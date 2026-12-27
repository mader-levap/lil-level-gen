using System;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>A chance that grows with how spacious a room is (<see cref="RoomTuning.SpaciousnessOf"/>). Immutable.</summary>
internal readonly record struct ChanceRange
{
  /// <summary>Create a range.</summary>
  /// <param name="low">Chance in a room of its usual size, at least 0. One above 1 is certain, even when it is multiplied by something small.</param>
  /// <param name="high">Chance in a spacious room, at least <paramref name="low"/>.</param>
  /// <exception cref="ArgumentOutOfRangeException">A chance is negative or not finite, or the high one is below the low one.</exception>
  public ChanceRange(float low, float high)
  {
    if (!float.IsFinite(low) || low < 0) throw new ArgumentOutOfRangeException(nameof(low), low, "A chance must be finite and at least 0.");
    if (!float.IsFinite(high) || high < low)
      throw new ArgumentOutOfRangeException(nameof(high), high, "The high chance must be finite and at least the low one.");
    (Low, High) = (low, high);
  }

  /// <summary>Chance in a room of its usual size or smaller.</summary>
  public float Low { get; }

  /// <summary>Chance in a spacious room.</summary>
  public float High { get; }

  /// <summary>A chance that is the same in every room.</summary>
  /// <param name="chance">The chance, at least 0.</param>
  /// <returns>The range.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="chance"/> is negative or not finite.</exception>
  public static ChanceRange Always(float chance) => new(chance, chance);

  /// <summary>The chance in a room.</summary>
  /// <param name="spaciousness">How spacious it is, from 0 to 1; values outside count as the nearest end.</param>
  /// <returns>The chance, evenly between both ends.</returns>
  public float At(float spaciousness) => Low + (High - Low) * Math.Clamp(spaciousness, 0f, 1f);
}
