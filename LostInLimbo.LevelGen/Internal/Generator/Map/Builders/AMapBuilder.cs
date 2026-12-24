using System;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders;

/// <summary>
/// A map builder: builds the root of an empty map and expands the planned areas named after it.
/// </summary>
/// <remarks>
/// <para>
/// The generator calls <see cref="BuildRoot"/> while the map has no live space, otherwise
/// <see cref="ExpandArea"/> on the first live planned or building area (by depth, then id) with the builder that area
/// names. Only the root builder (forced or default) answers <see cref="IsComplete"/> and
/// <see cref="EstimateProgress"/>.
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
  /// Entries of the theme catalog this builder can't do without, those of the builders its areas name included. A run with this
  /// root builder is refused when the catalog lacks one. Default: none.
  /// </summary>
  public virtual CatalogNeeds CatalogNeeds => CatalogNeeds.None;

  /// <summary>Finds out whether a catalog has what this builder needs (<see cref="CatalogNeeds"/>). Deterministic.</summary>
  /// <param name="catalog">The catalog.</param>
  /// <returns>The first missing entry as a sentence that names the builder, or null when nothing is missing.</returns>
  public string? FindCatalogProblem(ThmCatalog catalog) => CatalogNeeds.FindMissing(catalog) is { } missing
    ? $"Builder '{Name}' needs {missing}, which the theme catalog doesn't have."
    : null;

  /// <summary>
  /// Builds the root of an empty map (usually a space and its root areas).
  /// </summary>
  /// <param name="context">Context seeded with the world seed.</param>
  public abstract void BuildRoot(MapBuildContext context);

  /// <summary>
  /// Works on one pending area: expands it, finalizes it, or finishes one stage of it. Afterward the area must be
  /// <see cref="EnAreaState.Expanded"/>, <see cref="EnAreaState.Finalized"/>, or <see cref="EnAreaState.Building"/> at a
  /// higher stage than before, below <see cref="MaxAreaSteps"/>.
  /// </summary>
  /// <param name="context">Context seeded with the area's step seed (the area's seed at stage 0).</param>
  /// <param name="area">Live planned or building area naming this builder.</param>
  public abstract void ExpandArea(MapBuildContext context, LilMapArea area);

  /// <summary>
  /// How many <see cref="ExpandArea"/> calls this builder expects an area to take until it is expanded or finalized.
  /// Only an estimate for progress (<see cref="EstimateProgress"/>), never enforced. Default: 1.
  /// </summary>
  /// <param name="context">Context of the query.</param>
  /// <param name="area">Live area naming this builder.</param>
  /// <returns>Expected step count, at least 1.</returns>
  public virtual int AreaSteps(MapBuildContext context, LilMapArea area) => 1;

  /// <summary>
  /// Whether the map is complete. Default: a live space and a live root area exist and no live area is pending.
  /// Realization is not a step: the generator realizes whenever it stops.
  /// </summary>
  /// <param name="context">Context of the query.</param>
  /// <returns>True when map generation is complete.</returns>
  public virtual bool IsComplete(MapBuildContext context)
  {
    var map = context.Map;
    return map.Spaces.Any(space => !space.Removed)
      && map.Areas.Any(area => !area.Removed && area.ParentId == 0)
      && !map.Areas.Any(area => !area.Removed && area.State is EnAreaState.Planned or EnAreaState.Building);
  }

  /// <summary>
  /// Estimates how much of the map phase is done. Default: the mean credit of the live areas, where an expanded or
  /// finalized area counts 1, a planned one 0, and a building one <c>Stage / steps</c>; <c>steps</c> is the
  /// <see cref="AreaSteps"/> of the builder the area names (1 when unknown), raised to <c>Stage + 1</c> so a building
  /// area never counts as done. 0 with no live area, 1 when <see cref="IsComplete"/> holds.
  /// </summary>
  /// <param name="context">Context of the query.</param>
  /// <returns>Fraction from 0 to 1.</returns>
  public virtual float EstimateProgress(MapBuildContext context)
  {
    if (IsComplete(context)) return 1f;
    var live = context.Map.Areas.Where(area => !area.Removed).ToList();
    return live.Count == 0 ? 0f : live.Sum(area => AreaCredit(context, area)) / live.Count;
  }

  /// <summary>How much of a live area is done, from 0 to 1 (see <see cref="EstimateProgress"/>).</summary>
  private static float AreaCredit(MapBuildContext context, LilMapArea area)
  {
    switch (area.State)
    {
      case EnAreaState.Planned:
        return 0f;
      case EnAreaState.Building:
        var builder = context.FindBuilder(context.Map.Strings[area.Builder]);
        var steps = Math.Max(builder?.AreaSteps(context, area) ?? 1, area.Stage + 1);
        return (float)area.Stage / steps;
      default:
        return 1f;
    }
  }
}
