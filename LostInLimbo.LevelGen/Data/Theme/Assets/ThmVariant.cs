using System.Collections.Generic;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>An alternative look of an asset: other materials on the same model.</summary>
public sealed record ThmVariant
{
  /// <summary>Weight in the draw, greater than 0. The base look has weight 1.</summary>
  public float Weight { get; init; } = 1f;

  /// <summary>Tags of this look alone, e.g. <c>w.worn</c>; not null. Preferences for them change its weight.</summary>
  public IReadOnlyList<string> Tags { get; init; } = [];

  /// <summary>Material keys by slot name, replacing those of the base look; not null.</summary>
  public IReadOnlyDictionary<string, string> Materials { get; init; } = new Dictionary<string, string>();
}
