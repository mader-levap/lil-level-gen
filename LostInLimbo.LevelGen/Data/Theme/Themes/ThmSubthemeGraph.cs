namespace LostInLimbo.LevelGen.Data.Theme.Themes;

/// <summary>Which style groups of a level graph a subtheme suits.</summary>
public sealed record ThmSubthemeGraph
{
  /// <summary>Fewest nodes, at least 1.</summary>
  public int NodesMin { get; init; } = 1;

  /// <summary>Most nodes, at least <see cref="NodesMin"/>; null for no limit.</summary>
  public int? NodesMax { get; init; }
}
