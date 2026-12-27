using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>A set of cells within a box, such as the cells of an area of any shape.</summary>
internal sealed class CellMask
{
  /// <summary>The box; a size of 0 when the mask can hold no cells.</summary>
  private readonly LilBox _box;

  /// <summary>Whether each cell of the box is in the set, X first, then Y, then Z.</summary>
  private readonly bool[] _cells;

  /// <summary>Create an empty set.</summary>
  /// <param name="bounds">Box the cells lie in, valid; null for a set that stays empty.</param>
  public CellMask(LilBox? bounds)
  {
    Bounds = bounds;
    _box = bounds ?? default;
    _cells = new bool[_box.Volume];
  }

  /// <summary>Box the cells lie in; null when there can be none.</summary>
  public LilBox? Bounds { get; }

  /// <summary>Number of cells in the set.</summary>
  public int Count { get; private set; }

  /// <summary>Put a cell in the set.</summary>
  /// <param name="cell">A cell within the box.</param>
  public void Add(LilPoint cell)
  {
    ref var isIn = ref _cells[IndexOf(cell)];
    if (!isIn) Count++;
    isIn = true;
  }

  /// <summary>Whether a cell is in the set.</summary>
  /// <param name="cell">Any cell, also outside the box.</param>
  /// <returns>True when it is.</returns>
  public bool Contains(LilPoint cell) => _box.Contains(cell) && _cells[IndexOf(cell)];

  /// <summary>The cells of the set.</summary>
  /// <returns>The cells in (Z, Y, X) order.</returns>
  public IEnumerable<LilPoint> Cells()
  {
    var (min, max) = (_box.Min, _box.Max);
    var index = 0;
    for (var z = min.Z; z < max.Z; z++)
      for (var y = min.Y; y < max.Y; y++)
        for (var x = min.X; x < max.X; x++)
          if (_cells[index++]) yield return new LilPoint(x, y, z);
  }

  /// <summary>Index of a cell of the box.</summary>
  private int IndexOf(LilPoint cell) =>
    cell.X - _box.Min.X + _box.Size.X * (cell.Y - _box.Min.Y + _box.Size.Y * (cell.Z - _box.Min.Z));
}
