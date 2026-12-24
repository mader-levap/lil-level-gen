using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelGen.Data.Theme.Themes;

/// <summary>
/// The look used where a builder doesn't choose one. Every entry is optional. A later level replaces single entries of an
/// earlier one, in the order theme, subtheme, knob values, zone.
/// </summary>
public sealed record ThmDefaults
{
  /// <summary>Material keys by surface role; not null.</summary>
  public IReadOnlyDictionary<EnSurfaceRole, string> Finishes { get; init; } = new Dictionary<EnSurfaceRole, string>();

  /// <summary>Boundary type keys by boundary role; not null.</summary>
  public IReadOnlyDictionary<EnBoundaryRole, string> BoundaryTypes { get; init; } = new Dictionary<EnBoundaryRole, string>();

  /// <summary>Panels for walls, slabs and railings; null for none.</summary>
  public ThmPanelDefaults? Panels { get; init; }

  /// <summary>Key of the flat half panel for the bare surface of solid cells; null for none.</summary>
  public string? Mass { get; init; }

  /// <summary>Opening asset keys by opening kind and boundary role; not null.</summary>
  public IReadOnlyDictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>> Openings { get; init; } =
    new Dictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>>();

  /// <summary>Asset keys of disguised openings, tagged <c>g.secret</c>, by opening kind and boundary role; not null.</summary>
  public IReadOnlyDictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>> SecretOpenings { get; init; } =
    new Dictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>>();

  /// <summary>Key of the filler asset; null for none.</summary>
  public string? Filler { get; init; }

  /// <summary>Seams; null for none.</summary>
  public ThmSeamDefaults? Seams { get; init; }

  /// <summary>Stairs, ladders and other features; null for none.</summary>
  public ThmFeatureDefaults? Features { get; init; }
}
