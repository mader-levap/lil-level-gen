using System;
using System.Collections.Generic;
using System.Threading;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

/// <summary>
/// Computes tight bounds of spaces and areas from the grids, read-only, for comparison with stored <c>Bounds</c>.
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
    foreach (var (_, chunk) in space.Geometry.SortedChunks())
    {
      cancellationToken.ThrowIfCancellationRequested();
      for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
        if (chunk.Cells[index].Fill != EnCellFill.Empty) accumulator.Add(ChunkAddressing.CellAt(chunk.Origin, index));
    }

    foreach (var (_, chunk) in space.Owners.SortedChunks())
    {
      cancellationToken.ThrowIfCancellationRequested();
      for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
        if (chunk.Owner[index] != 0) accumulator.Add(ChunkAddressing.CellAt(chunk.Origin, index));
    }

    return accumulator.Box;
  }

  /// <summary>
  /// The tight box of every area: the cells owned by it and by its descendants in the same space. An owned cell
  /// counts for its owner and for every ancestor whose space is the cell's space (ancestors in other spaces are
  /// skipped, the walk goes on above them). An owner whose own space differs from the cell's (a broken map)
  /// counts the cell for itself alone, as the editor's bookkeeping does. Walks stop after as many steps as there are areas, so a cyclic tree
  /// (a broken map) still ends. Removed areas get no box; live spaces only.
  /// </summary>
  /// <param name="map">Map whose references are sound.</param>
  /// <param name="cancellationToken">Token checked once per chunk.</param>
  /// <returns>Boxes indexed by area id − 1 (min inclusive, size in cells); <see langword="null"/> when an area has no cells.</returns>
  /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
  public static LilBox?[] OfAreas(LilMap map, CancellationToken cancellationToken)
  {
    var boxes = new BoxAccumulator[map.Areas.Count];
    // Per owner first (indexed by area id − 1, reused for every space), so the ancestor walk runs once per
    // owner and space, not once per cell.
    var perOwner = new BoxAccumulator[map.Areas.Count];
    foreach (var space in MapObjects.Live(map.Spaces))
    {
      Array.Clear(perOwner, 0, perOwner.Length);
      foreach (var (_, chunk) in space.Owners.SortedChunks())
      {
        cancellationToken.ThrowIfCancellationRequested();
        for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
        {
          var owner = chunk.Owner[index];
          if (owner == 0) continue;
          perOwner[owner - 1].Add(ChunkAddressing.CellAt(chunk.Origin, index));
        }
      }

      for (var owner = 1; owner <= perOwner.Length; owner++)
      {
        var box = perOwner[owner - 1];
        if (box.IsEmpty) continue;
        boxes[owner - 1].Merge(box);
        if (map.Areas[owner - 1].SpaceId != space.Id) continue;
        foreach (var id in AreaTree.Ancestors(map, owner))
          if (map.Areas[id - 1].SpaceId == space.Id) boxes[id - 1].Merge(box);
      }
    }

    var result = new LilBox?[boxes.Length];
    for (var index = 0; index < boxes.Length; index++)
      result[index] = map.Areas[index].Removed ? null : boxes[index].Box;
    return result;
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

    /// <summary>Whether no cell was added yet.</summary>
    public readonly bool IsEmpty => !_any;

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

    /// <summary>Extends the box to contain another one.</summary>
    /// <param name="other">Box to include; nothing happens when it is empty.</param>
    public void Merge(BoxAccumulator other)
    {
      if (!other._any) return;
      Add(other._min);
      Add(other._max);
    }

    /// <summary>The box so far; <see langword="null"/> when empty.</summary>
    public readonly LilBox? Box =>
      _any ? new LilBox(_min, new LilPoint(_max.X - _min.X + 1, _max.Y - _min.Y + 1, _max.Z - _min.Z + 1)) : null;
  }
}
