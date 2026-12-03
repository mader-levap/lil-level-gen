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
/// <see cref="ExpandArea"/> on the first live planned or building area (by depth, then id) with the builder that area
/// names.
/// Only the root builder (forced or default) answers <see cref="IsComplete"/> and <see cref="EstimateProgress"/>.
/// </para>
/// <para>
/// Builders must be stateless and deterministic: all randomness comes from the context. A builder that works on an
/// area over several steps keeps its progress in the map: <see cref="Api.Editor.LevelMapEditor.AdvanceArea"/> makes the
/// area <see cref="EnAreaState.Building"/> and counts its <see cref="LilMapArea.Stage"/>, so pause, resume and world
/// copies continue where it left off.
/// </para>
/// </remarks>
internal abstract class AMapBuilder
{
  /// <summary>
  /// Most steps one area may take: a building area that reaches this stage without being finished fails the step,
  /// so a builder that keeps advancing an area can't run forever. Far above what any builder needs.
  /// </summary>
  public const int MaxAreaSteps = 1000;

  /// <summary>Registered name, stored in <see cref="LilMapArea.Builder"/> of the areas it should expand.</summary>
  public abstract string Name { get; }

  /// <summary>
  /// Builds the root of an empty map (usually a space and its root areas).
  /// </summary>
  /// <param name="context">Context seeded with the world seed.</param>
  public abstract void BuildRoot(MapBuildContext context);

  /// <summary>
  /// Works on one pending area: expands it, finalizes it, or finishes one stage of it. Afterwards the area must be
  /// <see cref="EnAreaState.Expanded"/>, <see cref="EnAreaState.Finalized"/>, or <see cref="EnAreaState.Building"/> at a
  /// higher stage than before, below <see cref="MaxAreaSteps"/>.
  /// </summary>
  /// <param name="context">Context seeded with the area's step seed (the area's seed at stage 0).</param>
  /// <param name="area">Live planned or building area naming this builder.</param>
  public abstract void ExpandArea(MapBuildContext context, LilMapArea area);

  /// <summary>
  /// Whether the map is complete. Default: a live space and a live root area exist, no live area is pending and the
  /// map is <see cref="LilMap.Realized"/>.
  /// </summary>
  /// <param name="context">Context of the query.</param>
  /// <returns>True when map generation is complete.</returns>
  public virtual bool IsComplete(MapBuildContext context)
  {
    var map = context.Map;
    return map.Spaces.Any(space => !space.Removed)
      && map.Areas.Any(area => !area.Removed && area.ParentId == 0)
      && !map.Areas.Any(area => !area.Removed && area.State is EnAreaState.Planned or EnAreaState.Building)
      && map.Realized;
  }

  /// <summary>
  /// Estimates how much of the map phase is done. Default: <c>processed / (processed + pending + 1)</c> over live
  /// areas, where processed areas are expanded or finalized, pending ones are planned or building, and the 1 stands
  /// for realization;
  /// 1 when <see cref="IsComplete"/> holds.
  /// </summary>
  /// <param name="context">Context of the query.</param>
  /// <returns>Fraction from 0 to 1.</returns>
  public virtual float EstimateProgress(MapBuildContext context)
  {
    if (IsComplete(context)) return 1f;
    var live = context.Map.Areas.Where(area => !area.Removed).ToList();
    var pending = live.Count(area => area.State is EnAreaState.Planned or EnAreaState.Building);
    var processed = live.Count - pending;
    return (float)processed / (processed + pending + 1);
  }
}
