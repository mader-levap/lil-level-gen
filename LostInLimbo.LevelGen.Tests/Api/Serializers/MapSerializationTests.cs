using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using System.Buffers.Binary;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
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
      // Grid block: geometry, owner and chunk revision counts, then the chunks and revisions.
      gridBytes += CountSize * 3 + (long)space.ChunkRevisions.Count * ChunkRevisionSize;
      foreach (var (_, chunk) in space.Geometry.SortedChunks())
        if (!chunk.IsDefault()) gridBytes += GeometryChunkSize;
      foreach (var (_, chunk) in space.Owners.SortedChunks())
        if (!chunk.IsDefault()) gridBytes += OwnerChunkSize;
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
  /// given chunks and chunk revisions verbatim (no sorting, no default skipping).
  /// </summary>
  private static byte[] HandMadeMap(IReadOnlyList<RawChunk> geometry, IReadOnlyList<RawChunk> owners, int stringCount = 0, int boundaryCount = 0,
    byte boundaryFlags = 0,
    int entityTypeCount = 0, byte occupancy = 0, long revision = 0, long realizedRevision = -1,
    IReadOnlyList<(LilPoint Key, long Revision)>? chunkRevisions = null)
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
    writer.Write(entityTypeCount);
    var writtenTypes = Math.Min(entityTypeCount, LilMap.MaxTableCount + 1);
    for (var index = 0; index < writtenTypes; index++)
    {
      for (var component = 0; component < 12; component++) writer.Write(0f); // box, inner box: min, max
      writer.Write(0);       // map collision boxes
      writer.Write(occupancy);
      writer.Write((byte)0); // rest faces
      writer.Write(index + 1);
      writer.Write(0);       // surfaces
      writer.Write(0);       // holds
    }
    writer.Write(1);          // spaces
    writer.Write((byte)0);    // removed
    writer.Write((byte)0);    // no bounds
    for (var list = 0; list < 8; list++) writer.Write(0); // areas ... entities, object links, pieces
    writer.Write(0f);         // degeneration
    writer.Write(0f);         // wear
    writer.Write(revision);   // map revision
    writer.Write(realizedRevision);
    WriteChunks(writer, geometry);
    WriteChunks(writer, owners);
    chunkRevisions ??= [];
    writer.Write(chunkRevisions.Count);
    foreach (var (key, chunkRevision) in chunkRevisions)
    {
      writer.Write(key.X);
      writer.Write(key.Y);
      writer.Write(key.Z);
      writer.Write(chunkRevision);
    }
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

  /// <summary>Geometry body whose cell at <paramref name="cellIndex"/> is solid; <see langword="null"/> leaves every cell empty.</summary>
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
      var map = TestMaps.FullyPopulated.Create();

      // Act: Save and load it.
      var loaded = Load(Save(map)).Map;

      // Assert: Every field, tombstones and grids included, survives.
      DeepAssert.Equal(map, loaded);
    }

    [Fact]
    public void Texts_WithEmojiAndOtherScripts_RoundTrip()
    {
      // Arrange: Valid surrogate pairs and non-Latin text in keys, a theme and a plain string.
      var editor = new LevelMapEditor(new LilMap(), 0);
      var space = editor.AddSpace();
      editor.AddFinish("wall.\U0001F600");
      editor.AddArea(new LilAreaSpec { SpaceId = space, Theme = "\U0001F600\U0001F47B", Zone = "\u65E5\u672C\u8A9E" });
      editor.Intern("Pozna\u0144");

      // Act: Save and load it.
      var loaded = Load(Save(editor.Map)).Map;

      // Assert: Every text survives.
      DeepAssert.Equal(editor.Map, loaded);
      Assert.True(loaded.Strings.Contains("wall.\U0001F600"), "The emoji key should be in the string table.");
    }

    [Fact]
    public void RealizedRevision_RoundTripsSetAndNever()
    {
      // Arrange: The fixture (realized) and a copy never realized.
      var realized = TestMaps.FullyPopulated.Create();
      var never = TestMaps.FullyPopulated.Create();
      never.RealizedRevision = -1;

      // Act/Assert: Both values survive.
      Assert.True(realized.RealizedRevision >= 0 && Load(Save(realized)).Map.RealizedRevision == realized.RealizedRevision,
        $"Realized revision {realized.RealizedRevision}.");
      Assert.True(Load(Save(never)).Map.RealizedRevision == -1, "Never realized should load as -1.");
    }

    [Fact]
    public void ReserveEntityKind_RoundTrips()
    {
      // Arrange: The fixture with its first entity turned into a reservation.
      var map = TestMaps.FullyPopulated.Create();
      var entity = map.Entities.First(item => item.PoiId is null);
      entity.Kind = EnEntityKind.Reserve;

      // Act: Save and load it.
      var loaded = Load(Save(map)).Map.Entities[entity.Id - 1];

      // Assert: The kind survives.
      Assert.True(loaded.Kind == EnEntityKind.Reserve, $"Loaded kind: {loaded.Kind}.");
    }

    [Fact]
    public void InnerBoxes_RoundTrip()
    {
      // Arrange: The fully populated map, whose stairs and cup have inner boxes smaller than their boxes.
      var map = TestMaps.FullyPopulated.Create();

      // Act: Save and load it.
      var loaded = Load(Save(map)).Map;

      // Assert: Identical, the inner boxes and the stairs' outer box included.
      DeepAssert.Equal(map, loaded);
      Assert.True(loaded.Features.Any(feature => feature.InnerMin == new Vector3(0f, 0.1f, 0f) && feature.InnerMax == new Vector3(2f, 0.9f, 2f)),
        "The stairs' inner box must survive.");
      Assert.True(loaded.Features.Any(feature => feature.OuterMin == new Vector3(0f, 0.05f, 0f) && feature.OuterMax == new Vector3(2f, 0.95f, 2f)),
        "The stairs' outer box must survive.");
      Assert.True(loaded.EntityTypes.Any(type => type.InnerBox.Max == new Vector3(0.04f, 0.04f, 0.1f)), "The cup's inner box must survive.");
      Assert.True(loaded.EntityTypes.Any(type => type.MapCollisions.SequenceEqual(
        [new(new Vector3(-0.05f, -0.06f, 0f), new Vector3(0.07f, 0.05f, 0.15f)), new(new Vector3(0f, 0f, 0.2f), new Vector3(0.05f, 0.05f, 0.3f), true)])),
        "The cup's map collision boxes must survive, one solid and one clear.");
    }

    [Fact]
    public void OpeningLocks_RoundTripInOrder()
    {
      // Arrange: The fixture with a second lock on its first locked opening.
      var map = TestMaps.FullyPopulated.Create();
      var opening = map.Openings.First(item => item.Locks.Count > 0);
      opening.Locks.Add(new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = new Guid("0b6f2c1e-4d5a-4f7b-9c3e-2a1d8e6f5b40") });

      // Act: Save and load it.
      var loaded = Load(Save(map)).Map.Openings[opening.Id - 1];

      // Assert: Both locks survive, in order.
      Assert.Equal(opening.Locks.Select(item => (item.Type, item.RequiresPoi)), loaded.Locks.Select(item => (item.Type, item.RequiresPoi)));
      Assert.Equal(2, loaded.Locks.Count);
    }

    [Fact]
    public void ObjectLinks_RoundTrip()
    {
      // Arrange: A live and a removed link.
      var map = new LilMap();
      map.ObjectLinks.Add(new LilObjectLink { Id = 1, Kind = EnObjectLinkKind.Bound, A = LilMapObjectRef.Entity(4), B = LilMapObjectRef.Opening(7) });
      map.ObjectLinks.Add(new LilObjectLink
      {
        Id = 2, Removed = true, Kind = EnObjectLinkKind.Joined, A = LilMapObjectRef.Opening(7), B = LilMapObjectRef.Feature(1),
      });

      // Act: Save and load.
      var loaded = Load(Save(map)).Map;

      // Assert: Identical.
      DeepAssert.Equal(map.ObjectLinks, loaded.ObjectLinks);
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
      Assert.True(multi.Spaces[0].Geometry.Count > 20, $"Expected more than 20 geometry chunks, got {multi.Spaces[0].Geometry.Count}.");
    }

    [Fact]
    public void HandMadeRoom_ValidatesAndRoundTripsIdentically()
    {
      // Arrange: The hand-made one-room map (doorway, window, three entities), built through the editor.
      var world = new LilWorld { Map = TestMaps.OneRoom.Create() };

      // Act: Validate, save, load, save again.
      var validation = LevelMapValidation.Validate(world, CnfValidMapOpt.DefEnabled);
      var data = Save(world);
      var loaded = Load(data);
      var again = Save(loaded);

      // Assert: The map is valid without warnings, loads back equal and saves to identical bytes.
      IssueAssert.Success(validation);
      IssueAssert.Clean(validation);
      DeepAssert.Equal(world.Map, loaded.Map);
      Assert.Equal(data, again);
    }

    [Fact]
    public void Write_OfLoadedMap_ReproducesIdenticalBytes()
    {
      // Arrange: Bytes of the fixture.
      var data = Save(TestMaps.FullyPopulated.Create());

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
      var undefinedLinkKind = new LilMap();
      undefinedLinkKind.ObjectLinks.Add(new LilObjectLink
      {
        Id = 1, Kind = (EnObjectLinkKind)99, A = LilMapObjectRef.Entity(1), B = LilMapObjectRef.Entity(2),
      });
      Assert.Throws<ArgumentException>(() => Save(undefinedLinkKind));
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
      var undefinedSides = new LilMap();
      undefinedSides.Pieces.Add(new LilPiece { HiddenSides = (EnPieceSides)64 });

      // Act/Assert: Combinations round trip; undefined bits are rejected.
      DeepAssert.Equal(combined, Load(Save(combined)).Map);
      Assert.Throws<ArgumentException>(() => Save(undefined));
      Assert.Throws<ArgumentException>(() => Save(undefinedSides));
    }

    [Fact]
    public void Write_MapWithNonDenseIds_ThrowsArgumentException()
    {
      // Arrange: An object id that is not index + 1, and table ids that are not their index.
      var badObject = new LilMap();
      badObject.Areas.Add(new LilMapArea { Id = 5 });
      var badTable = new LilMap();
      badTable.Finishes.Add(new LilFinish { Id = 7, Key = 1 });
      var badBoundary = new LilMap();
      badBoundary.BoundaryTypes.Add(new LilBoundaryType { Id = 7, Key = 1 });
      var badEntityType = new LilMap();
      badEntityType.EntityTypes.Add(new LilEntityType { Id = 7, Key = 1 });

      // Act/Assert: Ids are not stored, so they must already be what the reader assigns.
      Assert.Contains("Map.Areas[0]", Assert.Throws<ArgumentException>(() => Save(badObject)).Message);
      Assert.Contains("Map.Finishes[1]", Assert.Throws<ArgumentException>(() => Save(badTable)).Message);
      Assert.Contains("Map.BoundaryTypes[1]", Assert.Throws<ArgumentException>(() => Save(badBoundary)).Message);
      Assert.Contains("Map.EntityTypes[1]", Assert.Throws<ArgumentException>(() => Save(badEntityType)).Message);
    }

    [Fact]
    public void Write_TableAtMaximum_RoundTrips()
    {
      // Arrange: A finish table as long as an index can address.
      var map = new LilMap();
      for (var index = 1; index < LilMap.MaxTableCount; index++) map.Finishes.Add(new LilFinish { Id = (ushort)index, Key = index });

      // Act: Save and load it.
      var loaded = Load(Save(map)).Map;

      // Assert: Every entry is back.
      Assert.Equal(LilMap.MaxTableCount, loaded.Finishes.Count);
      Assert.Equal(LilMap.MaxTableCount - 1, loaded.Finishes[^1].Key);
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

    [Theory]
    [InlineData(-1, -1, "map revision -1")]
    [InlineData(5, -2, "realized revision -2")]
    [InlineData(5, 6, "realized revision 6")]
    [InlineData(5, 7, "realized revision 7")]
    public void Write_RevisionsOutsideRange_ThrowsArgumentException(long revision, long realizedRevision, string expected)
    {
      // Arrange: A map with inconsistent revisions.
      var map = new LilMap { Revision = revision, RealizedRevision = realizedRevision };

      // Act/Assert: Refused, naming the value; the reader could not load it back.
      Assert.Contains(expected, Assert.Throws<ArgumentException>("world", () => Save(map)).Message);
    }

    /// <summary>Grid content outside the coordinate limits: case name, then the expected message part.</summary>
    public static TheoryData<string, string> OutOfLimitsChunks => new()
    {
      { "geometry key", "geometry chunk" }, { "owner key", "owner chunk" }, { "top cell", "cell" }, { "top face", "face" },
      { "top floor", "face" }, { "top owner", "owner chunk" },
    };

    [Theory]
    [MemberData(nameof(OutOfLimitsChunks))]
    public void Write_ChunkContentOutsideLimits_ThrowsArgumentException(string name, string expected)
    {
      // Arrange: A map whose second space got raw content outside the limits (normal writes check them).
      var map = new LilMap();
      map.Spaces.Add(new LilSpace { Id = 1 });
      map.Spaces.Add(new LilSpace { Id = 2 });
      var space = map.Spaces[1];
      var beyondKey = new LilPoint(0, 0, -ChunkAddressing.MaxKeyZ - 1);
      var topKey = new LilPoint(ChunkAddressing.MaxKeyXY, 0, 0);
      switch (name)
      {
        case "geometry key": space.Geometry.GetOrCreate(beyondKey).Cells[0] = LilCell.Solid(); break;
        case "owner key": space.Owners.GetOrCreate(beyondKey).Owner[0] = 1; break;
        case "top cell": space.Geometry.GetOrCreate(topKey).Cells[0] = LilCell.Solid(); break;
        // Only the X face of cell 0 lies on the top plane; its Y face lies beyond it.
        case "top face": space.Geometry.GetOrCreate(topKey).Faces[LilGeometryChunk.FaceIndex(0, EnDimension.Y)] = new LilFace(1, 0, 0, 0); break;
        case "top floor": space.Geometry.GetOrCreate(topKey).Faces[LilGeometryChunk.FaceIndex(0, EnDimension.Z)] = new LilFace(1, 0, 0, 0); break;
        case "top owner": space.Owners.GetOrCreate(topKey).Owner[0] = 1; break;
        default: throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown case.");
      }

      // Act: Save it; the reader could not load it back.
      var message = Assert.Throws<ArgumentException>("world", () => Save(map)).Message;

      // Assert: The space and the problem are named.
      Assert.Contains("space 2", message);
      Assert.Contains(expected, message);
      Assert.Contains("outside the coordinate limits", message);
    }

    [Fact]
    public void Write_TopPlaneFacesAndEmptyChunksBeyondLimits_RoundTrip()
    {
      // Arrange: Faces on the top plane of every axis, and an all-default chunk beyond the limits, which is never written.
      var map = new LilMap();
      map.Spaces.Add(new LilSpace { Id = 1 });
      const int top = CoordinateLimits.MaxCoordinate;
      LilFaceRef[] faces =
        [new(new LilPoint(top, 0, 0), EnDimension.X), new(new LilPoint(0, top, 0), EnDimension.Y), new(new LilPoint(0, 0, top), EnDimension.Z)];
      foreach (var face in faces) map.Spaces[0].WriteFace(face, new LilFace(1, 0, 0, 0));
      map.Spaces[0].Geometry.GetOrCreate(new LilPoint(ChunkAddressing.MaxKeyXY + 1, 0, 0));

      // Act: Save and load it.
      var space = Load(Save(map)).Map.Spaces[0];

      // Assert: The faces survive; the empty chunk is gone.
      Assert.True(faces.All(face => space.GetFace(face).BoundaryType == 1), "A face on the top plane was lost.");
      Assert.True(space.Geometry.Count == faces.Length, $"{space.Geometry.Count} geometry chunks.");
    }

    /// <summary>Bad chunk stamps: map revision, chunk key, stamp, expected message part.</summary>
    public static TheoryData<long, LilPoint, long, string> BadChunkStamps => new()
    {
      { 0, default, 3, "outside 0..0" },
      { 5, default, 6, "outside 0..5" },
      { 5, default, -1, "outside 0..5" },
      { 5, new LilPoint(ChunkAddressing.MaxKeyXY + 1, 0, 0), 1, "limits" },
      { 5, new LilPoint(0, -ChunkAddressing.MaxKeyXY - 1, 0), 1, "limits" },
      { 5, new LilPoint(0, 0, ChunkAddressing.MaxKeyZ + 1), 1, "limits" },
    };

    [Theory]
    [MemberData(nameof(BadChunkStamps))]
    public void Write_BadChunkStamp_ThrowsArgumentException(long revision, LilPoint key, long stamp, string expected)
    {
      // Arrange: A map whose second space has one bad stamp.
      var map = new LilMap { Revision = revision };
      map.Spaces.Add(new LilSpace { Id = 1 });
      map.Spaces.Add(new LilSpace { Id = 2 });
      map.Spaces[1].MarkChunk(key, stamp);

      // Act/Assert: Refused, naming the space and the problem.
      var message = Assert.Throws<ArgumentException>("world", () => Save(map)).Message;
      Assert.Contains("space 2", message);
      Assert.Contains(expected, message);
    }

    [Theory]
    [InlineData(0, -1)]
    [InlineData(0, 0)]
    [InlineData(5, -1)]
    [InlineData(5, 5)]
    public void Write_RevisionsAtRangeEnds_RoundTrip(long revision, long realizedRevision)
    {
      // Arrange: Stamps of 0 and of the map's revision, at both ends of the chunk key range.
      var map = new LilMap { Revision = revision, RealizedRevision = realizedRevision };
      map.Spaces.Add(new LilSpace { Id = 1 });
      map.Spaces[0].MarkChunk(new LilPoint(-ChunkAddressing.MaxKeyXY, -ChunkAddressing.MaxKeyXY, -ChunkAddressing.MaxKeyZ), 0);
      map.Spaces[0].MarkChunk(new LilPoint(ChunkAddressing.MaxKeyXY, ChunkAddressing.MaxKeyXY, ChunkAddressing.MaxKeyZ), revision);

      // Act/Assert: Every allowed extreme is accepted and survives.
      DeepAssert.Equal(map, Load(Save(map)).Map);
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

    [Theory]
    [InlineData(FaceDominantA, EnFaceSide.A)]
    [InlineData(FaceDominantB, EnFaceSide.B)]
    [InlineData(FaceDominantB + 1, null)]
    public void Read_FaceDominantByte_IsASideOrRefused(byte value, EnFaceSide? side)
    {
      // Arrange: A geometry chunk whose first face has only this byte, right after its three table indexes.
      var body = GeometryBody(null);
      body[ChunkAddressing.CellsPerChunk * CellSize + 6] = value;
      var data = WithMapPayload(HandMadeMap([new RawChunk(default, body)], []));

      // Act/Assert: Read back, or refused when it is no side.
      if (side is null) Assert.Throws<InvalidDataException>(() => Load(data));
      else Assert.Equal(side, Load(data).Map.Spaces[0].GetFace(new LilFaceRef(default, EnDimension.X)).Dominant);
    }

    [Theory]
    [InlineData(0, nameof(EnCellFill))]
    [InlineData(1, nameof(EnCellShape))]
    public void Read_UndefinedCellByte_IsRejected(int offset, string expected)
    {
      // Arrange: A geometry chunk whose second cell has an undefined fill or shape.
      var body = GeometryBody();
      body[CellSize + offset] = byte.MaxValue;
      var data = WithMapPayload(HandMadeMap([new RawChunk(default, body)], []));

      // Act/Assert: Refused, naming the enum.
      Assert.Contains(expected, Assert.Throws<InvalidDataException>(() => Load(data)).Message);
    }

    [Fact]
    public void Read_OfTruncatedFixture_ThrowsOnlyInvalidDataException()
    {
      // Arrange: Bytes of the fixture and where its grid region starts.
      var map = TestMaps.FullyPopulated.Create();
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
      var map = TestMaps.FullyPopulated.Create();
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Read_HugeEntity_IsReported_AndClaimsNothingInAnEditor(bool byItsBox)
    {
      // Arrange: Every entity 100 m large, by the box of its type or by a rotation that isn't a unit one: a million cells each.
      var map = TestMaps.FullyPopulated.Create();
      if (byItsBox)
        foreach (var type in map.EntityTypes.Skip(1)) type.Box = new(new Vector3(-50), new Vector3(50));
      else
        foreach (var entity in map.Entities) entity.Rotation = new Quaternion(0, 0, 10, 10);

      // Act: Read it, open an editor on it and validate it.
      var world = Load(Save(map));
      var editor = new LevelMapEditor(world.Map, worldSeed: 0);
      var issues = LevelMapValidation.Validate(world, CnfValidMapOpt.DefEnabled).Issues;

      // Assert: The cause is reported; no entity holds its anchor cell.
      var code = byItsBox ? EnIssueCode.MapEntityTypeBoxInvalid : EnIssueCode.MapRotationNotUnit;
      Assert.True(issues.Any(issue => issue.Code == code), $"{code} is missing: {string.Join(" ", issues.Select(issue => issue.Code).Distinct())}.");
      Assert.All(world.Map.Entities.Where(entity => !entity.Removed),
        entity => Assert.False(editor.IsVolumeHeld(entity.SpaceId, entity.Anchor), $"Entity {entity.Id} holds {entity.Anchor}."));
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
      Assert.Contains("at most",
        Assert.Throws<InvalidDataException>(() => Load(WithMapPayload(HandMadeMap([], [], boundaryCount: LilMap.MaxTableCount + 1)))).Message);
      Assert.Contains("boundary flags",
        Assert.Throws<InvalidDataException>(() => Load(WithMapPayload(HandMadeMap([], [], boundaryCount: 1, boundaryFlags: 0x80)))).Message);
    }

    [Fact]
    public void Read_UndefinedObjectLinkKind_IsRejected()
    {
      // Arrange: A saved map with one link whose first end has a recognizable id; the link kind byte comes before the end's kind byte.
      const int marker = 0x5A6B7C0D;
      var map = new LilMap();
      map.ObjectLinks.Add(new LilObjectLink { Id = 1, Kind = EnObjectLinkKind.Bound, A = LilMapObjectRef.Entity(marker), B = LilMapObjectRef.Entity(2) });
      var data = Save(map);
      var markerBytes = BitConverter.GetBytes(marker);
      var markerAt = Enumerable.Range(0, data.Length - 3).Single(index => data.AsSpan(index, 4).SequenceEqual(markerBytes));

      // Act: Corrupt the kind byte.
      data[markerAt - 2] = 99;
      var exception = Assert.Throws<InvalidDataException>(() => Load(data));

      // Assert: The field is named.
      Assert.Contains("object link kind", exception.Message);
    }

    [Fact]
    public void Read_UndefinedHiddenSides_AreRejected()
    {
      // Arrange: A saved map with one piece whose finishes are recognizable; the color seed and the hidden sides follow them.
      const ushort marker = 0x5A6B;
      var map = new LilMap();
      map.Pieces.Add(new LilPiece { Materials = LilPieceMaterials.All(marker), ColorSeed = 7, HiddenSides = EnPieceSides.All });
      var data = Save(map);
      byte[] markerBytes = [0x6B, 0x5A, 0x6B, 0x5A, 0x6B, 0x5A];
      var sidesAt = Enumerable.Range(0, data.Length - 6).Single(index => data.AsSpan(index, 6).SequenceEqual(markerBytes)) + 6 + sizeof(int);
      Assert.True(data[sidesAt] == (byte)EnPieceSides.All, $"Byte {data[sidesAt]} should be the hidden sides.");

      // Act: Set an undefined bit.
      data[sidesAt] = 64;
      var exception = Assert.Throws<InvalidDataException>(() => Load(data));

      // Assert: The field is named.
      Assert.Contains("piece hidden sides", exception.Message);
    }

    [Fact]
    public void ExactOccupancy_IsSavedAndLoaded()
    {
      // Arrange: A map with a type for an exact reservation.
      var map = new LilMap();
      map.EntityTypes.Add(new LilEntityType
      {
        Id = (ushort)map.EntityTypes.Count, Box = new(Vector3.Zero, Vector3.One), Occupancy = EnOccupancy.Body | EnOccupancy.Exact,
      });

      // Act/Assert: Every bit arrives.
      Assert.Equal(EnOccupancy.Body | EnOccupancy.Exact, Load(Save(map)).Map.EntityTypes[^1].Occupancy);
    }

    [Fact]
    public void Read_EntityTypeTableOverMaximumOrBadOccupancyBits_IsRejected()
    {
      // Act/Assert: An entity type count over the maximum, and an undefined occupancy bit.
      Assert.Contains("at most",
        Assert.Throws<InvalidDataException>(() => Load(WithMapPayload(HandMadeMap([], [], entityTypeCount: LilMap.MaxTableCount + 1)))).Message);
      Assert.Contains("entity occupancy",
        Assert.Throws<InvalidDataException>(() => Load(WithMapPayload(HandMadeMap([], [], entityTypeCount: 1, occupancy: 0x80)))).Message);
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(6)]
    public void Read_RealizedRevisionOutsideRange_IsRejected(long realizedRevision)
    {
      // Arrange: Map revision 5 with the given realized revision.
      var payload = HandMadeMap([], [], revision: 5, realizedRevision: realizedRevision);

      // Act/Assert: Refused, naming the range.
      Assert.Contains("realized revision", Assert.Throws<InvalidDataException>(() => Load(WithMapPayload(payload))).Message);
    }

    [Fact]
    public void Read_HandMadeValidChunks_Load()
    {
      // Arrange: Two ascending geometry chunks, one owner chunk, and a top-key chunk holding only a face on plane MaxCoordinate.
      var topFace = new byte[GeometryBodySize];
      BinaryPrimitives.WriteUInt16LittleEndian(topFace.AsSpan(ChunkAddressing.CellsPerChunk * CellSize), 1); // cell 0, axis X: boundary 1
      var data = WithMapPayload(HandMadeMap(
        [new RawChunk(new LilPoint(0, 0, 0), GeometryBody()), new RawChunk(new LilPoint(1, 0, 0), GeometryBody()),
          new RawChunk(new LilPoint(ChunkAddressing.MaxKeyXY, 0, 0), topFace)],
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
    public void Read_HandMadeChunkRevisions_Load()
    {
      // Arrange: Map revision 5; two stamps in key order.
      var payload = HandMadeMap([], [], revision: 5, chunkRevisions: [(new LilPoint(1, 0, 0), 2), (new LilPoint(0, 1, 0), 5)]);

      // Act: Load it.
      var map = Load(WithMapPayload(payload)).Map;

      // Assert: Revision and stamps arrive.
      Assert.True(map.Revision == 5, $"Revision {map.Revision}.");
      Assert.True(map.Spaces[0].ChunksChangedSince(-1).SequenceEqual([new LilPoint(1, 0, 0), new LilPoint(0, 1, 0)]), "Stamped chunks.");
      Assert.True(map.Spaces[0].TryGetChunkRevision(new LilPoint(0, 1, 0), out var revision) && revision == 5, $"Stamp {revision}.");
    }

    /// <summary>Bad chunk revision lists: case name, then the expected message part.</summary>
    public static TheoryData<string, string> BadChunkRevisions => new()
    {
      { "descending", "order" }, { "duplicate", "order" }, { "out of limits", "limits" }, { "above revision", "outside 0..5" },
      { "negative", "outside 0..5" }, { "negative map revision", "negative" },
    };

    [Theory]
    [MemberData(nameof(BadChunkRevisions))]
    public void Read_BadChunkRevisions_AreRejected(string name, string expected)
    {
      // Arrange: The bad list (map revision 5 unless the case changes it).
      var payload = name switch
      {
        "descending" => HandMadeMap([], [], revision: 5, chunkRevisions: [(new LilPoint(1, 0, 0), 1), (new LilPoint(0, 0, 0), 1)]),
        "duplicate" => HandMadeMap([], [], revision: 5, chunkRevisions: [(new LilPoint(0, 0, 0), 1), (new LilPoint(0, 0, 0), 1)]),
        "out of limits" => HandMadeMap([], [], revision: 5, chunkRevisions: [(new LilPoint(ChunkAddressing.MaxKeyXY + 1, 0, 0), 1)]),
        "above revision" => HandMadeMap([], [], revision: 5, chunkRevisions: [(new LilPoint(0, 0, 0), 6)]),
        "negative" => HandMadeMap([], [], revision: 5, chunkRevisions: [(new LilPoint(0, 0, 0), -1)]),
        "negative map revision" => HandMadeMap([], [], revision: -1),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown case."),
      };

      // Act/Assert: Rejected, naming the problem.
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

    [Fact]
    public void Read_AllZeroOwnerChunk_IsRejected()
    {
      // Arrange: An owner chunk whose cells are all unowned.
      var payload = HandMadeMap([], [new RawChunk(default, new byte[OwnerBodySize])]);

      // Act/Assert: Writers skip such chunks, so the reader rejects one.
      Assert.Contains("holds only zeros", Assert.Throws<InvalidDataException>(() => Load(WithMapPayload(payload))).Message);
    }

    [Theory]
    [InlineData(1, 0, 0, 0, 0, 0, "order")]          // descending
    [InlineData(0, 0, 0, 0, 0, 0, "order")]          // duplicate
    [InlineData(ChunkAddressing.MaxKeyXY + 1, 0, 0, 0, 1, 0, "limits")]
    public void Read_BadOwnerChunkKeys_AreRejected(int x1, int y1, int z1, int x2, int y2, int z2, string expected)
    {
      // Arrange: Two owner chunks with the given keys.
      var payload = HandMadeMap([], [new RawChunk(new LilPoint(x1, y1, z1), OwnerBody()), new RawChunk(new LilPoint(x2, y2, z2), OwnerBody())]);

      // Act: Load it.
      var message = Assert.Throws<InvalidDataException>(() => Load(WithMapPayload(payload))).Message;

      // Assert: The owner grid is named, with the reason.
      Assert.Contains("owner chunk key", message);
      Assert.Contains(expected, message);
    }
  }

  /// <summary>The smallest-object sizes the reader bounds counts with, against the writer's real output.</summary>
  public sealed class SizeTests
  {
    /// <summary>
    /// Each object kind: its name, the size constant, and a way to add its smallest object (optional parts absent,
    /// lists empty) to a map.
    /// </summary>
    public static TheoryData<string, int, Action<LilMap>> SmallestObjects => new()
    {
      { "space", MinSpaceSize, map => map.Spaces.Add(new LilSpace { Id = map.Spaces.Count + 1 }) },
      { "area", MinAreaSize, map => map.Areas.Add(new LilMapArea { Id = map.Areas.Count + 1 }) },
      { "opening", MinOpeningSize, map => map.Openings.Add(new LilOpening { Id = map.Openings.Count + 1 }) },
      { "feature", MinFeatureSize, map => map.Features.Add(new LilFeature { Id = map.Features.Count + 1 }) },
      { "passage", MinPassageSize, map => map.Passages.Add(new LilPassage { Id = map.Passages.Count + 1 }) },
      { "portal", PortalSize, map => map.Portals.Add(new LilPortal { Id = map.Portals.Count + 1 }) },
      { "entity", MinEntitySize, map => map.Entities.Add(new LilEntity { Id = map.Entities.Count + 1 }) },
      { "object link", ObjectLinkSize, map => map.ObjectLinks.Add(new LilObjectLink { Id = map.ObjectLinks.Count + 1 }) },
      { "piece", MinPieceSize, map => map.Pieces.Add(new LilPiece()) },
    };

    [Theory]
    [MemberData(nameof(SmallestObjects))]
    public void MinObjectSizes_EqualSerializedSizeOfSmallestObject(string kind, int constant, Action<LilMap> addSmallest)
    {
      // Arrange: An empty map, and the same map with one smallest object of the kind.
      var empty = new LilMap();
      var withObject = new LilMap();
      addSmallest(withObject);

      // Act: Save both.
      var size = Save(withObject).Length - Save(empty).Length;

      // Assert: The object takes exactly the constant's bytes, so the reader's count bound is tight.
      Assert.True(size == constant, $"The smallest {kind} takes {size} bytes, but its size constant is {constant}.");
    }
  }
}
