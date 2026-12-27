using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Theme;
using static LostInLimbo.LevelGen.Internal.Serialization.WorldBinaryFormat;
using static LostInLimbo.LevelGen.Internal.Serialization.BinaryReadPrimitives;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>
/// Reads a <see cref="LilWorld"/> written in the binary world format (see <see cref="WorldBinaryFormat"/>).
/// </summary>
/// <remarks>
/// Strict: the signature and the format version must match, every section must appear exactly
/// once in order and consume exactly its declared length, and every count, flag and enum value
/// must be valid, as must the properties and the configuration. The catalog must be well-formed, but its data isn't checked. Any violation is reported as
/// <see cref="InvalidDataException"/>; graph and map semantics (references, beatability, map validity) are not checked.
/// </remarks>
internal static class WorldBinaryReader
{
  #region Container

  /// <summary>
  /// Reads a whole world and stops right after its end marker. Leaves the stream open.
  /// </summary>
  /// <param name="stream">Readable source stream.</param>
  /// <returns>The world read from the stream.</returns>
  /// <exception cref="InvalidDataException">The data is not a valid saved world of this format version.</exception>
  public static LilWorld Read(Stream stream)
  {
    try
    {
      return ReadWorld(stream);
    }
    catch (EndOfStreamException exception)
    {
      throw Fail("the data ends unexpectedly.", exception);
    }
    catch (DecoderFallbackException exception)
    {
      throw Fail("a string is not valid UTF-8.", exception);
    }
  }

  /// <summary>Reads the header, every section in order and the end marker.</summary>
  /// <param name="stream">Readable source stream.</param>
  /// <returns>The world read from the stream.</returns>
  private static LilWorld ReadWorld(Stream stream)
  {
    using var reader = new BinaryReader(stream, Utf8, leaveOpen: true);
    ReadHeader(reader);

    var world = new LilWorld();
    ReadSection(reader, EnSection.World, payload => world.Phase = ReadEnum<EnPhase>(payload, "phase"));
    ReadSection(reader, EnSection.Meta, payload =>
    {
      world.Meta.Props = ReadInput(payload, "properties", LevelGenSerializer.DeserializeProperties);
      world.Meta.Config = ReadInput(payload, "configuration", LevelGenSerializer.DeserializeConfig);
      world.Meta.Catalog = ReadCatalog(payload);
    });
    ReadSection(reader, EnSection.Stats, payload =>
    {
      world.Stats.Steps = payload.ReadInt64();
      world.Stats.GraphFallbacks = payload.ReadInt64();
      world.Stats.PortalFallbacks = payload.ReadInt64();
      world.Stats.FixturesLeftOut = payload.ReadInt64();
    });
    ReadSection(reader, EnSection.Graph, payload => world.Graph = ReadGraph(payload));
    ReadSection(reader, EnSection.Map, payload => world.Map = MapBinaryReader.Read(payload));

    var end = reader.ReadByte();
    if (end != (byte)EnSection.End) throw Fail($"expected the end marker, found section id {end}.");
    return world;
  }

  /// <summary>Checks the signature and the format version.</summary>
  /// <param name="reader">Reader of the source stream.</param>
  private static void ReadHeader(BinaryReader reader)
  {
    Span<byte> magic = stackalloc byte[Magic.Length];
    ReadExactly(reader, magic);
    if (!magic.SequenceEqual(Magic)) throw Fail("the signature does not match; the data is not a saved world.");

    var version = reader.ReadUInt16();
    if (version != FormatVersion)
      throw Fail($"format version {version} is not supported; this library reads only version {FormatVersion}.");
  }

  /// <summary>
  /// Reads one section: checks its id and length, then reads its payload through a view bounded
  /// to that length and requires the payload to consume it exactly.
  /// </summary>
  /// <param name="reader">Reader of the source stream.</param>
  /// <param name="expected">Section that must come next.</param>
  /// <param name="readPayload">Reads the payload from the given bounded reader.</param>
  private static void ReadSection(BinaryReader reader, EnSection expected, Action<BinaryReader> readPayload)
  {
    var id = reader.ReadByte();
    if (id != (byte)expected)
    {
      throw Fail(Enum.IsDefined(typeof(EnSection), id)
        ? $"expected section {expected}, found section {(EnSection)id}."
        : $"unknown section id {id} where section {expected} was expected.");
    }

    var length = reader.ReadInt32();
    if (length < 0) throw Fail(Invariant($"section {expected} has a negative length {length}."));
    var stream = reader.BaseStream;
    if (stream.CanSeek && length > stream.Length - stream.Position)
      throw Fail(Invariant($"section {expected} declares {length} bytes, but only {stream.Length - stream.Position} remain."));

    using var bounded = new BoundedReadStream(reader.BaseStream, length);
    using var payload = new BinaryReader(bounded, Utf8, leaveOpen: true);
    try
    {
      readPayload(payload);
    }
    catch (EndOfStreamException exception) when (bounded.Remaining == 0)
    {
      // The bound was hit, not the end of the data: the declared length is too short.
      throw Fail($"section {expected} is shorter than its content.", exception);
    }

    if (bounded.Remaining != 0)
      throw Fail(Invariant($"section {expected} has {bounded.Remaining} unread bytes; its length does not match its content."));
  }

  /// <summary>Reads one optional JSON object of the meta section.</summary>
  /// <typeparam name="T">Data class.</typeparam>
  /// <param name="reader">Payload reader.</param>
  /// <param name="what">Name of the object, for error messages.</param>
  /// <param name="deserialize">Parses and validates the JSON; throws <see cref="ArgumentException"/> when it is bad.</param>
  /// <returns>The object, or <see langword="null"/> when absent.</returns>
  private static T? ReadInput<T>(BinaryReader reader, string what, Func<string, T> deserialize) where T : class
  {
    return ReadNullableString(reader, what) is { } json ? Parse(json, what, deserialize) : null;
  }

  /// <summary>
  /// Reads the optional theme catalog. Only its form is checked: a catalog that a later version of the library finds errors in
  /// must still load.
  /// </summary>
  /// <param name="reader">Payload reader.</param>
  /// <returns>The catalog, or <see langword="null"/> when absent.</returns>
  private static ThmCatalog? ReadCatalog(BinaryReader reader)
  {
    if (!ReadFlag(reader, "catalog presence")) return null;
    var assets = Parse(ReadBoundedString(reader, "catalog assets"), "catalog assets", LevelGenSerializer.DeserializeAssets);
    var degeneration = Parse(ReadBoundedString(reader, "catalog degeneration"), "catalog degeneration", LevelGenSerializer.DeserializeDegeneration);
    var themes = ReadList(reader, "catalog theme", MinStringSize, itemReader =>
      Parse(ReadBoundedString(itemReader, "catalog theme"), "catalog theme", LevelGenSerializer.DeserializeTheme));
    try
    {
      return ThmCatalog.CreateUnchecked(assets, degeneration, themes);
    }
    catch (ArgumentException exception)
    {
      throw Fail($"the catalog can't be read: {exception.Message}", exception);
    }
  }

  /// <summary>Parses the JSON of an object of the meta section.</summary>
  /// <typeparam name="T">Data class.</typeparam>
  /// <param name="json">The JSON.</param>
  /// <param name="what">Name of the object, for error messages.</param>
  /// <param name="deserialize">Parses the JSON; throws <see cref="ArgumentException"/> when it is bad.</param>
  /// <returns>The object.</returns>
  private static T Parse<T>(string json, string what, Func<string, T> deserialize)
  {
    try
    {
      return deserialize(json);
    }
    catch (ArgumentException exception)
    {
      throw Fail($"the {what} can't be read: {exception.Message}", exception);
    }
  }

  #endregion

  #region Graph

  /// <summary>Reads the graph: nodes, then edges.</summary>
  /// <param name="reader">Payload reader.</param>
  /// <returns>The graph.</returns>
  private static LilGraph ReadGraph(BinaryReader reader)
  {
    var nodes = ReadList(reader, "node", MinNodeSize, ReadNode);
    var edges = ReadList(reader, "edge", MinEdgeSize, ReadEdge);

    return new LilGraph { Nodes = nodes, Edges = edges };
  }

  /// <summary>Reads one node with its style, POIs and reach metadata.</summary>
  /// <param name="reader">Payload reader.</param>
  /// <returns>The node.</returns>
  private static LilNode ReadNode(BinaryReader reader)
  {
    var id = ReadGuid(reader);
    var relSize = reader.ReadInt32();
    var maxEdges = reader.ReadInt32();
    var secret = ReadFlag(reader, "node secret");
    var group = ReadNullableString(reader, "style group");

    var pois = ReadList(reader, "POI", MinPoiSize, ReadPoi);

    var reach = ReadReach(reader);
    var openReach = ReadGuidList(reader, "open reach");
    return new LilNode
    {
      Id = id,
      RelSize = relSize,
      MaxEdges = maxEdges,
      Secret = secret,
      Style = new LilStyle { Group = group },
      Pois = pois,
      Reach = reach,
      OpenReach = openReach,
      BuildOrder = reader.ReadInt32(),
    };
  }

  /// <summary>Reads one POI: id, type, optional name.</summary>
  /// <param name="reader">Payload reader.</param>
  /// <returns>The POI.</returns>
  private static LilPoi ReadPoi(BinaryReader reader)
  {
    var id = ReadGuid(reader);
    var type = ReadEnum<EnPoiType>(reader, "POI type");
    return new LilPoi { Id = id, Type = type, Name = ReadNullableString(reader, "POI name") };
  }

  /// <summary>Reads the reach map; every key must be unique.</summary>
  /// <param name="reader">Payload reader.</param>
  /// <returns>The reach map.</returns>
  private static Dictionary<Guid, List<Guid>> ReadReach(BinaryReader reader)
  {
    var count = ReadCount(reader, "reach entry", MinReachEntrySize);
    var reach = new Dictionary<Guid, List<Guid>>(Capacity(count));
    for (var i = 0; i < count; i++)
    {
      var key = ReadGuid(reader);
      if (!reach.TryAdd(key, ReadGuidList(reader, "reach")))
        throw Fail($"reach key {key} appears twice in one node.");
    }

    return reach;
  }

  /// <summary>Reads one edge with its conditions.</summary>
  /// <param name="reader">Payload reader.</param>
  /// <returns>The edge.</returns>
  private static LilEdge ReadEdge(BinaryReader reader)
  {
    var id = ReadGuid(reader);
    var from = ReadGuid(reader);
    var to = ReadGuid(reader);
    var direction = ReadEnum<EnPassageDirection>(reader, "passage direction");
    var chokepoint = ReadFlag(reader, "edge chokepoint");
    var secret = ReadFlag(reader, "edge secret");

    var conditions = ReadConditionList(reader, "edge condition");

    return new LilEdge
    {
      Id = id,
      From = from,
      To = to,
      Direction = direction,
      Chokepoint = chokepoint,
      Secret = secret,
      Conditions = conditions,
    };
  }

  #endregion
}
