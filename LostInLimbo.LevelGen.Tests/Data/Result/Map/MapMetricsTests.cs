using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>Tests of <see cref="MapMetrics"/>.</summary>
public sealed class MapMetricsTests
{
  [Theory]
  [InlineData(3f, 17)]
  [InlineData(4f, 23)]
  [InlineData(1.8f, 10)] // an exact multiple doesn't round up
  [InlineData(0.05f, 1)]
  [InlineData(0.00001f, 1)] // within the slack of no riser at all
  public void Risers_OfARise_IsCeilOfRiseOverMaxRiser(float rise, int expected)
  {
    // Act: The count.
    var risers = MapMetrics.Risers(rise);

    // Assert: As expected.
    Assert.True(risers == expected, $"Rise {rise} m: expected {expected} risers, got {risers}.");
  }

  [Theory]
  [InlineData(0f)]
  [InlineData(-1f)]
  [InlineData(float.NaN)]
  [InlineData(float.PositiveInfinity)]
  public void Risers_OfABadRise_Throws(float rise)
  {
    // Act/Assert: Refused.
    Assert.Throws<ArgumentOutOfRangeException>("rise", () => MapMetrics.Risers(rise));
  }
}
