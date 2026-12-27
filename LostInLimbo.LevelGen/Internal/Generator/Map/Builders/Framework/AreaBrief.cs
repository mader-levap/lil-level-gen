using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>
/// Everything a builder has to know about an area it is about to work on. Worked out from the map at the start of a step
/// (<see cref="AreaBriefs.Read"/>), never stored, and not updated when the map changes afterwards.
/// </summary>
internal sealed record AreaBrief
{
  /// <summary>The area.</summary>
  public LilMapArea Area { get; init; } = new();

  /// <summary>Its cells.</summary>
  public CellMask Cells { get; init; } = new(null);

  #region Look

  /// <summary>Its resolved theme path; null when it has no theme the catalog knows.</summary>
  public ResolvedPath? Path { get; init; }

  /// <summary>Its effective degeneration.</summary>
  public float Degeneration { get; init; }

  /// <summary>Its tags, ordinal order.</summary>
  public IReadOnlyList<string> Tags { get; init; } = [];

  #endregion

  #region Graph

  /// <summary>The graph nodes it holds, by id; empty for an area built without nodes.</summary>
  public IReadOnlyList<LilNode> Nodes { get; init; } = [];

  /// <summary>Edges between two of its nodes, by id.</summary>
  public IReadOnlyList<LilEdge> InnerEdges { get; init; } = [];

  /// <summary>Edges between one of its nodes and a node it doesn't hold, by id.</summary>
  public IReadOnlyList<LilEdge> OuterEdges { get; init; } = [];

  /// <summary>POIs handed to it, by id, each with the node that holds it.</summary>
  public IReadOnlyList<(LilPoi Poi, LilNode Node)> Pois { get; init; } = [];

  #endregion

  #region Surroundings

  /// <summary>Passages that already lead into it, by id.</summary>
  public IReadOnlyList<PinnedPassage> Passages { get; init; } = [];

  /// <summary>Features that already stand in it or arrive in it, by id, also those of <see cref="Passages"/>.</summary>
  public IReadOnlyList<PinnedFeature> Features { get; init; } = [];

  /// <summary>Its outer faces, by its cells in (Z, Y, X) order, then −X, +X, −Y, +Y, −Z, +Z.</summary>
  public IReadOnlyList<EnvelopeFace> Envelope { get; init; } = [];

  /// <summary>The leaf areas behind its outer faces, by id.</summary>
  public IReadOnlyDictionary<int, BriefNeighbor> Neighbors { get; init; } = new SortedDictionary<int, BriefNeighbor>();

  /// <summary>
  /// Outer walls of the building it lies in, or its own when it was started without a building; whole, so also parts far from
  /// the area. Empty when there are none.
  /// </summary>
  public IReadOnlyList<LilFacade> Facades { get; init; } = [];

  #endregion
}
