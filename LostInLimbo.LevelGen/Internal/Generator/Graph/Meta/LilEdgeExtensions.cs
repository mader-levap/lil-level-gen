using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Graph;

namespace LostInLimbo.LevelGen.Internal.Generator.Graph.Meta;

/// <summary>
/// Condition checks on a <see cref="LilEdge"/>, shared by the key-door floods of the metadata pass and the validator.
/// </summary>
/// <remarks>
/// Extension methods: called as <c>edge.IsOpenWith(held)</c>, yet they add nothing to the public
/// <see cref="LilEdge"/> contract. Pure and deterministic.
/// </remarks>
internal static class LilEdgeExtensions
{
  /// <summary>
  /// Checks whether a passage can be crossed while holding the given POIs.
  /// </summary>
  /// <param name="edge">Passage to check.</param>
  /// <param name="held">Ids of the POIs held so far.</param>
  /// <returns>True when every condition of the passage requires a held POI; an unconditioned passage is always open.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="edge"/> or <paramref name="held"/> is null.</exception>
  public static bool IsOpenWith(this LilEdge edge, HashSet<Guid> held)
  {
    if (edge is null) throw new ArgumentNullException(nameof(edge));
    if (held is null) throw new ArgumentNullException(nameof(held));

    foreach (var condition in edge.Conditions)
    {
      if (!held.Contains(condition.RequiresPoi)) return false;
    }

    return true;
  }
}
