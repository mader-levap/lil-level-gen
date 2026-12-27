using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Framework;

/// <summary>Tests <see cref="MapBuilderTuning"/>.</summary>
public sealed class MapBuilderTuningTests
{
  [Theory]
  [InlineData(0, 0)]
  [InlineData(1, 1)] // rounded up
  [InlineData(11, 2)]
  [InlineData(12, 3)]
  [InlineData(1100, 200)]
  public void StepsFor_IsTwoPerElevenSquareMeters_RoundedUp(int floorCells, int expected)
  {
    // Act/Assert: The values used for real levels.
    Assert.Equal(expected, MapBuilderTuning.Default.StepsFor(floorCells));
  }

  [Fact]
  public void StepsFor_FollowsTheRecord_AndRefusesNegativeFloor()
  {
    // Act/Assert: One step per two square meters; no negative floor.
    var tuning = new MapBuilderTuning { SquareMetersPerStep = 2f };
    Assert.Equal(6, tuning.StepsFor(12));
    Assert.Throws<ArgumentOutOfRangeException>(() => tuning.StepsFor(-1));
  }
}
