using System;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Thin boundary between two neighbouring cells: wall, slab, railing or nothing, with a finish on
/// each side and an optional opening cut into it (D1). 12 bytes; the default is an open face.
/// Immutable; compares by value. Addressed by <see cref="LilFaceRef"/>: side A faces minus, side B plus.
/// </summary>
/// <param name="BoundaryType">Index into the map's boundary types; 0 = open (no boundary).</param>
/// <param name="FinishA">Finish of side A (facing minus), index into the map's finishes; 0 = none/theme default.</param>
/// <param name="FinishB">Finish of side B (facing plus), index into the map's finishes; 0 = none/theme default.</param>
/// <param name="Opening">Id of the opening cutting this face; 0 = none.</param>
public readonly record struct LilFace(ushort BoundaryType, ushort FinishA, ushort FinishB, int Opening)
{
  /// <summary>Whether the face is the default: open, no finishes, no opening.</summary>
  public bool IsEmpty => this == default;

  /// <summary>Get the finish of one side.</summary>
  /// <param name="side">Side A or B.</param>
  /// <returns><see cref="FinishA"/> or <see cref="FinishB"/>.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="side"/> is not a defined value.</exception>
  public ushort GetFinish(EnFaceSide side)
  {
    return side switch
    {
      EnFaceSide.A => FinishA,
      EnFaceSide.B => FinishB,
      _ => throw new ArgumentOutOfRangeException(nameof(side), side, "Unknown EnFaceSide value."),
    };
  }
}
