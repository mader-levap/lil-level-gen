using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Support.DebugCatalog;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>Tests <see cref="RealizerEntries"/>: what a started map gets from its catalog.</summary>
public sealed class RealizerEntriesTests
{
  /// <summary>Defaults naming one filler, one doorway and one material.</summary>
  private static ThmDefaults Defaults(string name) => new()
  {
    Filler = $"{name}.filler",
    Openings = new Dictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>>
    {
      [EnOpeningKind.Doorway] = new Dictionary<EnBoundaryRole, string> { [EnBoundaryRole.InteriorWall] = $"{name}.door" },
    },
    Finishes = new Dictionary<EnSurfaceRole, string> { [EnSurfaceRole.Floor] = $"{name}.fin" },
  };

  /// <summary>
  /// A catalog (unchecked) with other defaults at every level: two themes, a subtheme, a zone and both values of a knob. The
  /// subtheme's door has a component, which has a component of its own.
  /// </summary>
  private static ThmCatalog Catalog()
  {
    ThmAsset With(params string[] components) => new()
    {
      Kind = EnThmAssetKind.Opening, Components = components.Select(key => new ThmOpeningComponent { Asset = key }).ToArray(),
    };
    var full = new ThmTheme
    {
      Key = "full", Defaults = Defaults("theme"),
      Subthemes = new Dictionary<string, ThmSubtheme> { ["s"] = new() { Defaults = Defaults("sub") } },
      Zones = new Dictionary<string, ThmZone> { ["z"] = new() { Defaults = Defaults("zone") }, ["plain"] = new() },
      Knobs = new Dictionary<string, ThmKnob>
      {
        ["k"] = new()
        {
          Default = "a",
          Values = new Dictionary<string, ThmKnobValue> { ["a"] = new() { Defaults = Defaults("knobA") }, ["b"] = new() { Defaults = Defaults("knobB") } },
        },
      },
    };
    var assets = new ThmAssets
    {
      Assets = new Dictionary<string, ThmAsset> { ["sub.door"] = With("leaf"), ["leaf"] = With("handle"), ["handle"] = With(), ["unused"] = With() },
    };
    return ThmCatalog.CreateUnchecked(assets, new ThmDegeneration(), [full, new ThmTheme { Key = "other", Defaults = Defaults("other") }]);
  }

  /// <summary>Names of the levels of <see cref="Catalog"/>.</summary>
  private static readonly string[] Levels = ["theme", "sub", "zone", "knobA", "knobB", "other"];

  [Fact]
  public void Keys_NameTheDefaultsOfEveryLevel_AndWhatIsRealizedWithThem()
  {
    // Act: Collect the keys.
    var keys = RealizerEntries.Keys(Catalog());

    // Assert: Each level's assets, the door's components at every depth and the missing key, sorted; not the unused asset.
    var expected = Levels.SelectMany(level => new[] { $"{level}.filler", $"{level}.door" }).Concat(["leaf", "handle", DebugKeys.Missing]);
    Assert.Equal(expected.Order(StringComparer.Ordinal), keys);
  }

  [Fact]
  public void Materials_NameTheDefaultsOfEveryLevel()
  {
    // Act/Assert: Each level's material, sorted.
    Assert.Equal(Levels.Select(level => $"{level}.fin").Order(StringComparer.Ordinal), RealizerEntries.Materials(Catalog()));
  }

  [Fact]
  public void AddTo_AddsKeysThenMaterials_AndTwiceChangesNothing()
  {
    // Arrange: An empty map.
    var catalog = Catalog();
    var editor = new LevelMapEditor(new LilMap(), 1);

    // Act: Add the entries, twice.
    RealizerEntries.AddTo(editor, catalog);
    var once = editor.Map.Strings.ToArray();
    RealizerEntries.AddTo(editor, catalog);

    // Assert: Keys, then materials, after the reserved empty string; the materials are finishes too.
    Assert.Equal(RealizerEntries.Keys(catalog).Concat(RealizerEntries.Materials(catalog)), once.Skip(1));
    Assert.Equal(once, editor.Map.Strings);
    Assert.Equal(RealizerEntries.Materials(catalog), editor.Map.Finishes.Skip(1).Select(finish => editor.Map.Strings[finish.Key]));
  }

  [Fact]
  public void AddTo_WithNull_ThrowsArgumentNullException()
  {
    // Act/Assert: Both arguments are required.
    Assert.Throws<ArgumentNullException>("editor", () => RealizerEntries.AddTo(null!, DebugThemeCatalog.Shared));
    Assert.Throws<ArgumentNullException>("catalog", () => RealizerEntries.AddTo(new LevelMapEditor(new LilMap(), 1), null!));
  }
}
