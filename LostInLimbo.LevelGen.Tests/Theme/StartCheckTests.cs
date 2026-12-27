using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Theme;

/// <summary>
/// Tests <see cref="StartCheck"/> with the themes <c>home</c> (zones <c>bath</c> and <c>balcony</c>; subthemes <c>flat</c>, which allows only the
/// first, and <c>villa</c>) and <c>yard</c>, which has weight 0.
/// </summary>
public sealed class StartCheckTests
{
  /// <summary>The catalog.</summary>
  private static readonly ThmCatalog Catalog = new TestCatalogs.Valid().Create();

  /// <summary>Find the problem of a start with a style of these themes.</summary>
  private static string? Problem(CnfMapStart start, params CnfStyleTheme[] themes) => StartCheck.FindProblem(start, new CnfStyle { Themes = themes }, Catalog);

  /// <summary>A start with these keys.</summary>
  private static CnfMapStart Start(string? theme = null, string? subtheme = null, string? zone = null) => new() { Theme = theme, Subtheme = subtheme, Zone = zone };

  [Fact]
  public void FindProblem_WhenEverythingCanBeUsed_IsNull()
  {
    // Act/Assert: Nothing named; each part named; a zone of a subtheme that allows it, and of one that allows all.
    var yard = new CnfStyleTheme { Theme = "yard" };
    Assert.Null(Problem(Start()));
    Assert.Null(Problem(Start(), yard));
    Assert.Null(Problem(Start("home")));
    Assert.Null(Problem(Start("home", zone: "balcony")));
    Assert.Null(Problem(Start("home", "flat", "bath")));
    Assert.Null(Problem(Start("home", "villa", "balcony")));

    // Act/Assert: A theme of weight 0 that the style names; a subtheme the style names.
    Assert.Null(Problem(Start("yard"), yard));
    Assert.Null(Problem(Start("home", "flat"), new CnfStyleTheme { Theme = "home", Subthemes = new Dictionary<string, float> { ["flat"] = 1f } }));
  }

  [Fact]
  public void FindProblem_WhenKeysAreSpelledDifferently_IsNull()
  {
    // Act/Assert: Upper and lower case make no difference, neither in the start nor in the style.
    Assert.Null(Problem(Start("HOME", "Flat", "Bath")));
    Assert.Null(Problem(Start("home", "flat", "bath"), new CnfStyleTheme { Theme = "Home", Subthemes = new Dictionary<string, float> { ["FLAT"] = 1f } }));
  }

  [Fact]
  public void FindProblem_NamesTheUnknownEntryAndTheKnownOnes()
  {
    // Act/Assert: What the catalog doesn't have.
    Assert.Equal("Start theme 'house' is not in the theme catalog (known: home, yard).", Problem(Start("house")));
    Assert.Equal("Start theme 'home': the theme has no subtheme 'hut' (known: flat, villa).", Problem(Start("home", "hut")));
    Assert.Equal("Start theme 'home': the theme has no zone 'kitchen' (known: balcony, bath).", Problem(Start("home", zone: "kitchen")));
    Assert.Equal("Start theme 'home': subtheme 'flat' doesn't allow zone 'balcony' (known: bath).", Problem(Start("home", "flat", "balcony")));
  }

  [Fact]
  public void FindProblem_WhenTheStyleCantDrawIt_SaysSo()
  {
    // Act/Assert: A theme or subtheme the style leaves out, and a theme only drawn when named.
    var villas = new CnfStyleTheme { Theme = "home", Subthemes = new Dictionary<string, float> { ["villa"] = 1f } };
    Assert.Equal("Start theme 'yard' is not in the style (known: home).", Problem(Start("yard"), villas));
    Assert.Equal("Start theme 'home': the style leaves out subtheme 'flat' (known: villa).", Problem(Start("home", "flat"), villas));
    Assert.Equal("Start theme 'yard' has weight 0, so it is only used when the style names it.", Problem(Start("yard")));
  }
}
