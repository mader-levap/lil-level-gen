using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// A place where carried entities may stand on an entity asset, as <see cref="LilEntitySurface"/>: a box in the asset's frame,
/// flat along the face's axis when open above (a table top), deeper for a compartment (a shelf).
/// </summary>
public sealed record ThmSurface
{
  /// <summary>Minimum corner, meters, relative to the pivot.</summary>
  public Vector3 Min { get; init; }

  /// <summary>Maximum corner, meters, relative to the pivot; at least <see cref="Min"/> on every axis.</summary>
  public Vector3 Max { get; init; }

  /// <summary>The face the asset rests on while the surface holds things: exactly one.</summary>
  public EnRestFaces Face { get; init; } = EnRestFaces.Bottom;

  /// <summary>
  /// Whether points of interest may be put here. True only permits it: the surface must still be in reach, large enough, and not in a compartment behind a
  /// door. False forbids it where all of that is fine. Counts for points of interest only; other things may stand here either way.
  /// </summary>
  public bool AllowPoi { get; init; } = true;
}
