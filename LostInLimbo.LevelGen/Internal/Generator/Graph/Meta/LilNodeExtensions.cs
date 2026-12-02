using System;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;

namespace LostInLimbo.LevelGen.Internal.Generator.Graph.Meta;

/// <summary>
/// POI lookups and the edge-capacity rule on a <see cref="LilNode"/>, shared by builders, processors and the validator.
/// </summary>
/// <remarks>
/// Extension methods: called as <c>node.HasPoi(type)</c>, yet they add nothing to the public
/// <see cref="LilNode"/> contract. POIs are scanned in list order, so results are deterministic.
/// </remarks>
internal static class LilNodeExtensions
{
  /// <summary>
  /// Checks whether a node holds at least one POI of the given type.
  /// </summary>
  /// <param name="node">Node to check.</param>
  /// <param name="type">POI type to look for.</param>
  /// <returns>True when such a POI exists.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="node"/> is null.</exception>
  public static bool HasPoi(this LilNode node, EnPoiType type)
  {
    return node.FindPoi(type) != null;
  }

  /// <summary>
  /// Finds the first POI of the given type in a node.
  /// </summary>
  /// <param name="node">Node to search.</param>
  /// <param name="type">POI type to look for.</param>
  /// <returns>The first matching POI in list order, or <see langword="null"/> when there is none.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="node"/> is null.</exception>
  public static LilPoi? FindPoi(this LilNode node, EnPoiType type)
  {
    if (node is null) throw new ArgumentNullException(nameof(node));

    foreach (var poi in node.Pois)
    {
      if (poi.Type == type) return poi;
    }

    return null;
  }

  /// <summary>
  /// Checks whether a node may hold the given total number of relationships under its
  /// <see cref="LilNode.MaxEdges"/> hard cap; a negative cap means no limit.
  /// </summary>
  /// <param name="node">Node to check.</param>
  /// <param name="edgeCount">Total relationship count to test, including any the caller plans to add.</param>
  /// <returns>True when the cap is negative or <paramref name="edgeCount"/> does not exceed it.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="node"/> is null.</exception>
  public static bool HasEdgeCapacity(this LilNode node, int edgeCount)
  {
    if (node is null) throw new ArgumentNullException(nameof(node));

    return node.MaxEdges < 0 || edgeCount <= node.MaxEdges;
  }
}
