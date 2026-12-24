using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>
/// Pins the numeric values of the grid enums. They are stored in map data (one byte each), so a
/// changed value would silently corrupt saved worlds.
/// </summary>
public sealed class GridEnumValuesTests
{
  [Fact]
  public void EnCellFill_HasPinnedValues()
  {
    // Act/Assert: Every member keeps its stored value; Empty is 0.
    Assert.Equal(0, (int)EnCellFill.Empty);
    Assert.Equal(1, (int)EnCellFill.Solid);
    Assert.Equal(2, (int)EnCellFill.Feature);
    Assert.Equal(3, Enum.GetValues<EnCellFill>().Length);
  }

  [Fact]
  public void EnCellShape_HasPinnedValues()
  {
    // Act/Assert: Only Full, at 0.
    Assert.Equal(0, (int)EnCellShape.Full);
    Assert.Single(Enum.GetValues<EnCellShape>());
  }
}
