using System.Text.Json.Serialization;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// A box to keep clear beside an entity asset; it turns with the entity. All or nothing: where it can't be held, the entity
/// doesn't fit either.
/// </summary>
public sealed record ThmClearance
{
  /// <summary>The box in the asset's frame, meters, relative to the pivot; not null. Required in JSON.</summary>
  [JsonRequired]
  public LilLocalBox Box { get; init; } = LilLocalBox.Zero;

  /// <summary>What is kept clear: the volume, the surfaces it touches, or both; never none.</summary>
  public EnOccupancy Occupancy { get; init; } = EnOccupancy.Body;
}
