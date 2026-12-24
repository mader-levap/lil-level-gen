using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>What an asset fits. Only the fields of the asset's kind may be set.</summary>
public sealed record ThmFits
{
  /// <summary>Panels: keys of the boundary types it covers; not null.</summary>
  public IReadOnlyList<string> BoundaryTypes { get; init; } = [];

  /// <summary>Panels: boundary kinds it covers whatever the type; not null.</summary>
  public IReadOnlyList<EnBoundaryKind> BoundaryKinds { get; init; } = [];

  /// <summary>Openings: opening kinds it can be, each with the boundary kinds it may sit in; not null.</summary>
  public IReadOnlyDictionary<EnOpeningKind, IReadOnlyList<EnBoundaryKind>> Openings { get; init; } =
    new Dictionary<EnOpeningKind, IReadOnlyList<EnBoundaryKind>>();

  /// <summary>Features: feature kinds it can be; empty for any, not null.</summary>
  public IReadOnlyList<EnFeatureKind> FeatureKinds { get; init; } = [];

  /// <summary>Features: stair shapes it can be; empty for any, not null.</summary>
  public IReadOnlyList<EnFeatureShape> Shapes { get; init; } = [];

  /// <summary><see cref="EnThmAssetKind.Dressing"/>: opening kinds it dresses; not null.</summary>
  public IReadOnlyList<EnOpeningKind> Dresses { get; init; } = [];
}
