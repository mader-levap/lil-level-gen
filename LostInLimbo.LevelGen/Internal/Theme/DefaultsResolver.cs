using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;

namespace LostInLimbo.LevelGen.Internal.Theme;

/// <summary>
/// Merges the default looks of a theme path. Later levels replace single entries of earlier ones, in the order theme,
/// subtheme, knob values (by knob key), zone. Deterministic.
/// </summary>
/// <remarks>
/// An entry is one role, one opening kind with one role, one seam, one feature shape or kind, or the panels of one boundary
/// type or kind; those panels are replaced together, never one by one.
/// </remarks>
internal static class DefaultsResolver
{
  /// <summary>The default look of a path.</summary>
  /// <param name="theme">The theme.</param>
  /// <param name="subtheme">Key of the subtheme; null for none, an unknown one is skipped.</param>
  /// <param name="zone">Key of the zone; null for none, an unknown one is skipped.</param>
  /// <param name="knobs">Chosen knob values; a knob not named here, or with an unknown value, takes its default value.</param>
  /// <returns>The merged defaults; nested objects are never null.</returns>
  public static ThmDefaults Resolve(ThmTheme theme, string? subtheme, string? zone, IReadOnlyDictionary<string, string> knobs)
  {
    var merged = new Merged();
    merged.Add(theme.Defaults);
    if (subtheme != null && theme.Subthemes.TryGetValue(subtheme, out var subthemeData)) merged.Add(subthemeData.Defaults);

    foreach (var value in KnobValues(theme, knobs)) merged.Add(value.Defaults);

    if (zone != null && theme.Zones.TryGetValue(zone, out var zoneData)) merged.Add(zoneData.Defaults);
    return merged.ToDefaults();
  }

  /// <summary>The values a theme's knobs have, in the order they apply: by knob key.</summary>
  /// <param name="theme">The theme.</param>
  /// <param name="knobs">Chosen knob values; a knob not named here, or with an unknown value, takes its default value.</param>
  /// <returns>One value per knob; a knob whose default value is unknown too is left out.</returns>
  public static IEnumerable<ThmKnobValue> KnobValues(ThmTheme theme, IReadOnlyDictionary<string, string> knobs)
  {
    foreach (var key in new SortedSet<string>(theme.Knobs.Keys, CatalogKeys.Comparer))
    {
      var knob = theme.Knobs[key];
      if ((knobs.TryGetValue(key, out var chosen) && knob.Values.TryGetValue(chosen, out var value))
        || knob.Values.TryGetValue(knob.Default, out value))
        yield return value;
    }
  }

  /// <summary>The panels for a boundary type: those listed for its key, otherwise those for its kind.</summary>
  /// <param name="defaults">Merged defaults.</param>
  /// <param name="typeKey">Key of the boundary type.</param>
  /// <param name="kind">Its kind.</param>
  /// <returns>The panels; null when there are none.</returns>
  public static ThmPanelSet? PanelsFor(ThmDefaults defaults, string typeKey, EnBoundaryKind kind)
  {
    if (defaults.Panels is not { } panels) return null;
    return panels.ByType.TryGetValue(typeKey, out var set) || panels.ByKind.TryGetValue(kind, out set) ? set : null;
  }

  /// <summary>Defaults being merged.</summary>
  private sealed class Merged
  {
    /// <summary>Finishes by surface role.</summary>
    private readonly SortedDictionary<EnSurfaceRole, string> _finishes = [];
    /// <summary>Boundary types by role.</summary>
    private readonly SortedDictionary<EnBoundaryRole, string> _boundaryTypes = [];
    /// <summary>Panels by boundary type key.</summary>
    private readonly SortedDictionary<string, ThmPanelSet> _panelsByType = new(CatalogKeys.Comparer);
    /// <summary>Panels by boundary kind.</summary>
    private readonly SortedDictionary<EnBoundaryKind, ThmPanelSet> _panelsByKind = [];
    /// <summary>Openings by kind and role.</summary>
    private readonly SortedDictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>> _openings = [];
    /// <summary>Secret openings by kind and role.</summary>
    private readonly SortedDictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>> _secretOpenings = [];
    /// <summary>Stairs by shape.</summary>
    private readonly SortedDictionary<EnFeatureShape, string> _featuresByShape = [];
    /// <summary>Features by kind.</summary>
    private readonly SortedDictionary<EnFeatureKind, string> _featuresByKind = [];
    /// <summary>Seams.</summary>
    private ThmSeamDefaults _seams = new();
    /// <summary>Panel of solid cells.</summary>
    private string? _mass;
    /// <summary>Filler.</summary>
    private string? _filler;

    /// <summary>Lay a level over the ones before it.</summary>
    /// <param name="level">The level; null for none.</param>
    public void Add(ThmDefaults? level)
    {
      if (level is null) return;
      Overlay(_finishes, level.Finishes);
      Overlay(_boundaryTypes, level.BoundaryTypes);
      if (level.Panels is { } panels)
      {
        Overlay(_panelsByType, panels.ByType);
        Overlay(_panelsByKind, panels.ByKind);
      }
      OverlayRoles(_openings, level.Openings);
      OverlayRoles(_secretOpenings, level.SecretOpenings);
      if (level.Features is { } features)
      {
        Overlay(_featuresByShape, features.ByShape);
        Overlay(_featuresByKind, features.ByKind);
      }
      if (level.Seams is { } seams)
      {
        _seams = new ThmSeamDefaults
        {
          Floor = seams.Floor ?? _seams.Floor,
          Wall = seams.Wall ?? _seams.Wall,
          Ceiling = seams.Ceiling ?? _seams.Ceiling,
          Threshold = seams.Threshold ?? _seams.Threshold,
          Seamless = seams.Seamless ?? _seams.Seamless,
        };
      }
      _mass = level.Mass ?? _mass;
      _filler = level.Filler ?? _filler;
    }

    /// <summary>The result.</summary>
    public ThmDefaults ToDefaults() => new()
    {
      Finishes = _finishes,
      BoundaryTypes = _boundaryTypes,
      Panels = new ThmPanelDefaults { ByType = _panelsByType, ByKind = _panelsByKind },
      Mass = _mass,
      Openings = _openings,
      SecretOpenings = _secretOpenings,
      Filler = _filler,
      Seams = _seams,
      Features = new ThmFeatureDefaults { ByShape = _featuresByShape, ByKind = _featuresByKind },
    };

    /// <summary>Replace the entries a level has.</summary>
    private static void Overlay<TKey, T>(SortedDictionary<TKey, T> target, IReadOnlyDictionary<TKey, T> level) where TKey : notnull
    {
      foreach (var (key, value) in level) target[key] = value;
    }

    /// <summary>Replace the entries a level has, by opening kind and role.</summary>
    private static void OverlayRoles<TKind, TRole>(
      SortedDictionary<TKind, IReadOnlyDictionary<TRole, string>> target, IReadOnlyDictionary<TKind, IReadOnlyDictionary<TRole, string>> level)
      where TKind : notnull where TRole : notnull
    {
      foreach (var (kind, roles) in level)
      {
        var merged = new SortedDictionary<TRole, string>();
        if (target.TryGetValue(kind, out var earlier)) Overlay(merged, earlier);
        Overlay(merged, roles);
        target[kind] = merged;
      }
    }
  }
}
