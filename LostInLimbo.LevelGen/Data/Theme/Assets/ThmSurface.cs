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
}
