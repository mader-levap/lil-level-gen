using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Editor;

/// <summary>
/// Tests <see cref="LayerCounts"/>: the box grows and shrinks with the counted cells and always
/// equals the box computed from scratch.
/// </summary>
public sealed class LayerCountsTests
{
  #region Growth

  [Fact]
  public void New_HasNoCellsAndNoBox()
  {
    // Arrange: Fresh counts.
    var counts = new LayerCounts();

    // Act/Assert: Nothing counted.
    Assert.Equal(0, counts.Count);
    Assert.Null(counts.Box);
  }

  [Fact]
  public void Add_OneCell_GivesUnitBox()
  {
    // Arrange: Fresh counts.
    var counts = new LayerCounts();

    // Act: Count one negative cell.
    counts.Add(new LilPoint(-3, 4, -1));

    // Assert: Box of that cell.
    Assert.Equal(1, counts.Count);
    Assert.Equal(LilBox.FromCell(new LilPoint(-3, 4, -1)), counts.Box);
  }

  [Theory]
  [InlineData(-5, 0, 0, -5, 0, 0, 7, 2, 2)]
  [InlineData(6, 0, 0, 0, 0, 0, 7, 2, 2)]
  [InlineData(0, -5, 0, 0, -5, 0, 2, 7, 2)]
  [InlineData(0, 6, 0, 0, 0, 0, 2, 7, 2)]
  [InlineData(0, 0, -5, 0, 0, -5, 2, 2, 7)]
  [InlineData(0, 0, 6, 0, 0, 0, 2, 2, 7)]
  public void Add_BeyondEdge_GrowsThatSideOnly(int x, int y, int z, int minX, int minY, int minZ, int sizeX, int sizeY, int sizeZ)
  {
    // Arrange: A 2x2x2 block of cells at the origin.
    var counts = CountsOf(Block(new LilPoint(0, 0, 0), 2));

    // Act: Count one cell beyond one edge.
    counts.Add(new LilPoint(x, y, z));

    // Assert: Only that side moved.
    Assert.Equal(new LilBox(new LilPoint(minX, minY, minZ), new LilPoint(sizeX, sizeY, sizeZ)), counts.Box);
  }

  #endregion

  #region Shrinking

  [Fact]
  public void Remove_InteriorOrSharedEdgeCell_KeepsBox()
  {
    // Arrange: A 3x3x3 block.
    var counts = CountsOf(Block(new LilPoint(-1, -1, -1), 3));
    var before = counts.Box;

    // Act: Remove the center cell and one cell of the min-X layer (its layer keeps 8 others).
    counts.Remove(new LilPoint(0, 0, 0));
    counts.Remove(new LilPoint(-1, -1, -1));

    // Assert: Box unchanged.
    Assert.Equal(before, counts.Box);
    Assert.Equal(25, counts.Count);
  }

  [Fact]
  public void Remove_LastCellOfEdgeLayer_ShrinksPastEveryEmptyLayer()
  {
    // Arrange: Cells at x = 0 and x = 5, with empty layers 1-4 between them.
    var counts = CountsOf([new LilPoint(0, 0, 0), new LilPoint(5, 0, 0)]);

    // Act: Remove the max-X cell.
    counts.Remove(new LilPoint(5, 0, 0));

    // Assert: Max X jumps back to 0, not to 4.
    Assert.Equal(LilBox.FromCell(new LilPoint(0, 0, 0)), counts.Box);
  }

  [Fact]
  public void Remove_LastCellOfMinLayer_ShrinksFromBelow()
  {
    // Arrange: Cells at z = -7 and z = 2.
    var counts = CountsOf([new LilPoint(0, 0, -7), new LilPoint(0, 0, 2)]);

    // Act: Remove the min-Z cell.
    counts.Remove(new LilPoint(0, 0, -7));

    // Assert: Min Z moves up to 2.
    Assert.Equal(LilBox.FromCell(new LilPoint(0, 0, 2)), counts.Box);
  }

  [Fact]
  public void Remove_LastCell_ClearsBoxAndAllowsFarAdd()
  {
    // Arrange: One cell counted.
    var counts = CountsOf([new LilPoint(1, 2, 3)]);

    // Act: Remove it, then count a cell far away (forces array growth after emptying).
    counts.Remove(new LilPoint(1, 2, 3));
    var emptyBox = counts.Box;
    var emptyCount = counts.Count;
    counts.Add(new LilPoint(-8000, 8000, -8000));

    // Assert: Empty in between, then exactly the far cell.
    Assert.Null(emptyBox);
    Assert.Equal(0, emptyCount);
    Assert.Equal(LilBox.FromCell(new LilPoint(-8000, 8000, -8000)), counts.Box);
  }

  [Fact]
  public void Add_SameCellTwice_NeedsTwoRemoves()
  {
    // Arrange: The same cell counted twice.
    var cell = new LilPoint(2, 2, 2);
    var counts = CountsOf([cell, cell]);

    // Act: Remove it once.
    counts.Remove(cell);

    // Assert: Still counted; the second remove empties it.
    Assert.Equal(LilBox.FromCell(cell), counts.Box);
    counts.Remove(cell);
    Assert.Null(counts.Box);
  }

  [Fact]
  public void Remove_CellNeverAdded_ThrowsAndChangesNothing()
  {
    // Arrange: Two cells counted.
    var counts = CountsOf([new LilPoint(0, 0, 0), new LilPoint(3, 3, 3)]);
    var before = counts.Box;

    // Act/Assert: A cell in an empty layer (and one outside every array) is rejected.
    Assert.Throws<InvalidOperationException>(() => counts.Remove(new LilPoint(1, 0, 0)));
    Assert.Throws<InvalidOperationException>(() => counts.Remove(new LilPoint(0, 0, 500)));
    Assert.Equal(2, counts.Count);
    Assert.Equal(before, counts.Box);
  }

  [Fact]
  public void Remove_FromEmpty_Throws()
  {
    // Act/Assert: Nothing to remove.
    Assert.Throws<InvalidOperationException>(() => new LayerCounts().Remove(default));
  }

  #endregion

  #region Random sequence

  [Fact]
  public void RandomSequence_BoxAlwaysMatchesBoxFromScratch()
  {
    // Arrange: Seeded generator, counts and the reference multiset of counted cells.
    var random = new SeededRandom(20261130);
    var counts = new LayerCounts();
    var cells = new List<LilPoint>(); // reference multiset; a list so a cell to remove can be picked by index

    for (var step = 0; step < 2000; step++)
    {
      // Act: Add a random cell (55%) or remove a random counted one; an added cell occasionally lies far out.
      if (cells.Count == 0 || random.NextInt(100) < 55)
      {
        var range = random.NextInt(50) == 0 ? 8000 : 40;
        var cell = new LilPoint(random.NextInt(-range, range), random.NextInt(-range, range), random.NextInt(-range / 4, range / 4 + 1));
        counts.Add(cell);
        cells.Add(cell);
      }
      else
      {
        var index = random.NextInt(cells.Count);
        var cell = cells[index];
        cells[index] = cells[^1];
        cells.RemoveAt(cells.Count - 1);
        counts.Remove(cell);
      }

      // Assert: Count and box equal the brute-force values.
      Assert.Equal(cells.Count, counts.Count);
      Assert.Equal(BoxOf(cells), counts.Box);
    }
  }

  #endregion

  #region AddAll

  [Fact]
  public void AddAll_EqualsAddingEachCell()
  {
    // Arrange: Two blocks with negative coordinates, sharing layers on X only, counted apart and one by one.
    var first = Block(new LilPoint(-4, -2, -1), 3).ToList();
    var second = Block(new LilPoint(-3, 5, 2), 4).ToList();
    var target = CountsOf(first);
    var expected = CountsOf(first.Concat(second));

    // Act: Merge the second block's counts.
    target.AddAll(CountsOf(second));

    // Assert: Same count and box as adding every cell.
    Assert.True(expected.Count == target.Count, $"Count {target.Count}, expected {expected.Count}.");
    Assert.True(expected.Box == target.Box, $"Box {target.Box}, expected {expected.Box}.");
  }

  [Fact]
  public void AddAll_ThenRemoveEachCell_EmptiesCounts()
  {
    // Arrange: Counts merged from two sets sharing one cell.
    var first = Block(new LilPoint(0, 0, 0), 2).ToList();
    var second = Block(new LilPoint(1, 1, 1), 2).ToList();
    var counts = CountsOf(first);
    counts.AddAll(CountsOf(second));

    // Act: Remove every cell of both sets, shrinking step by step.
    foreach (var cell in second) counts.Remove(cell);
    var afterSecond = counts.Box;
    foreach (var cell in first) counts.Remove(cell);

    // Assert: The first set's box came back, then nothing is left.
    Assert.True(BoxOf(first) == afterSecond, $"Box after removing the merged cells: {afterSecond}.");
    Assert.True(counts.Count == 0, $"Count {counts.Count} after removing every cell.");
    Assert.Null(counts.Box);
  }

  [Fact]
  public void AddAll_OfEmpty_ChangesNothing()
  {
    // Arrange: A block and empty counts.
    var counts = CountsOf(Block(new LilPoint(2, 2, 2), 2));
    var before = counts.Box;

    // Act: Merge nothing.
    counts.AddAll(new LayerCounts());

    // Assert: Unchanged.
    Assert.True(counts.Count == 8, $"Count {counts.Count}, expected 8.");
    Assert.True(before == counts.Box, $"Box {counts.Box}, expected {before}.");
  }

  [Fact]
  public void AddAll_IntoEmpty_CopiesBox()
  {
    // Arrange: Empty counts and a block.
    var counts = new LayerCounts();
    var source = CountsOf(Block(new LilPoint(-7, 3, -2), 3));

    // Act: Merge the block.
    counts.AddAll(source);

    // Assert: Same box and count as the source.
    Assert.True(source.Count == counts.Count, $"Count {counts.Count}, expected {source.Count}.");
    Assert.True(source.Box == counts.Box, $"Box {counts.Box}, expected {source.Box}.");
  }

  [Fact]
  public void AddAll_ExtendingBothSides_GrowsArrays()
  {
    // Arrange: A small block in the middle, and counts reaching far beyond it on both sides of every axis.
    var counts = CountsOf(Block(new LilPoint(0, 0, 0), 2));
    var wide = CountsOf([new LilPoint(-100, -200, -50), new LilPoint(100, 200, 50)]);

    // Act: Merge the wide counts.
    counts.AddAll(wide);

    // Assert: The box spans both; removing the far cells shrinks it back.
    Assert.True(Box(-100, -200, -50, 100, 200, 50) == counts.Box, $"Box {counts.Box} after merging.");
    counts.Remove(new LilPoint(-100, -200, -50));
    counts.Remove(new LilPoint(100, 200, 50));
    Assert.True(Box(0, 0, 0, 1, 1, 1) == counts.Box, $"Box {counts.Box} after removing the far cells.");
  }

  #endregion

  #region Helpers

  /// <summary>Box from inclusive corners.</summary>
  private static LilBox Box(int x0, int y0, int z0, int x1, int y1, int z1) =>
    new(new LilPoint(x0, y0, z0), new LilPoint(x1 - x0 + 1, y1 - y0 + 1, z1 - z0 + 1));

  /// <summary>Counts holding the given cells.</summary>
  private static LayerCounts CountsOf(IEnumerable<LilPoint> cells)
  {
    var counts = new LayerCounts();
    foreach (var cell in cells) counts.Add(cell);
    return counts;
  }

  /// <summary>Every cell of a cube of the given edge length.</summary>
  private static IEnumerable<LilPoint> Block(LilPoint min, int size)
  {
    for (var z = 0; z < size; z++)
      for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
          yield return new LilPoint(min.X + x, min.Y + y, min.Z + z);
  }

  /// <summary>Tight box of the cells computed from scratch; null when empty.</summary>
  private static LilBox? BoxOf(IReadOnlyCollection<LilPoint> cells)
  {
    if (cells.Count == 0) return null;
    var min = new LilPoint(cells.Min(c => c.X), cells.Min(c => c.Y), cells.Min(c => c.Z));
    var max = new LilPoint(cells.Max(c => c.X), cells.Max(c => c.Y), cells.Max(c => c.Z));
    return new LilBox(min, new LilPoint(max.X - min.X + 1, max.Y - min.Y + 1, max.Z - min.Z + 1));
  }

  #endregion
}
