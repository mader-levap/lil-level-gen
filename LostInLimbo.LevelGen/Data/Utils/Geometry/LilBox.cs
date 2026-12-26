using System.Collections.Generic;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Data.Utils.Geometry;

/// <summary>
/// Axis-aligned box of cells. Immutable; compares by value. Plain data: any values are accepted;
/// <see cref="IsValid"/> and <see cref="IsWithinLimits"/> check them. Cell <c>(x, y, z)</c> covers
/// <c>[x, x+1) × [y, y+1) × [z, z+1)</c> meters, so the box covers <c>[Min, Max)</c>.
/// </summary>
/// <remarks>
/// <see cref="Max"/>, <see cref="Contains(LilPoint)"/>, <see cref="Contains(LilBox)"/> and
/// <see cref="Intersects"/> assume valid boxes within the coordinate limits (no overflow then).
/// </remarks>
/// <param name="Min">Minimum corner cell (inclusive).</param>
/// <param name="Size">Size in cells per axis; all components must be &gt; 0 for a valid box.</param>
public readonly record struct LilBox(LilPoint Min, LilPoint Size)
{
  /// <summary>Maximum corner (exclusive): <c>Min + Size</c>.</summary>
  public LilPoint Max => new(Min.X + Size.X, Min.Y + Size.Y, Min.Z + Size.Z);

  /// <summary>Number of cells (product of the sizes), computed in <see langword="long"/>.</summary>
  public long Volume => (long)Size.X * Size.Y * Size.Z;

  /// <summary>Whether every size component is positive.</summary>
  public bool IsValid => Size.X > 0 && Size.Y > 0 && Size.Z > 0;

  /// <summary>
  /// Whether the box is valid and lies within the coordinate limits: <c>Min ≥ −MaxCoordinate</c>
  /// and <c>Max ≤ MaxCoordinate</c> on every axis. Safe on arbitrary values (no overflow).
  /// </summary>
  public bool IsWithinLimits =>
    IsValid && IsAxisWithinLimits(Min.X, Size.X) && IsAxisWithinLimits(Min.Y, Size.Y) && IsAxisWithinLimits(Min.Z, Size.Z);

  /// <summary>Create the 1×1×1 box of one cell.</summary>
  /// <param name="cell">The cell.</param>
  /// <returns>A box with <c>Min = cell</c> and size 1 on every axis.</returns>
  public static LilBox FromCell(LilPoint cell) => new(cell, new LilPoint(1, 1, 1));

  /// <summary>Whether the cell lies inside the box (half-open on the max side).</summary>
  /// <param name="cell">Cell coordinates.</param>
  /// <returns><see langword="true"/> when <c>Min ≤ cell &lt; Max</c> on every axis.</returns>
  public bool Contains(LilPoint cell)
  {
    var max = Max;
    return cell.X >= Min.X && cell.X < max.X
      && cell.Y >= Min.Y && cell.Y < max.Y
      && cell.Z >= Min.Z && cell.Z < max.Z;
  }

  /// <summary>Whether another box lies entirely inside this one.</summary>
  /// <param name="other">Box to test.</param>
  /// <returns><see langword="true"/> when every cell of <paramref name="other"/> is in this box.</returns>
  public bool Contains(LilBox other)
  {
    var max = Max;
    var otherMax = other.Max;
    return other.Min.X >= Min.X && otherMax.X <= max.X
      && other.Min.Y >= Min.Y && otherMax.Y <= max.Y
      && other.Min.Z >= Min.Z && otherMax.Z <= max.Z;
  }

  /// <summary>Whether the boxes share at least one cell; boxes that only touch do not intersect.</summary>
  /// <param name="other">Box to test.</param>
  /// <returns><see langword="true"/> when the boxes overlap.</returns>
  public bool Intersects(LilBox other)
  {
    var max = Max;
    var otherMax = other.Max;
    return Min.X < otherMax.X && other.Min.X < max.X
      && Min.Y < otherMax.Y && other.Min.Y < max.Y
      && Min.Z < otherMax.Z && other.Min.Z < max.Z;
  }

  /// <summary>
  /// Enumerate the cells of the box in (Z, Y, X) order: X fastest, Z slowest. A box that is not valid
  /// (some size ≤ 0) has no cells. Lazy.
  /// </summary>
  /// <returns>Every cell with <c>Min ≤ cell &lt; Max</c>.</returns>
  public IEnumerable<LilPoint> Cells()
  {
    var min = Min;
    var max = Max;
    for (var z = min.Z; z < max.Z; z++)
      for (var y = min.Y; y < max.Y; y++)
        for (var x = min.X; x < max.X; x++)
          yield return new LilPoint(x, y, z);
  }

  /// <summary>Limit check of one axis, in <see langword="long"/> so huge sizes cannot overflow.</summary>
  private static bool IsAxisWithinLimits(int min, int size)
  {
    return min >= -CoordinateLimits.MaxCoordinate && (long)min + size <= CoordinateLimits.MaxCoordinate;
  }

  /// <summary>Every property by name, with numbers written the same in every culture (this text goes into messages).</summary>
  /// <returns>The text.</returns>
  public override string ToString() =>
    Invariant($"LilBox {{ Min = {Min}, Size = {Size}, Max = {Max}, Volume = {Volume}, IsValid = {IsValid}, IsWithinLimits = {IsWithinLimits} }}");
}
