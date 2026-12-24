using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelGen.Data.Theme.Themes;

/// <summary>
/// A theme: which assets and materials it uses, what it prefers, and its default look (<c>&lt;theme&gt;.json</c>). It only
/// refers to entries of <see cref="ThmAssets"/>.
/// </summary>
public sealed record ThmTheme
{
  /// <summary>Format version; see <see cref="ThmCatalog.CurrentCatalogVersion"/>.</summary>
  public int CatalogVersion { get; init; } = ThmCatalog.CurrentCatalogVersion;

  /// <summary>Key, unique in the catalog; non-empty. Areas of a map name it.</summary>
  public string Key { get; init; } = "";

  /// <summary>Name for people.</summary>
  public string Name { get; init; } = "";

  /// <summary>Description for people.</summary>
  public string Description { get; init; } = "";

  /// <summary>Chance to be picked for a generated configuration, at least 0; 0 means only when a configuration names it.</summary>
  public float Weight { get; init; } = 1f;

  /// <summary>How closed its spaces are, unless a subtheme or zone says otherwise.</summary>
  public EnEnclosure Enclosure { get; init; } = EnEnclosure.Enclosed;

  /// <summary>Which theme decides at a border between equally enclosed spaces: the higher one.</summary>
  public int StructuralRank { get; init; }

  /// <summary>Name of the map builder for its style groups; non-empty, case-sensitive. A subtheme may name another.</summary>
  public string Builder { get; init; } = "";

  /// <summary>Preferences of the whole theme; null for none.</summary>
  public ThmContext? Context { get; init; }

  /// <summary>Default look; null for none.</summary>
  public ThmDefaults? Defaults { get; init; }

  /// <summary>Assets it contains; not null. An asset matched by several entries takes the highest weight.</summary>
  public IReadOnlyList<ThmInclude> Assets { get; init; } = [];

  /// <summary>Materials it contains; not null.</summary>
  public IReadOnlyList<ThmInclude> Materials { get; init; } = [];

  /// <summary>Subthemes by key, e.g. a mansion; not null.</summary>
  public IReadOnlyDictionary<string, ThmSubtheme> Subthemes { get; init; } = new Dictionary<string, ThmSubtheme>();

  /// <summary>Zones by key, e.g. a bathroom; not null.</summary>
  public IReadOnlyDictionary<string, ThmZone> Zones { get; init; } = new Dictionary<string, ThmZone>();

  /// <summary>Style knobs by key, e.g. an era; not null.</summary>
  public IReadOnlyDictionary<string, ThmKnob> Knobs { get; init; } = new Dictionary<string, ThmKnob>();
}
