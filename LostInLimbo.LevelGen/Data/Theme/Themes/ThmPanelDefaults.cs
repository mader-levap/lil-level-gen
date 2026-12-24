using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Data.Theme.Themes;

/// <summary>Default panels. A face looks up its boundary type first, then its kind. A level replaces entries as a whole.</summary>
public sealed record ThmPanelDefaults
{
  /// <summary>Panels by boundary type key; not null.</summary>
  public IReadOnlyDictionary<string, ThmPanelSet> ByType { get; init; } = new Dictionary<string, ThmPanelSet>();

  /// <summary>Panels by boundary kind, for types without an entry of their own; not null.</summary>
  public IReadOnlyDictionary<EnBoundaryKind, ThmPanelSet> ByKind { get; init; } = new Dictionary<EnBoundaryKind, ThmPanelSet>();
}
