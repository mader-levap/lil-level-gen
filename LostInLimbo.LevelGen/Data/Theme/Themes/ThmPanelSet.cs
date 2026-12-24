namespace LostInLimbo.LevelGen.Data.Theme.Themes;

/// <summary>The panels of one kind of wall, slab or railing, by asset key.</summary>
public sealed record ThmPanelSet
{
  /// <summary>
  /// Two-sided panel, used where both sides agree on it; null to always use half panels, which alone can have relief.
  /// See-through boundary types need one.
  /// </summary>
  public string? TwoSided { get; init; }

  /// <summary>Half panel, used where the two sides differ; null for none.</summary>
  public string? Half { get; init; }

  /// <summary>Flat half panel that stretches, for the wall around openings and the visible edges of walls; null for none.</summary>
  public string? Fill { get; init; }
}
