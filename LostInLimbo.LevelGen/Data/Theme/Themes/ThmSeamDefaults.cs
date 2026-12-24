namespace LostInLimbo.LevelGen.Data.Theme.Themes;

/// <summary>Default seams, by asset key.</summary>
public sealed record ThmSeamDefaults
{
  /// <summary>Between two floors; null for none.</summary>
  public string? Floor { get; init; }

  /// <summary>Between two stretches of wall; null for none.</summary>
  public string? Wall { get; init; }

  /// <summary>Between two ceilings; null for none.</summary>
  public string? Ceiling { get; init; }

  /// <summary>Under doorways; null for none.</summary>
  public string? Threshold { get; init; }
}
