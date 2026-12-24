using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Tests.Theme.Selection;

/// <summary>Tests how preferences change weights with degeneration (<see cref="DegenerationCurve"/>, <see cref="SelectionWeights"/>).</summary>
public sealed class SelectionWeightsTests
{
  #region Helpers

  /// <summary>Degeneration starting at 50, full at 150, preferring worn things four times.</summary>
  private static readonly ThmDegeneration Decay = new()
  {
    StartDegeneration = 50f, FullDegeneration = 150f, Context = new ThmContext { Prefer = new Dictionary<string, float> { ["w.worn"] = 4f } },
  };

  /// <summary>The weight of tags at a degeneration.</summary>
  private static int Weigh(float degeneration, string[] tags, Dictionary<string, double>? prefer = null, string[]? areaTags = null, float weight = 1f) =>
    SelectionWeights.Of(weight, SelectionWeights.SortTags(tags), prefer, areaTags ?? [], Decay, DegenerationCurve.Progress(Decay, degeneration));

  #endregion

  #region Curve

  [Theory]
  [InlineData(0f, 0)]
  [InlineData(50f, 0)]
  [InlineData(75f, 0.25)]
  [InlineData(100f, 0.5)]
  [InlineData(150f, 1)]
  [InlineData(1000f, 1)]
  public void Progress_IsLinearBetweenStartAndFull(float degeneration, double expected)
  {
    // Act/Assert: Nothing up to the start, all from the full degeneration on.
    Assert.Equal(expected, DegenerationCurve.Progress(Decay, degeneration));
  }

  [Theory]
  [InlineData(-1f)]
  [InlineData(float.NaN)]
  [InlineData(float.PositiveInfinity)]
  public void Progress_OfInvalidDegeneration_Throws(float degeneration)
  {
    // Act/Assert: It must be finite and at least 0.
    Assert.Throws<ArgumentOutOfRangeException>("degeneration", () => DegenerationCurve.Progress(Decay, degeneration));
  }

  [Theory]
  [InlineData(0.1)]
  [InlineData(3.7)]
  [InlineData(1e30)]
  public void FadeAndRamp_AreExactAtBothEnds(double factor)
  {
    // Act/Assert: No rounding left at the ends, whatever the factor.
    Assert.Equal(factor, DegenerationCurve.Fade(factor, 0));
    Assert.Equal(1, DegenerationCurve.Fade(factor, 1));
    Assert.Equal(1, DegenerationCurve.Ramp(factor, 0));
    Assert.Equal(factor, DegenerationCurve.Ramp(factor, 1));
  }

  #endregion

  #region Weights

  [Theory]
  [InlineData(0f, 300)]
  [InlineData(50f, 300)]
  [InlineData(100f, 200)]
  [InlineData(150f, 100)]
  [InlineData(900f, 100)]
  public void Of_ThemePreference_FadesToNothing(float degeneration, int expected)
  {
    // Act/Assert: A factor of 3 is whole up to the start, halfway 2, then 1; never inverted.
    Assert.Equal(expected, Weigh(degeneration, ["c.nice"], new Dictionary<string, double> { ["c.nice"] = 3 }));
  }

  [Theory]
  [InlineData(0f, 100)]
  [InlineData(50f, 100)]
  [InlineData(100f, 250)]
  [InlineData(150f, 400)]
  [InlineData(900f, 400)]
  public void Of_DecayPreference_GrowsToItsWholeFactor(float degeneration, int expected)
  {
    // Act/Assert: A factor of 4 does nothing up to the start, is halfway 2.5, then 4.
    Assert.Equal(expected, Weigh(degeneration, ["w.worn"]));
  }

  [Fact]
  public void Of_MultipliesTheFactorsOfOneTagBeforeFading()
  {
    // Act: Halfway, a tag the theme prefers 3 times and the area has too.
    var weight = Weigh(100f, ["f.kitchen"], new Dictionary<string, double> { ["f.kitchen"] = 3 }, ["f.kitchen"]);

    // Assert: 3 × 2 = 6 fades to 3.5; faded apart they would give 2 × 1.5 = 3.
    Assert.Equal(350, weight);
  }

  [Theory]
  [InlineData("f.kitchen", 200)]
  [InlineData("m.wine", 200)]
  [InlineData("s.unit", 100)]
  [InlineData("c.cheap", 100)]
  public void Of_AreaTag_CountsOnlyWhatTheAreaIsFor(string tag, int expected)
  {
    // Act/Assert: Shared function and variety tags double the weight, others don't.
    Assert.Equal(expected, Weigh(0f, [tag], areaTags: [tag, "f.other"]));
  }

  [Fact]
  public void Of_RepeatedTag_CountsOnce()
  {
    // Act/Assert: A tag listed twice, in any order, weighs like one listed once.
    var prefer = new Dictionary<string, double> { ["c.a"] = 3, ["c.b"] = 0.7 };
    Assert.Equal(Weigh(0f, ["c.a", "c.b"], prefer), Weigh(0f, ["c.b", "c.a", "c.a"], prefer));
  }

  [Theory]
  [InlineData(0.004f, 1)] // 0.4 would round to 0
  [InlineData(0.025f, 3)] // 2.5 rounds away from zero
  [InlineData(1f, 100)]
  [InlineData(1e30f, SelectionWeights.MaxWeight)]
  public void Of_RoundsWithinItsLimits(float weight, int expected)
  {
    // Act/Assert: No tags, only the base weight.
    Assert.Equal(expected, Weigh(0f, [], weight: weight));
  }

  [Fact]
  public void Of_WithFactorsPastTheRangeOfADouble_StopsAtTheLimit()
  {
    // Act: Stacked factors whose product is infinite.
    var prefer = new Dictionary<string, double> { ["c.a"] = 1e200, ["c.b"] = 1e200 };
    var weight = Weigh(0f, ["c.a", "c.b"], prefer);

    // Assert: The highest weight, not an overflowed one.
    Assert.Equal(SelectionWeights.MaxWeight, weight);
  }

  #endregion

  [Theory]
  [InlineData(1, 100)]
  [InlineData(0.125, 13)]
  [InlineData(1e-9, 1)]
  [InlineData(1e30, SelectionWeights.MaxWeight)]
  public void Scale_RoundsAndHoldsInRange(double weight, int expected)
  {
    // Act/Assert: Hundredths, half away from zero, never 0 and never above the maximum.
    Assert.Equal(expected, SelectionWeights.Scale(weight));
  }
}
