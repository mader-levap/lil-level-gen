using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Graph;

namespace LostInLimbo.LevelGen.Internal.Generator.Graph.Meta;

/// <summary>
/// Whole-graph lookups on a <see cref="LilGraph"/>, shared by the metadata pass and the validator.
/// </summary>
/// <remarks>
/// Extension methods: called as <c>graph.CollectRequiredPois()</c>, yet they add nothing to the public
/// <see cref="LilGraph"/> contract. Pure and deterministic.
/// </remarks>
internal static class LilGraphExtensions
{
  /// <summary>
  /// Collects every POI identifier that at least one passage condition requires.
  /// </summary>
  /// <param name="graph">Graph whose passages are scanned.</param>
  /// <returns>
  /// Identifiers of all required POIs; empty when no passage has a condition. The result is a set
  /// meant for membership tests, so its iteration order must not affect output.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="graph"/> is null.</exception>
  public static HashSet<Guid> CollectRequiredPois(this LilGraph graph)
  {
    if (graph is null) throw new ArgumentNullException(nameof(graph));

    var required = new HashSet<Guid>();
    foreach (var edge in graph.Edges)
    {
      foreach (var condition in edge.Conditions)
        required.Add(condition.RequiresPoi);
    }

    return required;
  }
}
