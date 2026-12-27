using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Graph.En;

namespace LostInLimbo.LevelGen.Data.Theme.Themes;

/// <summary>Which nodes of a level graph a zone suits.</summary>
public sealed record ThmZoneGraph
{
  /// <summary>Kinds of points of interest it can hold; empty for none, not null.</summary>
  public IReadOnlyList<EnPoiType> PoiKinds { get; init; } = [];

  /// <summary>Whether it may be a secret node.</summary>
  public bool Secret { get; init; }
}
