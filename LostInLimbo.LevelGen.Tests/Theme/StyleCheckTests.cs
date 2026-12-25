using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Theme;

/// <summary>Tests <see cref="StyleCheck"/> with the themes <c>home</c> (subthemes <c>flat</c> and <c>villa</c>, knob <c>era</c>) and <c>yard</c>.</summary>
public sealed class StyleCheckTests
{
  /// <summary>The catalog.</summary>
  private static readonly ThmCatalog Catalog = new TestCatalogs.Valid().Create();

  /// <summary>Find the problem of a style.</summary>
  private static string? Problem(params CnfStyleTheme[] themes) => StyleCheck.FindProblem(new CnfStyle { Themes = themes }, Catalog);

  [Fact]
  public void FindProblem_WhenEverythingIsKnown_IsNull()
  {
    // Act/Assert: No themes, and all there is; a theme of weight 0 may be named.
    Assert.Null(Problem());
    Assert.Null(Problem(
      new CnfStyleTheme
      {
        Theme = "home", Subthemes = new Dictionary<string, float> { ["flat"] = 1f, ["villa"] = 2f }, Knobs = new Dictionary<string, string> { ["era"] = "old" },
      },
      new CnfStyleTheme { Theme = "yard" }));
  }

  [Fact]
  public void FindProblem_WhenKeysAreSpelledDifferently_IsNull()
  {
    // Act/Assert: Upper and lower case make no difference in any of the keys.
    Assert.Null(Problem(new CnfStyleTheme
    {
      Theme = "Home", Subthemes = new Dictionary<string, float> { ["FLAT"] = 1f }, Knobs = new Dictionary<string, string> { ["Era"] = "Old" },
    }));
  }

  [Fact]
  public void FindProblem_NamesTheUnknownEntryAndTheKnownOnes()
  {
    // Act/Assert: Theme, subtheme, knob and value, the second theme's too.
    var home = new CnfStyleTheme { Theme = "home" };
    Assert.Equal("Style theme 'house' is not in the theme catalog (known: home, yard).", Problem(home, new CnfStyleTheme { Theme = "house" }));
    Assert.Equal("Style theme 'home': the theme has no subtheme 'hut' (known: flat, villa).",
      Problem(home with { Subthemes = new Dictionary<string, float> { ["flat"] = 1f, ["hut"] = 1f } }));
    Assert.Equal("Style theme 'home': the theme has no knob 'class' (known: era).", Problem(home with { Knobs = new Dictionary<string, string> { ["class"] = "poor" } }));
    Assert.Equal("Style theme 'home': knob 'era' has no value 'soviet' (known: modern, old).",
      Problem(home with { Knobs = new Dictionary<string, string> { ["era"] = "soviet" } }));
    Assert.Equal("Style theme 'yard': the theme has no knob 'era' (it has none).",
      Problem(home, new CnfStyleTheme { Theme = "yard", Knobs = new Dictionary<string, string> { ["era"] = "old" } }));
  }
}
