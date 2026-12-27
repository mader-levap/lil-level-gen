using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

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
  /// Entries of the theme catalog this builder can't do without; those of other builders it hands areas to are found through
  /// <see cref="ChildBuilders"/>. Default: none.
  /// </summary>
  public virtual CatalogNeeds CatalogNeeds => CatalogNeeds.None;

  /// <summary>
  /// Names of the builders this one may name in the areas it makes, itself aside. Default: none. Builders may hand areas to each
  /// other, so the names can form cycles.
  /// </summary>
  public virtual IReadOnlyList<string> ChildBuilders => [];

  /// <summary>
  /// Finds out whether a catalog has what a run with this root builder needs. Default: its own <see cref="CatalogNeeds"/>, then
  /// those of all builders reached through <see cref="ChildBuilders"/>, nearest first. A name without a builder is skipped: it
  /// may never be used. Deterministic.
  /// </summary>
  /// <param name="catalog">The catalog.</param>
  /// <param name="style">The run's style; null for none. Only for builders whose needs depend on it.</param>
  /// <param name="findBuilder">Finds a builder by name; null when unknown.</param>
  /// <returns>The first missing entry as a sentence that names the builder needing it, or null when nothing is missing.</returns>
  public virtual string? FindCatalogProblem(ThmCatalog catalog, CnfStyle? style, Func<string, AMapBuilder?> findBuilder)
  {
    var seen = new HashSet<string>(StringComparer.Ordinal) { Name };
    var open = new Queue<AMapBuilder>();
    open.Enqueue(this);
    while (open.Count > 0)
    {
      var builder = open.Dequeue();
      if (builder.CatalogNeeds.FindMissing(catalog) is { } missing)
        return $"Builder '{builder.Name}' needs {missing}, which the theme catalog doesn't have.";
      foreach (var name in builder.ChildBuilders)
        if (seen.Add(name) && findBuilder(name) is { } child) open.Enqueue(child);
    }
    return null;
  }

  /// <summary>
  /// What an area should be like for this builder to give a normal result: its size and its windows. Parents size and place
  /// areas with it before they exist. It is no limit; the builder copes with any area it gets. Default: anything goes.
  /// </summary>
  /// <param name="context">Context of the query; its random generator must not be used.</param>
  /// <param name="request">The area asked about.</param>
  /// <returns>The demand.</returns>
  public virtual RoomDemand Demand(MapBuildContext context, DemandRequest request) => RoomDemand.Any;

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
  /// How many steps this builder expects everything below an area to take, the area's own (<see cref="AreaSteps"/>) aside. Only
  /// areas that don't exist yet count, and sealed ones take no steps. A builder that splits areas estimates it from the floor
  /// area (<see cref="MapBuilderTuning.StepsFor"/>). Only an estimate for progress, never enforced. Default: 0.
  /// </summary>
  /// <param name="context">Context of the query; its random generator must not be used.</param>
  /// <param name="area">Live pending area naming this builder.</param>
  /// <returns>Expected step count, at least 0.</returns>
  public virtual int StepsBelow(MapBuildContext context, LilMapArea area) => 0;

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
  /// Estimates how much of the map phase is done. Default: the steps done (<see cref="Data.Result.Stats.LilStats.Steps"/>)
  /// divided by them plus the steps still expected; 1 only when <see cref="IsComplete"/> holds. A pending area expects what is
  /// left of the <see cref="AreaSteps"/> of the builder it names, at least one, and that builder's <see cref="StepsBelow"/>; one
  /// that names no known builder expects one step.
  /// </summary>
  /// <remarks>
  /// Depends only on the world, so it goes on where it was after a pause or a load. It may fall a little when an estimate was too
  /// low; the generator never publishes a lower value.
  /// </remarks>
  /// <param name="context">Context of the query.</param>
  /// <returns>Fraction from 0 to 1.</returns>
  public virtual float EstimateProgress(MapBuildContext context)
  {
    if (IsComplete(context)) return 1f;
    var expected = 0L;
    foreach (var area in context.Map.Areas)
      if (!area.Removed && area.State is EnAreaState.Planned or EnAreaState.Building) expected += StepsLeft(context, area);
    // Something is always left while the map isn't complete, even when no area is pending.
    var done = context.Stats.Steps;
    return (float)((double)done / (done + Math.Max(expected, 1)));
  }

  /// <summary>Steps still expected for a pending area and everything below it, at least 1 (see <see cref="EstimateProgress"/>).</summary>
  private static long StepsLeft(MapBuildContext context, LilMapArea area)
  {
    if (context.FindBuilder(context.Map.Strings[area.Builder]) is not { } builder) return 1;
    return Math.Max(builder.AreaSteps(context, area) - area.Stage, 1) + (long)builder.StepsBelow(context, area);
  }
}
