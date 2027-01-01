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
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>
/// Writes the payload of the Map section (see <see cref="WorldBinaryFormat"/>).
/// </summary>
/// <remarks>
/// <para>Layout (lists are an <c>int</c> count followed by the items; a nullable value is a presence
/// flag followed by the value; ids are never written, the reader assigns them):</para>
/// <list type="number">
/// <item>Strings; boundary types (kind, flags, thickness, key); finishes (key); entity types (box, inner box, map collision box, occupancy,
/// rest faces, key, surfaces). Entry 0 is written like any other.</item>
/// <item>Space headers (removed, bounds).</item>
/// <item>Areas, openings, features, passages, portals, entities, object links, pieces: fields in declaration order.</item>
/// <item>Degeneration, then wear; revision, then realized revision.</item>
/// <item>Grids, one block per space in list order: geometry chunks (key, then cells and faces), then
/// owner chunks (key, then owners), then chunk revisions (key, revision). Chunks go in (Z, Y, X) key order;
/// all-default chunks are skipped, so equal content gives equal bytes whatever the allocation history.</item>
/// </list>
/// <para>
/// Deterministic. Rejects (with <see cref="ArgumentException"/>) what the reader could not restore:
/// nulls, undefined enum values or flag bits, ids that are not dense (objects <c>index + 1</c>, table
/// entries <c>index</c>), tables over <see cref="LilMap.MaxTableCount"/> entries, revisions out of range (map below 0,
/// realized outside -1..map, chunk stamps outside 0..map), and grid chunks and chunk stamps outside the coordinate
/// limits (<see cref="ChunkLimitChecks"/>).
/// References and canonical cells are not checked, so broken maps can still be saved for debugging.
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
    WriteList(writer, strings, (itemWriter, text) => itemWriter.Write(Require(text, "Map.Strings item")));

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

    var entityTypes = CheckTable(Require(map.EntityTypes, "Map.EntityTypes"), "Map.EntityTypes");
    writer.Write(entityTypes.Count);
    for (var index = 0; index < entityTypes.Count; index++)
    {
      var entry = Require(entityTypes[index], "Map.EntityTypes item");
      CheckTableId(entry.Id, index, "Map.EntityTypes");
      foreach (var box in new[] { Require(entry.Box, "LilEntityType.Box"), Require(entry.InnerBox, "LilEntityType.InnerBox") })
      {
        WriteVector3(writer, box.Min);
        WriteVector3(writer, box.Max);
      }
      WriteList(writer, Require(entry.MapCollisions, "LilEntityType.MapCollisions"), (itemWriter, collision) =>
      {
        Require(collision, "LilEntityType.MapCollisions item");
        WriteVector3(itemWriter, collision.Min);
        WriteVector3(itemWriter, collision.Max);
        itemWriter.Write(collision.Clear);
      });
      WriteFlags(writer, entry.Occupancy, "LilEntityType.Occupancy");
      WriteFlags(writer, entry.RestFaces, "LilEntityType.RestFaces");
      writer.Write(entry.Key);
      WriteList(writer, Require(entry.Surfaces, "LilEntityType.Surfaces"), (itemWriter, surface) =>
      {
        WriteVector3(itemWriter, surface.Min);
        WriteVector3(itemWriter, surface.Max);
        WriteFlags(itemWriter, surface.Face, "LilEntitySurface.Face");
      });
      WriteList(writer, Require(entry.Holds, "LilEntityType.Holds"), WriteVector3);
    }

    var spaces = Require(map.Spaces, "Map.Spaces");
    WriteObjects(writer, spaces, "Map.Spaces", WriteSpaceHeader);
    WriteObjects(writer, Require(map.Areas, "Map.Areas"), "Map.Areas", WriteArea);
    WriteObjects(writer, Require(map.Openings, "Map.Openings"), "Map.Openings", WriteOpening);
    WriteObjects(writer, Require(map.Features, "Map.Features"), "Map.Features", WriteFeature);
    WriteObjects(writer, Require(map.Passages, "Map.Passages"), "Map.Passages", WritePassage);
    WriteObjects(writer, Require(map.Portals, "Map.Portals"), "Map.Portals", WritePortal);
    WriteObjects(writer, Require(map.Entities, "Map.Entities"), "Map.Entities", WriteEntity);
    WriteObjects(writer, Require(map.ObjectLinks, "Map.ObjectLinks"), "Map.ObjectLinks", WriteObjectLink);

    var pieces = Require(map.Pieces, "Map.Pieces");
    WriteList(writer, pieces, (itemWriter, piece) => WritePiece(itemWriter, Require(piece, "Map.Pieces item")));
    CheckRevisions(map);
    writer.Write(map.Degeneration);
    writer.Write(map.Wear);
    writer.Write(map.Revision);
    writer.Write(map.RealizedRevision);

    var buffer = new byte[GeometryBodySize];
    foreach (var space in spaces) WriteGrids(writer, space, buffer, map.Revision);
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
        throw new ArgumentException(Invariant($"World holds {path}[{index}] with id {item.Id}; ids must be index + 1 ({index + 1})."), WorldParam);
      WriteFlag(writer, item.Removed);
      writeObject(writer, item);
    }
  }

  /// <summary>Checks a table's size.</summary>
  private static List<T> CheckTable<T>(List<T> table, string path)
  {
    if (table.Count > LilMap.MaxTableCount)
      throw new ArgumentException(Invariant($"World holds {path} with {table.Count} entries; at most {LilMap.MaxTableCount} are allowed."), WorldParam);
    return table;
  }

  /// <summary>Checks the map's revision (at least 0) and realized revision (-1 to the map's revision).</summary>
  private static void CheckRevisions(LilMap map)
  {
    if (map.Revision < 0)
      throw new ArgumentException(Invariant($"World holds map revision {map.Revision}; it must be at least 0."), WorldParam);
    if (map.RealizedRevision < -1 || map.RealizedRevision > map.Revision)
      throw new ArgumentException(Invariant($"World holds realized revision {map.RealizedRevision} outside -1..{map.Revision}."), WorldParam);
  }

  /// <summary>Checks a table entry's id is its index.</summary>
  private static void CheckTableId(ushort id, int index, string path)
  {
    if (id != index)
      throw new ArgumentException(Invariant($"World holds {path}[{index}] with id {id}; table ids must equal the index."), WorldParam);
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
    WriteGuidList(writer, Require(area.PoiIds, "LilMapArea.PoiIds"));
    WriteList(writer, Require(area.Facades, "LilMapArea.Facades"), WriteFacade);
    WriteIntList(writer, Require(area.ChildIds, "LilMapArea.ChildIds"));
    WriteEnum(writer, area.State, "LilMapArea.State");
    writer.Write(area.Stage);
    WriteFlag(writer, area.Degeneration.HasValue);
    if (area.Degeneration is { } degeneration) writer.Write(degeneration);
    WriteFlag(writer, area.Wear.HasValue);
    if (area.Wear is { } wear) writer.Write(wear);
  }

  /// <summary>Writes a facade: rect, front, bays.</summary>
  private static void WriteFacade(BinaryWriter writer, LilFacade facade)
  {
    WriteFaceRect(writer, Require(facade, "LilMapArea.Facades item").Rect);
    WriteEnum(writer, facade.Front, "LilFacade.Front");
    WriteIntList(writer, Require(facade.Bays, "LilFacade.Bays"));
  }

  /// <summary>Writes an opening's fields after <c>Removed</c>.</summary>
  private static void WriteOpening(BinaryWriter writer, LilOpening opening)
  {
    writer.Write(opening.SpaceId);
    WriteFaceRect(writer, opening.Rect);
    WriteEnum(writer, opening.Kind, "LilOpening.Kind");
    WriteInset(writer, opening.Inset);
    WriteInset(writer, opening.Frame);
    writer.Write(opening.FrameProtrusion);
    writer.Write(opening.PassageId);
    WriteConditionList(writer, Require(opening.Locks, "LilOpening.Locks"), "LilOpening.Locks");
    WriteFlag(writer, opening.Secret);
    WriteEnum(writer, opening.PassableFrom, "LilOpening.PassableFrom");
    writer.Write(opening.Asset);
    WriteEnum(writer, opening.Front, "LilOpening.Front");
    WriteFlag(writer, opening.Mirrored);
    writer.Write(opening.DressingFront);
    writer.Write(opening.DressingBack);
    writer.Write(opening.DressingFrontDepth);
    writer.Write(opening.DressingBackDepth);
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
    WriteEnum(writer, feature.Shape, "LilFeature.Shape");
    WriteVector3(writer, feature.OuterMin);
    WriteVector3(writer, feature.OuterMax);
    WriteVector3(writer, feature.InnerMin);
    WriteVector3(writer, feature.InnerMax);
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
    writer.Write(entity.Type);
    writer.Write(entity.SpaceId);
    WriteVector3(writer, entity.Position);
    WriteQuaternion(writer, entity.Rotation);
    WritePoint(writer, entity.Anchor);
    WriteEnum(writer, entity.Mount, "LilEntity.Mount");
    writer.Write(entity.Support);
    WriteFlag(writer, entity.Hold.HasValue);
    if (entity.Hold is { } hold) writer.Write(hold);
    WriteFlag(writer, entity.PoiId.HasValue);
    if (entity.PoiId is { } poiId) WriteGuid(writer, poiId);
    WriteFlag(writer, entity.Variant.HasValue);
    if (entity.Variant is { } variant) writer.Write(variant);
  }

  /// <summary>Writes an object link.</summary>
  private static void WriteObjectLink(BinaryWriter writer, LilObjectLink link)
  {
    WriteEnum(writer, link.Kind, "LilObjectLink.Kind");
    WriteObjectRef(writer, link.A, "LilObjectLink.A");
    WriteObjectRef(writer, link.B, "LilObjectLink.B");
  }

  /// <summary>Writes an object reference: kind, id.</summary>
  private static void WriteObjectRef(BinaryWriter writer, LilMapObjectRef reference, string path)
  {
    WriteEnum(writer, reference.Kind, path + ".Kind");
    writer.Write(reference.Id);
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
    writer.Write(piece.Materials.M0);
    writer.Write(piece.Materials.M1);
    writer.Write(piece.Materials.M2);
    writer.Write(piece.ColorSeed);
    WriteFlags(writer, piece.HiddenSides, "LilPiece.HiddenSides");
  }

  #endregion

  #region Grids

  /// <summary>Writes a space's grid block: geometry chunks, then owner chunks (skipping all-default chunks), then chunk revisions.</summary>
  /// <param name="writer">Payload writer.</param>
  /// <param name="space">The space.</param>
  /// <param name="buffer">Scratch buffer of at least <see cref="GeometryBodySize"/> bytes.</param>
  /// <param name="mapRevision">The map's revision; no chunk stamp may exceed it.</param>
  /// <exception cref="ArgumentException">A chunk lies outside the coordinate limits, or a chunk stamp or its key is out of range.</exception>
  private static void WriteGrids(BinaryWriter writer, LilSpace space, byte[] buffer, long mapRevision)
  {
    WriteChunks(writer, space.Geometry, space.Id, buffer, "geometry", GeometryBodySize,
      chunk => chunk.IsDefault(), ChunkLimitChecks.GeometryProblem, EncodeGeometry);
    WriteChunks(writer, space.Owners, space.Id, buffer, "owner", OwnerBodySize,
      chunk => chunk.IsDefault(), ChunkLimitChecks.OwnerProblem, EncodeOwners);
    var revisions = Require(space.ChunkRevisions, "LilSpace.ChunkRevisions");
    writer.Write(revisions.Count);
    foreach (var (key, revision) in revisions)
    {
      if (!ChunkAddressing.IsKeyInLimits(key))
        throw new ArgumentException(Invariant($"World holds a revision of chunk {key} in space {space.Id} outside the coordinate limits."), WorldParam);
      if (revision < 0 || revision > mapRevision)
        throw new ArgumentException(Invariant($"World holds revision {revision} of chunk {key} in space {space.Id} outside 0..{mapRevision}."), WorldParam);
      WritePoint(writer, key);
      writer.Write(revision);
    }
  }

  /// <summary>Encodes one chunk's body into <paramref name="body"/>, which is exactly one body long.</summary>
  /// <typeparam name="TChunk">Chunk type.</typeparam>
  private delegate void ChunkEncoder<in TChunk>(TChunk chunk, Span<byte> body);

  /// <summary>
  /// Writes one grid: the count of its non-default chunks, then each one's key and body in (Z, Y, X) key order.
  /// The per-chunk delegates run once per chunk; the per-cell work stays in <paramref name="encode"/>.
  /// </summary>
  /// <typeparam name="TChunk">Chunk type.</typeparam>
  /// <param name="writer">Payload writer.</param>
  /// <param name="grid">The grid.</param>
  /// <param name="spaceId">Id of the grid's space, for messages.</param>
  /// <param name="buffer">Scratch buffer of at least <paramref name="bodySize"/> bytes.</param>
  /// <param name="gridName">Grid name for messages, e.g. "geometry".</param>
  /// <param name="bodySize">Size of one encoded chunk body in bytes.</param>
  /// <param name="isDefault">Whether a chunk holds only defaults (such chunks are skipped).</param>
  /// <param name="limitProblem">Why a non-default chunk with a key breaks the coordinate limits; null when it doesn't.</param>
  /// <param name="encode">Encodes a chunk's body.</param>
  /// <exception cref="ArgumentException">A non-default chunk lies outside the coordinate limits.</exception>
  private static void WriteChunks<TChunk>(BinaryWriter writer, LilChunkGrid<TChunk> grid, int spaceId, byte[] buffer,
    string gridName, int bodySize, Func<TChunk, bool> isDefault, Func<TChunk, LilPoint, string?> limitProblem,
    ChunkEncoder<TChunk> encode)
    where TChunk : class
  {
    var chunks = new List<(LilPoint Key, TChunk Chunk)>();
    foreach (var (key, chunk) in grid.SortedChunks())
    {
      if (isDefault(chunk)) continue;
      if (limitProblem(chunk, key) is { } problem)
        throw new ArgumentException(Invariant($"World holds a {gridName} chunk {key} in space {spaceId} that {problem}."), WorldParam);
      chunks.Add((key, chunk));
    }
    writer.Write(chunks.Count);
    foreach (var (key, chunk) in chunks)
    {
      WritePoint(writer, key);
      encode(chunk, buffer.AsSpan(0, bodySize));
      writer.Write(buffer, 0, bodySize);
    }
  }

  /// <summary>Encodes an owner chunk's owners, one little-endian <see langword="int"/> per cell.</summary>
  private static void EncodeOwners(LilOwnerChunk chunk, Span<byte> body)
  {
    for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
      BinaryPrimitives.WriteInt32LittleEndian(body.Slice(index * OwnerSize), chunk.Owner[index]);
  }

  /// <summary>Encodes a geometry chunk's cells and faces into the body, checking their enum bytes.</summary>
  private static void EncodeGeometry(LilGeometryChunk chunk, Span<byte> span)
  {
    for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
    {
      var cell = chunk.Cells[index];
      var fill = (byte)cell.Fill;
      var shape = (byte)cell.Shape;
      if (!EnumBytes<EnCellFill>.IsDefined(fill) || !EnumBytes<EnCellShape>.IsDefined(shape))
        throw new ArgumentException(Invariant($"World holds a cell with undefined fill {fill} or shape {shape} near {chunk.Origin}."), WorldParam);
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
      faceBytes[6] = face.Dominant switch { null => FaceDominantNone, EnFaceSide.A => FaceDominantA, _ => FaceDominantB };
      BinaryPrimitives.WriteInt32LittleEndian(faceBytes.Slice(7), face.Opening);
    }
  }

  #endregion

  #region Values

  /// <summary>Writes an int list: count, then each value.</summary>
  private static void WriteIntList(BinaryWriter writer, List<int> values) =>
    WriteList(writer, values, (itemWriter, value) => itemWriter.Write(value));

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

  /// <summary>Writes a <c>[Flags]</c> value as one byte; only defined bits may be set.</summary>
  /// <typeparam name="T">Byte-sized flags enum.</typeparam>
  private static void WriteFlags<T>(BinaryWriter writer, T value, string path) where T : struct, Enum
  {
    var raw = Convert.ToByte(value, System.Globalization.CultureInfo.InvariantCulture);
    if (!EnumBytes<T>.HasOnlyDefinedBits(raw))
      throw new ArgumentException($"World holds undefined {typeof(T).Name} bits {raw} at {path}.", WorldParam);
    writer.Write(raw);
  }

  #endregion
}
