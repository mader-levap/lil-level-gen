using System;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Fixed properties of each <see cref="EnOpeningKind"/>. C# enums cannot carry fields, so the per-kind
/// table lives here as extension methods (call them like members: <c>kind.GetPasses()</c>).
/// </summary>
public static class OpeningKinds
{
  /// <summary>What an opening of this kind lets through (fixed per kind; direction and locks not considered).</summary>
  /// <param name="kind">Opening kind.</param>
  /// <returns>Movement and sight: every kind passes sight; every kind but <see cref="EnOpeningKind.Window"/> passes movement.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined value.</exception>
  public static LilOpeningPasses GetPasses(this EnOpeningKind kind)
  {
    return kind switch
    {
      EnOpeningKind.Doorway or EnOpeningKind.Arch or EnOpeningKind.Hole or EnOpeningKind.Vent or EnOpeningKind.Hatch
        => new LilOpeningPasses(true, true),
      EnOpeningKind.Window => new LilOpeningPasses(false, true),
      _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown EnOpeningKind value."),
    };
  }

  /// <summary>
  /// Whether an opening of this kind may lie on faces of the given axis: doorways and arches only on X/Y faces, hatches
  /// only on Z faces, windows, holes and vents on any.
  /// </summary>
  /// <param name="kind">Opening kind.</param>
  /// <param name="axis">Axis (normal) of the opening's faces.</param>
  /// <returns><see langword="true"/> when the kind fits the axis.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> or <paramref name="axis"/> is not a defined value.</exception>
  public static bool FitsAxis(this EnOpeningKind kind, EnDimension axis)
  {
    var horizontal = KindAxes.IsHorizontal(axis);
    return kind switch
    {
      EnOpeningKind.Doorway or EnOpeningKind.Arch => !horizontal,
      EnOpeningKind.Hatch => horizontal,
      EnOpeningKind.Window or EnOpeningKind.Hole or EnOpeningKind.Vent => true,
      _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown EnOpeningKind value."),
    };
  }
}
