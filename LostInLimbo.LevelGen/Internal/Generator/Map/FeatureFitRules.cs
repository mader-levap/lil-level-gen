using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Serialization;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// Collision rules of features as drawn (<see cref="DrawnFit.OfFeature"/>), shared by the map editor and the validator:
/// a feature against the walls beside it, against other features, and against entities. Deterministic.
/// </summary>
/// <remarks>
/// A feature takes part when it is live, of a defined kind, with a box within the coordinate limits, sound outer and
/// inner boxes and a feasible fit; one that doesn't fit is reported on its own (<see cref="Data.Status.EnIssueCode.MapFeatureTooNarrow"/>)
/// and left out of the rest. Two features collide when their drawn boxes overlap by more than
/// <see cref="MapTolerances.PositionEpsilon"/> on every axis. An entity collides with a feature when its drawn box
/// (<see cref="DrawnOverlapRules.Participant.Drawn"/>) overlaps the feature's, unless its root's footprint meets the
/// feature's box (the chain may stand in a feature cell; an item carried there goes with it). Each search looks in the
/// searcher's drawn cells grown by one cell: a drawn box reaches at most one cell past its own cells.
/// </remarks>
internal static class FeatureFitRules
{
  /// <summary>Whether a feature's fit can be computed (see the remarks of <see cref="FeatureFitRules"/>, fit aside).</summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="feature">The feature.</param>
  /// <returns>True when it can be fitted.</returns>
  public static bool IsFittable(LilMap map, LilFeature feature) =>
    !feature.Removed && EnumBytes.IsDefined(feature.Kind) && feature.Box.IsWithinLimits
    && feature.SpaceId >= 1 && feature.SpaceId <= map.Spaces.Count && !map.Spaces[feature.SpaceId - 1].Removed
    && (feature.Kind != EnFeatureKind.Ladder || EnumBytes.IsDefined(feature.Mount))
    && MapRules.IsValidFeatureOuter(feature) && MapRules.IsValidFeatureInner(feature);

  /// <summary>A feature's drawn box, or null when it takes no part (see the remarks of <see cref="FeatureFitRules"/>).</summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="feature">The feature.</param>
  /// <returns>Minimum and maximum corner, meters, or null.</returns>
  public static (Vector3 Min, Vector3 Max)? DrawnBoxOf(LilMap map, LilFeature feature)
  {
    if (!IsFittable(map, feature)) return null;
    var fit = DrawnFit.OfFeature(map, feature);
    return fit.Feasible ? DrawnFit.DrawnBox(feature, fit) : null;
  }

  /// <summary>The ids of the features with a cell in a box of cells (feature cells' ids), ascending.</summary>
  /// <param name="space">The space.</param>
  /// <param name="cells">The cells; those outside the coordinate limits are skipped.</param>
  /// <returns>The ids.</returns>
  public static SortedSet<int> FeaturesIn(LilSpace space, LilBox cells)
  {
    var result = new SortedSet<int>();
    foreach (var cell in cells.Cells())
    {
      if (!CoordinateLimits.IsCellInLimits(cell)) continue;
      var value = space.GetCell(cell);
      if (value.Fill == EnCellFill.Feature && value.Feature > 0) result.Add(value.Feature);
    }
    return result;
  }

  /// <summary>The cells to search around a box drawn from a box of cells: both, grown by one cell.</summary>
  /// <param name="cells">The logical cells (footprint or feature box).</param>
  /// <param name="min">Minimum corner of the drawn box, meters.</param>
  /// <param name="max">Maximum corner of the drawn box, meters.</param>
  /// <returns>The cells.</returns>
  public static LilBox SearchCells(LilBox cells, Vector3 min, Vector3 max)
  {
    var drawn = EntityPlacementRules.DrawnCells(cells, min, max);
    return new LilBox(new LilPoint(drawn.Min.X - 1, drawn.Min.Y - 1, drawn.Min.Z - 1), new LilPoint(drawn.Size.X + 2, drawn.Size.Y + 2, drawn.Size.Z + 2));
  }

  /// <summary>Whether two axis-aligned drawn boxes overlap by more than the position epsilon on every axis.</summary>
  /// <param name="a">One box.</param>
  /// <param name="b">The other.</param>
  /// <returns>True when they overlap.</returns>
  public static bool BoxesOverlap((Vector3 Min, Vector3 Max) a, (Vector3 Min, Vector3 Max) b)
  {
    var overlap = Vector3.Min(a.Max, b.Max) - Vector3.Max(a.Min, b.Min);
    return overlap.X > MapTolerances.PositionEpsilon && overlap.Y > MapTolerances.PositionEpsilon && overlap.Z > MapTolerances.PositionEpsilon;
  }

  /// <summary>Whether an entity hits a feature (see the remarks of <see cref="FeatureFitRules"/>).</summary>
  /// <param name="entity">The entity as the overlap test sees it.</param>
  /// <param name="feature">The feature.</param>
  /// <param name="drawn">The feature's drawn box (<see cref="DrawnBoxOf"/>).</param>
  /// <returns>True when they collide.</returns>
  public static bool EntityHits(DrawnOverlapRules.Participant entity, LilFeature feature, (Vector3 Min, Vector3 Max) drawn)
  {
    if (entity.RootCells.Intersects(feature.Box)) return false;
    return StackingRules.BoxesOverlap(entity.Drawn, OrientedBox.AxisAligned(drawn.Min, drawn.Max));
  }
}
