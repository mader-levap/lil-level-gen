using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>
/// Tests <see cref="LilSpace"/> and <see cref="SpaceAccessor"/>: sparse reads and raw writes,
/// coordinate limits, face ownership at max edges, box helpers, the cached accessor and chunk revisions.
/// </summary>
public sealed class LilSpaceTests
{
  /// <summary>Short name of the coordinate limit.</summary>
  private const int M = CoordinateLimits.MaxCoordinate;

  /// <summary>A face with a boundary type and a finish on each side.</summary>
  private static readonly LilFace Wall = new(1, 2, 3, 0);

  #region Reads and sparse allocation

  [Fact]
  public void NewSpace_ReadsDefaultsEverywhereAndHasNoChunks()
  {
    // Arrange: Empty space.
    var space = new LilSpace();

    // Act/Assert: Defaults inside and outside the limits; nothing allocated.
    Assert.Equal(default, space.GetCell(new LilPoint(3, -4, 5)));
    Assert.Equal(default, space.GetFace(new LilFaceRef(new LilPoint(3, -4, 5), EnDimension.Z)));
    Assert.Equal(0, space.GetOwner(new LilPoint(3, -4, 5)));
    Assert.Equal(default, space.GetCell(new LilPoint(int.MaxValue, int.MinValue, M)));
    Assert.Equal(0, space.Geometry.Count);
    Assert.Equal(0, space.Owners.Count);
  }

  [Fact]
  public void GetFace_UndefinedAxis_Throws()
  {
    // Act/Assert: The axis is not a position, so it is validated.
    Assert.Throws<ArgumentOutOfRangeException>(() => new LilSpace().GetFace(new LilFaceRef(default, (EnDimension)3)));
  }

  [Fact]
  public void WriteCell_AllocatesOneChunk_NeighborOnlyAcrossBorder()
  {
    // Arrange: Empty space.
    var space = new LilSpace();

    // Act: Two writes in one chunk, then one across the X border.
    space.WriteCell(new LilPoint(0, 0, 0), LilCell.Solid());
    space.WriteCell(new LilPoint(15, 15, 3), LilCell.Solid());
    var afterSameChunk = space.Geometry.Count;
    space.WriteCell(new LilPoint(16, 0, 0), LilCell.Solid());

    // Assert: One chunk, then two.
    Assert.Equal(1, afterSameChunk);
    Assert.Equal(2, space.Geometry.Count);
  }

  [Theory]
  [InlineData(-1, 0, 0)]
  [InlineData(-16, 0, 0)]
  [InlineData(-17, 0, 0)]
  [InlineData(0, -17, 0)]
  [InlineData(0, 0, -1)]
  [InlineData(0, 0, -4)]
  [InlineData(0, 0, -5)]
  public void Writes_AtNegativeCoordinates_RoundTripWithoutTouchingNeighbors(int x, int y, int z)
  {
    // Arrange: Empty space and a negative cell.
    var space = new LilSpace();
    var cell = new LilPoint(x, y, z);

    // Act: Write cell, face and owner.
    space.WriteCell(cell, LilCell.Solid(4));
    space.WriteFace(new LilFaceRef(cell, EnDimension.Y), Wall);
    space.WriteOwner(cell, 9);

    // Assert: Read back exactly; the +1 neighbor on each axis is untouched.
    Assert.Equal(LilCell.Solid(4), space.GetCell(cell));
    Assert.Equal(Wall, space.GetFace(new LilFaceRef(cell, EnDimension.Y)));
    Assert.Equal(default, space.GetFace(new LilFaceRef(cell, EnDimension.X)));
    Assert.Equal(9, space.GetOwner(cell));
    Assert.Equal(default, space.GetCell(cell.Move(EnDimension.X, 1)));
    Assert.Equal(default, space.GetCell(cell.Move(EnDimension.Y, 1)));
    Assert.Equal(default, space.GetCell(cell.Move(EnDimension.Z, 1)));
  }

  [Fact]
  public void WriteOwner_DoesNotAllocateGeometry()
  {
    // Arrange: Empty space.
    var space = new LilSpace();

    // Act: Own a box.
    space.FillOwners(new LilBox(default, new LilPoint(20, 20, 6)), 1);

    // Assert: Owner chunks only.
    Assert.Equal(0, space.Geometry.Count);
    Assert.Equal(8, space.Owners.Count);
  }

  [Fact]
  public void WritingDefaults_IntoMissingChunks_AllocatesNothing()
  {
    // Arrange: Empty space.
    var space = new LilSpace();
    var box = new LilBox(default, new LilPoint(40, 40, 8));

    // Act: Clear cells, faces and owners everywhere.
    space.WriteCell(new LilPoint(1, 1, 1), default);
    space.WriteFace(new LilFaceRef(new LilPoint(1, 1, 1), EnDimension.Z), default);
    space.WriteOwner(new LilPoint(1, 1, 1), 0);
    space.FillCells(box, default);
    space.FillFaces(new LilFaceRect(EnDimension.Z, 4, 0, 0, 40, 40), default);
    space.FillOwners(box, 0);

    // Assert: Still no chunks.
    Assert.Equal(0, space.Geometry.Count);
    Assert.Equal(0, space.Owners.Count);
  }

  #endregion

  #region Coordinate limits

  [Theory]
  [InlineData(-M)]
  [InlineData(M - 1)]
  public void WriteCell_AtLimit_Succeeds(int coordinate)
  {
    // Arrange: Empty space.
    var space = new LilSpace();

    // Act: Write at the limit on every axis.
    space.WriteCell(new LilPoint(coordinate, coordinate, coordinate), LilCell.Solid());
    space.WriteOwner(new LilPoint(coordinate, coordinate, coordinate), 1);

    // Assert: Read back.
    Assert.Equal(LilCell.Solid(), space.GetCell(new LilPoint(coordinate, coordinate, coordinate)));
    Assert.Equal(1, space.GetOwner(new LilPoint(coordinate, coordinate, coordinate)));
  }

  [Theory]
  [InlineData(-M - 1, 0, 0)]
  [InlineData(M, 0, 0)]
  [InlineData(0, M, 0)]
  [InlineData(0, 0, -M - 1)]
  public void WriteCell_BeyondLimit_Throws(int x, int y, int z)
  {
    // Arrange: Empty space.
    var space = new LilSpace();

    // Act/Assert: Cell and owner writes reject the cell, naming the parameter, and allocate nothing.
    Assert.Throws<ArgumentOutOfRangeException>("cell", () => space.WriteCell(new LilPoint(x, y, z), LilCell.Solid()));
    Assert.Throws<ArgumentOutOfRangeException>("cell", () => space.WriteOwner(new LilPoint(x, y, z), 1));
    Assert.Equal(0, space.Geometry.Count);
    Assert.Equal(0, space.Owners.Count);
  }

  [Fact]
  public void WriteFace_OnPlaneMaxCoordinate_Succeeds_BeyondThrows()
  {
    // Arrange: Empty space; the max-edge face of the outermost cell, and one plane further.
    var space = new LilSpace();
    var edge = new LilFaceRef(new LilPoint(M, 0, 0), EnDimension.X);
    var beyond = new LilFaceRef(new LilPoint(M + 1, 0, 0), EnDimension.X);
    var otherAxis = new LilFaceRef(new LilPoint(0, M, 0), EnDimension.X);

    // Act: Write the edge face.
    space.WriteFace(edge, Wall);

    // Assert: Stored; plane M + 1 and an out-of-range in-plane axis are rejected.
    Assert.Equal(Wall, space.GetFace(edge));
    Assert.Throws<ArgumentOutOfRangeException>(() => space.WriteFace(beyond, Wall));
    Assert.Throws<ArgumentOutOfRangeException>(() => space.WriteFace(otherAxis, Wall));
  }

  [Fact]
  public void Fills_WithAnyCellBeyondLimit_AreRejected()
  {
    // Arrange: Empty space; a box whose last cell is at M, and a rect one plane too far.
    var space = new LilSpace();
    var box = new LilBox(new LilPoint(M - 2, 0, 0), new LilPoint(3, 1, 1));
    var rect = new LilFaceRect(EnDimension.Z, M + 1, 0, 0, 1, 1);

    // Act/Assert: Rejected before writing anything.
    Assert.Throws<ArgumentException>(() => space.FillCells(box, LilCell.Solid()));
    Assert.Throws<ArgumentException>(() => space.FillOwners(box, 1));
    Assert.Throws<ArgumentException>(() => space.FillFaces(rect, Wall));
    Assert.Throws<ArgumentException>(() => space.ForEachCell(box, (_, _) => { }));
    Assert.Equal(0, space.Geometry.Count);
    Assert.Equal(0, space.Owners.Count);
  }

  #endregion

  #region Face ownership and box helpers

  [Fact]
  public void PlusFaceOfEdgeCell_IsStoredInNeighborChunk()
  {
    // Arrange: Empty space; cell 15 is the last X cell of chunk 0.
    var space = new LilSpace();
    var (face, _) = FaceAddressing.FaceOf(new LilPoint(15, 0, 0), EnMount.XPlus);

    // Act: Write the +X face of cell 15.
    space.WriteFace(face, Wall);

    // Assert: It is face (16, X), held by chunk 1, which has no non-empty cell.
    Assert.Equal(new LilFaceRef(new LilPoint(16, 0, 0), EnDimension.X), face);
    Assert.Equal([new LilPoint(1, 0, 0)], space.Geometry.SortedKeys);
    Assert.True(space.Geometry.TryGet(new LilPoint(1, 0, 0), out var chunk), "Chunk (1, 0, 0) was not created.");
    Assert.All(chunk.Cells, cell => Assert.Equal(default, cell));
  }

  [Fact]
  public void RoofOnFourHighBox_AllocatesOneLayerOfFaceOnlyChunks()
  {
    // Arrange: A 32x16x4 block of solid cells (two chunks, one chunk layer high).
    var space = new LilSpace();
    var box = new LilBox(default, new LilPoint(32, 16, 4));
    space.FillCells(box, LilCell.Solid());

    // Act: Lay the roof slab on plane z = 4, the ceiling of the top cells.
    space.FillFaces(new LilFaceRect(EnDimension.Z, 4, 0, 0, 32, 16), Wall);

    // Assert: Exactly two more chunks, at chunk z = 1, holding faces only.
    Assert.Equal([new LilPoint(0, 0, 0), new LilPoint(1, 0, 0), new LilPoint(0, 0, 1), new LilPoint(1, 0, 1)], space.Geometry.SortedKeys);
    Assert.True(space.Geometry.TryGet(new LilPoint(0, 0, 1), out var roof), "Roof chunk (0, 0, 1) was not created.");
    Assert.All(roof.Cells, cell => Assert.Equal(default, cell));
    Assert.Equal(Wall, space.GetFace(new LilFaceRef(new LilPoint(31, 15, 4), EnDimension.Z)));
    Assert.Equal(default, space.GetFace(new LilFaceRef(new LilPoint(31, 15, 4), EnDimension.X)));
  }

  [Fact]
  public void FillCells_EqualsCellByCellWrites()
  {
    // Arrange: Two spaces and a box crossing chunk borders at negative coordinates.
    var filled = new LilSpace();
    var written = new LilSpace();
    var box = new LilBox(new LilPoint(-3, 13, -2), new LilPoint(5, 6, 4));

    // Act: Fill one, write the other cell by cell.
    filled.FillCells(box, LilCell.Solid(2));
    filled.FillOwners(box, 5);
    written.ForEachCell(box, (cell, _) =>
    {
      written.WriteCell(cell, LilCell.Solid(2));
      written.WriteOwner(cell, 5);
    });

    // Assert: Same chunks and same contents in and around the box.
    Assert.Equal(written.Geometry.SortedKeys, filled.Geometry.SortedKeys);
    var around = new LilBox(new LilPoint(-4, 12, -3), new LilPoint(7, 8, 6));
    filled.ForEachCell(around, (cell, value) => Assert.Equal(written.GetCell(cell), value));
    filled.ForEachOwner(around, (cell, owner) => Assert.Equal(written.GetOwner(cell), owner));
    Assert.Equal(LilCell.Solid(2), filled.GetCell(new LilPoint(-3, 13, -2)));
    Assert.Equal(default, filled.GetCell(new LilPoint(2, 13, -2)));
  }

  [Fact]
  public void FillFaces_WritesOnlyTheRectFaces()
  {
    // Arrange: Empty space; a wall rect on plane x = 0 crossing chunk borders.
    var space = new LilSpace();
    var rect = new LilFaceRect(EnDimension.X, 0, -2, 2, 4, 3);

    // Act: Fill it.
    space.FillFaces(rect, Wall);

    // Assert: Every rect face is set; faces on other axes and just outside are not.
    Assert.All(rect.Faces(), face => Assert.Equal(Wall, space.GetFace(face)));
    Assert.Equal(default, space.GetFace(new LilFaceRef(new LilPoint(0, 2, 5), EnDimension.X)));
    Assert.Equal(default, space.GetFace(new LilFaceRef(new LilPoint(0, -3, 2), EnDimension.X)));
    Assert.Equal(default, space.GetFace(new LilFaceRef(new LilPoint(0, 0, 2), EnDimension.Y)));
  }

  [Fact]
  public void ForEach_VisitsEveryCellWithDefaultsInDocumentedOrder()
  {
    // Arrange: One owned, solid cell inside a box spanning four chunks, three of them missing.
    var space = new LilSpace();
    space.WriteCell(new LilPoint(1, 1, 1), LilCell.Solid());
    space.WriteOwner(new LilPoint(1, 1, 1), 3);
    var box = new LilBox(new LilPoint(-1, -1, 0), new LilPoint(3, 3, 2));
    var cells = new List<(LilPoint Cell, LilCell Value)>();
    var owners = new List<(LilPoint Cell, int Owner)>();

    // Act: Visit cells and owners.
    space.ForEachCell(box, (cell, value) => cells.Add((cell, value)));
    space.ForEachOwner(box, (cell, owner) => owners.Add((cell, owner)));

    // Assert: All 18 cells once; only the written one is non-default.
    Assert.Equal((int)box.Volume, cells.Count);
    Assert.Equal(cells.Count, cells.Select(c => c.Cell).Distinct().Count());
    Assert.Equal(new LilPoint(1, 1, 1), Assert.Single(cells, c => c.Value != default).Cell);
    Assert.Equal(new LilPoint(1, 1, 1), Assert.Single(owners, o => o.Owner != 0).Cell);
    Assert.Equal(cells.Select(c => c.Cell), owners.Select(o => o.Cell));

    // Assert: Chunk by chunk in (Z, Y, X) chunk order, then (Z, Y, X) inside each chunk.
    var expected = cells.Select(c => c.Cell)
      .OrderBy(c => ChunkAddressing.ChunkKeyOf(c), ChunkAddressing.KeyComparer)
      .ThenBy(c => c.Z).ThenBy(c => c.Y).ThenBy(c => c.X);
    Assert.Equal(expected, cells.Select(c => c.Cell));
  }

  #endregion

  #region Accessor

  [Fact]
  public void Accessor_MatchesDirectReadsAcrossChunks()
  {
    // Arrange: Scattered cells, faces and owners over several chunks.
    var space = new LilSpace();
    var box = new LilBox(new LilPoint(-18, -18, -5), new LilPoint(36, 36, 10));
    var index = 0;
    space.ForEachCell(box, (cell, _) =>
    {
      index++;
      if (index % 7 == 0) space.WriteCell(cell, LilCell.Solid((ushort)(index % 100)));
      if (index % 11 == 0) space.WriteFace(new LilFaceRef(cell, (EnDimension)(index % 3)), new LilFace(1, 0, 0, index));
      if (index % 13 == 0) space.WriteOwner(cell, index);
    });
    var accessor = space.CreateAccessor();

    // Act/Assert: Every read through the accessor equals the direct read.
    space.ForEachCell(box, (cell, value) =>
    {
      Assert.Equal(value, accessor.GetCell(cell));
      Assert.Equal(space.GetOwner(cell), accessor.GetOwner(cell));
      for (var axis = EnDimension.X; axis <= EnDimension.Z; axis++)
        Assert.Equal(space.GetFace(new LilFaceRef(cell, axis)), accessor.GetFace(new LilFaceRef(cell, axis)));
    });
  }

  [Fact]
  public void Accessor_SeesChunkAllocatedAfterReadingItMissing()
  {
    // Arrange: Accessor that has read a missing chunk.
    var space = new LilSpace();
    var accessor = space.CreateAccessor();
    var cell = new LilPoint(40, 40, 8);
    var missingCell = accessor.GetCell(cell);
    var missingOwner = accessor.GetOwner(cell);

    // Act: Allocate the chunk by writing.
    space.WriteCell(cell, LilCell.Solid());
    space.WriteOwner(cell, 2);

    // Assert: Defaults before, new values after.
    Assert.Equal(default, missingCell);
    Assert.Equal(0, missingOwner);
    Assert.Equal(LilCell.Solid(), accessor.GetCell(cell));
    Assert.Equal(2, accessor.GetOwner(cell));
  }

  [Fact]
  public void Accessor_DefaultOrNullSpace_Throws()
  {
    // Act/Assert: A default accessor has no space; a null space is refused.
    var accessor = default(SpaceAccessor);
    Assert.Throws<InvalidOperationException>(() => accessor.GetCell(default));
    Assert.Throws<ArgumentNullException>(() => new SpaceAccessor(null!));
  }

  #endregion

  #region Chunk revisions

  [Fact]
  public void MarkChunks_BoxAcrossChunkPlanes_StampsExactlyItsChunks()
  {
    // Arrange: A space; a box from (−1, 15, −1) to (16, 16, 0), crossing X = 0, X = 16, Y = 16 and Z = 0.
    var space = new LilSpace();
    var box = new LilBox(new LilPoint(-1, 15, -1), new LilPoint(18, 2, 2));

    // Act: Stamp it at revision 4.
    space.MarkChunks(box, 4);

    // Assert: The 3 × 2 × 2 chunks it reaches, in (Z, Y, X) order, all at 4.
    var expected = new List<LilPoint>();
    for (var z = -1; z <= 0; z++)
      for (var y = 0; y <= 1; y++)
        for (var x = -1; x <= 1; x++) expected.Add(new LilPoint(x, y, z));
    Assert.True(space.ChunksChangedSince(-1).SequenceEqual(expected), $"Chunks: {string.Join(", ", space.ChunksChangedSince(-1))}.");
    Assert.True(expected.All(key => space.TryGetChunkRevision(key, out var revision) && revision == 4), "Every chunk should carry revision 4.");
  }

  [Fact]
  public void ChunksChangedSince_ReturnsOnlyLaterStampsInKeyOrder()
  {
    // Arrange: Stamps 1, 3 and 2 on chunks given out of order.
    var space = new LilSpace();
    space.MarkChunk(new LilPoint(5, 0, 1), 1);
    space.MarkChunk(new LilPoint(0, 2, 0), 3);
    space.MarkChunk(new LilPoint(-3, 0, 0), 2);

    // Act/Assert: After revision 1, the two later chunks in (Z, Y, X) order; after 3, none.
    Assert.True(space.ChunksChangedSince(1).SequenceEqual([new LilPoint(-3, 0, 0), new LilPoint(0, 2, 0)]),
      $"Since 1: {string.Join(", ", space.ChunksChangedSince(1))}.");
    Assert.True(space.ChunksChangedSince(3).Count == 0, "Nothing after revision 3.");
    Assert.False(space.TryGetChunkRevision(new LilPoint(9, 9, 9), out _), "An unstamped chunk has no revision.");
  }

  [Theory]
  [InlineData(0, 0, 0)]
  [InlineData(-1, -1, -1)]
  [InlineData(15, 16, 3)]
  [InlineData(-17, 31, 4)]
  public void ChunkKeyOfAndChunkBox_AgreeWithChunkAddressing(int x, int y, int z)
  {
    // Arrange: A cell.
    var cell = new LilPoint(x, y, z);

    // Act: Its chunk key and the chunk's box.
    var key = LilSpace.ChunkKeyOf(cell);
    var box = LilSpace.ChunkBox(key);

    // Assert: The internal key; a 16 × 16 × 4 box from the chunk origin that holds the cell.
    Assert.True(key == ChunkAddressing.ChunkKeyOf(cell), $"Key {key}.");
    Assert.True(box.Min == ChunkAddressing.OriginOf(key) && box.Size == new LilPoint(16, 16, 4) && box.Contains(cell), $"Box {box}.");
  }

  [Fact]
  public void DeepCopy_CopiesChunkRevisionsWithoutSharing()
  {
    // Arrange: A space with a stamp.
    var space = new LilSpace();
    space.MarkChunk(new LilPoint(1, 2, 3), 7);

    // Act: Copy it, then stamp the original again.
    var copy = space.DeepCopy();
    space.MarkChunk(new LilPoint(1, 2, 3), 8);

    // Assert: The copy keeps 7.
    Assert.True(copy.TryGetChunkRevision(new LilPoint(1, 2, 3), out var revision) && revision == 7, $"Copy: {revision}.");
  }

  #endregion
}
