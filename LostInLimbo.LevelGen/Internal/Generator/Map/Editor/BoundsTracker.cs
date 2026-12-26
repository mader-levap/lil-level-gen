using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Editor;

/// <summary>
/// Keeps the <c>Bounds</c> of every area and space of one map tight: per-layer cell counts
/// (<see cref="LayerCounts"/>) per area and per space, updated on every write that changes ownership or
/// whether a cell is in use, with the stored <c>Bounds</c> rewritten from them.
/// </summary>
/// <remarks>
/// <para>
/// An area counts the cells owned by it and by its descendants in the same space: an owned cell is counted
/// for its owner and every live ancestor in the owner's space (removed ancestors and those in other spaces
/// are skipped). An owner whose own space differs from the cell's space (an invalid map) is counted for
/// itself alone. A space counts its cells in use: <see cref="LilCell.Fill"/> not
/// <see cref="EnCellFill.Empty"/>, or owned.
/// </para>
/// <para>
/// Bookkeeping of <c>LevelMapEditor</c> only: never stored in the map. Built from the grids of every live
/// space on construction, which also rewrites every stored <c>Bounds</c> (so bounds left stale by hand edits
/// are repaired; removed objects get <see langword="null"/>). Deterministic; not thread-safe.
/// </para>
/// </remarks>
internal sealed class BoundsTracker
{
  /// <summary>The map whose bounds are kept.</summary>
  private readonly LilMap _map;

  /// <summary>Counts per area, indexed by id − 1; created on first use.</summary>
  private readonly List<LayerCounts?> _areas = [];

  /// <summary>Counts per space, indexed by id − 1; created on first use.</summary>
  private readonly List<LayerCounts?> _spaces = [];

  /// <summary>Scratch list of <see cref="CollectCountedAreas"/>, reused so updates don't allocate a list each.</summary>
  private readonly List<int> _countedAreas = [];

  /// <summary>Whether a batch is open (<see cref="BeginBatch"/>): counts change, <c>Bounds</c> wait for <see cref="EndBatch"/>.</summary>
  private bool _batching;

  /// <summary>Ids of the areas whose counts changed in the open batch, each once.</summary>
  private readonly List<int> _pendingAreas = [];

  /// <summary>Ids of the spaces whose counts changed in the open batch, each once.</summary>
  private readonly List<int> _pendingSpaces = [];

  /// <summary>Whether an area id − 1 is in <see cref="_pendingAreas"/>.</summary>
  private readonly List<bool> _areaPending = [];

  /// <summary>Whether a space id − 1 is in <see cref="_pendingSpaces"/>.</summary>
  private readonly List<bool> _spacePending = [];

  /// <summary>Key of the cached owner change of the open batch: space, old owner, new owner; space 0 when none.</summary>
  private (int Space, int Old, int New) _run;

  /// <summary>Counts losing the cell in the cached owner change (the old owner and its counted ancestors).</summary>
  private readonly List<LayerCounts> _runLosing = [];

  /// <summary>Counts gaining the cell in the cached owner change (the new owner and its counted ancestors).</summary>
  private readonly List<LayerCounts> _runGaining = [];

  /// <summary>Build the counts from the map's grids and rewrite every stored <c>Bounds</c>.</summary>
  /// <param name="map">Map that passed the fundamental and reference checks.</param>
  /// <param name="paramName">Parameter name for the exception.</param>
  /// <exception cref="ArgumentException">The area parents form a cycle.</exception>
  public BoundsTracker(LilMap map, string paramName)
  {
    _map = map;
    CheckNoParentCycles(map, paramName);

    foreach (var space in map.Spaces)
    {
      if (space.Removed) continue;
      CountGeometry(space);
      CountOwners(space);
    }

    foreach (var area in map.Areas)
      area.Bounds = area.Removed ? null : _areas.Count >= area.Id ? _areas[area.Id - 1]?.Box : null;
    foreach (var space in map.Spaces)
      space.Bounds = space.Removed ? null : _spaces.Count >= space.Id ? _spaces[space.Id - 1]?.Box : null;
  }

  /// <summary>
  /// Record a change of a cell's owner: the old owner and its counted ancestors lose it, the new owner and
  /// its counted ancestors gain it, and their <c>Bounds</c> are rewritten. Call before or after the raw
  /// write; the space counts are updated separately (<see cref="UpdateInUse"/>). Allocates only when an area
  /// is first counted or its counts must grow.
  /// </summary>
  /// <param name="spaceId">Space of the cell.</param>
  /// <param name="cell">The cell.</param>
  /// <param name="oldOwner">Previous owner; 0 = none.</param>
  /// <param name="newOwner">New owner; 0 = none.</param>
  public void ChangeOwner(int spaceId, LilPoint cell, int oldOwner, int newOwner)
  {
    if (oldOwner == newOwner) return;
    if (_batching)
    {
      ChangeOwnerBatched(spaceId, cell, oldOwner, newOwner);
      return;
    }
    if (oldOwner != 0)
    {
      CollectCountedAreas(spaceId, oldOwner);
      foreach (var id in _countedAreas)
      {
        var counts = ForArea(id);
        counts.Remove(cell);
        _map.Areas[id - 1].Bounds = counts.Box;
      }
    }
    if (newOwner != 0)
    {
      CollectCountedAreas(spaceId, newOwner);
      foreach (var id in _countedAreas)
      {
        var counts = ForArea(id);
        counts.Add(cell);
        _map.Areas[id - 1].Bounds = counts.Box;
      }
    }
  }

  /// <summary>Record whether a cell was and is in use, updating the space's counts and <c>Bounds</c>.</summary>
  /// <param name="space">Space of the cell.</param>
  /// <param name="cell">The cell.</param>
  /// <param name="wasInUse">Whether it was in use before the write.</param>
  /// <param name="isInUse">Whether it is in use after the write.</param>
  public void UpdateInUse(LilSpace space, LilPoint cell, bool wasInUse, bool isInUse)
  {
    if (wasInUse == isInUse) return;
    var counts = ForSpace(space.Id);
    if (isInUse) counts.Add(cell);
    else counts.Remove(cell);
    if (_batching) MarkPending(_spacePending, _pendingSpaces, space.Id);
    else space.Bounds = counts.Box;
  }

  #region Batches

  /// <summary>
  /// Open a batch: until <see cref="EndBatch"/>, <see cref="ChangeOwner"/> and <see cref="UpdateInUse"/> update the
  /// counts only, and the ancestors of an owner change are looked up once while the (space, old, new) triple repeats.
  /// The area tree must not change inside a batch. The result after <see cref="EndBatch"/> equals the unbatched one.
  /// </summary>
  /// <exception cref="InvalidOperationException">A batch is already open.</exception>
  public void BeginBatch()
  {
    if (_batching) throw new InvalidOperationException("A bounds batch is already open.");
    _batching = true;
  }

  /// <summary>Close the batch: write the <c>Bounds</c> of every area and space whose counts changed in it.</summary>
  public void EndBatch()
  {
    foreach (var id in _pendingAreas)
    {
      _map.Areas[id - 1].Bounds = ForArea(id).Box;
      _areaPending[id - 1] = false;
    }
    foreach (var id in _pendingSpaces)
    {
      _map.Spaces[id - 1].Bounds = ForSpace(id).Box;
      _spacePending[id - 1] = false;
    }
    _pendingAreas.Clear();
    _pendingSpaces.Clear();
    _run = default;
    _runLosing.Clear();
    _runGaining.Clear();
    _batching = false;
  }

  /// <summary>A batched owner change: the counts of the cached triple, recollected when the triple changes.</summary>
  private void ChangeOwnerBatched(int spaceId, LilPoint cell, int oldOwner, int newOwner)
  {
    if (_run != (spaceId, oldOwner, newOwner))
    {
      _run = (spaceId, oldOwner, newOwner);
      CollectRun(spaceId, oldOwner, _runLosing);
      CollectRun(spaceId, newOwner, _runGaining);
    }
    foreach (var counts in _runLosing) counts.Remove(cell);
    foreach (var counts in _runGaining) counts.Add(cell);
  }

  /// <summary>Counts of an owner and its counted ancestors (none for owner 0), marking each area pending.</summary>
  private void CollectRun(int spaceId, int ownerId, List<LayerCounts> run)
  {
    run.Clear();
    if (ownerId == 0) return;
    CollectCountedAreas(spaceId, ownerId);
    foreach (var id in _countedAreas)
    {
      run.Add(ForArea(id));
      MarkPending(_areaPending, _pendingAreas, id);
    }
  }

  /// <summary>Add an id to a pending list once.</summary>
  private static void MarkPending(List<bool> flags, List<int> pending, int id)
  {
    while (flags.Count < id) flags.Add(false);
    if (flags[id - 1]) return;
    flags[id - 1] = true;
    pending.Add(id);
  }

  #endregion

  #region Build

  /// <summary>Count every non-empty cell of a space as in use.</summary>
  private void CountGeometry(LilSpace space)
  {
    var spaceCounts = ForSpace(space.Id);
    foreach (var (_, chunk) in space.Geometry.SortedChunks())
    {
      for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
      {
        if (chunk.Cells[index].Fill != EnCellFill.Empty) spaceCounts.Add(ChunkAddressing.CellAt(chunk.Origin, index));
      }
    }
  }

  /// <summary>
  /// Count every owned cell for its areas, and for the space when it was not counted as non-empty. Each cell is
  /// first counted for its owner alone; then each owner's counts are merged into every area that counts its
  /// cells (<see cref="CollectCountedAreas"/>), so ancestors cost per owner, not per cell.
  /// </summary>
  private void CountOwners(LilSpace space)
  {
    var spaceCounts = ForSpace(space.Id);
    var byOwner = new List<LayerCounts?>();
    var lastOwner = 0;
    LayerCounts? lastCounts = null;

    foreach (var (key, chunk) in space.Owners.SortedChunks())
    {
      // Both grids share chunk keys: one lookup serves the whole chunk.
      var cells = space.Geometry.TryGet(key, out var geometry) ? geometry.Cells : null;
      for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
      {
        var owner = chunk.Owner[index];
        if (owner == 0) continue;

        if (owner != lastOwner)
        {
          lastOwner = owner;
          lastCounts = GetOrCreate(byOwner, owner);
        }
        var cell = ChunkAddressing.CellAt(chunk.Origin, index);
        lastCounts!.Add(cell);
        if (cells is null || cells[index].Fill == EnCellFill.Empty) spaceCounts.Add(cell);
      }
    }

    for (var owner = 1; owner <= byOwner.Count; owner++)
    {
      if (byOwner[owner - 1] is not { } ownCells) continue;
      CollectCountedAreas(space.Id, owner);
      foreach (var id in _countedAreas) ForArea(id).AddAll(ownCells);
    }
  }

  /// <summary>Reject parent chains that loop: walks up such a chain reach no root, so ancestor counts would be wrong.</summary>
  /// <param name="map">Map that passed the fundamental and reference checks.</param>
  /// <param name="paramName">Parameter name for the exception; null to name none.</param>
  /// <exception cref="ArgumentException">The area parents form a cycle.</exception>
  internal static void CheckNoParentCycles(LilMap map, string? paramName)
  {
    foreach (var area in map.Areas)
    {
      if (!AreaTree.TryGetDepth(map, area.Id, out _))
        throw new ArgumentException(
          Invariant($"The map is broken: the parents of area {area.Id} form a cycle. Run LevelMapValidation to list every issue."), paramName);
    }
  }

  #endregion

  #region Helpers

  /// <summary>
  /// Fill <see cref="_countedAreas"/> with the ids of the areas that count a cell owned by
  /// <paramref name="ownerId"/> in space <paramref name="spaceId"/>: the owner, then every live ancestor in that
  /// space, nearest first. An owner in another space than the cell is listed alone.
  /// </summary>
  private void CollectCountedAreas(int spaceId, int ownerId)
  {
    _countedAreas.Clear();
    _countedAreas.Add(ownerId);
    if (_map.Areas[ownerId - 1].SpaceId != spaceId) return;

    foreach (var id in AreaTree.Ancestors(_map, ownerId))
    {
      var ancestor = _map.Areas[id - 1];
      if (ancestor.SpaceId == spaceId && !ancestor.Removed) _countedAreas.Add(id);
    }
  }

  /// <summary>Counts of an area, created on first use.</summary>
  private LayerCounts ForArea(int id) => GetOrCreate(_areas, id);

  /// <summary>Counts of a space, created on first use.</summary>
  private LayerCounts ForSpace(int id) => GetOrCreate(_spaces, id);

  /// <summary>Entry <paramref name="id"/> − 1 of a list, growing the list and creating the counts as needed.</summary>
  private static LayerCounts GetOrCreate(List<LayerCounts?> list, int id)
  {
    while (list.Count < id) list.Add(null);
    return list[id - 1] ??= new LayerCounts();
  }

  #endregion
}
