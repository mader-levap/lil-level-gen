using System;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>
/// Settings that builders of every family share. Immutable. A builder gets its tuning through its constructor when it is
/// registered, so tests can build with other values.
/// </summary>
internal sealed record MapBuilderTuning
{
  /// <summary>The values used for real levels.</summary>
  public static MapBuilderTuning Default { get; } = new();

  /// <summary>
  /// Square meters of floor per expected step, for everything below an area that is still to be split; above 0. Two steps for
  /// every 11 m², about one room. Only an estimate for progress.
  /// </summary>
  public float SquareMetersPerStep { get; init; } = 5.5f;

  /// <summary>Size in cells of a room that is generated alone when neither the configuration nor its builder names one.</summary>
  public LilPoint FallbackRoomSize { get; init; } = new(4, 4, 3);

  /// <summary>Chance, from 0 to 1, that a room that wants large windows gets rows of joined narrow ones instead.</summary>
  public float WindowRowChance { get; init; } = 0.3f;

  /// <summary>
  /// How far a wall across may be from a door, in cells, for the door to open against it; 0 for a wall right beside it.
  /// </summary>
  public int HingeWallDistance { get; init; } = 2;

  /// <summary>Steps expected for building a floor area with everything on it.</summary>
  /// <param name="floorCells">Floor area in cells (square meters), over all storeys, without sealed parts; at least 0.</param>
  /// <returns>The steps, rounded up; 0 for no floor.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="floorCells"/> is negative.</exception>
  public int StepsFor(int floorCells)
  {
    if (floorCells < 0) throw new ArgumentOutOfRangeException(nameof(floorCells), floorCells, "A floor area can't be negative.");
    return (int)Math.Ceiling(floorCells / (double)SquareMetersPerStep);
  }
}
