using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static LostInLimbo.LevelGen.Internal.Serialization.BinaryReadPrimitives;
using static LostInLimbo.LevelGen.Internal.Serialization.WorldBinaryFormat;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>
/// Reads the payload of the Map section written by <see cref="MapBinaryWriter"/> (layout there).
/// </summary>
/// <remarks>
/// Guarantees memory safety and shape only; every failure reaches the caller of <see cref="WorldBinaryReader"/> as an
/// <see cref="InvalidDataException"/>:
/// <list type="bullet">
/// <item>every count is checked against the bytes left (each chunk is backed by its bytes), table counts are at most <see cref="LilMap.MaxTableCount"/>;</item>
/// <item>enum bytes are defined, flag bits defined, flag bytes 0 or 1;</item>
/// <item>ids are assigned (objects <c>index + 1</c>, table entries <c>index</c>), so they are dense by construction;</item>
/// <item>chunks are canonical: keys within the coordinate limits' chunk range, strictly ascending in (Z, Y, X)
/// order, no all-default chunk, and chunks at the top key on an axis hold only values within the limits.</item>
/// </list>
/// References, box validity and canonical cells are not checked; that is the editor's and validator's job.
/// </remarks>
internal static class MapBinaryReader
{
  #region Map

  /// <summary>Reads the whole map payload.</summary>
  /// <param name="reader">Payload reader bounded to the Map section.</param>
  /// <returns>The map.</returns>
  public static LilMap Read(BinaryReader reader)
  {
    var strings = ReadList(reader, "string", MinStringSize, itemReader => ReadBoundedString(itemReader, "map string"));

    var boundaryCount = ReadTableCount(reader, "boundary type", BoundaryTypeSize);
    var boundaryTypes = new List<LilBoundaryType>(Capacity(boundaryCount));
    for (var index = 0; index < boundaryCount; index++)
    {
      boundaryTypes.Add(new LilBoundaryType
      {
        Id = (ushort)index,
        Kind = ReadEnum<EnBoundaryKind>(reader, "boundary kind"),
        Flags = ReadFlags<EnBoundaryFlags>(reader, "boundary flags"),
        Thickness = reader.ReadSingle(),
        Key = reader.ReadInt32(),
      });
    }

    var finishCount = ReadTableCount(reader, "finish", FinishSize);
    var finishes = new List<LilFinish>(Capacity(finishCount));
    for (var index = 0; index < finishCount; index++) finishes.Add(new LilFinish { Id = (ushort)index, Key = reader.ReadInt32() });

    var entityTypeCount = ReadTableCount(reader, "entity type", MinEntityTypeSize);
    var entityTypes = new List<LilEntityType>(Capacity(entityTypeCount));
    for (var index = 0; index < entityTypeCount; index++)
    {
      entityTypes.Add(new LilEntityType
      {
        Id = (ushort)index,
        Box = new(ReadVector3(reader), ReadVector3(reader)),
        InnerBox = new(ReadVector3(reader), ReadVector3(reader)),
        MapCollisions = ReadList(reader, "entity map collision box", MapCollisionSize, itemReader =>
          new LilMapCollision(ReadVector3(itemReader), ReadVector3(itemReader), ReadFlag(itemReader, "entity map collision clear"))),
        Occupancy = ReadFlags<EnOccupancy>(reader, "entity occupancy"),
        RestFaces = ReadFlags<EnRestFaces>(reader, "entity rest faces"),
        Key = reader.ReadInt32(),
        Surfaces = ReadList(reader, "entity surface", EntitySurfaceSize, itemReader =>
          new LilEntitySurface(ReadVector3(itemReader), ReadVector3(itemReader), ReadFlags<EnRestFaces>(itemReader, "entity surface face"))),
        Holds = ReadList(reader, "entity hold", Vector3Size, ReadVector3),
      });
    }

    var map = new LilMap
    {
      Strings = strings,
      BoundaryTypes = boundaryTypes,
      Finishes = finishes,
      EntityTypes = entityTypes,
      Spaces = ReadObjects(reader, "space", MinSpaceSize, ReadSpaceHeader),
      Areas = ReadObjects(reader, "area", MinAreaSize, ReadArea),
      Openings = ReadObjects(reader, "opening", MinOpeningSize, ReadOpening),
      Features = ReadObjects(reader, "feature", MinFeatureSize, ReadFeature),
      Passages = ReadObjects(reader, "passage", MinPassageSize, ReadPassage),
      Portals = ReadObjects(reader, "portal", PortalSize, ReadPortal),
      Entities = ReadObjects(reader, "entity", MinEntitySize, ReadEntity),
      ObjectLinks = ReadObjects(reader, "object link", ObjectLinkSize, ReadObjectLink),
    };

    map.Pieces = ReadList(reader, "piece", MinPieceSize, ReadPiece);
    map.Degeneration = reader.ReadSingle();
    map.Wear = reader.ReadSingle();
    map.Revision = reader.ReadInt64();
    if (map.Revision < 0) throw Fail(Invariant($"map revision {map.Revision} is negative."));
    map.RealizedRevision = reader.ReadInt64();
    if (map.RealizedRevision < -1 || map.RealizedRevision > map.Revision)
      throw Fail(Invariant($"realized revision {map.RealizedRevision} is outside -1..{map.Revision}."));

    var buffer = new byte[GeometryBodySize];
    foreach (var space in map.Spaces) ReadGrids(reader, space, buffer, map.Revision);
    return map;
  }

  /// <summary>Reads an object list, assigning <c>Id = index + 1</c> and reading <c>Removed</c> first.</summary>
  /// <typeparam name="T">Map object type.</typeparam>
  /// <param name="reader">Payload reader.</param>
  /// <param name="what">Name of the objects, for error messages.</param>
  /// <param name="minSize">Smallest serialized object in bytes.</param>
  /// <param name="readObject">Reads one object's remaining fields; receives the id and the removed flag.</param>
  /// <returns>The objects.</returns>
  private static List<T> ReadObjects<T>(BinaryReader reader, string what, int minSize, Func<BinaryReader, int, bool, T> readObject)
  {
    var count = ReadCount(reader, what, minSize);
    var objects = new List<T>(Capacity(count));
    for (var index = 0; index < count; index++)
    {
      var removed = ReadFlag(reader, what + " removed");
      objects.Add(readObject(reader, index + 1, removed));
    }
    return objects;
  }

  /// <summary>Reads a table count: a regular count that is also at most <see cref="LilMap.MaxTableCount"/>.</summary>
  private static int ReadTableCount(BinaryReader reader, string what, int entrySize)
  {
    var count = ReadCount(reader, what, entrySize);
    if (count > LilMap.MaxTableCount) throw Fail(Invariant($"the {what} table has {count} entries; at most {LilMap.MaxTableCount} are allowed."));
    return count;
  }

  #endregion

  #region Objects

  /// <summary>Reads a space header; its grids are read last (see <see cref="ReadGrids"/>).</summary>
  private static LilSpace ReadSpaceHeader(BinaryReader reader, int id, bool removed)
  {
    return new LilSpace { Id = id, Removed = removed, Bounds = ReadNullableBox(reader, "space bounds") };
  }

  /// <summary>Reads an area.</summary>
  private static LilMapArea ReadArea(BinaryReader reader, int id, bool removed)
  {
    return new LilMapArea
    {
      Id = id,
      Removed = removed,
      ParentId = reader.ReadInt32(),
      Depth = reader.ReadInt32(),
      Priority = reader.ReadInt32(),
      SpaceId = reader.ReadInt32(),
      Role = ReadEnum<EnAreaRole>(reader, "area role"),
      Bounds = ReadNullableBox(reader, "area bounds"),
      Theme = reader.ReadInt32(),
      Subtheme = reader.ReadInt32(),
      Zone = reader.ReadInt32(),
      Builder = reader.ReadInt32(),
      Seed = reader.ReadInt64(),
      Tags = ReadIntList(reader, "area tag"),
      GraphNodeIds = ReadGuidList(reader, "area graph node"),
      PoiIds = ReadGuidList(reader, "area POI"),
      Facades = ReadList(reader, "area facade", MinFacadeSize, ReadFacade),
      ChildIds = ReadIntList(reader, "area child"),
      State = ReadEnum<EnAreaState>(reader, "area state"),
      Stage = reader.ReadInt32(),
      Degeneration = ReadFlag(reader, "area degeneration presence") ? reader.ReadSingle() : null,
      Wear = ReadFlag(reader, "area wear presence") ? reader.ReadSingle() : null,
    };
  }

  /// <summary>Reads a facade: rect, front, bays.</summary>
  private static LilFacade ReadFacade(BinaryReader reader) => new()
  {
    Rect = ReadFaceRect(reader),
    Front = ReadEnum<EnFaceSide>(reader, "facade front"),
    Bays = ReadIntList(reader, "facade bay"),
  };

  /// <summary>Reads an opening.</summary>
  private static LilOpening ReadOpening(BinaryReader reader, int id, bool removed)
  {
    var opening = new LilOpening
    {
      Id = id,
      Removed = removed,
      SpaceId = reader.ReadInt32(),
      Rect = ReadFaceRect(reader),
      Kind = ReadEnum<EnOpeningKind>(reader, "opening kind"),
      Inset = ReadInset(reader),
      Frame = ReadInset(reader),
      FrameProtrusion = reader.ReadSingle(),
      PassageId = reader.ReadInt32(),
    };

    opening.Locks = ReadConditionList(reader, "opening lock");
    opening.Secret = ReadFlag(reader, "opening secret");
    opening.PassableFrom = ReadEnum<EnOpeningPass>(reader, "opening passable-from");
    opening.Asset = reader.ReadInt32();
    opening.Front = ReadEnum<EnFaceSide>(reader, "opening front");
    opening.Mirrored = ReadFlag(reader, "opening mirrored");
    opening.DressingFront = reader.ReadInt32();
    opening.DressingBack = reader.ReadInt32();
    opening.DressingFrontDepth = reader.ReadSingle();
    opening.DressingBackDepth = reader.ReadSingle();
    return opening;
  }

  /// <summary>Reads a feature.</summary>
  private static LilFeature ReadFeature(BinaryReader reader, int id, bool removed)
  {
    return new LilFeature
    {
      Id = id,
      Removed = removed,
      SpaceId = reader.ReadInt32(),
      Kind = ReadEnum<EnFeatureKind>(reader, "feature kind"),
      Box = ReadBox(reader),
      Direction = ReadFlag(reader, "feature direction presence") ? ReadEnum<EnDir>(reader, "feature direction") : null,
      Mount = ReadEnum<EnMount>(reader, "feature mount"),
      Shape = ReadEnum<EnFeatureShape>(reader, "feature shape"),
      OuterMin = ReadVector3(reader),
      OuterMax = ReadVector3(reader),
      InnerMin = ReadVector3(reader),
      InnerMax = ReadVector3(reader),
    };
  }

  /// <summary>Reads a passage.</summary>
  private static LilPassage ReadPassage(BinaryReader reader, int id, bool removed)
  {
    return new LilPassage
    {
      Id = id,
      Removed = removed,
      AreaA = reader.ReadInt32(),
      AreaB = reader.ReadInt32(),
      Region = ReadFlag(reader, "passage region presence") ? ReadFaceRect(reader) : null,
      Kind = ReadEnum<EnPassageKind>(reader, "passage kind"),
      Direction = ReadEnum<EnPassageDirection>(reader, "passage direction"),
      Required = ReadFlag(reader, "passage required"),
      Secret = ReadFlag(reader, "passage secret"),
      GraphEdgeId = ReadFlag(reader, "passage graph edge presence") ? ReadGuid(reader) : null,
      State = ReadEnum<EnPassageState>(reader, "passage state"),
      OpeningIds = ReadIntList(reader, "passage opening"),
      FeatureIds = ReadIntList(reader, "passage feature"),
      PortalIds = ReadIntList(reader, "passage portal"),
    };
  }

  /// <summary>Reads a portal.</summary>
  private static LilPortal ReadPortal(BinaryReader reader, int id, bool removed)
  {
    return new LilPortal
    {
      Id = id,
      Removed = removed,
      From = ReadPortalEnd(reader),
      To = ReadPortalEnd(reader),
      Turn = ReadEnum<EnQuarterTurn>(reader, "portal turn"),
      Direction = ReadEnum<EnPassageDirection>(reader, "portal direction"),
    };
  }

  /// <summary>Reads an entity.</summary>
  private static LilEntity ReadEntity(BinaryReader reader, int id, bool removed)
  {
    return new LilEntity
    {
      Id = id,
      Removed = removed,
      Kind = ReadEnum<EnEntityKind>(reader, "entity kind"),
      Type = reader.ReadUInt16(),
      SpaceId = reader.ReadInt32(),
      Position = ReadVector3(reader),
      Rotation = ReadQuaternion(reader),
      Anchor = ReadPoint(reader),
      Mount = ReadEnum<EnMount>(reader, "entity mount"),
      Support = reader.ReadInt32(),
      Hold = ReadFlag(reader, "entity hold presence") ? reader.ReadInt32() : null,
      PoiId = ReadFlag(reader, "entity POI presence") ? ReadGuid(reader) : null,
      Variant = ReadFlag(reader, "entity variant presence") ? reader.ReadInt32() : null,
    };
  }

  /// <summary>Reads an object link.</summary>
  private static LilObjectLink ReadObjectLink(BinaryReader reader, int id, bool removed)
  {
    return new LilObjectLink
    {
      Id = id,
      Removed = removed,
      Kind = ReadEnum<EnObjectLinkKind>(reader, "object link kind"),
      A = ReadObjectRef(reader),
      B = ReadObjectRef(reader),
    };
  }

  /// <summary>Reads an object reference: kind, id.</summary>
  private static LilMapObjectRef ReadObjectRef(BinaryReader reader) =>
    new(ReadEnum<EnMapObjectKind>(reader, "object link end kind"), reader.ReadInt32());

  /// <summary>Reads a piece.</summary>
  private static LilPiece ReadPiece(BinaryReader reader)
  {
    var piece = new LilPiece
    {
      AssetKey = reader.ReadInt32(),
      Variant = reader.ReadInt32(),
      SpaceId = reader.ReadInt32(),
      Position = ReadVector3(reader),
      Rotation = ReadQuaternion(reader),
      Scale = ReadVector3(reader),
    };
    var kind = ReadEnum<EnPieceSource>(reader, "piece source kind");
    var box = ReadNullableBox(reader, "piece source box");
    LilFaceRect? rect = ReadFlag(reader, "piece source rect presence") ? ReadFaceRect(reader) : null;
    piece.Source = new LilPieceSource(kind, box, rect, reader.ReadInt32());
    piece.Materials = new LilPieceMaterials(reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16());
    piece.ColorSeed = reader.ReadInt32();
    piece.HiddenSides = ReadFlags<EnPieceSides>(reader, "piece hidden sides");
    return piece;
  }

  #endregion

  #region Grids

  /// <summary>Reads a space's grid block: geometry chunks, then owner chunks, then chunk revisions.</summary>
  /// <param name="reader">Payload reader.</param>
  /// <param name="space">The space the chunks go into.</param>
  /// <param name="buffer">Scratch buffer of at least <see cref="GeometryBodySize"/> bytes.</param>
  /// <param name="mapRevision">The map's revision; no chunk stamp may exceed it.</param>
  private static void ReadGrids(BinaryReader reader, LilSpace space, byte[] buffer, long mapRevision)
  {
    ReadChunks(reader, space.Geometry, space.Id, buffer, "geometry", GeometryChunkSize, GeometryBodySize,
      DecodeGeometry, chunk => chunk.IsDefault(), "only defaults", ChunkLimitChecks.GeometryProblem);
    ReadChunks(reader, space.Owners, space.Id, buffer, "owner", OwnerChunkSize, OwnerBodySize,
      DecodeOwners, chunk => chunk.IsDefault(), "only zeros", ChunkLimitChecks.OwnerProblem);
    ReadChunkRevisions(reader, space, mapRevision);
  }

  /// <summary>
  /// Reads a space's chunk revisions: a count, then each chunk's key (in range, strictly ascending in (Z, Y, X)
  /// order) and revision (0 to the map's revision).
  /// </summary>
  /// <exception cref="InvalidDataException">The list is malformed.</exception>
  private static void ReadChunkRevisions(BinaryReader reader, LilSpace space, long mapRevision)
  {
    var count = ReadCount(reader, "chunk revision", ChunkRevisionSize);
    LilPoint? previous = null;
    for (var index = 0; index < count; index++)
    {
      var key = ReadChunkKey(reader, ref previous, "chunk revision");
      var revision = reader.ReadInt64();
      if (revision < 0 || revision > mapRevision)
        throw Fail(Invariant($"chunk revision {revision} of chunk {key} in space {space.Id} is outside 0..{mapRevision}."));
      space.ChunkRevisions.Add(key, revision);
    }
  }

  /// <summary>Decodes one chunk body (exactly one body long) into a fresh chunk, checking its values.</summary>
  /// <typeparam name="TChunk">Chunk type.</typeparam>
  private delegate void ChunkDecoder<in TChunk>(ReadOnlySpan<byte> body, TChunk chunk);

  /// <summary>
  /// Reads one grid: a chunk count, then each chunk's key (in range, strictly ascending in (Z, Y, X) order)
  /// and body. A chunk holding only defaults is rejected (writers skip those), and so is one for which
  /// <paramref name="limitProblem"/> finds a problem. The per-chunk delegates run once per chunk; the
  /// per-cell work stays in <paramref name="decode"/>.
  /// </summary>
  /// <typeparam name="TChunk">Chunk type.</typeparam>
  /// <param name="reader">Payload reader.</param>
  /// <param name="grid">Grid the chunks go into.</param>
  /// <param name="spaceId">Id of the grid's space, for messages.</param>
  /// <param name="buffer">Scratch buffer of at least <paramref name="bodySize"/> bytes.</param>
  /// <param name="gridName">Grid name for messages, e.g. "geometry".</param>
  /// <param name="chunkSize">Size of one chunk (key and body) in bytes, bounding the count by the bytes left.</param>
  /// <param name="bodySize">Size of one chunk body in bytes.</param>
  /// <param name="decode">Decodes a body into a chunk.</param>
  /// <param name="isDefault">Whether a chunk holds only defaults.</param>
  /// <param name="defaultContent">What an all-default chunk holds, for the message, e.g. "only zeros".</param>
  /// <param name="limitProblem">Why a non-default chunk with a key breaks the coordinate limits; null when it doesn't.</param>
  /// <exception cref="InvalidDataException">The grid is malformed.</exception>
  private static void ReadChunks<TChunk>(BinaryReader reader, LilChunkGrid<TChunk> grid, int spaceId, byte[] buffer,
    string gridName, int chunkSize, int bodySize, ChunkDecoder<TChunk> decode, Func<TChunk, bool> isDefault,
    string defaultContent, Func<TChunk, LilPoint, string?> limitProblem)
    where TChunk : class
  {
    var count = ReadCount(reader, gridName + " chunk", chunkSize);
    LilPoint? previous = null;
    for (var index = 0; index < count; index++)
    {
      var key = ReadChunkKey(reader, ref previous, gridName);
      var body = buffer.AsSpan(0, bodySize);
      ReadExactly(reader, body);
      var chunk = grid.GetOrCreate(key);
      decode(body, chunk);
      if (isDefault(chunk)) throw Fail(Invariant($"{gridName} chunk {key} of space {spaceId} holds {defaultContent}."));
      if (limitProblem(chunk, key) is { } problem) throw Fail(Invariant($"{gridName} chunk {key} of space {spaceId} {problem}."));
    }
  }

  /// <summary>Decodes an owner body (one little-endian <see langword="int"/> per cell) into a chunk.</summary>
  private static void DecodeOwners(ReadOnlySpan<byte> body, LilOwnerChunk chunk)
  {
    for (var cell = 0; cell < ChunkAddressing.CellsPerChunk; cell++)
      chunk.Owner[cell] = BinaryPrimitives.ReadInt32LittleEndian(body.Slice(cell * OwnerSize));
  }


  /// <summary>Reads a chunk key: within range and strictly after the previous key in (Z, Y, X) order.</summary>
  private static LilPoint ReadChunkKey(BinaryReader reader, ref LilPoint? previous, string grid)
  {
    var key = ReadPoint(reader);
    if (!ChunkAddressing.IsKeyInLimits(key))
      throw Fail(Invariant($"{grid} chunk key {key} lies outside the coordinate limits."));
    if (previous is { } last && ChunkAddressing.KeyComparer.Compare(last, key) >= 0)
      throw Fail(Invariant($"{grid} chunk key {key} does not follow {last} in (Z, Y, X) order."));
    previous = key;
    return key;
  }


  /// <summary>Decodes a geometry body into a chunk, checking the enum bytes.</summary>
  private static void DecodeGeometry(ReadOnlySpan<byte> body, LilGeometryChunk chunk)
  {
    for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
    {
      var cellBytes = body.Slice(index * CellSize, CellSize);
      var fill = cellBytes[0];
      var shape = cellBytes[1];
      if (!EnumBytes<EnCellFill>.IsDefined(fill)) throw Fail($"a cell fill value {fill} is not a defined {nameof(EnCellFill)}.");
      if (!EnumBytes<EnCellShape>.IsDefined(shape)) throw Fail($"a cell shape value {shape} is not a defined {nameof(EnCellShape)}.");
      chunk.Cells[index] = new LilCell(
        (EnCellFill)fill,
        (EnCellShape)shape,
        BinaryPrimitives.ReadUInt16LittleEndian(cellBytes.Slice(2)),
        BinaryPrimitives.ReadInt32LittleEndian(cellBytes.Slice(4)));
    }

    var faces = body.Slice(ChunkAddressing.CellsPerChunk * CellSize);
    for (var index = 0; index < ChunkAddressing.FacesPerChunk; index++)
    {
      var faceBytes = faces.Slice(index * FaceSize, FaceSize);
      var dominant = faceBytes[6];
      if (dominant > FaceDominantB) throw Fail($"a face's dominant side byte {dominant} is not {FaceDominantNone}, {FaceDominantA} or {FaceDominantB}.");
      chunk.Faces[index] = new LilFace(
        BinaryPrimitives.ReadUInt16LittleEndian(faceBytes),
        BinaryPrimitives.ReadUInt16LittleEndian(faceBytes.Slice(2)),
        BinaryPrimitives.ReadUInt16LittleEndian(faceBytes.Slice(4)),
        BinaryPrimitives.ReadInt32LittleEndian(faceBytes.Slice(7)))
      {
        Dominant = dominant switch { FaceDominantNone => null, FaceDominantA => EnFaceSide.A, _ => EnFaceSide.B },
      };
    }
  }

  #endregion

  #region Values

  /// <summary>Reads an int list: count, then each value.</summary>
  private static List<int> ReadIntList(BinaryReader reader, string what) =>
    ReadList(reader, what, IntSize, itemReader => itemReader.ReadInt32());

  /// <summary>Reads a point: X, Y, Z.</summary>
  private static LilPoint ReadPoint(BinaryReader reader) => new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());

  /// <summary>Reads a box: min, then size.</summary>
  private static LilBox ReadBox(BinaryReader reader) => new(ReadPoint(reader), ReadPoint(reader));

  /// <summary>Reads a presence flag, then the box when present.</summary>
  private static LilBox? ReadNullableBox(BinaryReader reader, string what) =>
    ReadFlag(reader, what + " presence") ? ReadBox(reader) : null;

  /// <summary>Reads a face rect: axis, plane, min U, min V, size U, size V.</summary>
  private static LilFaceRect ReadFaceRect(BinaryReader reader)
  {
    var axis = ReadEnum<EnDimension>(reader, "face rect axis");
    return new LilFaceRect(axis, reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
  }

  /// <summary>Reads a portal end: space id, rect, side.</summary>
  private static LilPortalEnd ReadPortalEnd(BinaryReader reader)
  {
    var spaceId = reader.ReadInt32();
    var rect = ReadFaceRect(reader);
    return new LilPortalEnd(spaceId, rect, ReadEnum<EnFaceSide>(reader, "portal end side"));
  }

  /// <summary>Reads an inset: min U, min V, max U, max V.</summary>
  private static LilInset ReadInset(BinaryReader reader) =>
    new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

  /// <summary>Reads a vector: X, Y, Z.</summary>
  private static Vector3 ReadVector3(BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

  /// <summary>Reads a quaternion: X, Y, Z, W.</summary>
  private static Quaternion ReadQuaternion(BinaryReader reader) =>
    new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

  /// <summary>Reads a <c>[Flags]</c> byte; only defined bits may be set.</summary>
  /// <typeparam name="T">Byte-sized flags enum.</typeparam>
  /// <param name="reader">Payload reader.</param>
  /// <param name="what">Name of the value, for error messages.</param>
  private static T ReadFlags<T>(BinaryReader reader, string what) where T : struct, Enum
  {
    var raw = reader.ReadByte();
    if (!EnumBytes<T>.HasOnlyDefinedBits(raw))
      throw Fail($"the {what} byte {raw} sets bits outside {typeof(T).Name}.");
    return (T)Enum.ToObject(typeof(T), raw);
  }

  #endregion
}
