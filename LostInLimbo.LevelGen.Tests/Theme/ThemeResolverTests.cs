using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Tests.Theme;

/// <summary>Tests what the levels of a theme path and the knob values add up to.</summary>
public sealed class ThemeResolverTests
{
  #region Helpers

  /// <summary>Preferences for tags.</summary>
  private static ThmContext Prefer(params (string Tag, float Factor)[] factors) => new() { Prefer = factors.ToDictionary(entry => entry.Tag, entry => entry.Factor) };

  /// <summary>
  /// A resolver of one theme <c>home</c> with subtheme <c>flat</c>, zone <c>bath</c>, and the knobs <c>class</c> (values
  /// <c>rich</c>, the default, and <c>poor</c>) and <c>era</c> (<c>new</c>, the default, and <c>old</c>).
  /// </summary>
  private static ThemeResolver Resolver(string wealth = "rich", string era = "new")
  {
    var theme = new ThmTheme
    {
      Key = "home",
      Context = Prefer(("c.a", 2f), ("c.b", 3f)),
      Subthemes = new Dictionary<string, ThmSubtheme> { ["flat"] = new() { Enclosure = EnEnclosure.Attached, Context = Prefer(("c.a", 5f)) } },
      Zones = new Dictionary<string, ThmZone> { ["bath"] = new() { Enclosure = EnEnclosure.Open, Context = Prefer(("c.a", 0.5f)) }, ["hall"] = new() },
      Knobs = new Dictionary<string, ThmKnob>
      {
        ["class"] = new()
        {
          Default = "rich",
          Values = new Dictionary<string, ThmKnobValue>
          {
            ["rich"] = new(), ["poor"] = new() { Context = Prefer(("c.a", 10f), ("c.k", 4f)), Exclude = ["c.gold", "c.modern"] },
          },
        },
        ["era"] = new()
        {
          Default = "new",
          Values = new Dictionary<string, ThmKnobValue>
          {
            ["new"] = new(), ["old"] = new() { Context = Prefer(("c.a", 3f)), Exclude = ["c.modern", "c.digital"], Defaults = new ThmDefaults { Filler = "old" } },
          },
        },
      },
    };
    return new ThemeResolver(ThmCatalog.CreateUnchecked(new ThmAssets(), new ThmDegeneration(), [theme]),
      new Dictionary<string, IReadOnlyDictionary<string, string>> { ["home"] = new Dictionary<string, string> { ["class"] = wealth, ["era"] = era } });
  }

  /// <summary>Resolve a path of the theme <c>home</c>.</summary>
  private static ResolvedPath Resolve(ThemeResolver resolver, string? subtheme = null, string? zone = null) =>
    resolver.Resolve(new ThmPath("home", subtheme, zone)) ?? throw new InvalidOperationException("The path must resolve.");

  #endregion

  #region Paths

  [Fact]
  public void Resolve_InAnySpelling_GivesTheSameResult()
  {
    // Arrange: A resolver whose knob values are not the defaults.
    var resolver = Resolver(era: "Old");

    // Act: Resolve one path in two spellings.
    var plain = Resolve(resolver, "flat", "bath");
    var other = resolver.Resolve(new ThmPath("HOME", "Flat", "BATH"));

    // Assert: The very same result, spelled as in the catalog, with the chosen knob value.
    Assert.Same(plain, other);
    Assert.Equal(new ThmPath("home", "flat", "bath"), plain.Path);
    Assert.Equal("old", plain.Defaults.Filler);
  }

  [Fact]
  public void Resolve_WithoutAKnownTheme_IsNull()
  {
    // Act/Assert: No path, a theme the catalog lacks, and the default struct.
    var resolver = Resolver();
    Assert.True(resolver.Resolve(null) is null, "No path has no theme.");
    Assert.True(resolver.Resolve(new ThmPath("gone", "flat", "bath")) is null, "An unknown theme counts as none.");
    Assert.True(resolver.Resolve(default(ThmPath)) is null, "An empty path has no theme.");
  }

  [Fact]
  public void Resolve_WithUnknownSubthemeAndZone_TreatsThemAsUnset()
  {
    // Act: Resolve a path with a misspelled subtheme, one with a misspelled zone, and the theme alone.
    var resolver = Resolver();
    var gone = Resolve(resolver, "gone", "gone");
    var flat = Resolve(resolver, "flat", "gone");

    // Assert: The unknown levels are dropped, the known one stays, and equal paths are one object.
    Assert.True(ReferenceEquals(gone, Resolve(resolver)), "Without its unknown levels the path is the theme's own.");
    Assert.Equal(new ThmPath("home", "flat"), flat.Path);
    Assert.True(flat.Zone is null && flat.Subtheme is not null, "Only the zone is unknown.");
  }

  [Theory]
  [InlineData(null, null, EnEnclosure.Enclosed)]
  [InlineData("flat", null, EnEnclosure.Attached)]
  [InlineData("flat", "hall", EnEnclosure.Attached)]
  [InlineData("flat", "bath", EnEnclosure.Open)]
  [InlineData(null, "bath", EnEnclosure.Open)]
  public void Enclosure_ComesFromTheMostSpecificLevelThatSetsIt(string? subtheme, string? zone, EnEnclosure expected)
  {
    // Act/Assert: Zone before subtheme before theme; the zone hall sets none.
    Assert.Equal(expected, Resolve(Resolver(), subtheme, zone).Enclosure);
  }

  [Fact]
  public void Of_ReadsTheKeysOfAMapPath()
  {
    // Arrange: A map with the three keys.
    var editor = new LevelMapEditor(new LilMap(), 1);
    var (theme, subtheme, zone) = (editor.Intern("home"), editor.Intern("flat"), editor.Intern("bath"));

    // Act/Assert: All levels, a level left out, and no theme.
    Assert.Equal(new ThmPath("home", "flat", "bath"), ThmPath.Of(editor.Map, new LilThemePath(theme, subtheme, zone)));
    Assert.Equal(new ThmPath("home", null, "bath"), ThmPath.Of(editor.Map, new LilThemePath(theme, 0, zone)));
    Assert.True(ThmPath.Of(editor.Map, default) is null, "Without a theme there is no path.");
  }

  #endregion

  #region Preferences and knobs

  [Theory]
  [InlineData(null, null, 2)]
  [InlineData("flat", null, 5)]
  [InlineData("flat", "hall", 5)]
  [InlineData("flat", "bath", 0.5)]
  public void Prefer_TakesTheMostSpecificLevelPerTag(string? subtheme, string? zone, double expected)
  {
    // Act: Resolve with knob values that prefer nothing.
    var path = Resolve(Resolver(), subtheme, zone);

    // Assert: The levels replace each other for the tag they share, and the theme's other tag stays.
    Assert.Equal(expected, path.Prefer["c.a"]);
    Assert.Equal(3, path.Prefer["c.b"]);
  }

  [Fact]
  public void Prefer_IsMultipliedByEveryKnobValue()
  {
    // Act: Resolve with two knob values that name the zone's tag.
    var path = Resolve(Resolver("poor", "old"), "flat", "bath");

    // Assert: The zone's factor times both; a tag only a knob value names has that factor.
    Assert.Equal(0.5 * 10 * 3, path.Prefer["c.a"]);
    Assert.Equal(4, path.Prefer["c.k"]);
  }

  [Fact]
  public void KnobExclude_JoinsTheListsOfAllKnobValues()
  {
    // Act/Assert: Each tag once, in ordinal order; none for the default values.
    Assert.Equal(["c.digital", "c.gold", "c.modern"], Resolve(Resolver("poor", "old")).KnobExclude);
    Assert.Empty(Resolve(Resolver()).KnobExclude);
  }

  [Fact]
  public void Defaults_FollowTheKnobValues()
  {
    // Act/Assert: The old era has another filler.
    Assert.Equal("old", Resolve(Resolver(era: "old")).Defaults.Filler);
    Assert.Null(Resolve(Resolver()).Defaults.Filler);
  }

  #endregion

  #region Style

  /// <summary>Exclusions of the theme's knob values for a style.</summary>
  private static string[] ExcludeFor(CnfStyle? style) => Resolve(ThemeResolver.ForStyle(Resolver().Catalog, style)).KnobExclude;

  /// <summary>An entry for the theme <c>home</c> with one knob value.</summary>
  private static CnfStyleTheme Home(string knob, string value) => new() { Theme = "home", Knobs = new Dictionary<string, string> { [knob] = value } };

  [Fact]
  public void ForStyle_TakesTheKnobValuesOfTheTheme()
  {
    // Act/Assert: The named knob has its value, the other its default; without an entry both have.
    Assert.Equal(["c.digital", "c.modern"], ExcludeFor(new CnfStyle { Themes = [new CnfStyleTheme { Theme = "yard" }, Home("era", "old")] }));
    Assert.Empty(ExcludeFor(new CnfStyle { Themes = [new CnfStyleTheme { Theme = "yard", Knobs = new Dictionary<string, string> { ["era"] = "old" } }] }));
    Assert.Empty(ExcludeFor(CnfStyle.Default));
    Assert.Empty(ExcludeFor(null));
  }

  [Fact]
  public void ForStyle_WithBrokenStyle_TakesWhatItCan()
  {
    // Arrange: Styles no check has seen: missing parts, unknown names, a theme listed twice.
    CnfStyle[] broken =
    [
      new() { Themes = null! }, new() { Themes = [null!, new CnfStyleTheme { Theme = null! }, new CnfStyleTheme { Theme = "home", Knobs = null! }] },
      new() { Themes = [Home("era", "gone")] }, new() { Themes = [Home("gone", "old")] },
    ];

    // Act/Assert: Default values, no exception; the first of two entries counts.
    Assert.All(broken, style => Assert.Empty(ExcludeFor(style)));
    Assert.Equal(["c.digital", "c.modern"], ExcludeFor(new CnfStyle { Themes = [Home("era", "old"), Home("class", "poor")] }));
  }

  #endregion
}
