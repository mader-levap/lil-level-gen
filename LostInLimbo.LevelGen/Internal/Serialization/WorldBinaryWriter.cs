using System;
using System.Collections.Generic;
using System.IO;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using static LostInLimbo.LevelGen.Internal.Serialization.WorldBinaryFormat;
using static LostInLimbo.LevelGen.Internal.Serialization.BinaryWritePrimitives;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>
/// Writes a <see cref="LilWorld"/> in the binary world format (see <see cref="WorldBinaryFormat"/>).
/// </summary>
/// <remarks>
/// Deterministic: the same world always produces the same bytes. Reach entries are written sorted
/// by key, so the output never depends on dictionary insertion order. Each section payload is
/// buffered in memory so its length can precede it.
/// </remarks>
internal static class WorldBinaryWriter
{
  #region Container

  /// <summary>
  /// Writes the whole world: header, every section and the end marker. Leaves the stream open.
  /// </summary>
  /// <param name="world">World to write.</param>
  /// <param name="stream">Writable target stream.</param>
  /// <exception cref="ArgumentException">
  /// The world holds a null container or an undefined enum value, its properties, configuration or catalog are invalid, or its
  /// map can't be written faithfully (see <see cref="MapBinaryWriter"/>).
  /// </exception>
  public static void Write(LilWorld world, Stream stream)
  {
    using var writer = new BinaryWriter(stream, Utf8, leaveOpen: true);
    writer.Write(Magic);
    writer.Write(FormatVersion);

    var meta = Require(world.Meta, "Meta");
    var stats = Require(world.Stats, "Stats");
    var graph = Require(world.Graph, "Graph");
    var map = Require(world.Map, "Map");
    WriteSection(writer, EnSection.World, payload => WriteEnum(payload, world.Phase, "Phase"));
    WriteSection(writer, EnSection.Meta, payload => WriteMeta(payload, meta));
    WriteSection(writer, EnSection.Stats, payload =>
    {
      payload.Write(stats.Steps);
      payload.Write(stats.GraphFallbacks);
      payload.Write(stats.PortalFallbacks);
      payload.Write(stats.FixturesLeftOut);
    });
    WriteSection(writer, EnSection.Graph, payload => WriteGraph(payload, graph));
    WriteSection(writer, EnSection.Map, payload => MapBinaryWriter.Write(payload, map));
    writer.Write((byte)EnSection.End);
  }

  /// <summary>
  /// Writes one section: its id, the payload length and the payload produced by <paramref name="writePayload"/>.
  /// </summary>
  /// <param name="writer">Writer of the target stream.</param>
  /// <param name="section">Section to write.</param>
  /// <param name="writePayload">Writes the payload into the given buffer writer.</param>
  private static void WriteSection(BinaryWriter writer, EnSection section, Action<BinaryWriter> writePayload)
  {
    using var buffer = new MemoryStream();
    using (var payload = new BinaryWriter(buffer, Utf8, leaveOpen: true))
    {
      writePayload(payload);
    }

    writer.Write((byte)section);
    writer.Write((int)buffer.Length);
    writer.Write(buffer.GetBuffer(), 0, (int)buffer.Length);
  }

  /// <summary>Writes the properties, the configuration and the catalog; each may be absent.</summary>
  /// <param name="writer">Payload writer.</param>
  /// <param name="meta">Meta data holding them.</param>
  private static void WriteMeta(BinaryWriter writer, LilWorldMeta meta)
  {
    WriteNullableString(writer, meta.Props is null ? null : LevelGenSerializer.SerializePropertiesCompact(meta.Props));
    WriteNullableString(writer, meta.Config is null ? null : LevelGenSerializer.SerializeConfigCompact(meta.Config));
    WriteFlag(writer, meta.Catalog is not null);
    if (meta.Catalog is not { } catalog) return;
    writer.Write(LevelGenSerializer.SerializeAssetsCompact(catalog.Assets));
    writer.Write(LevelGenSerializer.SerializeDegenerationCompact(catalog.Degeneration));
    // Themes enumerate in key order.
    writer.Write(catalog.Themes.Count);
    foreach (var theme in catalog.Themes.Values) writer.Write(LevelGenSerializer.SerializeThemeCompact(theme));
  }

  #endregion

  #region Graph

  /// <summary>Writes the graph: node count and nodes, then edge count and edges.</summary>
  /// <param name="writer">Payload writer.</param>
  /// <param name="graph">Graph to write.</param>
  private static void WriteGraph(BinaryWriter writer, LilGraph graph)
  {
    var nodes = Require(graph.Nodes, "Graph.Nodes");
    WriteList(writer, nodes, (itemWriter, node) => WriteNode(itemWriter, Require(node, "Graph.Nodes item")));

    var edges = Require(graph.Edges, "Graph.Edges");
    WriteList(writer, edges, (itemWriter, edge) => WriteEdge(itemWriter, Require(edge, "Graph.Edges item")));
  }

  /// <summary>Writes one node with its style, POIs and reach metadata.</summary>
  /// <param name="writer">Payload writer.</param>
  /// <param name="node">Node to write.</param>
  private static void WriteNode(BinaryWriter writer, LilNode node)
  {
    WriteGuid(writer, node.Id);
    writer.Write(node.RelSize);
    writer.Write(node.MaxEdges);
    WriteFlag(writer, node.Secret);
    WriteNullableString(writer, Require(node.Style, "LilNode.Style").Group);

    WriteList(writer, Require(node.Pois, "LilNode.Pois"), (itemWriter, poi) => WritePoi(itemWriter, Require(poi, "LilNode.Pois item")));

    WriteReach(writer, Require(node.Reach, "LilNode.Reach"));
    WriteGuidList(writer, Require(node.OpenReach, "LilNode.OpenReach"));
    writer.Write(node.BuildOrder);
  }

  /// <summary>Writes one POI: id, type, optional name.</summary>
  /// <param name="writer">Payload writer.</param>
  /// <param name="poi">POI to write.</param>
  private static void WritePoi(BinaryWriter writer, LilPoi poi)
  {
    WriteGuid(writer, poi.Id);
    WriteEnum(writer, poi.Type, "LilPoi.Type");
    WriteNullableString(writer, poi.Name);
  }

  /// <summary>Writes the reach map with entries sorted by key; each list keeps its order.</summary>
  /// <param name="writer">Payload writer.</param>
  /// <param name="reach">Reach map to write.</param>
  private static void WriteReach(BinaryWriter writer, Dictionary<Guid, List<Guid>> reach)
  {
    var keys = new List<Guid>(reach.Keys);
    keys.Sort();

    writer.Write(keys.Count);
    foreach (var key in keys)
    {
      WriteGuid(writer, key);
      WriteGuidList(writer, Require(reach[key], "LilNode.Reach list"));
    }
  }

  /// <summary>Writes one edge with its conditions.</summary>
  /// <param name="writer">Payload writer.</param>
  /// <param name="edge">Edge to write.</param>
  private static void WriteEdge(BinaryWriter writer, LilEdge edge)
  {
    WriteGuid(writer, edge.Id);
    WriteGuid(writer, edge.From);
    WriteGuid(writer, edge.To);
    WriteEnum(writer, edge.Direction, "LilEdge.Direction");
    WriteFlag(writer, edge.Chokepoint);
    WriteFlag(writer, edge.Secret);

    WriteConditionList(writer, Require(edge.Conditions, "LilEdge.Conditions"), "LilEdge.Conditions");
  }

  #endregion
}
