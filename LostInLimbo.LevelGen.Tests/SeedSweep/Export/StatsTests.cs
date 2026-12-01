using LostInLimbo.LevelGen.SeedSweep.Export;

namespace LostInLimbo.LevelGen.Tests.SeedSweep.Export;

/// <summary>Tests <see cref="Stats"/>: nearest-rank percentiles on sorted lists and zero-safe ratios.</summary>
public sealed class StatsTests
{
  /// <summary>Percentiles and medians.</summary>
  public sealed class PercentileTests
  {
    [Fact]
    public void Median_OddCount_ReturnsMiddle()
    {
      // Act/Assert: The middle of three.
      Assert.Equal(2.0, Stats.Median([1.0, 2.0, 9.0]));
    }

    [Fact]
    public void Median_EvenCount_ReturnsUpperMiddle()
    {
      // Act/Assert: Index count / 2, the upper of the two middles; no averaging.
      Assert.Equal(3.0, Stats.Median([1.0, 2.0, 3.0, 4.0]));
    }

    [Fact]
    public void Percentile_Bounds_StayInsideTheList()
    {
      // Arrange: 0..99.
      var values = Enumerable.Range(0, 100).Select(i => (double)i).ToList();

      // Act/Assert: Fraction 0 is the minimum; 0.99 of 100 is index 99, the last element.
      Assert.Equal(0.0, Stats.Percentile(values, 0));
      Assert.Equal(99.0, Stats.Percentile(values, 0.99));
      Assert.Equal(7.0, Stats.Percentile([7.0], 0.99));
    }

    [Fact]
    public void Percentile_EmptyList_ThrowsArgumentException()
    {
      // Act/Assert: No value to pick.
      Assert.Throws<ArgumentException>("sorted", () => Stats.Percentile([], 0.5));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.0)]
    [InlineData(double.NaN)]
    public void Percentile_FractionOutsideRange_ThrowsArgumentOutOfRangeException(double fraction)
    {
      // Act/Assert: Only [0, 1) maps to an index inside the list.
      Assert.Throws<ArgumentOutOfRangeException>("fraction", () => Stats.Percentile([1.0, 2.0], fraction));
    }
  }

  /// <summary>Ratios of totals.</summary>
  public sealed class RatioTests
  {
    [Fact]
    public void Ratio_NonZeroDenominator_Divides()
    {
      // Act/Assert: Plain division.
      Assert.Equal(0.75, Stats.Ratio(3, 4));
    }

    [Fact]
    public void Ratio_ZeroDenominator_CountsAsOne()
    {
      // Act/Assert: Nothing requested gives 0 (or the numerator), never NaN or infinity.
      Assert.Equal(0.0, Stats.Ratio(0, 0));
      Assert.Equal(2.0, Stats.Ratio(2, 0));
    }
  }
}
