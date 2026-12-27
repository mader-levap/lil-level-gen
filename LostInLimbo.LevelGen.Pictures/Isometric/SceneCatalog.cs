using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Pictures.Scenes;
using LostInLimbo.LevelGen.Support.DebugCatalog;

namespace LostInLimbo.LevelGen.Pictures.Isometric;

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

  /// <summary>The catalog to save with a map: <see cref="Shared"/> and a material for every finish of the scenes, with its color.</summary>
  /// <param name="map">A map of scenes; finishes that aren't custom colors are left out.</param>
  /// <returns>A catalog with which other programs draw the map in the picture's colors, without knowing its keys.</returns>
  public static ThmCatalog WithFinishesOf(LilMap map)
  {
    var materials = new Dictionary<string, ThmMaterial>(Shared.Assets.Materials);
    foreach (var finish in map.Finishes)
    {
      var key = map.Strings[finish.Key];
      if (SceneFinish.TryParse(key, out var color))
        materials[key] = new ThmMaterial { Tags = [DebugKeys.OriginTag], Params = new Dictionary<string, string> { [DebugMaterials.ColorParam] = color } };
    }
    return ThmCatalog.Create(Shared.Assets with { Materials = materials }, Shared.Degeneration, Shared.Themes.Values);
  }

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
