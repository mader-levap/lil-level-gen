using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Tests.Theme.Selection;

/// <summary>Tests the weights of an asset's looks and the choice between them.</summary>
public sealed class VariantLooksTests
{
  /// <summary>Degeneration full at 100, preferring worn things four times.</summary>
  private static readonly ThmDegeneration Decay = new()
  {
    FullDegeneration = 100f, Context = new ThmContext { Prefer = new Dictionary<string, float> { ["w.worn"] = 4f, ["c.cheap"] = 9f } },
  };

  /// <summary>A theme path that avoids cheap things, prefers red ones and has a knob value that excludes worn ones.</summary>
  private static readonly ResolvedPath Path = new ThemeResolver(ThmCatalog.CreateUnchecked(new ThmAssets(), Decay,
  [
    new ThmTheme
    {
      Key = "home",
      Context = new ThmContext { Prefer = new Dictionary<string, float> { ["c.cheap"] = 0.05f, ["c.red"] = 3f } },
      Knobs = new Dictionary<string, ThmKnob>
      {
        ["era"] = new() { Default = "new", Values = new Dictionary<string, ThmKnobValue> { ["new"] = new() { Exclude = ["w.worn"] } } },
      },
    },
  ])).Resolve(new ThmPath("home"))!;

  /// <summary>A cheap asset with a red look, a worn one and a rare one.</summary>
  private static readonly ThmAsset Sofa = new()
  {
    Tags = ["c.cheap"],
    Variants = [new ThmVariant { Tags = ["c.red"] }, new ThmVariant { Tags = ["w.worn"] }, new ThmVariant { Weight = 0.5f }],
  };

  [Theory]
  [InlineData(0f, new[] { 100, 300, 100, 50 })]
  [InlineData(50f, new[] { 100, 200, 250, 50 })]
  [InlineData(100f, new[] { 100, 100, 400, 50 })]
  public void Weights_ComeFromEachLooksOwnTagsOnly(float degeneration, int[] expected)
  {
    // Act/Assert: The asset's own tag skews nothing, and the knob value rules out no look.
    Assert.Equal(expected, VariantLooks.Weights(Sofa, Path, Decay, degeneration));
  }

  [Fact]
  public void Weights_WithoutATheme_StillFollowDegeneration()
  {
    // Act/Assert: Only the decay preference is left.
    Assert.Equal([100, 100, 400, 50], VariantLooks.Weights(Sofa, null, Decay, 100f));
  }

  [Theory]
  [InlineData(0, 0)]
  [InlineData(0.2499, 0)]
  [InlineData(0.25, 1)]
  [InlineData(0.7499, 1)]
  [InlineData(0.75, 2)]
  [InlineData(0.9999999999999999, 2)]
  public void Choose_TakesLooksInOrderByWeight(double value, int expected)
  {
    // Act/Assert: The base look has the first quarter, the next look half, the last the rest.
    Assert.Equal(expected, VariantLooks.Choose([100, 200, 100], value));
  }

  [Fact]
  public void Choose_AsTheLastLookGainsWeight_OnlyMovesToLaterLooks()
  {
    // Act/Assert: For many numbers, a growing last weight never moves a choice back.
    for (var step = 0; step < 1000; step++)
    {
      var before = 0;
      foreach (var worn in new[] { 1, 50, 100, 400, 100_000 })
      {
        var look = VariantLooks.Choose([100, 30, worn], step / 1000.0);
        Assert.True(look >= before, $"Number {step / 1000.0}: look {before} became {look} at weight {worn}.");
        before = look;
      }
    }
  }

  [Fact]
  public void Choose_WithInvalidInput_Throws()
  {
    // Act/Assert: No looks, and numbers outside [0, 1).
    Assert.Throws<ArgumentException>("weights", () => VariantLooks.Choose([], 0));
    foreach (var value in new[] { -0.1, 1, double.NaN })
      Assert.Throws<ArgumentOutOfRangeException>("value", () => VariantLooks.Choose([100], value));
  }
}
