using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;

namespace LostInLimbo.LevelGen.Internal.Theme.Debug;

/// <summary>The theme of the debug catalog and the table of all its assets.</summary>
internal static class DebugTheme
{
  /// <summary>Every asset by key.</summary>
  /// <returns>The assets.</returns>
  public static IReadOnlyDictionary<string, ThmAsset> Assets() =>
    DebugStructure.Assets().Concat(DebugOpenings.Assets()).Concat(DebugItems.Assets()).ToDictionary(entry => entry.Key, entry => entry.Value);

  /// <summary>
  /// The theme: every asset and material, and the look of the placeholder's room. It has no subthemes; its one zone is the
  /// space around the room, so the room's outer walls count as exterior ones.
  /// </summary>
  /// <returns>The theme.</returns>
  public static ThmTheme Theme() => new()
  {
    Key = DebugKeys.Theme,
    Name = "Debug",
    Description = "Plain colored boxes for tests and tools.",
    Builder = MapBuilderPlaceholder.BuilderName,
    Defaults = Defaults(),
    Assets = [new ThmInclude { Tags = [DebugKeys.OriginTag] }],
    Materials = [new ThmInclude { Tags = [DebugKeys.OriginTag] }],
    Zones = new Dictionary<string, ThmZone> { [DebugKeys.OutdoorsZone] = new() { Name = "Outdoors", Enclosure = EnEnclosure.Open } },
  };

  /// <summary>The default look.</summary>
  private static ThmDefaults Defaults() => new()
  {
    Finishes = new Dictionary<EnSurfaceRole, string>
    {
      [EnSurfaceRole.WallInterior] = DebugKeys.Wallpaper,
      [EnSurfaceRole.WallExterior] = DebugKeys.Facade,
      [EnSurfaceRole.Floor] = DebugKeys.WoodFloor,
      [EnSurfaceRole.Ceiling] = DebugKeys.Ceiling,
      [EnSurfaceRole.Roof] = DebugKeys.Roof,
      [EnSurfaceRole.Underside] = DebugKeys.Fundament,
      [EnSurfaceRole.Railing] = DebugKeys.RailingFinish,
      [EnSurfaceRole.Mass] = DebugKeys.MassFinish,
    },
    BoundaryTypes = new Dictionary<EnBoundaryRole, string>
    {
      [EnBoundaryRole.InteriorWall] = DebugKeys.Wall,
      [EnBoundaryRole.ExteriorWall] = DebugKeys.Wall,
      [EnBoundaryRole.FloorSlab] = DebugKeys.Slab,
      [EnBoundaryRole.RoofSlab] = DebugKeys.Slab,
      [EnBoundaryRole.Railing] = DebugKeys.Railing,
    },
    Panels = new ThmPanelDefaults
    {
      ByType = new Dictionary<string, ThmPanelSet>
      {
        [DebugKeys.Wall] = Panels(DebugKeys.Wall),
        [DebugKeys.ThickWall] = Panels(DebugKeys.ThickWall),
        [DebugKeys.Slab] = Panels(DebugKeys.Slab),
        [DebugKeys.Railing] = new() { TwoSided = DebugKeys.Railing },
      },
    },
    Mass = DebugKeys.MassPanel,
    Openings = new Dictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>>
    {
      [EnOpeningKind.Doorway] = InWalls(DebugKeys.Door),
      [EnOpeningKind.Window] = InWalls(DebugKeys.Window),
    },
    Filler = DebugKeys.Filler,
    Seams = new ThmSeamDefaults
    {
      Floor = DebugKeys.FloorSeam, Wall = DebugKeys.WallSeam, Ceiling = DebugKeys.CeilingSeam, Threshold = DebugKeys.ThresholdSeam,
    },
    Features = new ThmFeatureDefaults
    {
      ByShape = new[] { EnFeatureShape.Straight, EnFeatureShape.UTurn, EnFeatureShape.Spiral }.ToDictionary(shape => shape, DebugKeys.Stairs),
      ByKind = new Dictionary<EnFeatureKind, string> { [EnFeatureKind.Ladder] = DebugKeys.Ladder },
    },
  };

  /// <summary>Panels of a boundary type that has a two-sided one of its own.</summary>
  private static ThmPanelSet Panels(string twoSided) => new() { TwoSided = twoSided, Half = DebugKeys.HalfPanel, Fill = DebugKeys.FillPanel };

  /// <summary>One opening for walls inside and outside.</summary>
  private static IReadOnlyDictionary<EnBoundaryRole, string> InWalls(string key) => new Dictionary<EnBoundaryRole, string>
  {
    [EnBoundaryRole.InteriorWall] = key, [EnBoundaryRole.ExteriorWall] = key,
  };
}
