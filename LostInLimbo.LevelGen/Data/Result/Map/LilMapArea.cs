using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// One area (building, storey, flat, room...) in the builder hierarchy. Carries theme, tags and
/// graph links, and records which builder handles it and how far it got. Its shape is the set of
/// cells owned by its leaf descendants (see <see cref="LilSpace.GetOwner"/>).
/// </summary>
public sealed record LilMapArea : IMapObject
{
  /// <inheritdoc/>
  public int Id { get; set; }

  /// <inheritdoc/>
  public bool Removed { get; set; }

  /// <summary>Parent area id; 0 for a root.</summary>
  public int ParentId { get; set; }

  /// <summary>Depth in the tree; 0 for roots.</summary>
  public int Depth { get; set; }

  /// <summary>Resolves overlapping siblings in the default fill rule; higher wins, ties by lower id.</summary>
  public int Priority { get; set; }

  /// <summary>Id of the space the area lies in.</summary>
  public int SpaceId { get; set; }

  /// <summary>Normal, or reserved (deliberately empty, never playable).</summary>
  public EnAreaRole Role { get; set; }

  /// <summary>Tight box of cells owned by it and its same-space descendants; <see langword="null"/> when none.</summary>
  public LilBox? Bounds { get; set; }

  /// <summary>Theme (string id); 0 = inherit. Read effective values through <see cref="Api.Map.LevelMapQueries.ResolveTheme"/>.</summary>
  public int Theme { get; set; }

  /// <summary>Subtheme (string id); 0 = inherit.</summary>
  public int Subtheme { get; set; }

  /// <summary>Zone (string id); 0 = inherit.</summary>
  public int Zone { get; set; }

  /// <summary>Builder that expanded or will expand it (string id); not inherited.</summary>
  public int Builder { get; set; }

  /// <summary>Seed derived from the parent seed and child index (roots: world seed and root index).</summary>
  public long Seed { get; set; }

  /// <summary>
  /// Tags (string ids), e.g. "s.storey", "f.bathroom": area tags only (<see cref="TagNamespaces.IsAreaTag"/>); sorted
  /// ascending; not inherited.
  /// </summary>
  public List<int> Tags { get; set; } = new();

  /// <summary>Graph nodes this subtree realizes; sorted ascending. Finalized leaf: at most one; planned: the contract.</summary>
  public List<Guid> GraphNodeIds { get; set; } = new();

  /// <summary>
  /// Points of interest of the graph handed to this subtree; sorted ascending. Each is handed to one child only, down to
  /// the leaf its entity stands in. None on a <see cref="EnAreaRole.Reserved"/> area.
  /// </summary>
  public List<Guid> PoiIds { get; set; } = new();

  /// <summary>
  /// Outer walls of the building this area is, or of an area started without a building; empty on every other area. Set
  /// once, by the builder that writes the walls (<see cref="Api.Editor.LevelMapEditor.SetFacades"/>). They don't overlap.
  /// </summary>
  public List<LilFacade> Facades { get; set; } = new();

  /// <summary>Child area ids, ascending; removed children included (they keep sibling seed indices stable).</summary>
  public List<int> ChildIds { get; set; } = new();

  /// <summary>How far its builder got.</summary>
  public EnAreaState State { get; set; }

  /// <summary>
  /// Progress of a <see cref="EnAreaState.Building"/> area, counted from 1; each builder decides what its stages
  /// mean. 0 in every other state.
  /// </summary>
  public int Stage { get; set; }

  /// <summary>
  /// Degeneration of the area and everything under it, at least 0, replacing the inherited value; <see langword="null"/> =
  /// inherit. Written only when the area is added. Read effective values through
  /// <see cref="Api.Map.LevelMapQueries.ResolveDegeneration"/>.
  /// </summary>
  public float? Degeneration { get; set; }

  /// <summary>
  /// How worn the area and everything under it looks, 0 (new) to 1, replacing the inherited value; <see langword="null"/> =
  /// inherit. Written only when the area is added. Read effective values through
  /// <see cref="Api.Map.LevelMapQueries.ResolveWear"/>.
  /// </summary>
  public float? Wear { get; set; }
}
