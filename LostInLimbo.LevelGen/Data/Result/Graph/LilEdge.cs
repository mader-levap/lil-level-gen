using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Graph.En;

namespace LostInLimbo.LevelGen.Data.Result.Graph;

/// <summary>
/// Passage between two places (nodes) in the level graph.
/// </summary>
/// <remarks>
/// <para>
/// Relationships represent passages between places. A passage can be a single door or the
/// entire width of an open level; that physical detail belongs to the map, not the graph.
/// </para>
/// <para>
/// <see cref="Conditions"/> being empty means an open (always traversable) passage.
/// Multiple conditions mean all of them must be met, e.g. a door requiring both red and
/// blue keys. See <see cref="LilCondition"/> for how conditions reference POIs.
/// </para>
/// <para>
/// Scalar properties are init-only; <see cref="Conditions"/> is a mutable list that a
/// <c>with</c> copy shares with the original (copy the owning world with
/// <see cref="WorldCopy.Copy"/> for a detached copy). Invariants (enforced by
/// <see cref="LostInLimbo.LevelGen.Api.Graph.LevelGraphValidation"/>): <see cref="Id"/> must not be
/// <see cref="Guid.Empty"/> and must be unique; <see cref="From"/>
/// and <see cref="To"/> must reference existing nodes and must differ from each other.
/// </para>
/// </remarks>
public sealed record LilEdge
{
  /// <summary>
  /// Unique identifier of this edge. Assigned by the generator; must not be <see cref="Guid.Empty"/>.
  /// </summary>
  public required Guid Id { get; init; }

  /// <summary>Identifier of the source node.</summary>
  public required Guid From { get; init; }
  /// <summary>Identifier of the destination node.</summary>
  public required Guid To { get; init; }

  /// <summary>Direction of this passage.</summary>
  public EnPassageDirection Direction { get; init; } = EnPassageDirection.Bidirectional;

  /// <summary>If true, this relationship can represent only one physical passage.
  /// False means multiple passages can exist (though it is up to the map generator).</summary>
  public bool Chokepoint { get; init; } = false;

  /// <summary>If true, this is a secret passage.</summary>
  public bool Secret { get; init; } = false;

  /// <summary>
  /// Requirements that must be met before this passage can be used. Empty list means an open
  /// (always traversable) passage. All listed conditions must be met.
  /// </summary>
  public List<LilCondition> Conditions { get; init; } = new();
}
