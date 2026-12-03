using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders;

/// <summary>
/// A map builder: builds the root of an empty map and expands the planned areas named after it.
/// </summary>
/// <remarks>
/// <para>
/// The generator calls <see cref="BuildRoot"/> while the map has no live space, otherwise
/// <see cref="ExpandArea"/> on the first live planned area (by depth, then id) with the builder that area names.
/// Only the root builder (forced or default) answers <see cref="IsComplete"/> and <see cref="EstimateProgress"/>.
/// </para>
/// <para>Builders must be stateless and deterministic: all randomness comes from the context.</para>
/// </remarks>
internal abstract class AMapBuilder
{
  /// <summary>Registered name, stored in <see cref="LilMapArea.Builder"/> of the areas it should expand.</summary>
  public abstract string Name { get; }

  /// <summary>
  /// Builds the root of an empty map (usually a space and its root areas).
  /// </summary>
  /// <param name="context">Context seeded with the world seed.</param>
  public abstract void BuildRoot(MapBuildContext context);

  /// <summary>
  /// Expands or finalizes one planned area; afterwards the area must not be <see cref="EnAreaState.Planned"/>.
  /// </summary>
  /// <param name="context">Context seeded with the area's seed.</param>
  /// <param name="area">Live planned area naming this builder.</param>
  public abstract void ExpandArea(MapBuildContext context, LilMapArea area);

  /// <summary>
  /// Whether the map is complete. Default: a live space and a live root area exist, no live area is planned and the
  /// map is <see cref="LilMap.Realized"/>.
  /// </summary>
  /// <param name="context">Context of the query.</param>
  /// <returns>True when map generation is complete.</returns>
  public virtual bool IsComplete(MapBuildContext context)
  {
    var map = context.Map;
    return map.Spaces.Any(space => !space.Removed)
      && map.Areas.Any(area => !area.Removed && area.ParentId == 0)
      && !map.Areas.Any(area => !area.Removed && area.State == EnAreaState.Planned)
      && map.Realized;
  }

  /// <summary>
  /// Estimates how much of the map phase is done. Default: <c>processed / (processed + planned + 1)</c> over live
  /// areas, where processed areas are expanded or finalized and the 1 stands for realization;
  /// 1 when <see cref="IsComplete"/> holds.
  /// </summary>
  /// <param name="context">Context of the query.</param>
  /// <returns>Fraction from 0 to 1.</returns>
  public virtual float EstimateProgress(MapBuildContext context)
  {
    if (IsComplete(context)) return 1f;
    var live = context.Map.Areas.Where(area => !area.Removed).ToList();
    var planned = live.Count(area => area.State == EnAreaState.Planned);
    var processed = live.Count - planned;
    return (float)processed / (processed + planned + 1);
  }
}
