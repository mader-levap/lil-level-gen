using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Utils.Geometry;

/// <summary>Tests <see cref="Directions"/>: compass offsets and cardinality of <see cref="EnDir"/>.</summary>
public sealed class DirectionsTests
{
  [Theory]
  [InlineData(EnDir.N, 0, 1, true)]
  [InlineData(EnDir.NE, 1, 1, false)]
  [InlineData(EnDir.E, 1, 0, true)]
  [InlineData(EnDir.SE, 1, -1, false)]
  [InlineData(EnDir.S, 0, -1, true)]
  [InlineData(EnDir.SW, -1, -1, false)]
  [InlineData(EnDir.W, -1, 0, true)]
  [InlineData(EnDir.NW, -1, 1, false)]
  public void GetOffsetAndIsCardinal_FollowCompassMapping(EnDir direction, int x, int y, bool cardinal)
  {
    // Act/Assert: N = +Y, E = +X; diagonals combine them.
    Assert.Equal((x, y), direction.GetOffset());
    Assert.Equal(cardinal, direction.IsCardinal());
  }

  [Fact]
  public void GetOffset_OppositeDirectionsAreNegated()
  {
    // Act/Assert: Directions four steps apart (180 degrees) point opposite ways.
    foreach (var direction in Enum.GetValues<EnDir>())
    {
      var (x, y) = direction.GetOffset();
      var opposite = ((EnDir)(((int)direction + 4) % 8)).GetOffset();
      Assert.Equal((-x, -y), opposite);
    }
  }

  [Fact]
  public void UndefinedValue_Throws()
  {
    // Act/Assert: Undefined directions are rejected.
    Assert.Throws<ArgumentOutOfRangeException>(() => ((EnDir)8).GetOffset());
    Assert.Throws<ArgumentOutOfRangeException>(() => ((EnDir)8).IsCardinal());
  }
}
