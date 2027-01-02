namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>One picture of a texture set (<see cref="ThmTextureSet"/>).</summary>
public sealed record ThmTexture
{
  /// <summary>Where the picture is in the image of the set; inside of it, and not empty.</summary>
  public ThmPixelRect Rect { get; init; }

  /// <summary>Weight in the draw, greater than 0; only the ratios within a set count.</summary>
  public float Weight { get; init; } = 1f;

  /// <summary>What the picture shows, for whoever makes it. Null or empty when nobody wrote it. Generation never reads it.</summary>
  public string? Description { get; init; }
}
