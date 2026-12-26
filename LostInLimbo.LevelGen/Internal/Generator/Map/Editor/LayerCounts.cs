using System;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Editor;

/// <summary>
/// Per-layer cell counts and the tight box they imply. The map editor keeps one per area and per
/// space to keep their <c>Bounds</c> tight on every write.
/// </summary>
/// <remarks>
/// <para>
/// For each axis it counts how many counted cells lie at each coordinate. Adding a cell beyond an
/// edge extends the box; when an edge layer's count drops to 0, that side moves inward past every
/// empty layer. Counts form a multiset: a cell added twice must be removed twice.
/// </para>
/// <para>
/// Bookkeeping only: never stored in <c>LilMap</c>, never serialized or copied; the editor rebuilds
/// it from the grids. Deterministic: the box depends only on the counted cells, not on call order.
/// Memory is about (width + depth + height) ints over the range ever touched; arrays never shrink.
/// Cells are assumed to lie within the coordinate limits (the editor checks them). Not thread-safe.
/// </para>
/// </remarks>
internal sealed class LayerCounts
{
  /// <summary>Counts per X coordinate.</summary>
  private readonly AxisCounts _x = new();

  /// <summary>Counts per Y coordinate.</summary>
  private readonly AxisCounts _y = new();

  /// <summary>Counts per Z coordinate.</summary>
  private readonly AxisCounts _z = new();

  /// <summary>Number of cells counted (duplicates included).</summary>
  public long Count { get; private set; }

  /// <summary>Tight box of the counted cells; <see langword="null"/> when <see cref="Count"/> is 0.</summary>
  public LilBox? Box
  {
    get
    {
      if (Count == 0) return null;
      return new LilBox(
        new LilPoint(_x.Min, _y.Min, _z.Min),
        new LilPoint(_x.Max - _x.Min + 1, _y.Max - _y.Min + 1, _z.Max - _z.Min + 1));
    }
  }

  /// <summary>Count a cell, extending the box if it lies outside.</summary>
  /// <param name="cell">Cell coordinates, within the coordinate limits.</param>
  public void Add(LilPoint cell)
  {
    var first = Count == 0;
    _x.Add(cell.X, first);
    _y.Add(cell.Y, first);
    _z.Add(cell.Z, first);
    Count++;
  }

  /// <summary>
  /// Count every cell counted by <paramref name="other"/>: the same result as calling <see cref="Add"/> for each of
  /// them, at a cost proportional to <paramref name="other"/>'s extent rather than its cell count.
  /// </summary>
  /// <param name="other">Counts to merge in; not changed. Must not be this instance.</param>
  public void AddAll(LayerCounts other)
  {
    if (other.Count == 0) return;
    var first = Count == 0;
    _x.AddAll(other._x, first);
    _y.AddAll(other._y, first);
    _z.AddAll(other._z, first);
    Count += other.Count;
  }

  /// <summary>Stop counting a cell, shrinking the box past every layer left empty.</summary>
  /// <param name="cell">A cell previously added and not yet removed.</param>
  /// <exception cref="InvalidOperationException">
  /// A layer of <paramref name="cell"/> holds no counted cell (it was never added); nothing changes.
  /// </exception>
  public void Remove(LilPoint cell)
  {
    if (!_x.Has(cell.X) || !_y.Has(cell.Y) || !_z.Has(cell.Z))
      throw new InvalidOperationException(Invariant($"Cell {cell} is not counted."));

    Count--;
    var last = Count == 0;
    _x.Remove(cell.X, last);
    _y.Remove(cell.Y, last);
    _z.Remove(cell.Z, last);
  }

  /// <summary>Counts of one axis: a growable array of per-coordinate counts and the non-empty extent.</summary>
  private sealed class AxisCounts
  {
    /// <summary>Array length of the first allocation.</summary>
    private const int InitialLength = 16;

    /// <summary>Counted cells per coordinate, from <see cref="_origin"/> on; empty until the first cell.</summary>
    private int[] _counts = Array.Empty<int>();

    /// <summary>Coordinate stored at index 0 of the counts array.</summary>
    private int _origin;

    /// <summary>Lowest non-empty coordinate (inclusive); valid while cells are counted.</summary>
    public int Min { get; private set; }

    /// <summary>Highest non-empty coordinate (inclusive); valid while cells are counted.</summary>
    public int Max { get; private set; }

    /// <summary>Whether the layer at <paramref name="coordinate"/> holds at least one counted cell.</summary>
    public bool Has(int coordinate)
    {
      var index = (long)coordinate - _origin;
      return index >= 0 && index < _counts.Length && _counts[index] > 0;
    }

    /// <summary>Count one cell at <paramref name="coordinate"/>; <paramref name="first"/> when nothing was counted.</summary>
    public void Add(int coordinate, bool first)
    {
      EnsureRange(coordinate);
      _counts[coordinate - _origin]++;
      if (first)
      {
        Min = coordinate;
        Max = coordinate;
      }
      else
      {
        if (coordinate < Min) Min = coordinate;
        if (coordinate > Max) Max = coordinate;
      }
    }

    /// <summary>
    /// Add every count of <paramref name="other"/> (which counts at least one cell); <paramref name="first"/> when
    /// nothing was counted here.
    /// </summary>
    public void AddAll(AxisCounts other, bool first)
    {
      EnsureRange(other.Min);
      EnsureRange(other.Max);
      for (var coordinate = other.Min; coordinate <= other.Max; coordinate++)
        _counts[coordinate - _origin] += other._counts[coordinate - other._origin];

      Min = first ? other.Min : Math.Min(Min, other.Min);
      Max = first ? other.Max : Math.Max(Max, other.Max);
    }

    /// <summary>Uncount one cell (checked by the caller); <paramref name="last"/> when nothing remains counted.</summary>
    public void Remove(int coordinate, bool last)
    {
      var index = coordinate - _origin;
      _counts[index]--;
      if (last || _counts[index] > 0) return;
      if (coordinate == Min)
        while (_counts[Min - _origin] == 0) Min++;
      if (coordinate == Max)
        while (_counts[Max - _origin] == 0) Max--;
    }

    /// <summary>
    /// Grow the array to include <paramref name="coordinate"/>. Geometric: slack equal to the old
    /// length is added on the growing side, so repeated growth is amortized O(1).
    /// </summary>
    private void EnsureRange(int coordinate)
    {
      if (_counts.Length == 0)
      {
        _counts = new int[InitialLength];
        _origin = coordinate - InitialLength / 2;
        return;
      }

      var end = _origin + _counts.Length; // exclusive
      if (coordinate >= _origin && coordinate < end) return;

      var newOrigin = _origin;
      var newEnd = end;
      if (coordinate < _origin) newOrigin = coordinate - _counts.Length;
      else newEnd = coordinate + 1 + _counts.Length;

      var grown = new int[newEnd - newOrigin];
      Array.Copy(_counts, 0, grown, _origin - newOrigin, _counts.Length);
      _counts = grown;
      _origin = newOrigin;
    }
  }
}
