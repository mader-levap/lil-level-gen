namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>One color of a color set (<see cref="ThmAssets.ColorSets"/>).</summary>
public sealed record ThmColor
{
  /// <summary>The color, <c>#rrggbb</c>; not null.</summary>
  public string Color { get; init; } = "";

  /// <summary>Weight in the draw, greater than 0; only the ratios within a set count.</summary>
  public float Weight { get; init; } = 1f;
}
