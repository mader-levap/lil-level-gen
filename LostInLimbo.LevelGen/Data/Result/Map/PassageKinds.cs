using System;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Fixed properties of each <see cref="EnPassageKind"/>, as extension methods. The realization table
/// (which elements realize a kind) needs counts and geometry, so it stays in the validator.
/// </summary>
public static class PassageKinds
{
  /// <summary>
  /// Whether a passage of this kind may have the given direction:
  /// a drop is one-way by gravity; open ground, stairs and climbs have nothing that makes them one-way;
  /// doors, vents and portals may be either.
  /// </summary>
  /// <param name="kind">Passage kind.</param>
  /// <param name="direction">Passage direction.</param>
  /// <returns><see langword="true"/> when the direction is allowed for the kind.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> or <paramref name="direction"/> is not a defined value.</exception>
  public static bool AllowsDirection(this EnPassageKind kind, EnPassageDirection direction)
  {
    var oneWay = direction switch
    {
      EnPassageDirection.OneWay => true,
      EnPassageDirection.Bidirectional => false,
      _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "Unknown EnPassageDirection value."),
    };
    return kind switch
    {
      EnPassageKind.Drop => oneWay,
      EnPassageKind.Open or EnPassageKind.Stairs or EnPassageKind.Climb => !oneWay,
      EnPassageKind.Door or EnPassageKind.Vent or EnPassageKind.Portal => true,
      _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown EnPassageKind value."),
    };
  }
}
