using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Utils.Geometry;

/// <summary>
/// Pins the numeric values of the geometry enums stored in map data. The binary world format
/// stores them as bytes, so a changed value would silently corrupt saved worlds.
/// </summary>
public sealed class GeometryEnumValuesTests
{
  [Fact]
  public void EnFaceSide_HasPinnedValues()
  {
    // Act/Assert: Every member keeps its stored value.
    Assert.Equal(0, (int)EnFaceSide.A);
    Assert.Equal(1, (int)EnFaceSide.B);
    Assert.Equal(2, Enum.GetValues<EnFaceSide>().Length);
  }

  [Fact]
  public void EnQuarterTurn_HasPinnedValues()
  {
    // Act/Assert: Every member keeps its stored value.
    Assert.Equal(0, (int)EnQuarterTurn.R0);
    Assert.Equal(1, (int)EnQuarterTurn.R90);
    Assert.Equal(2, (int)EnQuarterTurn.R180);
    Assert.Equal(3, (int)EnQuarterTurn.R270);
    Assert.Equal(4, Enum.GetValues<EnQuarterTurn>().Length);
  }

  [Fact]
  public void EnMount_HasPinnedValues()
  {
    // Act/Assert: Every member keeps its stored value; None is 0 (zero means "none").
    Assert.Equal(0, (int)EnMount.None);
    Assert.Equal(1, (int)EnMount.Floor);
    Assert.Equal(2, (int)EnMount.Ceiling);
    Assert.Equal(3, (int)EnMount.XMinus);
    Assert.Equal(4, (int)EnMount.XPlus);
    Assert.Equal(5, (int)EnMount.YMinus);
    Assert.Equal(6, (int)EnMount.YPlus);
    Assert.Equal(7, Enum.GetValues<EnMount>().Length);
  }
}
