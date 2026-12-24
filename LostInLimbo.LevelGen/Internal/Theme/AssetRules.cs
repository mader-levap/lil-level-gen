using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelGen.Internal.Theme;

/// <summary>Rules about single assets and boundary types: what they fit and how unset fields resolve. Deterministic.</summary>
internal static class AssetRules
{
  /// <summary>Tag of things that may stand on a table; gives an asset without rest faces <see cref="EnRestFaces.Bottom"/>.</summary>
  public const string TabletopTag = "t.tabletop";

  /// <summary>Tag of disguised openings.</summary>
  public const string SecretTag = "g.secret";

  /// <summary>
  /// The faces an entity asset may rest on when carried: those it sets, otherwise <see cref="EnRestFaces.Bottom"/> with
  /// <see cref="TabletopTag"/> and none without.
  /// </summary>
  /// <param name="asset">The asset.</param>
  /// <returns>The faces.</returns>
  public static EnRestFaces RestFacesOf(ThmAsset asset) =>
    asset.RestFaces ?? (asset.Tags.Contains(TabletopTag) ? EnRestFaces.Bottom : EnRestFaces.None);

  /// <summary>The kind of boundary that has a role.</summary>
  /// <param name="role">The role.</param>
  /// <returns>The kind.</returns>
  public static EnBoundaryKind KindOf(EnBoundaryRole role) => role switch
  {
    EnBoundaryRole.InteriorWall or EnBoundaryRole.ExteriorWall => EnBoundaryKind.Wall,
    EnBoundaryRole.FloorSlab or EnBoundaryRole.RoofSlab => EnBoundaryKind.Slab,
    EnBoundaryRole.Railing => EnBoundaryKind.Railing,
    _ => EnBoundaryKind.None,
  };

  /// <summary>Whether one sees through a boundary type (glass, mesh, a railing).</summary>
  /// <param name="type">The boundary type.</param>
  /// <returns>True without <see cref="EnBoundaryFlags.BlocksSight"/>.</returns>
  public static bool IsSeeThrough(ThmBoundaryType type) => (type.Flags & EnBoundaryFlags.BlocksSight) == 0;

  /// <summary>Whether a panel or half panel covers a boundary type, by its key or its kind.</summary>
  /// <param name="panel">The panel.</param>
  /// <param name="typeKey">Key of the boundary type.</param>
  /// <param name="kind">Kind of the boundary type.</param>
  /// <returns>True when it fits.</returns>
  public static bool FitsBoundaryType(ThmAsset panel, string typeKey, EnBoundaryKind kind) =>
    panel.Fits is { } fits && (fits.BoundaryTypes.Contains(typeKey) || fits.BoundaryKinds.Contains(kind));

  /// <summary>Whether a panel or half panel covers every boundary type of a kind.</summary>
  /// <param name="panel">The panel.</param>
  /// <param name="kind">The kind.</param>
  /// <returns>True when it fits.</returns>
  public static bool FitsBoundaryKind(ThmAsset panel, EnBoundaryKind kind) =>
    panel.Fits is { } fits && fits.BoundaryKinds.Contains(kind);

  /// <summary>Whether an opening asset can be an opening kind in a boundary kind.</summary>
  /// <param name="opening">The opening asset.</param>
  /// <param name="kind">Opening kind.</param>
  /// <param name="boundary">Kind of the boundary it is in.</param>
  /// <returns>True when it fits.</returns>
  public static bool FitsOpening(ThmAsset opening, EnOpeningKind kind, EnBoundaryKind boundary) =>
    opening.Fits is { } fits && fits.Openings.TryGetValue(kind, out var boundaries) && boundaries.Contains(boundary);

  /// <summary>Whether a dressing asset dresses an opening kind.</summary>
  /// <param name="dressing">The dressing asset.</param>
  /// <param name="kind">Opening kind.</param>
  /// <returns>True when it fits.</returns>
  public static bool FitsDressing(ThmAsset dressing, EnOpeningKind kind) => dressing.Fits is { } fits && fits.Dresses.Contains(kind);

  /// <summary>Whether a feature asset can be a feature kind; one that names no kinds can be any.</summary>
  /// <param name="feature">The feature asset.</param>
  /// <param name="kind">Feature kind.</param>
  /// <returns>True when it fits.</returns>
  public static bool FitsFeatureKind(ThmAsset feature, EnFeatureKind kind) =>
    feature.Fits is not { FeatureKinds: { Count: > 0 } kinds } || kinds.Contains(kind);

  /// <summary>Whether a feature asset can be stairs of a shape; one that names no shapes can be any.</summary>
  /// <param name="feature">The feature asset.</param>
  /// <param name="shape">Stair shape.</param>
  /// <returns>True when it fits.</returns>
  public static bool FitsStairShape(ThmAsset feature, EnFeatureShape shape) =>
    FitsFeatureKind(feature, EnFeatureKind.Stairs) && (feature.Fits is not { Shapes: { Count: > 0 } shapes } || shapes.Contains(shape));
}
