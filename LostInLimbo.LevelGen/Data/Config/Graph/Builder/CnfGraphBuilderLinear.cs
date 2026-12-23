using System;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Data.Config.Graph.Builder;

/// <summary>
/// <para>Configuration of the Linear graph builder (<see cref="EnGraphBuilder.Linear"/>): degree caps,
/// condition limits and skip distance.</para>
/// </summary>
public sealed record CnfGraphBuilderLinear
{
  #region Defaults

  /// <summary>Default instance.</summary>
  public static CnfGraphBuilderLinear Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>
  /// Maximum number of relationships a node may have, counting skeleton and extra
  /// relationships together. Assigned to every node as its <see cref="LilNode.MaxEdges"/>
  /// hard cap.
  /// <para>Must be at least 2: every inner node of the chain links to both its neighbors.</para>
  /// </summary>
  public int MaxEdges { get; init; } = 5;

  /// <summary>
  /// Maximum number of extra relationships a node may gain in the extra-relationships phase (inclusive).
  /// Important: incoming and outgoing relationships are counted separately.
  /// </summary>
  public int MaxExtraDegree { get; init; } = 2;

  /// <summary>Maximum number of conditions that a single relationship can have.</summary>
  public int MaxConditionPerRel { get; init; } = 3;

  /// <summary>
  /// Maximum distance between the solution and the guarded node's chain predecessor (so at most
  /// <c>MaxConditionDistance + 1</c> from the guarded node).
  /// <para>Must be within [0, <see cref="CnfGraph.MaxSize"/>].</para>
  /// </summary>
  public int MaxConditionDistance { get; init; } = 3;

  /// <summary>
  /// Maximum number of nodes that can be skipped by an extra relationship.
  /// <para>Must be within [0, <see cref="CnfGraph.MaxSize"/>].</para>
  /// </summary>
  public int MaxSkipDistance { get; init; } = 2;

  /// <summary>
  /// Chance (0 to 1) that a skip relationship crossing a guarded cut stays unguarded, so it
  /// bypasses that obstacle. Rolled per obstacle and crossing skip relationship; direct entries
  /// from the guarded node's chain predecessor are always guarded.
  /// </summary>
  public float ChanceObstacleBypass { get; init; } = 0.05f;

  /// <summary>
  /// Chance (0 to 1) that the extra-relationship pass keeps a free slot under
  /// <see cref="MaxEdges"/> for every requested secret node. Rolled once per graph, and only
  /// when the free slots run short (another extra relationship would use a slot a secret
  /// needs); otherwise extra relationships take priority and secrets may find no host.
  /// </summary>
  public float ChanceReserveSecretSlots { get; init; } = 0.5f;

  #endregion

  #region Helpers

  /// <summary>
  /// Checks that this config can be used for generation.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A value is out of range.</exception>
  public void Validate()
  {
    ConfigChecks.AtLeast(MaxEdges, 2, nameof(MaxEdges));
    ConfigChecks.AtLeast(MaxExtraDegree, 0, nameof(MaxExtraDegree));
    ConfigChecks.AtLeast(MaxConditionPerRel, 1, nameof(MaxConditionPerRel));
    ConfigChecks.AtLeast(MaxConditionDistance, 0, nameof(MaxConditionDistance));
    ConfigChecks.AtMost(MaxConditionDistance, CnfGraph.MaxSize, nameof(MaxConditionDistance));
    ConfigChecks.AtLeast(MaxSkipDistance, 0, nameof(MaxSkipDistance));
    ConfigChecks.AtMost(MaxSkipDistance, CnfGraph.MaxSize, nameof(MaxSkipDistance));
    ConfigChecks.Chance(ChanceObstacleBypass, nameof(ChanceObstacleBypass));
    ConfigChecks.Chance(ChanceReserveSecretSlots, nameof(ChanceReserveSecretSlots));
  }

  #endregion
}
