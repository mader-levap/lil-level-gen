using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Utils.Geometry;

/// <summary>
/// Tests <see cref="LilBox"/>: derived values, half-open containment, intersection, checks and cell enumeration.
/// </summary>
public sealed class LilBoxTests
{
  /// <summary>Short name of the coordinate limit.</summary>
  private const int M = CoordinateLimits.MaxCoordinate;

  #region Derived values

  [Fact]
  public void Max_And_Volume_FollowMinAndSize()
  {
    // Arrange: Box at negative coordinates.
    var box = new LilBox(new LilPoint(-2, -3, -4), new LilPoint(2, 3, 5));

    // Act/Assert: Exclusive max and cell count.
    Assert.Equal(new LilPoint(0, 0, 1), box.Max);
    Assert.Equal(30L, box.Volume);
  }

  [Fact]
  public void Volume_WithHugeSizes_DoesNotOverflow()
  {
    // Arrange: Sizes whose product exceeds int.
    var box = new LilBox(default, new LilPoint(100_000, 100_000, 2));

    // Act/Assert: Computed in long.
    Assert.Equal(20_000_000_000L, box.Volume);
  }

  [Fact]
  public void FromCell_IsUnitBoxAtCell()
  {
    // Act: Box of one negative cell.
    var box = LilBox.FromCell(new LilPoint(-1, 2, -3));

    // Assert: Size 1 everywhere, containing only that cell.
    Assert.Equal(new LilBox(new LilPoint(-1, 2, -3), new LilPoint(1, 1, 1)), box);
    Assert.Equal(1L, box.Volume);
  }

  #endregion

  #region Containment and intersection

  [Theory]
  [InlineData(-17, false)]
  [InlineData(-16, true)]
  [InlineData(-1, true)]
  [InlineData(0, false)]
  public void Contains_Point_IsHalfOpenWithNegativeCoordinates(int x, bool expected)
  {
    // Arrange: Box covering X in [-16, 0).
    var box = new LilBox(new LilPoint(-16, 0, 0), new LilPoint(16, 1, 1));

    // Act/Assert: Min is inside, Max is outside.
    Assert.Equal(expected, box.Contains(new LilPoint(x, 0, 0)));
  }

  [Fact]
  public void Contains_Point_ChecksEveryAxis()
  {
    // Arrange: A 2x2x2 box at the origin.
    var box = new LilBox(default, new LilPoint(2, 2, 2));

    // Act/Assert: Outside on any single axis means outside.
    Assert.True(box.Contains(new LilPoint(1, 1, 1)), "Inner cell should be contained.");
    Assert.False(box.Contains(new LilPoint(2, 1, 1)), "Cell at max X should be outside.");
    Assert.False(box.Contains(new LilPoint(1, 2, 1)), "Cell at max Y should be outside.");
    Assert.False(box.Contains(new LilPoint(1, 1, 2)), "Cell at max Z should be outside.");
    Assert.False(box.Contains(new LilPoint(1, 1, -1)), "Cell below min Z should be outside.");
  }

  [Fact]
  public void Contains_Box_RequiresWholeBoxInside()
  {
    // Arrange: Outer box and candidates.
    var outer = new LilBox(new LilPoint(-4, -4, -4), new LilPoint(8, 8, 8));
    var inner = new LilBox(new LilPoint(-4, 0, 0), new LilPoint(8, 4, 4));
    var crossing = new LilBox(new LilPoint(0, 0, 0), new LilPoint(5, 1, 1));

    // Act/Assert: Itself and inner boxes are contained; a box crossing the max edge is not.
    Assert.True(outer.Contains(outer), "A box should contain itself.");
    Assert.True(outer.Contains(inner), $"{outer} should contain {inner}.");
    Assert.False(outer.Contains(crossing), $"{outer} should not contain {crossing}, which crosses its max edge.");
    Assert.False(inner.Contains(outer), $"{inner} should not contain the larger {outer}.");
  }

  [Fact]
  public void Intersects_OverlappingBoxes_IsTrueAndSymmetric()
  {
    // Arrange: Two boxes sharing one cell at (-1, -1, -1).
    var a = new LilBox(new LilPoint(-3, -3, -3), new LilPoint(3, 3, 3));
    var b = new LilBox(new LilPoint(-1, -1, -1), new LilPoint(3, 3, 3));

    // Act/Assert: Both directions agree.
    Assert.True(a.Intersects(b), $"{a} should intersect {b}.");
    Assert.True(b.Intersects(a), $"{b} should intersect {a}.");
  }

  [Theory]
  [InlineData(2, 0, 0)]
  [InlineData(0, 2, 0)]
  [InlineData(0, 0, 2)]
  public void Intersects_TouchingBoxes_IsFalse(int x, int y, int z)
  {
    // Arrange: Second box starting exactly at the first box's max on one axis.
    var a = new LilBox(default, new LilPoint(2, 2, 2));
    var b = new LilBox(new LilPoint(x, y, z), new LilPoint(2, 2, 2));

    // Act/Assert: Sharing a boundary is not sharing a cell.
    Assert.False(a.Intersects(b), $"{a} and {b} only share a boundary.");
    Assert.False(b.Intersects(a), $"{b} and {a} only share a boundary.");
  }

  #endregion

  #region Checks

  [Theory]
  [InlineData(1, 1, 1, true)]
  [InlineData(0, 1, 1, false)]
  [InlineData(1, 0, 1, false)]
  [InlineData(1, 1, 0, false)]
  [InlineData(1, 1, -1, false)]
  public void IsValid_RequiresPositiveSizes(int x, int y, int z, bool expected)
  {
    // Act/Assert: Any non-positive size component makes the box invalid.
    Assert.Equal(expected, new LilBox(default, new LilPoint(x, y, z)).IsValid);
  }

  [Fact]
  public void IsValid_Default_IsFalse()
  {
    // Act/Assert: default(LilBox) has size zero.
    Assert.False(default(LilBox).IsValid, "Default box should be invalid.");
    Assert.False(default(LilBox).IsWithinLimits, "Default box should be out of limits.");
  }

  [Fact]
  public void IsWithinLimits_AtExactEdges_IsTrue()
  {
    // Arrange: Box spanning the whole valid range.
    var box = new LilBox(new LilPoint(-M, -M, -M), new LilPoint(2 * M, 2 * M, 2 * M));

    // Act/Assert: Min = -M and Max = M are allowed.
    Assert.True(box.IsWithinLimits, $"{box} spans exactly the valid range.");
  }

  [Theory]
  [InlineData(-M - 1, 1)]
  [InlineData(M - 1, 2)]
  [InlineData(M, 1)]
  public void IsWithinLimits_PastAnEdge_IsFalse(int min, int size)
  {
    // Act/Assert: Each axis is checked separately.
    Assert.False(new LilBox(new LilPoint(min, 0, 0), new LilPoint(size, 1, 1)).IsWithinLimits, $"X min {min} with size {size} should be out of limits.");
    Assert.False(new LilBox(new LilPoint(0, min, 0), new LilPoint(1, size, 1)).IsWithinLimits, $"Y min {min} with size {size} should be out of limits.");
    Assert.False(new LilBox(new LilPoint(0, 0, min), new LilPoint(1, 1, size)).IsWithinLimits, $"Z min {min} with size {size} should be out of limits.");
  }

  [Fact]
  public void IsWithinLimits_WithHugeValues_IsFalseWithoutOverflow()
  {
    // Arrange: Values whose int sum would wrap around to a small number.
    var box = new LilBox(new LilPoint(int.MaxValue, 0, 0), new LilPoint(int.MaxValue, 1, 1));

    // Act/Assert: Rejected rather than wrapped into range.
    Assert.False(box.IsWithinLimits, "Overflowing max should be out of limits, not wrapped.");
  }

  #endregion

  /// <summary>Enumeration of a box's cells.</summary>
  public sealed class CellsTests
  {
    [Fact]
    public void Cells_VisitsZYXOrder()
    {
      // Arrange: A 2×2×2 box away from the origin.
      var box = new LilBox(new LilPoint(1, 2, 3), new LilPoint(2, 2, 2));

      // Act: Enumerate its cells.
      var cells = box.Cells().ToArray();

      // Assert: X changes fastest, Z slowest.
      LilPoint[] expected =
      [
        new(1, 2, 3), new(2, 2, 3), new(1, 3, 3), new(2, 3, 3),
        new(1, 2, 4), new(2, 2, 4), new(1, 3, 4), new(2, 3, 4),
      ];
      Assert.Equal(expected, cells);
    }

    [Fact]
    public void Cells_CountEqualsVolume_AllContained()
    {
      // Arrange: A box with unequal sizes, including a negative minimum.
      var box = new LilBox(new LilPoint(-1, 0, 5), new LilPoint(3, 1, 2));

      // Act: Enumerate its cells.
      var cells = box.Cells().ToArray();

      // Assert: One distinct cell per unit of volume, all inside the box.
      Assert.Equal(box.Volume, cells.Length);
      Assert.Equal(cells.Length, cells.Distinct().Count());
      Assert.All(cells, cell => Assert.True(box.Contains(cell), $"Cell {cell} lies outside {box}."));
    }

    [Fact]
    public void Cells_SingleCell_IsThatCell()
    {
      // Act/Assert: A one-cell box yields only its cell.
      var cell = new LilPoint(4, -2, 7);
      Assert.Equal([cell], LilBox.FromCell(cell).Cells());
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(1, 1, 0)]
    [InlineData(2, -1, 2)]
    public void Cells_InvalidBox_YieldsNothing(int sizeX, int sizeY, int sizeZ)
    {
      // Act/Assert: A box with a non-positive size has no cells.
      Assert.Empty(new LilBox(new LilPoint(0, 0, 0), new LilPoint(sizeX, sizeY, sizeZ)).Cells());
    }
  }
}
