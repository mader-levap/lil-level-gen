using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Data.Theme.Themes;

/// <summary>Default features, by asset key. The shape is looked up first, then the kind.</summary>
public sealed record ThmFeatureDefaults
{
  /// <summary>Stairs by shape; not null.</summary>
  public IReadOnlyDictionary<EnFeatureShape, string> ByShape { get; init; } = new Dictionary<EnFeatureShape, string>();

  /// <summary>Features by kind; not null.</summary>
  public IReadOnlyDictionary<EnFeatureKind, string> ByKind { get; init; } = new Dictionary<EnFeatureKind, string>();
}
