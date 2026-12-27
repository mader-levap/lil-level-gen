using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Framework;

/// <summary>Tests <see cref="RoomTuning"/>.</summary>
public sealed class RoomTuningTests
{
  /// <summary>Highest chance of anything that doesn't always come.</summary>
  private const float MostOfARange = 0.95f;

  [Theory]
  [InlineData(1, 0f)]
  [InlineData(6, 0f)] // the usual size
  [InlineData(9, 1 / 3f)]
  [InlineData(12, 2 / 3f)]
  [InlineData(15, 1f)] // 2.5 times the usual size
  [InlineData(29, 1f)]
  public void SpaciousnessOf_GrowsWithTheFloor(int floorCells, float expected)
  {
    // Act/Assert: From the usual floor to 2.5 times that; nothing without a usual size.
    Assert.Equal(expected, RoomTuning.Default.SpaciousnessOf(floorCells, new LilPoint(2, 3, 3)), 5);
    Assert.Equal(0f, RoomTuning.Default.SpaciousnessOf(floorCells, null));
  }

  [Fact]
  public void DefaultRanges_Grow_AndNeverReachCertainty()
  {
    // Arrange: Every range there is.
    var ranges = typeof(RoomTuning).GetProperties().Where(property => property.PropertyType == typeof(ChanceRange))
      .Select(property => (property.Name, Range: (ChanceRange)property.GetValue(RoomTuning.Default)!)).ToList();

    // Assert: More frequent in spacious rooms, but never sure.
    Assert.True(ranges.Count >= 7, $"{ranges.Count} ranges.");
    Assert.All(ranges, range => Assert.True(range.Range.High > range.Range.Low && range.Range.High <= MostOfARange, $"{range.Name}: {range.Range}."));
  }
}
