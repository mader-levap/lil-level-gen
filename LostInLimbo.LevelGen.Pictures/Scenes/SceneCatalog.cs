using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Internal.Theme.Debug;

namespace LostInLimbo.LevelGen.Pictures.Scenes;

/// <summary>
/// The catalog scenes are realized with: the debug catalog and a few assets that no theme uses by default, so a scene shows them
/// only where it names them.
/// </summary>
internal static class SceneCatalog
{
  /// <summary>A threshold that continues the floors on both sides in their own materials.</summary>
  public const string FloorThreshold = "picture.threshold.floors";

  /// <summary>The debug door, with <see cref="FloorThreshold"/> instead of the theme's threshold.</summary>
  public const string FloorThresholdDoor = "picture.door.floors";

  /// <summary>The catalog.</summary>
  public static readonly ThmCatalog Shared = Create();

  /// <summary>Add the assets to the debug catalog.</summary>
  private static ThmCatalog Create()
  {
    var debug = DebugThemeCatalog.Shared;
    var assets = new Dictionary<string, ThmAsset>(debug.Assets.Assets);
    assets[FloorThreshold] = assets[DebugKeys.ThresholdSeam] with { MaterialSlots = DebugMaterials.FromPiece("back", "front") };
    assets[FloorThresholdDoor] = assets[DebugKeys.Door] with { Threshold = FloorThreshold };
    return ThmCatalog.Create(debug.Assets with { Assets = assets }, debug.Degeneration, debug.Themes.Values);
  }
}
