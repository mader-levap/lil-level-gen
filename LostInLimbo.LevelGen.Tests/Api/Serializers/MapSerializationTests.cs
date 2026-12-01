using System.Buffers.Binary;
using System.Numerics;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Serialization;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Internal.Serialization.WorldBinaryFormat;

namespace LostInLimbo.LevelGen.Tests.Api.Serializers;

/// <summary>
/// Tests the Map section of the binary world format: lossless and canonical round trips, writer
/// rejections, and hardening of the reader against truncated, corrupted and hand-made data.
/// </summary>
public sealed class MapSerializationTests
{
  #region Helpers

  /// <summary>Saves a world holding the map.</summary>
  private static byte[] Save(LilMap map) => Save(new LilWorld { Map = map });

  /// <summary>Saves a world into a byte array.</summary>
  private static byte[] Save(LilWorld world)
  {
    using var stream = new MemoryStream();
    LevelGenWorldSerializer.Write(world, stream);
    return stream.ToArray();
  }

  /// <summary>Loads a world from a byte array.</summary>
  private static LilWorld Load(byte[] data)
  {
    using var stream = new MemoryStream(data);
    return LevelGenWorldSerializer.Read(stream);
  }

  /// <summary>Offset of a section's id byte, walking the sections from the header.</summary>
  private static int SectionOffset(byte[] data, EnSection section)
  {
    var offset = Magic.Length + sizeof(ushort);
    while (data[offset] != (byte)section)
      offset += 1 + IntSize + BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(offset + 1));
    return offset;
  }

  /// <summary>Offset where a map's grid region starts (after its pieces), in the saved bytes of that map.</summary>
  private static int GridStart(byte[] data, LilMap map)
  {
    var section = SectionOffset(data, EnSection.Map);
    var end = section + 1 + IntSize + BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(section + 1));
    long gridBytes = 0;
    foreach (var space in map.Spaces)
    {
      gridBytes += CountSize * 2;
      foreach (var key in space.Geometry.SortedKeys)
        if (space.Geometry.TryGet(key, out var chunk) && !MapBinaryWriter.IsDefault(chunk)) gridBytes += GeometryChunkSize;
      foreach (var key in space.Owners.SortedKeys)
        if (space.Owners.TryGet(key, out var chunk) && !MapBinaryWriter.IsDefault(chunk)) gridBytes += OwnerChunkSize;
    }
    return (int)(end - gridBytes);
  }

  /// <summary>Bytes of a default world whose Map payload is replaced by <paramref name="payload"/>.</summary>
  private static byte[] WithMapPayload(byte[] payload)
  {
    var data = Save(new LilWorld());
    var section = SectionOffset(data, EnSection.Map);
    using var stream = new MemoryStream();
    stream.Write(data, 0, section);
    using var writer = new BinaryWriter(stream);
    writer.Write((byte)EnSection.Map);
    writer.Write(payload.Length);
    writer.Write(payload);
    writer.Write((byte)EnSection.End);
    writer.Flush();
    return stream.ToArray();
  }

  /// <summary>One chunk of a hand-made map section: key and raw body.</summary>
  private sealed record RawChunk(LilPoint Key, byte[] Body);

  /// <summary>
  /// Hand-made Map payload: empty tables and object lists, one space whose grid block holds the
  /// given chunks verbatim (no sorting, no default skipping).
  /// </summary>
  private static byte[] HandMadeMap(IReadOnlyList<RawChunk> geometry, IReadOnlyList<RawChunk> owners, int stringCount = 0, int boundaryCount = 0, byte boundaryFlags = 0)
  {
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    writer.Write(stringCount);
    if (stringCount != int.MaxValue) for (var index = 0; index < stringCount; index++) writer.Write("");
    writer.Write(boundaryCount);
    var written = Math.Min(boundaryCount, LilMap.MaxTableCount + 1);
    for (var index = 0; index < written; index++)
    {
      writer.Write((byte)0);
      writer.Write(boundaryFlags);
      writer.Write(0f);
      writer.Write(index + 1);
    }
    writer.Write(0);          // finishes
    writer.Write(1);          // spaces
    writer.Write((byte)0);    // removed
    writer.Write((byte)0);    // no bounds
    for (var list = 0; list < 7; list++) writer.Write(0); // areas ... entities, pieces
    WriteChunks(writer, geometry);
    WriteChunks(writer, owners);
    writer.Flush();
    return stream.ToArray();
  }

  /// <summary>Writes a chunk count, then each key and body.</summary>
  private static void WriteChunks(BinaryWriter writer, IReadOnlyList<RawChunk> chunks)
  {
    writer.Write(chunks.Count);
    foreach (var chunk in chunks)
    {
      writer.Write(chunk.Key.X);
      writer.Write(chunk.Key.Y);
      writer.Write(chunk.Key.Z);
      writer.Write(chunk.Body);
    }
  }

  /// <summary>Geometry body whose cell at <paramref name="cellIndex"/> is solid (0 when none).</summary>
  private static byte[] GeometryBody(int? cellIndex = 0)
  {
    var body = new byte[GeometryBodySize];
    if (cellIndex is { } index) body[index * CellSize] = (byte)EnCellFill.Solid;
    return body;
  }

  /// <summary>Owner body with owner 1 at the first cell.</summary>
  private static byte[] OwnerBody()
  {
    var body = new byte[OwnerBodySize];
    body[0] = 1;
    return body;
  }

  /// <summary>A map with several chunks: negative keys, a stacked column and a face chunk at the top X key.</summary>
  private static LilMap MultiChunkMap()
  {
    var space = new LilSpace { Id = 1 };
    space.FillCells(new LilBox(new LilPoint(-40, -20, -9), new LilPoint(50, 30, 12)), LilCell.Solid(2));
    space.WriteFace(new LilFaceRef(new LilPoint(CoordinateLimits.MaxCoordinate, 0, 0), EnDimension.X), new LilFace(1, 0, 0, 0));
    space.FillOwners(new LilBox(new LilPoint(-5, -5, -5), new LilPoint(20, 3, 9)), 1);
    var map = new LilMap();
    map.Spaces.Add(space);
    return map;
  }

  #endregion

  /// <summary>Round trips and canonical bytes.</summary>
  public sealed class RoundTripTests
  {
    [Fact]
    public void Read_OfWrittenFixture_EqualsSource()
    {
      // Arrange: The fully populated map.
      var map = MapFixture.CreateFullyPopulated();

      // Act: Save and load it.
      var loaded = Load(Save(map)).Map;

      // Assert: Every field, tombstones and grids included, survives.
      DeepAssert.Equal(map, loaded);
    }

    [Fact]
    public void Read_OfWrittenEmptyAndMultiChunkMaps_EqualsSource()
    {
      // Arrange: A new map and a map with many chunks (negative keys, top-key face chunk).
      var empty = new LilMap();
      var multi = MultiChunkMap();

      // Act/Assert: Both round trip.
      DeepAssert.Equal(empty, Load(Save(empty)).Map);
      DeepAssert.Equal(multi, Load(Save(multi)).Map);
      Assert.True(multi.Spaces[0].Geometry.Count > 20);
    }

    [Fact]
    public void HandMadeRoom_ValidatesAndRoundTripsIdentically()
    {
      // Arrange: One 4×3×3 room built through the editor: floor, ceiling and four plastered walls, a doorway
      // in the east wall, a window in the south wall, a POI chest, a free-standing chair and a torch on the
      // east wall.
      var editor = new LevelMapEditor(new LilMap(), 7);
      var space = editor.AddSpace();
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, Thickness = 0.2f });
      var slab = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = 0.25f });
      var plaster = editor.AddFinish("plaster");
      var room = editor.AddArea(new LilAreaSpec { SpaceId = space, Theme = "home", Tags = ["room"], GraphNodeIds = [new Guid("00000000-0000-0000-0000-00000000000a")] });
      editor.FillOwners(space, new LilBox(new LilPoint(0, 0, 0), new LilPoint(4, 3, 3)), room);
      editor.FillFaces(space, new LilFaceRect(EnDimension.Z, 0, 0, 0, 4, 3), new LilFace(slab, 0, plaster, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.Z, 3, 0, 0, 4, 3), new LilFace(slab, plaster, 0, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 3), new LilFace(wall, 0, plaster, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.X, 4, 0, 0, 3, 3), new LilFace(wall, plaster, 0, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.Y, 0, 0, 0, 4, 3), new LilFace(wall, 0, plaster, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.Y, 3, 0, 0, 4, 3), new LilFace(wall, plaster, 0, 0));
      editor.AddOpening(new LilOpeningSpec { SpaceId = space, Rect = new LilFaceRect(EnDimension.X, 4, 1, 0, 1, 2), Kind = EnOpeningKind.Doorway });
      editor.AddOpening(new LilOpeningSpec { SpaceId = space, Rect = new LilFaceRect(EnDimension.Y, 0, 1, 1, 2, 1), Kind = EnOpeningKind.Window, Inset = new LilInset(0.1f, 0.1f, 0.2f, 0.1f) });
      editor.AddEntity(new LilEntitySpec { Kind = EnEntityKind.Poi, Key = "poi.chest", SpaceId = space, Anchor = new LilPoint(0, 0, 0), Position = new Vector3(0.5f, 0.5f, 0f), PoiId = new Guid("00000000-0000-0000-0000-0000000000b1") });
      editor.AddEntity(new LilEntitySpec { Kind = EnEntityKind.Prop, Key = "prop.chair", SpaceId = space, Anchor = new LilPoint(2, 1, 0), Position = new Vector3(2.5f, 1.5f, 0f), Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2) });
      editor.AddEntity(new LilEntitySpec { Kind = EnEntityKind.Prop, Key = "prop.torch", SpaceId = space, Anchor = new LilPoint(3, 2, 1), Mount = EnMount.XPlus, Position = new Vector3(4f, 2.5f, 1.5f) });
      editor.FinalizeArea(room);
      var world = new LilWorld { Map = editor.Map };

      // Act: Validate, save, load, save again.
      var validation = LevelMapValidation.Validate(world, CnfValidMapOpt.DefEnabled);
      var data = Save(world);
      var loaded = Load(data);
      var again = Save(loaded);

      // Assert: The map is valid without warnings, loads back equal and saves to identical bytes.
      Assert.True(validation.Success);
      Assert.Empty(validation.Issues);
      DeepAssert.Equal(world.Map, loaded.Map);
      Assert.Equal(data, again);
    }

    [Fact]
    public void Write_OfLoadedMap_ReproducesIdenticalBytes()
    {
      // Arrange: Bytes of the fixture.
      var data = Save(MapFixture.CreateFullyPopulated());

      // Act: Load and save again.
      var again = Save(Load(data));

      // Assert: write(load(write(map))) == write(map).
      Assert.Equal(data, again);
    }

    [Fact]
    public void Write_SameContentThroughDifferentHistories_ProducesIdenticalBytes()
    {
      // Arrange: One space written directly; another written in reverse order, with a cell and an
      // owner written and cleared again in a chunk that ends up all default.
      var direct = new LilMap();
      var direct1 = new LilSpace { Id = 1 };
      direct1.WriteCell(new LilPoint(-30, 0, 0), LilCell.Solid());
      direct1.WriteCell(new LilPoint(30, 0, 8), LilCell.Solid(3));
      direct.Spaces.Add(direct1);

      var winding = new LilMap();
      var winding1 = new LilSpace { Id = 1 };
      winding1.WriteCell(new LilPoint(100, 100, 0), LilCell.Solid());
      winding1.WriteCell(new LilPoint(100, 100, 0), LilCell.Empty);
      winding1.WriteOwner(new LilPoint(100, 100, 0), 4);
      winding1.WriteOwner(new LilPoint(100, 100, 0), 0);
      winding1.WriteCell(new LilPoint(30, 0, 8), LilCell.Solid(3));
      winding1.WriteCell(new LilPoint(-30, 0, 0), LilCell.Solid());
      winding.Spaces.Add(winding1);

      // Act/Assert: All-default chunks are skipped and order is canonical, so the bytes match.
      Assert.Equal(Save(direct), Save(winding));
    }
  }

  /// <summary>What the writer refuses.</summary>
  public sealed class WriterTests
  {
    [Fact]
    public void Write_MapWithNullOrUndefinedContent_ThrowsArgumentException()
    {
      // Act/Assert: Nulls and undefined enum values are rejected.
      Assert.Throws<ArgumentException>(() => Save(new LilMap { Areas = null! }));
      Assert.Throws<ArgumentException>(() => Save(new LilMap { Strings = ["", null!] }));
      var undefinedKind = new LilMap();
      undefinedKind.Openings.Add(new LilOpening { Id = 1, Kind = (EnOpeningKind)99 });
      Assert.Throws<ArgumentException>(() => Save(undefinedKind));
      var undefinedCell = new LilMap();
      var space = new LilSpace { Id = 1 };
      space.WriteCell(default, new LilCell((EnCellFill)9, EnCellShape.Full, 0, 0));
      undefinedCell.Spaces.Add(space);
      Assert.Throws<ArgumentException>(() => Save(undefinedCell));
    }

    [Fact]
    public void Write_FlagCombinations_AreAcceptedButUndefinedBitsAreNot()
    {
      // Arrange: A valid flag combination, and a byte with an undefined bit.
      var combined = new LilMap();
      combined.BoundaryTypes.Add(new LilBoundaryType { Id = 1, Key = 1, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.Mountable });
      var undefined = new LilMap();
      undefined.BoundaryTypes.Add(new LilBoundaryType { Id = 1, Key = 1, Flags = (EnBoundaryFlags)8 });

      // Act/Assert: Combinations round trip; undefined bits are rejected.
      DeepAssert.Equal(combined, Load(Save(combined)).Map);
      Assert.Throws<ArgumentException>(() => Save(undefined));
    }

    [Fact]
    public void Write_MapWithNonDenseIds_ThrowsArgumentException()
    {
      // Arrange: An object id that is not index + 1, and a table id that is not its index.
      var badObject = new LilMap();
      badObject.Areas.Add(new LilMapArea { Id = 5 });
      var badTable = new LilMap();
      badTable.Finishes.Add(new LilFinish { Id = 7, Key = 1 });

      // Act/Assert: Ids are not stored, so they must already be what the reader assigns.
      Assert.Contains("Map.Areas[0]", Assert.Throws<ArgumentException>(() => Save(badObject)).Message);
      Assert.Contains("Map.Finishes[1]", Assert.Throws<ArgumentException>(() => Save(badTable)).Message);
    }

    [Fact]
    public void Write_TableOverMaximum_ThrowsArgumentException()
    {
      // Arrange: A finish table with one entry too many.
      var map = new LilMap();
      for (var index = 1; index <= LilMap.MaxTableCount; index++) map.Finishes.Add(new LilFinish { Id = (ushort)index, Key = index });

      // Act/Assert: The writer never produces bytes the reader would refuse.
      Assert.Equal(LilMap.MaxTableCount + 1, map.Finishes.Count);
      Assert.Throws<ArgumentException>(() => Save(map));
    }
  }

  /// <summary>Reader hardening against corrupt and hostile data.</summary>
  public sealed class HardeningTests
  {
    /// <summary>Stride between truncation points inside the grid region.</summary>
    private const int GridStride = 251;

    /// <summary>Number of final bytes that are all used as truncation points.</summary>
    private const int TailBytes = 64;

    /// <summary>Number of seeded corruption trials.</summary>
    private const int FlipTrials = 500;

    [Fact]
    public void Read_OfTruncatedFixture_ThrowsOnlyInvalidDataException()
    {
      // Arrange: Bytes of the fixture and where its grid region starts.
      var map = MapFixture.CreateFullyPopulated();
      var data = Save(map);
      var gridStart = GridStart(data, map);

      // Act/Assert: Every cut before the grids, a stride inside them and the tail all fail cleanly.
      var cuts = Enumerable.Range(0, gridStart)
        .Concat(Enumerable.Range(0, (data.Length - gridStart) / GridStride).Select(step => gridStart + step * GridStride))
        .Concat(Enumerable.Range(data.Length - TailBytes, TailBytes));
      foreach (var length in cuts)
      {
        var truncated = data[..length];
        Assert.Throws<InvalidDataException>(() => Load(truncated));
      }
    }

    [Fact]
    public void Read_OfCorruptedFixture_LoadsOrThrowsInvalidDataException_AndEditorConstructsOrThrowsArgumentException()
    {
      // Arrange: Bytes of the fixture; half of the flips aim at the structure before the grids.
      var map = MapFixture.CreateFullyPopulated();
      var data = Save(map);
      var gridStart = GridStart(data, map);
      var random = new SeededRandom(20261201);

      for (var trial = 0; trial < FlipTrials; trial++)
      {
        // Act: Flip one to three bytes.
        var corrupted = (byte[])data.Clone();
        var flips = random.NextInt(1, 4);
        for (var flip = 0; flip < flips; flip++)
        {
          var offset = random.NextBool(0.5f) ? random.NextInt(gridStart) : random.NextInt(data.Length);
          corrupted[offset] ^= (byte)random.NextInt(1, 256);
        }

        // Assert: Either a world or InvalidDataException; nothing else, out of memory included.
        LilWorld world;
        try
        {
          world = Load(corrupted);
        }
        catch (InvalidDataException)
        {
          continue;
        }

        // Assert: An editor on the loaded map either constructs or throws ArgumentException; nothing else.
        try
        {
          _ = new LevelMapEditor(world.Map, worldSeed: 0);
        }
        catch (ArgumentException)
        {
        }
      }
    }

    [Fact]
    public void Read_HugeStringCount_IsRejectedBeforeAllocating()
    {
      // Act: A map section claiming int.MaxValue strings.
      var exception = Assert.Throws<InvalidDataException>(() => Load(WithMapPayload(HandMadeMap([], [], stringCount: int.MaxValue))));

      // Assert: The count is checked against the bytes left.
      Assert.Contains("string count", exception.Message);
    }

    [Fact]
    public void Read_TableOverMaximumOrBadFlagBits_IsRejected()
    {
      // Act/Assert: A table count over the maximum, and an undefined flag bit.
      Assert.Contains("at most", Assert.Throws<InvalidDataException>(() => Load(WithMapPayload(HandMadeMap([], [], boundaryCount: LilMap.MaxTableCount + 1)))).Message);
      Assert.Contains("boundary flags", Assert.Throws<InvalidDataException>(() => Load(WithMapPayload(HandMadeMap([], [], boundaryCount: 1, boundaryFlags: 0x80)))).Message);
    }

    [Fact]
    public void Read_HandMadeValidChunks_Load()
    {
      // Arrange: Two ascending geometry chunks, one owner chunk, and a top-key chunk holding only a face on plane MaxCoordinate.
      var topFace = new byte[GeometryBodySize];
      BinaryPrimitives.WriteUInt16LittleEndian(topFace.AsSpan(ChunkAddressing.CellsPerChunk * CellSize), 1); // cell 0, axis X: boundary 1
      var data = WithMapPayload(HandMadeMap(
        [new RawChunk(new LilPoint(0, 0, 0), GeometryBody()), new RawChunk(new LilPoint(1, 0, 0), GeometryBody()), new RawChunk(new LilPoint(ChunkAddressing.MaxKeyXY, 0, 0), topFace)],
        [new RawChunk(new LilPoint(-1, -1, -1), OwnerBody())]));

      // Act: Load it.
      var space = Load(data).Map.Spaces[0];

      // Assert: Contents arrive where expected.
      Assert.Equal(LilCell.Solid(), space.GetCell(new LilPoint(16, 0, 0)));
      Assert.Equal(1, space.GetOwner(new LilPoint(-16, -16, -4)));
      Assert.Equal(1, space.GetFace(new LilFaceRef(new LilPoint(CoordinateLimits.MaxCoordinate, 0, 0), EnDimension.X)).BoundaryType);
    }

    [Theory]
    [InlineData(1, 0, 0, 0, 0, 0, "order")]          // descending
    [InlineData(0, 0, 0, 0, 0, 0, "order")]          // duplicate
    [InlineData(0, 0, 1, 1, 0, 0, "order")]          // higher Z first
    [InlineData(ChunkAddressing.MaxKeyXY + 1, 0, 0, 0, 1, 0, "limits")]
    [InlineData(0, 0, -ChunkAddressing.MaxKeyZ - 1, 0, 1, 0, "limits")]
    public void Read_BadChunkKeys_AreRejected(int x1, int y1, int z1, int x2, int y2, int z2, string expected)
    {
      // Arrange: Two geometry chunks with the given keys.
      var payload = HandMadeMap([new RawChunk(new LilPoint(x1, y1, z1), GeometryBody()), new RawChunk(new LilPoint(x2, y2, z2), GeometryBody())], []);

      // Act/Assert: Unsorted, duplicate and out-of-range keys are rejected.
      Assert.Contains(expected, Assert.Throws<InvalidDataException>(() => Load(WithMapPayload(payload))).Message);
    }

    [Fact]
    public void Read_NonCanonicalChunks_AreRejected()
    {
      // Arrange: An all-default geometry chunk, a top-key chunk holding a cell, and an owner chunk at the top key.
      var allDefault = HandMadeMap([new RawChunk(default, GeometryBody(null))], []);
      var topCell = HandMadeMap([new RawChunk(new LilPoint(0, 0, ChunkAddressing.MaxKeyZ), GeometryBody())], []);
      var topOwner = HandMadeMap([], [new RawChunk(new LilPoint(0, ChunkAddressing.MaxKeyXY, 0), OwnerBody())]);

      // Act/Assert: Each is rejected.
      Assert.Contains("only defaults", Assert.Throws<InvalidDataException>(() => Load(WithMapPayload(allDefault))).Message);
      Assert.Contains("outside", Assert.Throws<InvalidDataException>(() => Load(WithMapPayload(topCell))).Message);
      Assert.Contains("outside", Assert.Throws<InvalidDataException>(() => Load(WithMapPayload(topOwner))).Message);
    }
  }
}
