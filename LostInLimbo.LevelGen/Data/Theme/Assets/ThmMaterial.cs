using System.Collections.Generic;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>A named surface look.</summary>
public sealed record ThmMaterial
{
  /// <summary>Tags with a namespace, e.g. <c>t.wallpaper</c>, <c>c.floral</c>; not null.</summary>
  public IReadOnlyList<string> Tags { get; init; } = [];

  /// <summary>Parameters only the consumer reads (shader, texture, tint, tiling), by name; not null.</summary>
  public IReadOnlyDictionary<string, string> Params { get; init; } = new Dictionary<string, string>();
}
