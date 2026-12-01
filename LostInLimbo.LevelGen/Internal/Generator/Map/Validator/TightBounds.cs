using System;
using System.Threading;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

/// <summary>
/// Computes tight bounds from a space's grids, read-only, for comparison with stored <c>Bounds</c>.
/// Deterministic.
/// </summary>
internal static class TightBounds
{
  /// <summary>
  /// The tight box of every cell of the space in use: <see cref="LilCell.Fill"/> not
  /// <see cref="EnCellFill.Empty"/>, or owned.
  /// </summary>
  /// <param name="space">Space to scan.</param>
  /// <param name="cancellationToken">Token checked once per chunk.</param>
  /// <returns>The box (min inclusive, size in cells), or <see langword="null"/> when no cell is in use.</returns>
  /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
  public static LilBox? OfSpace(LilSpace space, CancellationToken cancellationToken)
  {
    var accumulator = new BoxAccumulator();
    foreach (var key in space.Geometry.SortedKeys)
    {
      cancellationToken.ThrowIfCancellationRequested();
      if (!space.Geometry.TryGet(key, out var chunk)) continue;
      for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
        if (chunk.Cells[index].Fill != EnCellFill.Empty) accumulator.Add(ChunkAddressing.CellAt(chunk.Origin, index));
    }

    foreach (var key in space.Owners.SortedKeys)
    {
      cancellationToken.ThrowIfCancellationRequested();
      if (!space.Owners.TryGet(key, out var chunk)) continue;
      for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
        if (chunk.Owner[index] != 0) accumulator.Add(ChunkAddressing.CellAt(chunk.Origin, index));
    }

    return accumulator.Box;
  }

  /// <summary>Grows a box cell by cell.</summary>
  private struct BoxAccumulator
  {
    /// <summary>Whether a cell was added.</summary>
    private bool _any;
    /// <summary>Smallest coordinates seen (inclusive).</summary>
    private LilPoint _min;
    /// <summary>Largest coordinates seen (inclusive).</summary>
    private LilPoint _max;

    /// <summary>Extends the box to contain the cell.</summary>
    /// <param name="cell">Cell to include.</param>
    public void Add(LilPoint cell)
    {
      if (!_any)
      {
        _any = true;
        _min = _max = cell;
        return;
      }
      _min = new LilPoint(Math.Min(_min.X, cell.X), Math.Min(_min.Y, cell.Y), Math.Min(_min.Z, cell.Z));
      _max = new LilPoint(Math.Max(_max.X, cell.X), Math.Max(_max.Y, cell.Y), Math.Max(_max.Z, cell.Z));
    }

    /// <summary>The box so far; <see langword="null"/> when empty.</summary>
    public readonly LilBox? Box =>
      _any ? new LilBox(_min, new LilPoint(_max.X - _min.X + 1, _max.Y - _min.Y + 1, _max.Z - _min.Z + 1)) : null;
  }
}
