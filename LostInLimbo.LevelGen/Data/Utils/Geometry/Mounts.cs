using System;

namespace LostInLimbo.LevelGen.Data.Utils.Geometry;

/// <summary>Properties of <see cref="EnMount"/>, as extension methods.</summary>
public static class Mounts
{
  /// <summary>Whether the mount names one of the four wall (X/Y) faces of a cell.</summary>
  /// <param name="mount">The mount.</param>
  /// <returns><see langword="true"/> for <see cref="EnMount.XMinus"/>, <see cref="EnMount.XPlus"/>,
  /// <see cref="EnMount.YMinus"/> and <see cref="EnMount.YPlus"/>.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="mount"/> is not a defined value.</exception>
  public static bool IsWall(this EnMount mount)
  {
    return mount switch
    {
      EnMount.XMinus or EnMount.XPlus or EnMount.YMinus or EnMount.YPlus => true,
      EnMount.None or EnMount.Floor or EnMount.Ceiling => false,
      _ => throw new ArgumentOutOfRangeException(nameof(mount), mount, "Unknown EnMount value."),
    };
  }
}
