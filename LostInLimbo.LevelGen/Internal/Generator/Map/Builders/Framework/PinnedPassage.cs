using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>
/// A passage that already leads into an area: whoever splits the area must give its cells to a part that holds the node the
/// passage belongs to, and end no partition there.
/// </summary>
internal sealed record PinnedPassage
{
  /// <summary>The passage.</summary>
  public LilPassage Passage { get; init; } = new();

  /// <summary>Area at its other end, as the passage names it.</summary>
  public int OtherAreaId { get; init; }

  /// <summary>Graph edge it realizes; null for a purely architectural one.</summary>
  public LilEdge? Edge { get; init; }

  /// <summary>
  /// Nodes the cells may belong to, ascending. With an edge, its ends that the area holds: usually one, two when the area holds
  /// both. Without one, the nodes the area shares with what lies on the other side, since such a passage may not join two nodes.
  /// Empty when the area holds none of them.
  /// </summary>
  public IReadOnlyList<Guid> NodeIds { get; init; } = [];

  /// <summary>Cells of the area the passage touches, in (Z, Y, X) order; at least one.</summary>
  public IReadOnlyList<LilPoint> Cells { get; init; } = [];

  /// <summary>
  /// Whether one of <see cref="Cells"/> in the right part is enough: so for an open border, which stays a way through while any
  /// of its faces is left. An opening, feature or portal needs all its cells in one part.
  /// </summary>
  public bool IsAnyCellEnough { get; init; }
}
