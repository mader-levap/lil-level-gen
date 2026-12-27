using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Internal.Generator.Graph;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Theme;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator;

/// <summary>
/// Decides whether a world that did not come from a running generator can be continued by a new one.
/// </summary>
/// <remarks>
/// A generator normally trusts its own world, so everything it relies on after a pause is checked here. Reads the
/// world only. Deterministic.
/// </remarks>
internal static class WorldRestoreCheck
{
  /// <summary>
  /// Finds the first reason why the world can't be continued.
  /// </summary>
  /// <param name="world">World to check. Must not be <see langword="null"/>.</param>
  /// <param name="graphWarnings">
  /// Warnings the graph validation reported when the run passed it; empty before the graph was built or when the
  /// world is refused.
  /// </param>
  /// <returns>The reason as a sentence, or <see langword="null"/> when the world can be continued.</returns>
  public static string? FindProblem(LilWorld world, out IReadOnlyList<LilIssue> graphWarnings)
  {
    graphWarnings = [];
    return FindMissingData(world)
      ?? FindConfigProblem(world.Meta.Config)
      ?? FindPhaseProblem(world)
      ?? FindCatalogProblem(world.Meta.Catalog)
      ?? StyleCheck.FindProblem(world.Meta.Config!.Style, world.Meta.Catalog!)
      ?? StartCheck.FindProblem(world.Meta.Config.Map.Start, world.Meta.Config.Style, world.Meta.Catalog!)
      ?? FindNeedsProblem(world)
      ?? FindGraphProblem(world, ref graphWarnings)
      ?? FindMapProblem(world);
  }

  /// <summary>Reports <see langword="null"/> parts of the world, which even copying it relies on (the map has its own check).</summary>
  private static string? FindMissingData(LilWorld world)
  {
    if (world.Meta is null) return "The world has no meta data.";
    if (world.Stats is null) return "The world has no stats.";
    if (world.Map is null) return "The world has no map.";
    if (world.Graph?.Nodes is null || world.Graph.Edges is null) return "The world has no graph.";
    if (world.Graph.Nodes.Any(IsIncomplete) || world.Graph.Edges.Any(IsIncomplete)) return "The graph has missing (null) data.";
    return null;
  }

  /// <summary>Whether a node or one of its lists or list items is <see langword="null"/>.</summary>
  private static bool IsIncomplete(LilNode? node) =>
    node?.Pois is null || node.Reach is null || node.OpenReach is null
    || node.Pois.Any(poi => poi is null) || node.Reach.Values.Any(solutions => solutions is null);

  /// <summary>Whether an edge or its conditions are <see langword="null"/>.</summary>
  private static bool IsIncomplete(LilEdge? edge) =>
    edge?.Conditions is null || edge.Conditions.Any(condition => condition is null);

  /// <summary>Reports a missing or invalid configuration.</summary>
  private static string? FindConfigProblem(CnfLevelGeneration? config)
  {
    if (config is null) return "The world has no configuration.";
    try
    {
      config.Validate();
      return null;
    }
    catch (ArgumentException exception)
    {
      return $"The configuration is invalid: {exception.Message}";
    }
  }

  /// <summary>
  /// Reports a missing catalog, or one with errors: a world loads with such a catalog, but builders rely on sound data.
  /// Warnings are fine.
  /// </summary>
  private static string? FindCatalogProblem(ThmCatalog? catalog)
  {
    return catalog is null ? "The world has no theme catalog." : CatalogCheck.FindProblem(catalog);
  }

  /// <summary>
  /// Reports an entry the root builder, or one it hands areas to, needs and the catalog lacks. After the map phase nothing is built anymore, so nothing is
  /// needed.
  /// </summary>
  private static string? FindNeedsProblem(LilWorld world) => world.Phase > EnPhase.Map
    ? null
    : MapBuilderRegistry.RootBuilder(world.Meta.Config!.Map.Start)
      .FindCatalogProblem(world.Meta.Catalog!, world.Meta.Config.Style, MapBuilderRegistry.Find);

  /// <summary>Reports a phase that has nothing left to run, or that does not exist.</summary>
  private static string? FindPhaseProblem(LilWorld world)
  {
    if (world.Phase == EnPhase.Completed) return "The world is already complete.";
    return Enum.IsDefined(typeof(EnPhase), world.Phase) ? null : $"The phase {world.Phase} is unknown.";
  }

  /// <summary>
  /// Reports a graph the current phase can't start from: the graph phase needs an empty one (a filled one there failed
  /// its validation), a later phase one that passes the validation its configuration asks for.
  /// </summary>
  private static string? FindGraphProblem(LilWorld world, ref IReadOnlyList<LilIssue> graphWarnings)
  {
    if (world.Phase <= EnPhase.Graph)
      return world.Graph.Nodes.Count == 0 && world.Graph.Edges.Count == 0 ? null : "The graph was built, but it did not pass validation.";

    var result = GraphGenerator.Validate(world.Meta.Config!, world.Graph, CancellationToken.None);
    if (!result.Success) return $"The graph is invalid: {result.Summary()}";

    graphWarnings = result.Issues;
    return null;
  }

  /// <summary>Reports a map that can't be edited, or a pending area nobody can build.</summary>
  private static string? FindMapProblem(LilWorld world)
  {
    var map = world.Map;
    try
    {
      MapIntegrity.ThrowIfBroken(map, null);
      BoundsTracker.CheckNoParentCycles(map, null);
    }
    catch (ArgumentException exception)
    {
      return exception.Message;
    }

    // After the map phase no area is built anymore; the map validator judges what is left.
    return world.Phase > EnPhase.Map ? null : FindUnknownBuilder(map);
  }

  /// <summary>Reports the first live area still to be built whose builder is not registered.</summary>
  private static string? FindUnknownBuilder(LilMap map)
  {
    foreach (var area in map.Areas)
    {
      if (area.Removed || area.State is not (EnAreaState.Planned or EnAreaState.Building)) continue;

      var name = map.Strings[area.Builder];
      if (!MapBuilderRegistry.IsRegistered(name)) return Invariant($"Area {area.Id} needs builder '{name}', which is not registered.");
    }
    return null;
  }
}
