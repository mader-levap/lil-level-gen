using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Structure;

/// <summary>Tests <see cref="FacadeBays"/>: how a wall is divided, and which cells a window takes.</summary>
public sealed class FacadeBaysTests
{
  /// <summary>Seeds of tests that draw.</summary>
  private const int Seeds = 60;

  /// <summary>A facade on the plane X = 0 that looks to −X, from U = 10 and V = 3 on, so no coordinate is 0 by chance.</summary>
  private static LilFacade Facade(int height, params int[] bays) => new()
  {
    Rect = new LilFaceRect(EnDimension.X, 0, 10, 3, bays.Sum(), height), Front = EnFaceSide.A, Bays = [.. bays],
  };

  /// <summary>Cells behind that facade.</summary>
  private static CellMask Cells(params (int U, int V)[] cells)
  {
    var mask = new CellMask(new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 30, 30)));
    foreach (var (u, v) in cells) mask.Add(new LilPoint(0, u, v));
    return mask;
  }

  /// <summary>Cells of a rectangle.</summary>
  private static IEnumerable<(int U, int V)> Rect(int minU, int sizeU, int minV, int sizeV) =>
    from u in Enumerable.Range(minU, sizeU) from v in Enumerable.Range(minV, sizeV) select (u, v);

  #region Pattern

  [Fact]
  public void Pattern_AddsUpToAnyLength()
  {
    for (var length = 2; length <= 60; length++)
    {
      // Act: Divide the wall with many seeds.
      var patterns = Enumerable.Range(0, Seeds).Select(seed => FacadeBays.Pattern(length, new SeededRandom(seed))).ToList();

      // Assert: Bays are 2 or 3 wide and fill the wall; both widths occur wherever they can.
      Assert.All(patterns, bays => Assert.True(bays.Sum() == length && bays.All(bay => bay is 2 or 3), $"{length}: {string.Join(" ", bays)}"));
      int[] expected = length switch { 2 or 4 => [2], 3 => [3], _ => [2, 3] };
      Assert.Equal(expected, patterns.SelectMany(bays => bays).Distinct().Order());
    }
  }

  [Fact]
  public void Pattern_DrawsEveryOrder_AndIsTheSameForASeed()
  {
    // Act: Divide a wall of 7 cells with many seeds, twice.
    string Text(int seed) => string.Join(" ", FacadeBays.Pattern(7, new SeededRandom(seed)));
    var patterns = Enumerable.Range(0, Seeds).Select(Text).ToList();

    // Assert: Each of the three orders comes up, and each seed always gives the same.
    Assert.Equal(["2 2 3", "2 3 2", "3 2 2"], patterns.Distinct().Order(StringComparer.Ordinal));
    Assert.Equal(patterns, Enumerable.Range(0, Seeds).Select(Text));
  }

  [Fact]
  public void Pattern_OfAWallTooShort_IsEmpty_AndOfNoWall_Throws()
  {
    // Act/Assert: No bay fits one cell; there is no wall of 0 cells.
    Assert.Empty(FacadeBays.Pattern(1, new SeededRandom(1)));
    Assert.Throws<ArgumentOutOfRangeException>("length", () => FacadeBays.Pattern(0, new SeededRandom(1)));
  }

  #endregion

  #region Bays of an area

  [Fact]
  public void InFrontOf_GivesTheBaysWithTheAreaBehind()
  {
    // Arrange: Bays from 10, 12, 15 and 17 on; the area lies behind 13 to 15, one column of it starting a row higher.
    var facade = Facade(6, 2, 3, 2, 2);
    var cells = Cells([.. Rect(13, 1, 4, 2), .. Rect(14, 2, 3, 3)]);

    // Act: Ask for its bays.
    var bays = FacadeBays.InFrontOf(facade, cells);

    // Assert: The second and the third, with the rows of each column.
    Assert.Equal([12, 15], bays.Select(bay => bay.MinU));
    Assert.Equal([0, 2, 3], bays[0].Columns.Select(column => column.Height));
    Assert.Equal([4, 3], bays[0].Columns.Skip(1).Select(column => column.Floor));
    Assert.Equal([3, 0], bays[1].Columns.Select(column => column.Height));
  }

  [Fact]
  public void InFrontOf_StaysWithinTheFacade_AndStopsAtAGap()
  {
    // Arrange: An area from below the facade to above it, and one with a gap; the facade has rows 3 to 5.
    var facade = Facade(3, 2);
    int[] HeightsOf(params (int, int)[] cells) =>
      FacadeBays.InFrontOf(facade, Cells(cells)).SelectMany(bay => bay.Columns).Select(column => column.Height).ToArray();

    // Act/Assert: Only the facade's rows count, and only up to the gap.
    Assert.Equal([3, 3], HeightsOf([.. Rect(10, 2, 0, 12)]));
    Assert.Equal([1, 1], HeightsOf([.. Rect(10, 2, 3, 1), .. Rect(10, 2, 5, 1)]));
  }

  [Fact]
  public void InFrontOf_WithoutBaysOrArea_IsEmpty()
  {
    // Act/Assert: A blank wall, and an area on the outer side of the facade.
    Assert.Empty(FacadeBays.InFrontOf(new LilFacade { Rect = new LilFaceRect(EnDimension.X, 0, 10, 3, 4, 3), Front = EnFaceSide.A },
      Cells([.. Rect(10, 4, 3, 3)])));
    Assert.Empty(FacadeBays.InFrontOf(new LilFacade { Rect = new LilFaceRect(EnDimension.X, 0, 10, 3, 4, 3), Front = EnFaceSide.B, Bays = [2, 2] },
      Cells([.. Rect(10, 4, 3, 3)])));
  }

  #endregion

  #region Windows

  [Theory]
  [InlineData(2, "Large", "10+2 4+2")]
  [InlineData(3, "Large", "10+3 4+2")]
  [InlineData(2, "Row", "10+1 4+2|11+1 4+2")]
  [InlineData(3, "Row", "10+1 4+2|11+1 4+2|12+1 4+2")]
  [InlineData(2, "Narrow", "10+2 4+2")]
  [InlineData(3, "Narrow", "11+1 4+2")]
  [InlineData(2, "Small", "10+2 5+1")]
  [InlineData(3, "Small", "11+1 5+1")]
  [InlineData(2, "High", "10+2 5+1")]
  [InlineData(3, "High", "10+3 5+1")]
  public void Window_TakesTheMiddleOfItsBay(int width, string shape, string expected)
  {
    // Arrange: A room of three rows behind the whole bay.
    var bay = Assert.Single(FacadeBays.InFrontOf(Facade(3, width), Cells([.. Rect(10, width, 3, 3)])));

    // Act: Place the window.
    var rects = FacadeBays.Window(bay, Enum.Parse<EnWindowShape>(shape));

    // Assert: The same free space on both sides.
    Assert.All(rects, rect => Assert.Equal((EnDimension.X, 0), (rect.Axis, rect.Plane)));
    Assert.Equal(expected, string.Join("|", rects.Select(rect => $"{rect.MinU}+{rect.SizeU} {rect.MinV}+{rect.SizeV}")));
  }

  [Theory]
  [InlineData(1, null, 3)]
  [InlineData(2, 3, 4)]
  [InlineData(3, 4, 5)]
  [InlineData(8, 4, 5)]
  public void Window_InALowRoom_StartsLower(int height, int? narrowRow, int highRow)
  {
    // Arrange: A room of a height, in a facade that goes on above it.
    var bay = Assert.Single(FacadeBays.InFrontOf(Facade(10, 3), Cells([.. Rect(10, 3, 3, height)])));

    // Act/Assert: Its first row, none when it needs more rows than there are.
    Assert.Equal(narrowRow, FacadeBays.Window(bay, EnWindowShape.Narrow).Select(rect => (int?)rect.MinV).SingleOrDefault());
    foreach (var shape in new[] { EnWindowShape.Small, EnWindowShape.High }) Assert.Equal(highRow, FacadeBays.Window(bay, shape).Single().MinV);
  }

  [Fact]
  public void Window_InACutOffBay_NeedsOnlyItsOwnCells()
  {
    // Arrange: A partition cuts off the last column of a bay of 3 and of a bay of 2.
    var bays = FacadeBays.InFrontOf(Facade(3, 3), Cells([.. Rect(10, 2, 3, 3)]))
      .Concat(FacadeBays.InFrontOf(Facade(3, 2), Cells([.. Rect(10, 1, 3, 3)]))).ToList();

    // Act/Assert: The middle cell of the wide one is still there; nothing fits the other.
    Assert.Equal(11, Assert.Single(FacadeBays.Window(bays[0], EnWindowShape.Narrow)).MinU);
    foreach (var shape in new[] { EnWindowShape.Large, EnWindowShape.Row, EnWindowShape.High }) Assert.Empty(FacadeBays.Window(bays[0], shape));
    foreach (var shape in Enum.GetValues<EnWindowShape>()) Assert.Empty(FacadeBays.Window(bays[1], shape));
  }

  [Fact]
  public void Window_OverFloorsOfDifferentHeights_DoesNotFit()
  {
    // Arrange: A step in the floor, right in the middle of a bay of 2; both sides are high enough.
    var bay = Assert.Single(FacadeBays.InFrontOf(Facade(6, 2), Cells([.. Rect(10, 1, 3, 5), .. Rect(11, 1, 4, 4)])));

    // Act/Assert: No window stands over it.
    Assert.Empty(FacadeBays.Window(bay, EnWindowShape.Narrow));
  }

  #endregion
}
