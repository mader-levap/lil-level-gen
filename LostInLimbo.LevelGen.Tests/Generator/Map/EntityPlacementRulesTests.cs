using System.Numerics;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>
/// Tests of the cells <see cref="EntityPlacementRules"/> judges a drawn box by. The placement rules themselves are tested
/// through the editor (<c>LevelMapEditorDrawnFitTests</c>) and the validator (<c>MapObjectChecksTests</c>).
/// </summary>
public sealed class EntityPlacementRulesTests
{
  /// <summary>Cell (−1, 2, 0): the footprint of the boxes below.</summary>
  private static readonly LilBox Footprint = LilBox.FromCell(new LilPoint(-1, 2, 0));

  [Theory]
  [InlineData(0f, 0f, 0f, -1, 2, 0, 1, 1, 1)]
  [InlineData(-0.2f, 0f, 0f, -2, 2, 0, 2, 1, 1)]
  [InlineData(0.2f, 0f, 0f, -1, 2, 0, 2, 1, 1)]
  [InlineData(0f, -0.2f, 0f, -1, 1, 0, 1, 2, 1)]
  [InlineData(0f, 0.2f, 0f, -1, 2, 0, 1, 2, 1)]
  [InlineData(0f, 0f, -0.2f, -1, 2, -1, 1, 1, 2)]
  [InlineData(0f, 0f, 0.2f, -1, 2, 0, 1, 1, 2)]
  [InlineData(-0.2f, 0.2f, -0.2f, -2, 2, -1, 2, 2, 2)]
  public void DrawnCells_HoldTheFootprintAndWhatTheShiftedBoxReaches(float shiftX, float shiftY, float shiftZ, int minX, int minY, int minZ, int sizeX,
    int sizeY, int sizeZ)
  {
    // Arrange: A box that fills its cell, moved by a shift.
    var shift = new Vector3(shiftX, shiftY, shiftZ);

    // Act: Its drawn cells.
    var cells = EntityPlacementRules.DrawnCells(Footprint, new Vector3(-1f, 2f, 0f) + shift, new Vector3(0f, 3f, 1f) + shift);

    // Assert: The footprint, and the next cell on every side it was moved to.
    Assert.True(cells == new LilBox(new LilPoint(minX, minY, minZ), new LilPoint(sizeX, sizeY, sizeZ)), $"Shift {shift}: {cells}.");
  }

  [Fact]
  public void DrawnCells_OfABoxSmallerThanItsFootprint_AreTheFootprint()
  {
    // Arrange: A footprint of three cells on every axis, and a box within its middle cell.
    var footprint = new LilBox(new LilPoint(0, 0, 0), new LilPoint(3, 3, 3));

    // Act: The drawn cells.
    var cells = EntityPlacementRules.DrawnCells(footprint, new Vector3(1.2f), new Vector3(1.8f));

    // Assert: Never less than the footprint.
    Assert.True(cells == footprint, $"{cells}.");
  }
}
