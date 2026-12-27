using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using LostInLimbo.LevelGen.Support.DebugCatalog;

namespace LostInLimbo.LevelGen.Tests.Theme.Selection;

/// <summary>Tests <see cref="StylePicker"/>.</summary>
public sealed class StylePickerTests
{
  /// <summary>Draws per test, and how far a share may be from the expected one.</summary>
  private const int Draws = 2000;

  /// <inheritdoc cref="Draws"/>
  private const double Tolerance = 0.05;

  /// <summary>A theme with weights, zones and subthemes.</summary>
  private static ThmTheme Theme(string key, float weight, params (string Key, float Weight, string[] Zones)[] subthemes) =>
    DebugThemeCatalog.Shared.Themes.Values.First() with
    {
      Key = key, Weight = weight,
      Zones = new Dictionary<string, ThmZone> { ["bath"] = new(), ["hall"] = new() },
      Subthemes = subthemes.ToDictionary(entry => entry.Key, entry => new ThmSubtheme { Weight = entry.Weight, Zones = entry.Zones }),
    };

  /// <summary>A catalog with two themes to draw and one only for styles that name it.</summary>
  private static readonly ThmCatalog Catalog = ThmCatalog.Create(DebugThemeCatalog.Shared.Assets, DebugThemeCatalog.Shared.Degeneration,
    [Theme("rare", 1f), Theme("Common", 3f, ("flat", 1f, []), ("tower", 3f, ["hall"]), ("villa", 4f, ["BATH"])), Theme("hidden", 0f)]);

  /// <summary>Shares of many draws, by value.</summary>
  private static Dictionary<string, double> Shares(Func<SeededRandom, string?> draw)
  {
    var random = new SeededRandom(1);
    return Enumerable.Range(0, Draws).Select(_ => draw(random) ?? "").GroupBy(value => value)
      .ToDictionary(group => group.Key, group => group.Count() / (double)Draws);
  }

  /// <summary>Assert the shares of values, none of them missing or left over.</summary>
  private static void AssertShares(Dictionary<string, double> actual, params (string Key, double Share)[] expected)
  {
    Assert.Equal(expected.Select(entry => entry.Key).Order(), actual.Keys.Order());
    foreach (var (key, share) in expected) Assert.InRange(actual[key], share - Tolerance, share + Tolerance);
  }

  /// <summary>A style with one entry of the common theme.</summary>
  private static CnfStyle StyleOf(params (string Subtheme, float Weight)[] subthemes) => new()
  {
    Themes = [new CnfStyleTheme { Theme = "common", Subthemes = subthemes.ToDictionary(entry => entry.Subtheme, entry => entry.Weight) }],
  };

  [Fact]
  public void PickTheme_WithoutNamedThemes_FollowsTheCatalog()
  {
    // Act/Assert: By the themes' own weights; one of weight 0 never comes.
    AssertShares(Shares(random => StylePicker.PickTheme(Catalog, CnfStyle.Default, random)?.Key), ("Common", 0.75), ("rare", 0.25));
  }

  [Fact]
  public void PickTheme_WithNamedThemes_FollowsTheStyle()
  {
    // Arrange: A style with its own weights; it knows a theme the catalog doesn't have.
    var style = new CnfStyle
    {
      Themes = [new CnfStyleTheme { Theme = "RARE", Weight = 4f }, new CnfStyleTheme { Theme = "hidden" },
        new CnfStyleTheme { Theme = "unknown", Weight = 9f }],
    };

    // Act/Assert: Only those named, and never the unknown one.
    AssertShares(Shares(random => StylePicker.PickTheme(Catalog, style, random)?.Key), ("rare", 0.8), ("hidden", 0.2));
    Assert.Null(StylePicker.PickTheme(Catalog, new CnfStyle { Themes = [new CnfStyleTheme { Theme = "unknown" }] }, new SeededRandom(1)));
  }

  [Theory]
  [InlineData(null, 0.125, 0.375, 0.5)]
  [InlineData("hall", 0.25, 0.75, null)]
  [InlineData("bath", 0.2, null, 0.8)]
  public void PickSubtheme_AllowsTheZone(string? zone, double flat, double? tower, double? villa)
  {
    // Arrange: All subthemes of the theme; flat allows every zone.
    var expected = new[] { ("flat", (double?)flat), ("tower", tower), ("villa", villa) }.Where(entry => entry.Item2 is not null)
      .Select(entry => (entry.Item1, entry.Item2!.Value));

    // Act/Assert: By their own weights, among those that allow it.
    AssertShares(Shares(random => StylePicker.PickSubtheme(Catalog.Themes["common"], CnfStyle.Default, zone, random)), [.. expected]);
  }

  [Fact]
  public void PickSubtheme_WithNamedSubthemes_FollowsTheStyle()
  {
    // Arrange: A style that names two subthemes, spelled in another way, and one that doesn't exist.
    var style = StyleOf(("TOWER", 1f), ("flat", 3f), ("unknown", 9f));

    // Act/Assert: By the style's weights, spelled as in the catalog.
    AssertShares(Shares(random => StylePicker.PickSubtheme(Catalog.Themes["common"], style, null, random)), ("tower", 0.25), ("flat", 0.75));
    Assert.Equal("tower", StylePicker.PickSubtheme(Catalog.Themes["common"], StyleOf(("TOWER", 1f)), null, new SeededRandom(1)));
  }

  [Fact]
  public void PickSubtheme_WithoutASuitableOne_IsNull()
  {
    // Act/Assert: The style's only subtheme doesn't allow the zone; a theme without subthemes has none.
    Assert.Null(StylePicker.PickSubtheme(Catalog.Themes["common"], StyleOf(("tower", 1f)), "bath", new SeededRandom(1)));
    Assert.Null(StylePicker.PickSubtheme(Catalog.Themes["rare"], CnfStyle.Default, null, new SeededRandom(1)));
  }
}
