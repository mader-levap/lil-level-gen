using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// A box to keep clear beside an entity asset; it turns with the entity. All or nothing: where it can't be held, the entity
/// doesn't fit either.
/// </summary>
public sealed record ThmClearance
{
  /// <summary>Minimum corner in the asset's frame, meters, relative to the pivot.</summary>
  public Vector3 BoxMin { get; init; }

  /// <summary>Maximum corner in the asset's frame, meters, relative to the pivot.</summary>
  public Vector3 BoxMax { get; init; }

  /// <summary>What is kept clear: the volume, the surfaces it touches, or both; never none.</summary>
  public EnOccupancy Occupancy { get; init; } = EnOccupancy.Body;
}
