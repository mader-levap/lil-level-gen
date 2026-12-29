using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Data.Edit.Map;

/// <summary>
/// Input of <see cref="Api.Editor.LevelMapEditor.AddArea"/>: the caller-set fields of a <see cref="LilMapArea"/>.
/// The editor assigns the id, depth, seed and state, links the area to its parent and interns the strings.
/// </summary>
public sealed record LilAreaSpec
{
  /// <summary>Id of the live space the area lies in (may differ from the parent's).</summary>
  public int SpaceId { get; init; }

  /// <summary>Id of the live parent area; 0 for a root.</summary>
  public int ParentId { get; init; }

  /// <summary>Resolves overlapping siblings in the default fill rule; higher wins, ties by lower id.</summary>
  public int Priority { get; init; }

  /// <summary>Normal, or reserved (deliberately empty, never playable).</summary>
  public EnAreaRole Role { get; init; }

  /// <summary>Theme; <see langword="null"/> or empty = inherit.</summary>
  public string? Theme { get; init; }

  /// <summary>Subtheme; <see langword="null"/> or empty = inherit.</summary>
  public string? Subtheme { get; init; }

  /// <summary>Zone; <see langword="null"/> or empty = inherit.</summary>
  public string? Zone { get; init; }

  /// <summary>Builder that will expand the area; <see langword="null"/> or empty = none.</summary>
  public string? Builder { get; init; }

  /// <summary>
  /// Tags, e.g. "s.storey", "f.bathroom": distinct area tags (<see cref="TagNamespaces.IsAreaTag"/>), any order (stored
  /// sorted by string id).
  /// </summary>
  public IReadOnlyList<string> Tags { get; init; } = [];

  /// <summary>Graph nodes the subtree realizes (for a planned area: the contract); non-empty ids, distinct, any order (stored sorted).</summary>
  public IReadOnlyList<Guid> GraphNodeIds { get; init; } = [];

  /// <summary>
  /// Points of interest of the graph handed to the subtree; non-empty ids, distinct, any order (stored sorted). None on a
  /// <see cref="EnAreaRole.Reserved"/> area.
  /// </summary>
  public IReadOnlyList<Guid> PoiIds { get; init; } = [];

  /// <summary>
  /// Degeneration of the area and everything under it, finite and at least 0; <see langword="null"/> = inherit. It can't be
  /// changed later.
  /// </summary>
  public float? Degeneration { get; init; }

  /// <summary>
  /// How worn the area and everything under it looks, 0 (new) to 1; <see langword="null"/> = inherit. It can't be changed later.
  /// </summary>
  public float? Wear { get; init; }
}
