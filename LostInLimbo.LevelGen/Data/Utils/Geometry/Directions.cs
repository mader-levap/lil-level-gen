using System;

namespace LostInLimbo.LevelGen.Data.Utils.Geometry;

/// <summary>
/// Properties of <see cref="EnDir"/>, as extension methods. Compass mapping (Z is up): N = +Y,
/// E = +X, S = −Y, W = −X; diagonals combine them.
/// </summary>
public static class Directions
{
  /// <summary>Whether the direction is cardinal (N, E, S or W) rather than diagonal.</summary>
  /// <param name="direction">The direction.</param>
  /// <returns><see langword="true"/> for N, E, S and W.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="direction"/> is not a defined value.</exception>
  public static bool IsCardinal(this EnDir direction)
  {
    var (x, y) = direction.GetOffset();
    return x == 0 || y == 0;
  }

  /// <summary>One step in the direction, in cells on the XY plane.</summary>
  /// <param name="direction">The direction.</param>
  /// <returns>Offset along X and Y, each −1, 0 or 1 (N = (0, 1), NE = (1, 1), E = (1, 0)...).</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="direction"/> is not a defined value.</exception>
  public static (int X, int Y) GetOffset(this EnDir direction)
  {
    return direction switch
    {
      EnDir.N => (0, 1),
      EnDir.NE => (1, 1),
      EnDir.E => (1, 0),
      EnDir.SE => (1, -1),
      EnDir.S => (0, -1),
      EnDir.SW => (-1, -1),
      EnDir.W => (-1, 0),
      EnDir.NW => (-1, 1),
      _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "Unknown EnDir value."),
    };
  }
}
