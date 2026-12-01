using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static LostInLimbo.LevelGen.Internal.Serialization.BinaryReadPrimitives;
using static LostInLimbo.LevelGen.Internal.Serialization.WorldBinaryFormat;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>
/// Reads the payload of the Map section written by <see cref="MapBinaryWriter"/> (layout there).
/// </summary>
/// <remarks>
/// Guarantees memory safety and shape only; every failure is <see cref="InvalidDataException"/>:
/// <list type="bullet">
/// <item>every count is checked against the bytes left (each chunk is backed by its bytes), table counts are at most <see cref="MaxTableCount"/>;</item>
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
    var stringCount = ReadCount(reader, "string", MinStringSize);
    var strings = new List<string>(Capacity(stringCount));
    for (var index = 0; index < stringCount; index++) strings.Add(ReadBoundedString(reader, "map string"));

    var boundaryCount = ReadTableCount(reader, "boundary type", BoundaryTypeSize);
    var boundaryTypes = new List<LilBoundaryType>(Capacity(boundaryCount));
    for (var index = 0; index < boundaryCount; index++)
    {
      boundaryTypes.Add(new LilBoundaryType
      {
        Id = (ushort)index,
        Kind = ReadEnum<EnBoundaryKind>(reader, "boundary kind"),
        Flags = ReadBoundaryFlags(reader),
        Thickness = reader.ReadSingle(),
        Key = reader.ReadInt32(),
      });
    }

    var finishCount = ReadTableCount(reader, "finish", FinishSize);
    var finishes = new List<LilFinish>(Capacity(finishCount));
    for (var index = 0; index < finishCount; index++) finishes.Add(new LilFinish { Id = (ushort)index, Key = reader.ReadInt32() });

    var map = new LilMap
    {
      Strings = strings,
      BoundaryTypes = boundaryTypes,
      Finishes = finishes,
      Spaces = ReadObjects(reader, "space", MinSpaceSize, ReadSpaceHeader),
      Areas = ReadObjects(reader, "area", MinAreaSize, ReadArea),
      Openings = ReadObjects(reader, "opening", MinOpeningSize, ReadOpening),
      Features = ReadObjects(reader, "feature", MinFeatureSize, ReadFeature),
      Passages = ReadObjects(reader, "passage", MinPassageSize, ReadPassage),
      Portals = ReadObjects(reader, "portal", PortalSize, ReadPortal),
      Entities = ReadObjects(reader, "entity", MinEntitySize, ReadEntity),
    };

    var pieceCount = ReadCount(reader, "piece", MinPieceSize);
    var pieces = new List<LilPiece>(Capacity(pieceCount));
    for (var index = 0; index < pieceCount; index++) pieces.Add(ReadPiece(reader));
    map.Pieces = pieces;

    var buffer = new byte[GeometryBodySize];
    foreach (var space in map.Spaces) ReadGrids(reader, space, buffer);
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

  /// <summary>Reads a table count: a regular count that is also at most <see cref="MaxTableCount"/>.</summary>
  private static int ReadTableCount(BinaryReader reader, string what, int entrySize)
  {
    var count = ReadCount(reader, what, entrySize);
    if (count > MaxTableCount) throw Fail($"the {what} table has {count} entries; at most {MaxTableCount} are allowed.");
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
      ChildIds = ReadIntList(reader, "area child"),
      State = ReadEnum<EnAreaState>(reader, "area state"),
    };
  }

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
      PassageId = reader.ReadInt32(),
    };

    var lockCount = ReadCount(reader, "lock", MinConditionSize);
    var locks = new List<LilCondition>(Capacity(lockCount));
    for (var index = 0; index < lockCount; index++)
    {
      var type = ReadEnum<EnConditionType>(reader, "lock condition type");
      locks.Add(new LilCondition { Type = type, RequiresPoi = ReadGuid(reader) });
    }
    opening.Locks = locks;
    opening.Secret = ReadFlag(reader, "opening secret");
    opening.PassableFrom = ReadEnum<EnOpeningPass>(reader, "opening passable-from");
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
      Key = reader.ReadInt32(),
      SpaceId = reader.ReadInt32(),
      Position = ReadVector3(reader),
      Rotation = ReadQuaternion(reader),
      Anchor = ReadPoint(reader),
      Mount = ReadEnum<EnMount>(reader, "entity mount"),
      PoiId = ReadFlag(reader, "entity POI presence") ? ReadGuid(reader) : null,
    };
  }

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
    return piece;
  }

  #endregion

  #region Grids

  /// <summary>Reads a space's grid block: geometry chunks, then owner chunks.</summary>
  /// <param name="reader">Payload reader.</param>
  /// <param name="space">The space the chunks go into.</param>
  /// <param name="buffer">Scratch buffer of at least <see cref="GeometryBodySize"/> bytes.</param>
  private static void ReadGrids(BinaryReader reader, LilSpace space, byte[] buffer)
  {
    var geometryCount = ReadCount(reader, "geometry chunk", GeometryChunkSize);
    LilPoint? previous = null;
    for (var index = 0; index < geometryCount; index++)
    {
      var key = ReadChunkKey(reader, ref previous, "geometry");
      var body = buffer.AsSpan(0, GeometryBodySize);
      ReadExactly(reader, body);
      var chunk = space.Geometry.GetOrCreate(key);
      DecodeGeometry(body, chunk);
      if (MapBinaryWriter.IsDefault(chunk)) throw Fail($"geometry chunk {key} of space {space.Id} holds only defaults.");
      if (IsTopKey(key)) CheckTopGeometry(chunk, key, space.Id);
    }

    var ownerCount = ReadCount(reader, "owner chunk", OwnerChunkSize);
    previous = null;
    for (var index = 0; index < ownerCount; index++)
    {
      var key = ReadChunkKey(reader, ref previous, "owner");
      var body = buffer.AsSpan(0, OwnerBodySize);
      ReadExactly(reader, body);
      var chunk = space.Owners.GetOrCreate(key);
      for (var cell = 0; cell < ChunkAddressing.CellsPerChunk; cell++)
        chunk.Owner[cell] = BinaryPrimitives.ReadInt32LittleEndian(body.Slice(cell * OwnerSize));
      if (MapBinaryWriter.IsDefault(chunk)) throw Fail($"owner chunk {key} of space {space.Id} holds only zeros.");
      // Every cell of a top-key chunk is outside the limits, so a non-empty one is always invalid.
      if (IsTopKey(key)) throw Fail($"owner chunk {key} of space {space.Id} lies outside the coordinate limits.");
    }
  }

  /// <summary>Reads a chunk key: within range and strictly after the previous key in (Z, Y, X) order.</summary>
  private static LilPoint ReadChunkKey(BinaryReader reader, ref LilPoint? previous, string grid)
  {
    var key = ReadPoint(reader);
    if (Math.Abs(key.X) > MaxChunkKeyXY || Math.Abs(key.Y) > MaxChunkKeyXY || Math.Abs(key.Z) > MaxChunkKeyZ)
      throw Fail($"{grid} chunk key {key} lies outside the coordinate limits.");
    if (previous is { } last && ChunkAddressing.KeyComparer.Compare(last, key) >= 0)
      throw Fail($"{grid} chunk key {key} does not follow {last} in (Z, Y, X) order.");
    previous = key;
    return key;
  }

  /// <summary>Whether a key is the top key on some axis (its chunk starts at <c>MaxCoordinate</c>).</summary>
  private static bool IsTopKey(LilPoint key) => key.X == MaxChunkKeyXY || key.Y == MaxChunkKeyXY || key.Z == MaxChunkKeyZ;

  /// <summary>Checks that a top-key geometry chunk holds only faces within the coordinate limits and no cells.</summary>
  private static void CheckTopGeometry(LilGeometryChunk chunk, LilPoint key, int spaceId)
  {
    for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
    {
      var cell = CellOf(chunk.Origin, index);
      if (chunk.Cells[index] != default && !CoordinateLimits.IsCellInLimits(cell))
        throw Fail($"geometry chunk {key} of space {spaceId} holds cell {cell} outside the coordinate limits.");
      for (var axis = EnDimension.X; axis <= EnDimension.Z; axis++)
      {
        if (chunk.Faces[LilGeometryChunk.FaceIndex(index, axis)] != default && !new LilFaceRef(cell, axis).IsWithinLimits)
          throw Fail($"geometry chunk {key} of space {spaceId} holds face ({cell}, {axis}) outside the coordinate limits.");
      }
    }
  }

  /// <summary>Cell at a local index of a chunk (X fastest, then Y, then Z).</summary>
  private static LilPoint CellOf(LilPoint origin, int index)
  {
    var x = index % ChunkAddressing.ChunkSizeX;
    var y = index / ChunkAddressing.ChunkSizeX % ChunkAddressing.ChunkSizeY;
    var z = index / (ChunkAddressing.ChunkSizeX * ChunkAddressing.ChunkSizeY);
    return new LilPoint(origin.X + x, origin.Y + y, origin.Z + z);
  }

  /// <summary>Decodes a geometry body into a chunk, checking the cells' enum bytes.</summary>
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
      chunk.Faces[index] = new LilFace(
        BinaryPrimitives.ReadUInt16LittleEndian(faceBytes),
        BinaryPrimitives.ReadUInt16LittleEndian(faceBytes.Slice(2)),
        BinaryPrimitives.ReadUInt16LittleEndian(faceBytes.Slice(4)),
        BinaryPrimitives.ReadInt32LittleEndian(faceBytes.Slice(6)));
    }
  }

  #endregion

  #region Values

  /// <summary>Reads an int list: count, then each value.</summary>
  private static List<int> ReadIntList(BinaryReader reader, string what)
  {
    var count = ReadCount(reader, what, IntSize);
    var values = new List<int>(Capacity(count));
    for (var index = 0; index < count; index++) values.Add(reader.ReadInt32());
    return values;
  }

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

  /// <summary>Reads boundary flags; only defined bits may be set.</summary>
  private static EnBoundaryFlags ReadBoundaryFlags(BinaryReader reader)
  {
    var raw = reader.ReadByte();
    if (!EnumBytes<EnBoundaryFlags>.HasOnlyDefinedBits(raw))
      throw Fail($"the boundary flags byte {raw} sets bits outside {nameof(EnBoundaryFlags)}.");
    return (EnBoundaryFlags)raw;
  }

  #endregion
}
