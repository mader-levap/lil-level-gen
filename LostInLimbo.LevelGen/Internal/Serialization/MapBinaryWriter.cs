using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static LostInLimbo.LevelGen.Internal.Serialization.BinaryWritePrimitives;
using static LostInLimbo.LevelGen.Internal.Serialization.WorldBinaryFormat;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>
/// Writes the payload of the Map section (see <see cref="WorldBinaryFormat"/>).
/// </summary>
/// <remarks>
/// <para>Layout (lists are an <c>int</c> count followed by the items; a nullable value is a presence
/// flag followed by the value; ids are never written, the reader assigns them):</para>
/// <list type="number">
/// <item>Strings; boundary types (kind, flags, thickness, key); finishes (key). Entry 0 is written like any other.</item>
/// <item>Space headers (removed, bounds).</item>
/// <item>Areas, openings, features, passages, portals, entities, pieces: fields in declaration order.</item>
/// <item>Grids, one block per space in list order: geometry chunks (key, then cells and faces), then
/// owner chunks (key, then owners). Chunks go in (Z, Y, X) key order; all-default chunks are skipped,
/// so equal content gives equal bytes whatever the allocation history.</item>
/// </list>
/// <para>
/// Deterministic. Rejects (with <see cref="ArgumentException"/>) what the reader could not restore:
/// nulls, undefined enum values or flag bits, ids that are not dense (objects <c>index + 1</c>, table
/// entries <c>index</c>) and tables over <see cref="LilMap.MaxTableCount"/> entries. References and canonical
/// cells are not checked, so broken maps can still be saved for debugging.
/// </para>
/// </remarks>
internal static class MapBinaryWriter
{
  #region Map

  /// <summary>Writes the whole map payload.</summary>
  /// <param name="writer">Payload writer.</param>
  /// <param name="map">Map to write.</param>
  /// <exception cref="ArgumentException">The map cannot be written faithfully (see remarks).</exception>
  public static void Write(BinaryWriter writer, LilMap map)
  {
    var strings = Require(map.Strings, "Map.Strings");
    writer.Write(strings.Count);
    foreach (var text in strings) writer.Write(Require(text, "Map.Strings item"));

    var boundaryTypes = CheckTable(Require(map.BoundaryTypes, "Map.BoundaryTypes"), "Map.BoundaryTypes");
    writer.Write(boundaryTypes.Count);
    for (var index = 0; index < boundaryTypes.Count; index++)
    {
      var entry = Require(boundaryTypes[index], "Map.BoundaryTypes item");
      CheckTableId(entry.Id, index, "Map.BoundaryTypes");
      WriteEnum(writer, entry.Kind, "LilBoundaryType.Kind");
      WriteFlags(writer, entry.Flags, "LilBoundaryType.Flags");
      writer.Write(entry.Thickness);
      writer.Write(entry.Key);
    }

    var finishes = CheckTable(Require(map.Finishes, "Map.Finishes"), "Map.Finishes");
    writer.Write(finishes.Count);
    for (var index = 0; index < finishes.Count; index++)
    {
      var entry = Require(finishes[index], "Map.Finishes item");
      CheckTableId(entry.Id, index, "Map.Finishes");
      writer.Write(entry.Key);
    }

    var spaces = Require(map.Spaces, "Map.Spaces");
    WriteObjects(writer, spaces, "Map.Spaces", WriteSpaceHeader);
    WriteObjects(writer, Require(map.Areas, "Map.Areas"), "Map.Areas", WriteArea);
    WriteObjects(writer, Require(map.Openings, "Map.Openings"), "Map.Openings", WriteOpening);
    WriteObjects(writer, Require(map.Features, "Map.Features"), "Map.Features", WriteFeature);
    WriteObjects(writer, Require(map.Passages, "Map.Passages"), "Map.Passages", WritePassage);
    WriteObjects(writer, Require(map.Portals, "Map.Portals"), "Map.Portals", WritePortal);
    WriteObjects(writer, Require(map.Entities, "Map.Entities"), "Map.Entities", WriteEntity);

    var pieces = Require(map.Pieces, "Map.Pieces");
    writer.Write(pieces.Count);
    foreach (var piece in pieces) WritePiece(writer, Require(piece, "Map.Pieces item"));

    var buffer = new byte[GeometryBodySize];
    foreach (var space in spaces) WriteGrids(writer, space, buffer);
  }

  /// <summary>Writes an object list: count, then each object after checking its id is <c>index + 1</c>.</summary>
  /// <typeparam name="T">Map object type.</typeparam>
  /// <param name="writer">Payload writer.</param>
  /// <param name="objects">The list.</param>
  /// <param name="path">Location of the list, for error messages.</param>
  /// <param name="writeObject">Writes one object's fields.</param>
  private static void WriteObjects<T>(BinaryWriter writer, List<T> objects, string path, Action<BinaryWriter, T> writeObject)
    where T : class, IMapObject
  {
    writer.Write(objects.Count);
    for (var index = 0; index < objects.Count; index++)
    {
      var item = Require(objects[index], path + " item");
      if (item.Id != index + 1)
        throw new ArgumentException($"World holds {path}[{index}] with id {item.Id}; ids must be index + 1 ({index + 1}).", WorldParam);
      WriteFlag(writer, item.Removed);
      writeObject(writer, item);
    }
  }

  /// <summary>Checks a table's size.</summary>
  private static List<T> CheckTable<T>(List<T> table, string path)
  {
    if (table.Count > LilMap.MaxTableCount)
      throw new ArgumentException($"World holds {path} with {table.Count} entries; at most {LilMap.MaxTableCount} are allowed.", WorldParam);
    return table;
  }

  /// <summary>Checks a table entry's id is its index.</summary>
  private static void CheckTableId(ushort id, int index, string path)
  {
    if (id != index)
      throw new ArgumentException($"World holds {path}[{index}] with id {id}; table ids must equal the index.", WorldParam);
  }

  #endregion

  #region Objects

  /// <summary>Writes a space header (its grids come last, see <see cref="WriteGrids"/>).</summary>
  private static void WriteSpaceHeader(BinaryWriter writer, LilSpace space)
  {
    WriteNullableBox(writer, space.Bounds);
  }

  /// <summary>Writes an area's fields after <c>Removed</c>.</summary>
  private static void WriteArea(BinaryWriter writer, LilMapArea area)
  {
    writer.Write(area.ParentId);
    writer.Write(area.Depth);
    writer.Write(area.Priority);
    writer.Write(area.SpaceId);
    WriteEnum(writer, area.Role, "LilMapArea.Role");
    WriteNullableBox(writer, area.Bounds);
    writer.Write(area.Theme);
    writer.Write(area.Subtheme);
    writer.Write(area.Zone);
    writer.Write(area.Builder);
    writer.Write(area.Seed);
    WriteIntList(writer, Require(area.Tags, "LilMapArea.Tags"));
    WriteGuidList(writer, Require(area.GraphNodeIds, "LilMapArea.GraphNodeIds"));
    WriteIntList(writer, Require(area.ChildIds, "LilMapArea.ChildIds"));
    WriteEnum(writer, area.State, "LilMapArea.State");
  }

  /// <summary>Writes an opening's fields after <c>Removed</c>.</summary>
  private static void WriteOpening(BinaryWriter writer, LilOpening opening)
  {
    writer.Write(opening.SpaceId);
    WriteFaceRect(writer, opening.Rect);
    WriteEnum(writer, opening.Kind, "LilOpening.Kind");
    WriteInset(writer, opening.Inset);
    writer.Write(opening.PassageId);
    var locks = Require(opening.Locks, "LilOpening.Locks");
    writer.Write(locks.Count);
    foreach (var condition in locks)
    {
      var checkedCondition = Require(condition, "LilOpening.Locks item");
      WriteEnum(writer, checkedCondition.Type, "LilCondition.Type");
      WriteGuid(writer, checkedCondition.RequiresPoi);
    }
    WriteFlag(writer, opening.Secret);
    WriteEnum(writer, opening.PassableFrom, "LilOpening.PassableFrom");
  }

  /// <summary>Writes a feature's fields after <c>Removed</c>.</summary>
  private static void WriteFeature(BinaryWriter writer, LilFeature feature)
  {
    writer.Write(feature.SpaceId);
    WriteEnum(writer, feature.Kind, "LilFeature.Kind");
    WriteBox(writer, feature.Box);
    WriteFlag(writer, feature.Direction.HasValue);
    if (feature.Direction is { } direction) WriteEnum(writer, direction, "LilFeature.Direction");
    WriteEnum(writer, feature.Mount, "LilFeature.Mount");
  }

  /// <summary>Writes a passage's fields after <c>Removed</c>.</summary>
  private static void WritePassage(BinaryWriter writer, LilPassage passage)
  {
    writer.Write(passage.AreaA);
    writer.Write(passage.AreaB);
    WriteFlag(writer, passage.Region.HasValue);
    if (passage.Region is { } region) WriteFaceRect(writer, region);
    WriteEnum(writer, passage.Kind, "LilPassage.Kind");
    WriteEnum(writer, passage.Direction, "LilPassage.Direction");
    WriteFlag(writer, passage.Required);
    WriteFlag(writer, passage.Secret);
    WriteFlag(writer, passage.GraphEdgeId.HasValue);
    if (passage.GraphEdgeId is { } edgeId) WriteGuid(writer, edgeId);
    WriteEnum(writer, passage.State, "LilPassage.State");
    WriteIntList(writer, Require(passage.OpeningIds, "LilPassage.OpeningIds"));
    WriteIntList(writer, Require(passage.FeatureIds, "LilPassage.FeatureIds"));
    WriteIntList(writer, Require(passage.PortalIds, "LilPassage.PortalIds"));
  }

  /// <summary>Writes a portal's fields after <c>Removed</c>.</summary>
  private static void WritePortal(BinaryWriter writer, LilPortal portal)
  {
    WritePortalEnd(writer, portal.From, "LilPortal.From");
    WritePortalEnd(writer, portal.To, "LilPortal.To");
    WriteEnum(writer, portal.Turn, "LilPortal.Turn");
    WriteEnum(writer, portal.Direction, "LilPortal.Direction");
  }

  /// <summary>Writes an entity's fields after <c>Removed</c>.</summary>
  private static void WriteEntity(BinaryWriter writer, LilEntity entity)
  {
    WriteEnum(writer, entity.Kind, "LilEntity.Kind");
    writer.Write(entity.Key);
    writer.Write(entity.SpaceId);
    WriteVector3(writer, entity.Position);
    WriteQuaternion(writer, entity.Rotation);
    WritePoint(writer, entity.Anchor);
    WriteEnum(writer, entity.Mount, "LilEntity.Mount");
    WriteFlag(writer, entity.PoiId.HasValue);
    if (entity.PoiId is { } poiId) WriteGuid(writer, poiId);
  }

  /// <summary>Writes a piece (pieces have no id and no tombstone).</summary>
  private static void WritePiece(BinaryWriter writer, LilPiece piece)
  {
    writer.Write(piece.AssetKey);
    writer.Write(piece.Variant);
    writer.Write(piece.SpaceId);
    WriteVector3(writer, piece.Position);
    WriteQuaternion(writer, piece.Rotation);
    WriteVector3(writer, piece.Scale);
    var source = piece.Source;
    WriteEnum(writer, source.Kind, "LilPieceSource.Kind");
    WriteNullableBox(writer, source.Box);
    WriteFlag(writer, source.Rect.HasValue);
    if (source.Rect is { } rect) WriteFaceRect(writer, rect);
    writer.Write(source.Id);
  }

  #endregion

  #region Grids

  /// <summary>Writes a space's grid block: geometry chunks, then owner chunks, skipping all-default chunks.</summary>
  /// <param name="writer">Payload writer.</param>
  /// <param name="space">The space.</param>
  /// <param name="buffer">Scratch buffer of at least <see cref="GeometryBodySize"/> bytes.</param>
  private static void WriteGrids(BinaryWriter writer, LilSpace space, byte[] buffer)
  {
    var geometry = new List<(LilPoint Key, LilGeometryChunk Chunk)>();
    foreach (var key in space.Geometry.SortedKeys)
      if (space.Geometry.TryGet(key, out var chunk) && !IsDefault(chunk)) geometry.Add((key, chunk));
    writer.Write(geometry.Count);
    foreach (var (key, chunk) in geometry)
    {
      WritePoint(writer, key);
      EncodeGeometry(chunk, buffer);
      writer.Write(buffer, 0, GeometryBodySize);
    }

    var owners = new List<(LilPoint Key, LilOwnerChunk Chunk)>();
    foreach (var key in space.Owners.SortedKeys)
      if (space.Owners.TryGet(key, out var chunk) && !IsDefault(chunk)) owners.Add((key, chunk));
    writer.Write(owners.Count);
    foreach (var (key, chunk) in owners)
    {
      WritePoint(writer, key);
      var span = buffer.AsSpan(0, OwnerBodySize);
      for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(index * OwnerSize), chunk.Owner[index]);
      writer.Write(buffer, 0, OwnerBodySize);
    }
  }

  /// <summary>Encodes a geometry chunk's cells and faces into the buffer, checking their enum bytes.</summary>
  private static void EncodeGeometry(LilGeometryChunk chunk, byte[] buffer)
  {
    var span = buffer.AsSpan(0, GeometryBodySize);
    for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
    {
      var cell = chunk.Cells[index];
      var fill = (byte)cell.Fill;
      var shape = (byte)cell.Shape;
      if (!EnumBytes<EnCellFill>.IsDefined(fill) || !EnumBytes<EnCellShape>.IsDefined(shape))
        throw new ArgumentException($"World holds a cell with undefined fill {fill} or shape {shape} near {chunk.Origin}.", WorldParam);
      var cellBytes = span.Slice(index * CellSize, CellSize);
      cellBytes[0] = fill;
      cellBytes[1] = shape;
      BinaryPrimitives.WriteUInt16LittleEndian(cellBytes.Slice(2), cell.Material);
      BinaryPrimitives.WriteInt32LittleEndian(cellBytes.Slice(4), cell.Feature);
    }

    var faces = span.Slice(ChunkAddressing.CellsPerChunk * CellSize);
    for (var index = 0; index < ChunkAddressing.FacesPerChunk; index++)
    {
      var face = chunk.Faces[index];
      var faceBytes = faces.Slice(index * FaceSize, FaceSize);
      BinaryPrimitives.WriteUInt16LittleEndian(faceBytes, face.BoundaryType);
      BinaryPrimitives.WriteUInt16LittleEndian(faceBytes.Slice(2), face.FinishA);
      BinaryPrimitives.WriteUInt16LittleEndian(faceBytes.Slice(4), face.FinishB);
      BinaryPrimitives.WriteInt32LittleEndian(faceBytes.Slice(6), face.Opening);
    }
  }

  /// <summary>Whether a geometry chunk holds only default cells and faces.</summary>
  internal static bool IsDefault(LilGeometryChunk chunk)
  {
    foreach (var cell in chunk.Cells) if (cell != default) return false;
    foreach (var face in chunk.Faces) if (face != default) return false;
    return true;
  }

  /// <summary>Whether an owner chunk holds only zeros.</summary>
  internal static bool IsDefault(LilOwnerChunk chunk)
  {
    foreach (var owner in chunk.Owner) if (owner != 0) return false;
    return true;
  }

  #endregion

  #region Values

  /// <summary>Writes an int list: count, then each value.</summary>
  private static void WriteIntList(BinaryWriter writer, List<int> values)
  {
    writer.Write(values.Count);
    foreach (var value in values) writer.Write(value);
  }

  /// <summary>Writes a point: X, Y, Z.</summary>
  private static void WritePoint(BinaryWriter writer, LilPoint point)
  {
    writer.Write(point.X);
    writer.Write(point.Y);
    writer.Write(point.Z);
  }

  /// <summary>Writes a box: min, then size.</summary>
  private static void WriteBox(BinaryWriter writer, LilBox box)
  {
    WritePoint(writer, box.Min);
    WritePoint(writer, box.Size);
  }

  /// <summary>Writes a presence flag, then the box when present.</summary>
  private static void WriteNullableBox(BinaryWriter writer, LilBox? box)
  {
    WriteFlag(writer, box.HasValue);
    if (box is { } value) WriteBox(writer, value);
  }

  /// <summary>Writes a face rect: axis, plane, min U, min V, size U, size V.</summary>
  private static void WriteFaceRect(BinaryWriter writer, LilFaceRect rect)
  {
    WriteEnum(writer, rect.Axis, "LilFaceRect.Axis");
    writer.Write(rect.Plane);
    writer.Write(rect.MinU);
    writer.Write(rect.MinV);
    writer.Write(rect.SizeU);
    writer.Write(rect.SizeV);
  }

  /// <summary>Writes a portal end: space id, rect, side.</summary>
  private static void WritePortalEnd(BinaryWriter writer, LilPortalEnd end, string path)
  {
    writer.Write(end.SpaceId);
    WriteFaceRect(writer, end.Rect);
    WriteEnum(writer, end.Side, path + ".Side");
  }

  /// <summary>Writes an inset: min U, min V, max U, max V.</summary>
  private static void WriteInset(BinaryWriter writer, LilInset inset)
  {
    writer.Write(inset.MinU);
    writer.Write(inset.MinV);
    writer.Write(inset.MaxU);
    writer.Write(inset.MaxV);
  }

  /// <summary>Writes a vector: X, Y, Z.</summary>
  private static void WriteVector3(BinaryWriter writer, Vector3 value)
  {
    writer.Write(value.X);
    writer.Write(value.Y);
    writer.Write(value.Z);
  }

  /// <summary>Writes a quaternion: X, Y, Z, W.</summary>
  private static void WriteQuaternion(BinaryWriter writer, Quaternion value)
  {
    writer.Write(value.X);
    writer.Write(value.Y);
    writer.Write(value.Z);
    writer.Write(value.W);
  }

  /// <summary>Writes boundary flags as one byte; only defined bits may be set.</summary>
  private static void WriteFlags(BinaryWriter writer, EnBoundaryFlags value, string path)
  {
    var raw = (byte)value;
    if (!EnumBytes<EnBoundaryFlags>.HasOnlyDefinedBits(raw))
      throw new ArgumentException($"World holds undefined {nameof(EnBoundaryFlags)} bits {raw} at {path}.", WorldParam);
    writer.Write(raw);
  }

  #endregion
}
