using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Theme.Themes;

namespace LostInLimbo.LevelGen.Data.Theme.Degeneration;

/// <summary>
/// What degeneration does to every theme (<c>_degeneration.json</c>). What it does to one theme is in that theme's includes.
/// Degeneration is in configuration units: 0 is none, with no upper limit.
/// </summary>
public sealed record ThmDegeneration
{
  /// <summary>Default of <see cref="FullDegeneration"/>.</summary>
  public const float DefaultFullDegeneration = 200f;

  /// <summary>Default of <see cref="StartCorruption"/>.</summary>
  public const float DefaultStartCorruption = 60f;

  /// <summary>Default of <see cref="FullCorruption"/>.</summary>
  public const float DefaultFullCorruption = 200f;

  /// <summary>Format version; see <see cref="ThmCatalog.CurrentCatalogVersion"/>.</summary>
  public int CatalogVersion { get; init; } = ThmCatalog.CurrentCatalogVersion;

  /// <summary>Up to here themes are unaffected and <see cref="Context"/> has no effect; at least 0, below <see cref="FullDegeneration"/>.</summary>
  public float StartDegeneration { get; init; }

  /// <summary>From here on theme preferences no longer count and <see cref="Context"/> applies in full; greater than 0.</summary>
  public float FullDegeneration { get; init; } = DefaultFullDegeneration;

  /// <summary>Preferences that grow with degeneration, e.g. for worn looks; null for none.</summary>
  public ThmContext? Context { get; init; }

  /// <summary>
  /// Chance (0 to 1) that a component of an opening draws its own look instead of matching the opening, reached at
  /// <see cref="FullDegeneration"/> and growing from 0 at <see cref="StartDegeneration"/>.
  /// </summary>
  public float ComponentMismatch { get; init; }

  /// <summary>
  /// Up to this degeneration surfaces show nothing unnatural, such as meat under the paint; at least 0, below
  /// <see cref="FullCorruption"/>. The library itself doesn't use it: see <see cref="Api.Theme.SurfaceCorruption"/>.
  /// </summary>
  public float StartCorruption { get; init; } = DefaultStartCorruption;

  /// <summary>From this degeneration on surfaces are fully corrupted; greater than 0.</summary>
  public float FullCorruption { get; init; } = DefaultFullCorruption;

  /// <summary>Assets that intrude into themes; not null.</summary>
  public IReadOnlyList<ThmDegenerationInclude> Assets { get; init; } = [];

  /// <summary>Materials that intrude into themes; not null.</summary>
  public IReadOnlyList<ThmDegenerationInclude> Materials { get; init; } = [];
}
