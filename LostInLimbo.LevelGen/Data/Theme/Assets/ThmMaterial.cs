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
  /// Parameters for the consumer (shader, texture, tint, tiling), by name; not null. The library reads only <c>color</c>: <c>#rrggbb</c>, or
  /// the key of a color set (<see cref="ThmAssets.ColorSets"/>).
  /// </summary>
  public IReadOnlyDictionary<string, string> Params { get; init; } = new Dictionary<string, string>();
}
