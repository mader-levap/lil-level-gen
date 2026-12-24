using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Graph.En;

namespace LostInLimbo.LevelGen.Data.Theme.Themes;

/// <summary>Which nodes of a level graph a zone suits. Sizes are relative to the smallest node of the whole graph.</summary>
public sealed record ThmZoneGraph
{
  /// <summary>Smallest relative size (inclusive), at least 0; 2 means twice the smallest node.</summary>
  public float RelSizeMin { get; init; }

  /// <summary>Largest relative size (inclusive), at least <see cref="RelSizeMin"/>; null for no limit.</summary>
  public float? RelSizeMax { get; init; }

  /// <summary>How well it suits a node with many connections, 0 to 1; 0.5 is neutral.</summary>
  public float Hub { get; init; } = 0.5f;

  /// <summary>How well it suits a dead end, 0 to 1; 0.5 is neutral.</summary>
  public float DeadEnd { get; init; } = 0.5f;

  /// <summary>Kinds of points of interest it can hold; empty for none, not null.</summary>
  public IReadOnlyList<EnPoiType> PoiKinds { get; init; } = [];

  /// <summary>Whether it may be a secret node.</summary>
  public bool Secret { get; init; }
}
