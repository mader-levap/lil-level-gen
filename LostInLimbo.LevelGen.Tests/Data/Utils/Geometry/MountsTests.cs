using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Utils.Geometry;

/// <summary>Tests <see cref="Mounts"/>.</summary>
public sealed class MountsTests
{
  [Theory]
  [InlineData(EnMount.None, false)]
  [InlineData(EnMount.Floor, false)]
  [InlineData(EnMount.Ceiling, false)]
  [InlineData(EnMount.XMinus, true)]
  [InlineData(EnMount.XPlus, true)]
  [InlineData(EnMount.YMinus, true)]
  [InlineData(EnMount.YPlus, true)]
  public void IsWall_TrueForTheFourWallFaces(EnMount mount, bool expected)
  {
    // Act/Assert: Only X/Y faces are walls.
    Assert.Equal(expected, mount.IsWall());
  }

  [Fact]
  public void IsWall_UndefinedValue_Throws()
  {
    // Act/Assert: Undefined mounts are rejected.
    Assert.Throws<ArgumentOutOfRangeException>(() => ((EnMount)7).IsWall());
  }
}
