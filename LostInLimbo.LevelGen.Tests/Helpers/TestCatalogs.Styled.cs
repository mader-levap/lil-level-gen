using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Support.DebugCatalog;

namespace LostInLimbo.LevelGen.Tests.Helpers;

internal static partial class TestCatalogs
{
  /// <summary>
  /// A sound catalog the placeholder can build with and that has a choice of styles: the debug catalog, whose theme gets the knob
  /// <see cref="Era"/>, together with the themes and entries of <see cref="Valid"/>.
  /// </summary>
  internal static class Styled
  {
    /// <summary>Knob of the debug theme, and its values; the first is the default.</summary>
    public const string Era = "era", New = "new", Old = "old";

    /// <summary>Default threshold and door of the value <see cref="Old"/>; the door is narrower than the debug door.</summary>
    public const string OldThreshold = "old.threshold", OldDoor = "old.door";

    /// <summary>The catalog.</summary>
    public static readonly ThmCatalog Shared = Create();

    /// <summary>A style of the debug theme with a value of <see cref="Era"/>.</summary>
    public static CnfStyle Style(string era) => new()
    {
      Themes = [new CnfStyleTheme { Theme = DebugKeys.Theme, Knobs = new Dictionary<string, string> { [Era] = era } }],
    };

    /// <summary>Build the catalog, with its checks.</summary>
    private static ThmCatalog Create()
    {
      var (debug, valid) = (DebugThemeCatalog.Shared, new Valid());
      var door = debug.Assets.Assets[DebugKeys.Door];
      var assets = new Dictionary<string, ThmAsset>(debug.Assets.Assets.Concat(valid.Assets))
      {
        [OldThreshold] = debug.Assets.Assets[DebugKeys.ThresholdSeam],
        [OldDoor] = door with { Clear = door.Clear!.Value with { Width = door.Clear.Value.Width - 0.1f } },
      };
      var theme = debug.Themes[DebugKeys.Theme] with
      {
        Knobs = new Dictionary<string, ThmKnob>
        {
          [Era] = new() { Default = New, Values = new Dictionary<string, ThmKnobValue> { [New] = new(), [Old] = new() { Defaults = OldDefaults() } } },
        },
      };
      return ThmCatalog.Create(
        new ThmAssets
        {
          Id = "tests.styled",
          BoundaryTypes = new Dictionary<string, ThmBoundaryType>(debug.Assets.BoundaryTypes.Concat(valid.BoundaryTypes)),
          ColorSets = valid.ColorSets,
          TextureSets = valid.TextureSets,
          WearSets = valid.WearSets,
          Materials = new Dictionary<string, ThmMaterial>(debug.Assets.Materials.Concat(valid.Materials)),
          Assets = assets,
        },
        valid.Degeneration, [theme, .. valid.Themes]);
    }

    /// <summary>What <see cref="Old"/> changes.</summary>
    private static ThmDefaults OldDefaults() => new()
    {
      Seams = new ThmSeamDefaults { Threshold = OldThreshold },
      Openings = new Dictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>>
      {
        [EnOpeningKind.Doorway] = new Dictionary<EnBoundaryRole, string>
        {
          [EnBoundaryRole.InteriorWall] = OldDoor, [EnBoundaryRole.ExteriorWall] = OldDoor,
        },
      },
    };
  }
}
