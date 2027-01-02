using System.Collections.Generic;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>A named surface look.</summary>
public sealed record ThmMaterial
{
  /// <summary>
  /// What the material looks like, for whoever makes it; may name references (links or paths). Null or empty when nobody wrote
  /// it. Generation never reads it.
  /// </summary>
  public string? Description { get; init; }

  /// <summary>Tags with a namespace, e.g. <c>t.wallpaper</c>, <c>c.floral</c>; not null.</summary>
  public IReadOnlyList<string> Tags { get; init; } = [];

  /// <summary>
  /// Parameters for the consumer (shader, texture, tint, tiling), by name; not null. The library reads only two:
  /// <c>color</c>, which is <c>#rrggbb</c> or the key of a color set (<see cref="ThmAssets.ColorSets"/>), and <c>textureSet</c>, the key of a
  /// texture set (<see cref="ThmAssets.TextureSets"/>).
  /// </summary>
  public IReadOnlyDictionary<string, string> Params { get; init; } = new Dictionary<string, string>();
}
