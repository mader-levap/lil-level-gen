using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;

/// <summary>
/// Outer boxes (<see cref="LilFeatureSpec.OuterMin"/>, <see cref="LilFeatureSpec.OuterMax"/>) for features, so builders
/// size them to the walls around them. All in meters, relative to the feature box's minimum corner. Deterministic.
/// </summary>
internal static class FeatureSizing
{
  /// <summary>
  /// The outer box of a staircase as wide as the room between the walls beside it allows without leaving its cells: on
  /// each side across its direction it ends at the surface of the thickest movement-blocking wall along that side (or at
  /// the frame of an opening in it that stands out further), or at the cells' edge where there is none. So it is drawn
  /// neither into a wall nor into the cells beside it. Full length and height. Add the openings beside the stairs
  /// first: only frames already in the map are seen. Not for a <see cref="EnFeatureShape.Spiral"/>, which fills its box.
  /// </summary>
  /// <param name="map">The map, its walls already written; boundary type indices must be sound.</param>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="box">The staircase's box, within the coordinate limits.</param>
  /// <param name="direction">Its cardinal direction.</param>
  /// <returns>Minimum and maximum corner, or null when the walls leave no width.</returns>
  public static (Vector3 Min, Vector3 Max)? StairsBetweenWalls(LilMap map, int spaceId, LilBox box, EnDir direction)
  {
    var axis = direction.GetOffset().X != 0 ? EnDimension.Y : EnDimension.X;
    var limits = DrawnFit.Limits(map, map.Spaces[spaceId - 1].CreateAccessor(), box, axis);
    var size = DrawnFit.ToVector(box.Size);
    float corner = DrawnFit.Get(box.Min, axis);
    var low = MathF.Max(limits.Min.Soft - corner, 0f);
    var high = MathF.Min(limits.Max.Soft - corner, DrawnFit.Get(size, axis));
    if (high - low <= MapTolerances.PositionEpsilon) return null;
    return (DrawnFit.With(Vector3.Zero, axis, low), DrawnFit.With(size, axis, high));
  }

  /// <summary>
  /// The outer box of a wall-mounted ladder: its width centered in its box along the wall, its depth from the mount's
  /// side (drawing moves it on to the wall's surface), full height.
  /// </summary>
  /// <param name="box">The ladder's box.</param>
  /// <param name="mount">The wall side it hangs on.</param>
  /// <param name="width">Width along the wall, meters; above 0 and at most the box's.</param>
  /// <param name="depth">Depth off the wall's surface, the gap behind the ladder included, meters; above 0 and at most the box's.</param>
  /// <returns>Minimum and maximum corner.</returns>
  /// <exception cref="ArgumentOutOfRangeException">The mount is no wall, or a measure is out of range.</exception>
  public static (Vector3 Min, Vector3 Max) LadderOnWall(LilBox box, EnMount mount, float width, float depth)
  {
    if (!mount.IsWall()) throw new ArgumentOutOfRangeException(nameof(mount), mount, "Not a wall side.");
    var size = DrawnFit.ToVector(box.Size);
    var across = DrawnFit.MountAxis(mount);
    var along = across == EnDimension.X ? EnDimension.Y : EnDimension.X;
    var (boxWidth, boxDepth) = (DrawnFit.Get(size, along), DrawnFit.Get(size, across));
    if (!(width > 0f && width <= boxWidth)) throw new ArgumentOutOfRangeException(nameof(width), width, Invariant($"Must be above 0 and at most {boxWidth}."));
    if (!(depth > 0f && depth <= boxDepth)) throw new ArgumentOutOfRangeException(nameof(depth), depth, Invariant($"Must be above 0 and at most {boxDepth}."));
    var min = DrawnFit.With(Vector3.Zero, along, (boxWidth - width) / 2);
    var max = DrawnFit.With(size, along, (boxWidth + width) / 2);
    return DrawnFit.IsPositive(mount)
      ? (DrawnFit.With(min, across, boxDepth - depth), max)
      : (min, DrawnFit.With(max, across, depth));
  }
}
