using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Tests.Theme;

/// <summary>Tests how the default looks of a theme path are merged.</summary>
public sealed class DefaultsResolverTests
{
  /// <summary>No knob value chosen.</summary>
  private static readonly Dictionary<string, string> NoKnobs = [];

  [Theory]
  [InlineData(null, null, "", "knob.a")]
  [InlineData("sub", null, "", "knob.a")]
  [InlineData("sub", null, "off", "sub")]
  [InlineData(null, null, "off", "theme")]
  [InlineData("sub", "zone", "", "zone")]
  [InlineData("gone", "gone", "off", "theme")]
  public void Resolve_TakesLatestLevelThatSetsAnEntry(string? subtheme, string? zone, string knob, string expected)
  {
    // Arrange: Every level sets the filler; the knob value "off" sets nothing.
    var theme = new ThmTheme
    {
      Defaults = Filler("theme"),
      Subthemes = new Dictionary<string, ThmSubtheme> { ["sub"] = new() { Defaults = Filler("sub") } },
      Zones = new Dictionary<string, ThmZone> { ["zone"] = new() { Defaults = Filler("zone") } },
      Knobs = new Dictionary<string, ThmKnob> { ["era"] = Knob(("a", Filler("knob.a")), ("off", null)) },
    };
    var knobs = knob.Length == 0 ? NoKnobs : new Dictionary<string, string> { ["era"] = knob };

    // Act: Merge the path.
    var defaults = DefaultsResolver.Resolve(theme, subtheme, zone, knobs);

    // Assert: Theme, subtheme, knob value, zone: the last one that has it wins.
    Assert.Equal(expected, defaults.Filler);
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void Resolve_WithTwoKnobs_AppliesThemInKeyOrder(bool isReversed)
  {
    // Arrange: Two knobs that set the same entry, listed in either order.
    var knobs = new[] { ("age", Knob(("x", Filler("age")))), ("wealth", Knob(("x", Filler("wealth")))) };
    if (isReversed) Array.Reverse(knobs);
    var theme = new ThmTheme { Knobs = knobs.ToDictionary(knob => knob.Item1, knob => knob.Item2) };

    // Act: Merge.
    var defaults = DefaultsResolver.Resolve(theme, null, null, NoKnobs);

    // Assert: The later key wins.
    Assert.Equal("wealth", defaults.Filler);
  }

  [Fact]
  public void Resolve_WithUnknownKnobValue_TakesTheDefaultValue()
  {
    // Arrange: A knob whose first value is the default.
    var theme = new ThmTheme { Knobs = new Dictionary<string, ThmKnob> { ["era"] = Knob(("a", Filler("a")), ("b", Filler("b"))) } };

    // Act: Choose a value it doesn't have.
    var defaults = DefaultsResolver.Resolve(theme, null, null, new Dictionary<string, string> { ["era"] = "gone" });

    // Assert: The default value counts.
    Assert.Equal("a", defaults.Filler);
  }

  [Fact]
  public void Resolve_ReplacesSingleEntriesOnly()
  {
    // Arrange: A zone that changes one entry of everything the theme sets two of.
    var theme = new ThmTheme
    {
      Defaults = new ThmDefaults
      {
        Finishes = new Dictionary<EnSurfaceRole, string> { [EnSurfaceRole.Floor] = "f1", [EnSurfaceRole.Roof] = "r1" },
        BoundaryTypes = new Dictionary<EnBoundaryRole, string> { [EnBoundaryRole.Railing] = "b1", [EnBoundaryRole.FloorSlab] = "s1" },
        Openings = Openings((EnBoundaryRole.InteriorWall, "o1"), (EnBoundaryRole.ExteriorWall, "o1")),
        SecretOpenings = Openings((EnBoundaryRole.InteriorWall, "x1"), (EnBoundaryRole.ExteriorWall, "x1")),
        Seams = new ThmSeamDefaults { Floor = "m1", Wall = "m1", Ceiling = "m1", Threshold = "m1" },
        Features = new ThmFeatureDefaults
        {
          ByShape = new Dictionary<EnFeatureShape, string> { [EnFeatureShape.Straight] = "t1", [EnFeatureShape.Spiral] = "t1" },
          ByKind = new Dictionary<EnFeatureKind, string> { [EnFeatureKind.Ladder] = "k1", [EnFeatureKind.Rope] = "k1" },
        },
        Mass = "mass1",
      },
      Zones = new Dictionary<string, ThmZone>
      {
        ["zone"] = new()
        {
          Defaults = new ThmDefaults
          {
            Finishes = new Dictionary<EnSurfaceRole, string> { [EnSurfaceRole.Floor] = "f2" },
            BoundaryTypes = new Dictionary<EnBoundaryRole, string> { [EnBoundaryRole.Railing] = "b2" },
            Openings = Openings((EnBoundaryRole.InteriorWall, "o2")),
            SecretOpenings = Openings((EnBoundaryRole.InteriorWall, "x2")),
            Seams = new ThmSeamDefaults { Wall = "m2" },
            Features = new ThmFeatureDefaults
            {
              ByShape = new Dictionary<EnFeatureShape, string> { [EnFeatureShape.Spiral] = "t2" },
              ByKind = new Dictionary<EnFeatureKind, string> { [EnFeatureKind.Rope] = "k2" },
            },
          },
        },
      },
    };

    // Act: Merge with the zone.
    var defaults = DefaultsResolver.Resolve(theme, null, "zone", NoKnobs);

    // Assert: The entry it sets is new, the other one stays.
    Assert.Equal(("f2", "r1"), (defaults.Finishes[EnSurfaceRole.Floor], defaults.Finishes[EnSurfaceRole.Roof]));
    Assert.Equal(("b2", "s1"), (defaults.BoundaryTypes[EnBoundaryRole.Railing], defaults.BoundaryTypes[EnBoundaryRole.FloorSlab]));
    var (openings, secret) = (defaults.Openings[EnOpeningKind.Doorway], defaults.SecretOpenings[EnOpeningKind.Doorway]);
    Assert.Equal(("o2", "o1"), (openings[EnBoundaryRole.InteriorWall], openings[EnBoundaryRole.ExteriorWall]));
    Assert.Equal(("x2", "x1"), (secret[EnBoundaryRole.InteriorWall], secret[EnBoundaryRole.ExteriorWall]));
    Assert.Equal(new ThmSeamDefaults { Floor = "m1", Wall = "m2", Ceiling = "m1", Threshold = "m1" }, defaults.Seams);
    Assert.Equal(("t1", "t2"), (defaults.Features!.ByShape[EnFeatureShape.Straight], defaults.Features.ByShape[EnFeatureShape.Spiral]));
    Assert.Equal(("k1", "k2"), (defaults.Features.ByKind[EnFeatureKind.Ladder], defaults.Features.ByKind[EnFeatureKind.Rope]));
    Assert.Equal("mass1", defaults.Mass);

    // Assert: The theme's own data is untouched.
    Assert.Equal("o1", theme.Defaults.Openings[EnOpeningKind.Doorway][EnBoundaryRole.InteriorWall]);
  }

  [Theory]
  [InlineData("floor")]
  [InlineData("wall")]
  [InlineData("ceiling")]
  [InlineData("threshold")]
  public void Resolve_ReplacesTheSeamALevelSets_AndKeepsTheOthers(string seam)
  {
    // Arrange: A theme with all seams and a zone that sets one of them.
    var theme = new ThmTheme
    {
      Defaults = new ThmDefaults { Seams = Seams(_ => "old") },
      Zones = new Dictionary<string, ThmZone> { ["zone"] = new() { Defaults = new ThmDefaults { Seams = Seams(name => name == seam ? "new" : null) } } },
    };

    // Act: Merge with the zone.
    var defaults = DefaultsResolver.Resolve(theme, null, "zone", NoKnobs);

    // Assert: Only that one is new.
    Assert.Equal(Seams(name => name == seam ? "new" : "old"), defaults.Seams);

    static ThmSeamDefaults Seams(Func<string, string?> key) => new() { Floor = key("floor"), Wall = key("wall"), Ceiling = key("ceiling"), Threshold = key("threshold") };
  }

  [Fact]
  public void Resolve_ReplacesTheListOfSeamlessKindsAsAWhole()
  {
    // Arrange: A theme with a list, and zones with no list, one of their own and an empty one.
    static ThmZone Zone(IReadOnlyList<string>? seamless) => new() { Defaults = new ThmDefaults { Seams = new ThmSeamDefaults { Seamless = seamless } } };
    var theme = new ThmTheme
    {
      Defaults = new ThmDefaults { Seams = new ThmSeamDefaults { Floor = "strip", Seamless = ["t.tile", "t.lino"] } },
      Zones = new Dictionary<string, ThmZone> { ["none"] = Zone(null), ["own"] = Zone(["t.wood"]), ["empty"] = Zone([]) },
    };

    // Act/Assert: Only the zone without one takes the theme's; the strip stays in all of them.
    foreach (var (zone, expected) in new (string, string[])[] { ("none", ["t.tile", "t.lino"]), ("own", ["t.wood"]), ("empty", []) })
    {
      var seams = DefaultsResolver.Resolve(theme, null, zone, NoKnobs).Seams!;
      Assert.Equal(expected, seams.Seamless);
      Assert.Equal("strip", seams.Floor);
    }
  }

  [Fact]
  public void Resolve_TakesTheMassPanelOfTheLatestLevel()
  {
    // Arrange: A theme and a subtheme with different panels for solid cells.
    var theme = new ThmTheme
    {
      Defaults = new ThmDefaults { Mass = "theme" },
      Subthemes = new Dictionary<string, ThmSubtheme> { ["sub"] = new() { Defaults = new ThmDefaults { Mass = "sub" } } },
    };

    // Act/Assert: The subtheme's wins where it applies.
    Assert.Equal("sub", DefaultsResolver.Resolve(theme, "sub", null, NoKnobs).Mass);
    Assert.Equal("theme", DefaultsResolver.Resolve(theme, null, null, NoKnobs).Mass);
  }

  [Fact]
  public void Resolve_ReplacesPanelsOfAnEntryTogether()
  {
    // Arrange: A subtheme that gives walls only a half panel, and glass panels of its own.
    var theme = new ThmTheme
    {
      Defaults = Panels(new ThmPanelSet { TwoSided = "panel", Half = "half", Fill = "fill" }),
      Subthemes = new Dictionary<string, ThmSubtheme> { ["sub"] = new() { Defaults = Panels(new ThmPanelSet { Half = "brick" }, "wall.glass") } },
    };

    // Act: Merge with the subtheme.
    var defaults = DefaultsResolver.Resolve(theme, "sub", null, NoKnobs);

    // Assert: The other two panels are gone, not mixed in.
    Assert.Equal(new ThmPanelSet { Half = "brick" }, defaults.Panels!.ByKind[EnBoundaryKind.Wall]);
    Assert.Equal("glass", defaults.Panels.ByType["wall.glass"].TwoSided);
  }

  [Fact]
  public void Resolve_WithoutAnyDefaults_GivesEmptyOnes()
  {
    // Act: Merge a theme that sets nothing.
    var defaults = DefaultsResolver.Resolve(new ThmTheme(), null, null, NoKnobs);

    // Assert: Nothing set, and nested objects are there to be read.
    Assert.Empty(defaults.Finishes);
    Assert.Empty(defaults.Panels!.ByKind);
    Assert.Empty(defaults.Features!.ByKind);
    Assert.Equal(new ThmSeamDefaults(), defaults.Seams);
    Assert.Null(defaults.Filler);
  }

  [Theory]
  [InlineData("wall.glass", EnBoundaryKind.Wall, "glass")]
  [InlineData("wall.inner", EnBoundaryKind.Wall, "panel")]
  [InlineData("slab.floor", EnBoundaryKind.Slab, null)]
  public void PanelsFor_LooksUpTypeThenKind(string typeKey, EnBoundaryKind kind, string? expected)
  {
    // Arrange: Panels for walls, and others for one type of wall.
    var defaults = Panels(new ThmPanelSet { TwoSided = "panel" }, "wall.glass");

    // Act/Assert: The type's own come first; without either there are none.
    Assert.Equal(expected, DefaultsResolver.PanelsFor(defaults, typeKey, kind)?.TwoSided);
    Assert.Null(DefaultsResolver.PanelsFor(new ThmDefaults(), typeKey, kind));
  }

  /// <summary>Defaults that set the filler only.</summary>
  private static ThmDefaults Filler(string key) => new() { Filler = key };

  /// <summary>A knob; its first value is the default.</summary>
  private static ThmKnob Knob(params (string Key, ThmDefaults? Defaults)[] values) =>
    new() { Default = values[0].Key, Values = values.ToDictionary(value => value.Key, value => new ThmKnobValue { Defaults = value.Defaults }) };

  /// <summary>Doorways by boundary role.</summary>
  private static Dictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>> Openings(params (EnBoundaryRole Role, string Key)[] entries) =>
    new() { [EnOpeningKind.Doorway] = entries.ToDictionary(entry => entry.Role, entry => entry.Key) };

  /// <summary>Panels for walls, and with a type key also the panel "glass" for that type.</summary>
  private static ThmDefaults Panels(ThmPanelSet walls, string? typeKey = null) => new()
  {
    Panels = new ThmPanelDefaults
    {
      ByKind = new Dictionary<EnBoundaryKind, ThmPanelSet> { [EnBoundaryKind.Wall] = walls },
      ByType = typeKey is null ? [] : new Dictionary<string, ThmPanelSet> { [typeKey] = new() { TwoSided = "glass" } },
    },
  };
}
