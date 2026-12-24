using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Prop.Data;
using LostInLimbo.LevelGen.Internal.Prop.Resolvers;

namespace LostInLimbo.LevelGen.Tests.Prop.Resolvers;

/// <summary>
/// Tests style configuration resolution: which themes are drawn, and the values of their knobs. Validity over many inputs is in
/// <see cref="ResolverContractTests"/>.
/// </summary>
public sealed class StyleResolverTests
{
  #region Helpers

  /// <summary>Number of seeds for tests of chances.</summary>
  private const int Draws = 4000;

  /// <summary>Allowed difference of a share from its expected value; about four standard deviations.</summary>
  private const double Tolerance = 0.03;

  /// <summary>A catalog of themes with nothing but keys, weights and knobs.</summary>
  private static ThmCatalog Catalog(params ThmTheme[] themes) => ThmCatalog.CreateUnchecked(new ThmAssets(), new ThmDegeneration(), themes);

  /// <summary>A theme of a weight.</summary>
  private static ThmTheme Theme(string key, float weight = 1f) => new() { Key = key, Weight = weight };

  /// <summary>A knob with weighted values; the first is the default.</summary>
  private static ThmKnob Knob(params (string Key, float Weight)[] values) => new()
  {
    Default = values[0].Key, Values = values.ToDictionary(value => value.Key, value => new ThmKnobValue { Weight = value.Weight }),
  };

  /// <summary>Resolve the style for a seed.</summary>
  private static CnfStyle Resolve(ThmCatalog catalog, long seed, bool manyThemes = false, int groupCount = 1) =>
    new StyleResolver(PropMain.Default with { ManyThemes = manyThemes }, PropData.Default with { Seed = seed }, catalog, groupCount).Execute();

  /// <summary>Theme keys of a style.</summary>
  private static string[] Keys(CnfStyle style) => style.Themes.Select(theme => theme.Theme).ToArray();

  #endregion

  #region Themes

  [Fact]
  public void Execute_WithoutManyThemes_ListsOneTheme()
  {
    // Arrange: Three themes, and a group count that must not matter.
    var catalog = Catalog(Theme("a"), Theme("b"), Theme("c"));

    // Act: Draw for many seeds.
    var styles = Enumerable.Range(0, 100).Select(seed => Resolve(catalog, seed, groupCount: 3)).ToList();

    // Assert: One each time, every one of them at some time, with weight 1 and no choice of subthemes.
    Assert.All(styles, style => Assert.Single(style.Themes));
    Assert.Equal(["a", "b", "c"], styles.SelectMany(Keys).Distinct().Order());
    Assert.All(styles, style => Assert.Equal(new CnfStyleTheme { Theme = Keys(style)[0] }, style.Themes[0]));
  }

  [Theory]
  [InlineData(1, 1)]
  [InlineData(2, 2)]
  [InlineData(4, 4)]
  [InlineData(9, 4)]
  public void Execute_WithManyThemes_ListsUpToGroupCountDifferentThemes(int groupCount, int expected)
  {
    // Arrange: Four themes that can be drawn, one that can't.
    var catalog = Catalog(Theme("a", 5f), Theme("b"), Theme("c", 0.1f), Theme("d"), Theme("never", 0f));

    for (var seed = 0; seed < 200; seed++)
    {
      // Act: Draw them.
      var keys = Keys(Resolve(catalog, seed, manyThemes: true, groupCount));

      // Assert: As many as there are groups, no more than there are themes, none twice, none of weight 0.
      Assert.Equal(expected, keys.Length);
      Assert.Equal(expected, keys.Distinct().Count());
      Assert.DoesNotContain("never", keys);
    }
  }

  [Fact]
  public void Execute_DrawsThemesByWeight()
  {
    // Arrange: Weights 1, 2 and 5.
    var catalog = Catalog(Theme("a", 1f), Theme("b", 2f), Theme("c", 5f), Theme("never", 0f));

    // Act: Draw one, and two, for many seeds.
    var single = Enumerable.Range(0, Draws).Select(seed => Keys(Resolve(catalog, seed))[0]).ToList();
    var second = Enumerable.Range(0, Draws).Select(seed => Keys(Resolve(catalog, seed, manyThemes: true, groupCount: 2)))
      .Where(keys => keys[0] == "c").Select(keys => keys[1]).ToList();

    // Assert: Their shares are those of the weights; after one is drawn, the others keep theirs.
    Assert.InRange(single.Count(key => key == "a") / (double)Draws, 1 / 8d - Tolerance, 1 / 8d + Tolerance);
    Assert.InRange(single.Count(key => key == "c") / (double)Draws, 5 / 8d - Tolerance, 5 / 8d + Tolerance);
    Assert.InRange(second.Count(key => key == "b") / (double)second.Count, 2 / 3d - 2 * Tolerance, 2 / 3d + 2 * Tolerance);
  }

  [Fact]
  public void Execute_WithoutAThemeToDraw_Throws()
  {
    // Act/Assert: No theme at all, and only one that must be named.
    Assert.Throws<ArgumentException>("catalog", () => Resolve(Catalog(), 1));
    Assert.Contains("weight above 0", Assert.Throws<ArgumentException>("catalog", () => Resolve(Catalog(Theme("a", 0f)), 1, manyThemes: true)).Message);
  }

  #endregion

  #region Knobs

  [Fact]
  public void Execute_NamesEveryKnob_DrawnByWeight()
  {
    // Arrange: A theme with two knobs, one of whose values is rare.
    var catalog = Catalog(Theme("a") with
    {
      Knobs = new Dictionary<string, ThmKnob> { ["era"] = Knob(("modern", 3f), ("old", 1f)), ["class"] = Knob(("only", 1f)) },
    });

    // Act: Draw for many seeds.
    var knobs = Enumerable.Range(0, Draws).Select(seed => Resolve(catalog, seed).Themes[0].Knobs).ToList();

    // Assert: Both named every time, the values by their weights.
    Assert.All(knobs, chosen => Assert.Equal(["class", "era"], chosen.Keys));
    Assert.All(knobs, chosen => Assert.Equal("only", chosen["class"]));
    Assert.InRange(knobs.Count(chosen => chosen["era"] == "old") / (double)Draws, 0.25 - Tolerance, 0.25 + Tolerance);
  }

  [Fact]
  public void Execute_GivesEveryThemeItsOwnKnobs()
  {
    // Arrange: Two themes with different knobs, and one without.
    var catalog = Catalog(
      Theme("a") with { Knobs = new Dictionary<string, ThmKnob> { ["era"] = Knob(("modern", 1f), ("old", 1f)) } },
      Theme("b") with { Knobs = new Dictionary<string, ThmKnob> { ["class"] = Knob(("rich", 1f), ("poor", 1f)) } }, Theme("c"));

    // Act: List them all.
    var themes = Resolve(catalog, 7, manyThemes: true, groupCount: 3).Themes.ToDictionary(theme => theme.Theme);

    // Assert: Each names its own.
    Assert.Equal(["era"], themes["a"].Knobs.Keys);
    Assert.Equal(["class"], themes["b"].Knobs.Keys);
    Assert.Empty(themes["c"].Knobs);
  }

  [Fact]
  public void Execute_KnobsDoNotAffectWhichThemesAreDrawn()
  {
    // Arrange: The same themes without and with knobs.
    ThmTheme[] themes = [Theme("a"), Theme("b", 2f), Theme("c"), Theme("d", 3f)];
    var plain = Catalog(themes);
    var knobs = Catalog(themes.Select(theme => theme with
    {
      Knobs = new Dictionary<string, ThmKnob> { ["era"] = Knob(("modern", 1f), ("old", 1f)) },
    }).ToArray());

    // Act/Assert: The same choice for every seed.
    for (var seed = 0; seed < 50; seed++)
      Assert.Equal(Keys(Resolve(plain, seed, manyThemes: true, groupCount: 3)), Keys(Resolve(knobs, seed, manyThemes: true, groupCount: 3)));
  }

  #endregion

  [Fact]
  public void Execute_WithSameSeed_IsTheSameWhateverTheOrderOfTheCatalog()
  {
    // Arrange: One catalog given in two orders.
    ThmTheme With(string key, params (string, float)[] values) => Theme(key) with { Knobs = new Dictionary<string, ThmKnob> { ["era"] = Knob(values) } };
    var forward = Catalog(With("a", ("modern", 1f), ("old", 1f)), With("b", ("modern", 1f), ("old", 1f)), Theme("c", 2f));
    var backward = Catalog(Theme("c", 2f), With("b", ("old", 1f), ("modern", 1f)), With("a", ("old", 1f), ("modern", 1f)));

    // Act/Assert: Equal for every seed, though seeds differ.
    var styles = Enumerable.Range(0, 50).Select(seed => Resolve(forward, seed, manyThemes: true, groupCount: 2)).ToList();
    Assert.Equal(styles, Enumerable.Range(0, 50).Select(seed => Resolve(backward, seed, manyThemes: true, groupCount: 2)));
    Assert.True(styles.Distinct().Count() > 5, "The seed hardly changes the style.");
  }
}
