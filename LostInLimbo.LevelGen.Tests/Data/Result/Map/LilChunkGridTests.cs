using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>
/// Tests <see cref="ChunkAddressing"/> and <see cref="LilChunkGrid{TChunk}"/>: floor-division
/// addressing, local indices, allocation and the (Z, Y, X) key order.
/// </summary>
public sealed class LilChunkGridTests
{
  #region Addressing

  [Theory]
  [InlineData(-1, -1, 15)]
  [InlineData(-16, -1, 0)]
  [InlineData(-17, -2, 15)]
  [InlineData(0, 0, 0)]
  [InlineData(15, 0, 15)]
  [InlineData(16, 1, 0)]
  public void ChunkKeyOf_XY_FloorsForNegatives(int coordinate, int expectedChunk, int expectedLocal)
  {
    // Act: Address the coordinate on X and on Y.
    var keyX = ChunkAddressing.ChunkKeyOf(new LilPoint(coordinate, 0, 0));
    var keyY = ChunkAddressing.ChunkKeyOf(new LilPoint(0, coordinate, 0));

    // Assert: Chunk floors; local is the remainder in [0, 16).
    Assert.Equal(expectedChunk, keyX.X);
    Assert.Equal(expectedChunk, keyY.Y);
    Assert.Equal(expectedLocal, coordinate & ChunkAddressing.ChunkMaskX);
    Assert.Equal(expectedLocal, ChunkAddressing.LocalIndex(new LilPoint(coordinate, 0, 0)));
    Assert.Equal(expectedLocal * 16, ChunkAddressing.LocalIndex(new LilPoint(0, coordinate, 0)));
  }

  [Theory]
  [InlineData(-1, -1, 3)]
  [InlineData(-4, -1, 0)]
  [InlineData(-5, -2, 3)]
  [InlineData(3, 0, 3)]
  [InlineData(4, 1, 0)]
  public void ChunkKeyOf_Z_UsesItsOwnShift(int coordinate, int expectedChunk, int expectedLocal)
  {
    // Act: Address the coordinate on Z.
    var key = ChunkAddressing.ChunkKeyOf(new LilPoint(0, 0, coordinate));

    // Assert: Z chunks are 4 high.
    Assert.Equal(expectedChunk, key.Z);
    Assert.Equal(expectedLocal * 256, ChunkAddressing.LocalIndex(new LilPoint(0, 0, coordinate)));
  }

  [Fact]
  public void OriginOf_IsMinimumCellOfChunk()
  {
    // Arrange: A negative cell.
    var cell = new LilPoint(-17, 33, -5);

    // Act: Its chunk's origin.
    var origin = ChunkAddressing.OriginOf(ChunkAddressing.ChunkKeyOf(cell));

    // Assert: Origin is at local (0, 0, 0) and maps back to the same chunk.
    Assert.Equal(new LilPoint(-32, 32, -8), origin);
    Assert.Equal(0, ChunkAddressing.LocalIndex(origin));
    Assert.Equal(ChunkAddressing.ChunkKeyOf(cell), ChunkAddressing.ChunkKeyOf(origin));
  }

  [Fact]
  public void LocalIndex_IsXFastestThenYThenZ()
  {
    // Act/Assert: x + y*16 + z*256, last cell is 1023.
    Assert.Equal(1 + 2 * 16 + 3 * 256, ChunkAddressing.LocalIndex(1, 2, 3));
    Assert.Equal(ChunkAddressing.CellsPerChunk - 1, ChunkAddressing.LocalIndex(15, 15, 3));
  }

  [Fact]
  public void CellAt_InvertsLocalIndex_ForEveryIndexOfANegativeChunk()
  {
    // Arrange: A chunk with negative coordinates on all axes.
    var origin = ChunkAddressing.OriginOf(new LilPoint(-2, -1, -3));

    for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
    {
      // Act: Cell at the index.
      var cell = ChunkAddressing.CellAt(origin, index);

      // Assert: It lies in the chunk and maps back to the same index.
      Assert.Equal(origin, ChunkAddressing.OriginOf(ChunkAddressing.ChunkKeyOf(cell)));
      Assert.Equal(index, ChunkAddressing.LocalIndex(cell));
    }
  }

  [Theory]
  [InlineData(ChunkAddressing.MaxKeyXY, ChunkAddressing.MaxKeyXY, ChunkAddressing.MaxKeyZ, true)]
  [InlineData(-ChunkAddressing.MaxKeyXY, -ChunkAddressing.MaxKeyXY, -ChunkAddressing.MaxKeyZ, true)]
  [InlineData(ChunkAddressing.MaxKeyXY + 1, 0, 0, false)]
  [InlineData(0, -ChunkAddressing.MaxKeyXY - 1, 0, false)]
  [InlineData(0, 0, ChunkAddressing.MaxKeyZ + 1, false)]
  public void IsKeyInLimits_AcceptsExactlyTheKeyRange(int x, int y, int z, bool expected)
  {
    // Act/Assert: Keys within ±the maximum key on each axis are accepted.
    Assert.Equal(expected, ChunkAddressing.IsKeyInLimits(new LilPoint(x, y, z)));
  }

  [Fact]
  public void ChunkParts_SplitsBoxIntoClippedPartsInZYXOrder()
  {
    // Arrange: Box crossing chunk borders on every axis.
    var box = new LilBox(new LilPoint(-2, 14, 3), new LilPoint(4, 4, 2));

    // Act: Split it.
    var parts = ChunkAddressing.ChunkParts(box).ToList();

    // Assert: 8 parts, keys sorted, volumes summing to the box, each part inside its chunk.
    Assert.Equal(8, parts.Count);
    Assert.Equal(parts.Select(p => p.Key).OrderBy(k => k, ChunkAddressing.KeyComparer), parts.Select(p => p.Key));
    Assert.Equal(box.Volume, parts.Sum(p => p.Part.Volume));
    Assert.All(parts, p => Assert.True(box.Contains(p.Part), $"Part {p.Part} lies outside {box}."));
    Assert.All(parts, p => Assert.Equal(p.Key, ChunkAddressing.ChunkKeyOf(p.Part.Min)));
  }

  [Fact]
  public void ChunkParts_OfAWholeChunk_IsThatChunkAlone()
  {
    // Arrange: A box filling one chunk exactly.
    var key = new LilPoint(-1, 2, 1);
    var size = new LilPoint(ChunkAddressing.ChunkSizeX, ChunkAddressing.ChunkSizeY, ChunkAddressing.ChunkSizeZ);
    var box = new LilBox(ChunkAddressing.OriginOf(key), size);

    // Act: Split it.
    var parts = ChunkAddressing.ChunkParts(box);

    // Assert: No part in the chunks it only touches.
    Assert.Equal([(key, box)], parts);
  }

  #endregion

  #region Grid

  [Fact]
  public void GetOrCreate_AllocatesOnceAndPassesOrigin()
  {
    // Arrange: Empty grid.
    var grid = new LilChunkGrid<LilOwnerChunk>(origin => new LilOwnerChunk(origin));
    var key = new LilPoint(-1, 2, -3);

    // Act: Get the same chunk twice.
    var first = grid.GetOrCreate(key);
    var second = grid.GetOrCreate(key);

    // Assert: One chunk, created with its origin, found by TryGet.
    Assert.Same(first, second);
    Assert.Equal(1, grid.Count);
    Assert.Equal(ChunkAddressing.OriginOf(key), first.Origin);
    Assert.True(grid.TryGet(key, out var found), $"Chunk {key} was not found.");
    Assert.Same(first, found);
    Assert.False(grid.TryGet(new LilPoint(0, 0, 0), out _), "Chunk at the origin should not exist.");
  }

  [Fact]
  public void SortedKeys_AreZYXOrderedRegardlessOfAllocationOrder()
  {
    // Arrange: Keys in two different allocation orders.
    LilPoint[] keys =
    [
      new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1), new(5, -5, 0),
    ];
    var expected = new[]
    {
      new LilPoint(0, 0, -1), new LilPoint(5, -5, 0), new LilPoint(0, -1, 0), new LilPoint(-1, 0, 0),
      new LilPoint(1, 0, 0), new LilPoint(0, 1, 0), new LilPoint(0, 0, 1),
    };

    // Act: Allocate forwards in one grid and backwards in another.
    var forward = new LilChunkGrid<LilOwnerChunk>(origin => new LilOwnerChunk(origin));
    var backward = new LilChunkGrid<LilOwnerChunk>(origin => new LilOwnerChunk(origin));
    foreach (var key in keys) forward.GetOrCreate(key);
    foreach (var key in Enumerable.Reverse(keys)) backward.GetOrCreate(key);

    // Assert: Both list keys by Z, then Y, then X.
    Assert.Equal(expected, forward.SortedKeys);
    Assert.Equal(expected, backward.SortedKeys);
  }

  [Fact]
  public void SortedKeys_IsCurrentRightAfterAllocation()
  {
    // Arrange: Grid with one chunk.
    var grid = new LilChunkGrid<LilOwnerChunk>(origin => new LilOwnerChunk(origin));
    grid.GetOrCreate(new LilPoint(3, 0, 0));

    // Act: Allocate a chunk that sorts first.
    grid.GetOrCreate(new LilPoint(0, 0, -2));

    // Assert: Visible immediately, with no read in between.
    Assert.Equal([new LilPoint(0, 0, -2), new LilPoint(3, 0, 0)], grid.SortedKeys);
  }

  [Fact]
  public void SortedChunks_YieldsEveryChunkInZYXOrderWithItsKey()
  {
    // Arrange: Chunks allocated in scrambled order.
    var grid = new LilChunkGrid<LilOwnerChunk>(origin => new LilOwnerChunk(origin));
    foreach (var key in new LilPoint[] { new(1, 0, 0), new(0, 0, -1), new(-1, 2, 0), new(0, 0, 1) }) grid.GetOrCreate(key);

    // Act: Enumerate the chunks.
    var entries = grid.SortedChunks().ToList();

    // Assert: Same keys and order as SortedKeys; each chunk is the one stored under its key.
    Assert.Equal(grid.SortedKeys, entries.Select(entry => entry.Key));
    foreach (var (key, chunk) in entries)
    {
      Assert.True(grid.TryGet(key, out var stored), $"Chunk {key} was not found.");
      Assert.Same(stored, chunk);
    }
  }

  [Fact]
  public void SortedChunks_EmptyGrid_YieldsNothing()
  {
    // Act/Assert: No chunks, no entries.
    Assert.Empty(new LilChunkGrid<LilOwnerChunk>(origin => new LilOwnerChunk(origin)).SortedChunks());
  }

  [Fact]
  public void SortedChunks_AllocationDuringEnumeration_KeepsSnapshot()
  {
    // Arrange: Grid with two chunks.
    var grid = new LilChunkGrid<LilOwnerChunk>(origin => new LilOwnerChunk(origin));
    grid.GetOrCreate(new LilPoint(0, 0, 0));
    grid.GetOrCreate(new LilPoint(1, 0, 0));
    var added = new LilPoint(0, 0, -5);

    // Act: Allocate a chunk that sorts first while enumerating.
    var seen = new List<LilPoint>();
    foreach (var (key, _) in grid.SortedChunks())
    {
      seen.Add(key);
      grid.GetOrCreate(added);
    }

    // Assert: The loop ran over the original keys; the next enumeration includes the new chunk.
    Assert.Equal([new LilPoint(0, 0, 0), new LilPoint(1, 0, 0)], seen);
    Assert.Equal([added, new LilPoint(0, 0, 0), new LilPoint(1, 0, 0)], grid.SortedChunks().Select(entry => entry.Key));
  }

  #endregion
}
