using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Framework;

/// <summary>Tests <see cref="ChanceRange"/>.</summary>
public sealed class ChanceRangeTests
{
  [Theory]
  [InlineData(-1f, 0.2f)]
  [InlineData(0f, 0.2f)]
  [InlineData(0.25f, 0.3f)]
  [InlineData(0.5f, 0.4f)]
  [InlineData(1f, 0.6f)]
  [InlineData(2f, 0.6f)]
  public void At_GrowsEvenlyBetweenTheEnds(float spaciousness, float expected)
  {
    // Act/Assert: Between the ends evenly, and never past them.
    Assert.Equal(expected, new ChanceRange(0.2f, 0.6f).At(spaciousness), 5);
  }

  [Fact]
  public void Always_IsTheSameEverywhere()
  {
    // Act: A chance that doesn't depend on the room; above 1 is allowed.
    var range = ChanceRange.Always(100f);

    // Assert: One value.
    Assert.Equal((100f, 100f), (range.At(0), range.At(1)));
  }

  [Theory]
  [InlineData(-0.1f, 0.5f)]
  [InlineData(0.5f, 0.4f)]
  [InlineData(float.NaN, 0.5f)]
  [InlineData(0.5f, float.NaN)]
  [InlineData(0.5f, float.PositiveInfinity)]
  public void InvalidChances_Throw(float low, float high)
  {
    // Act/Assert: Refused.
    Assert.Throws<ArgumentOutOfRangeException>(() => new ChanceRange(low, high));
  }
}
