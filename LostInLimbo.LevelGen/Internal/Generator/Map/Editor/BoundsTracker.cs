using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Editor;

/// <summary>
/// Keeps the <c>Bounds</c> of every area and space of one map tight: per-layer cell counts
/// (<see cref="LayerCounts"/>) per area and per space, updated on every write that changes ownership or
/// whether a cell is in use, with the stored <c>Bounds</c> rewritten from them.
/// </summary>
/// <remarks>
/// <para>
/// An area counts the cells owned by it and by its descendants in the same space: an owned cell is counted
/// for its owner and every ancestor in the owner's space (ancestors in other spaces are skipped). An owner
/// whose own space differs from the cell's space (an invalid map) is counted for itself alone. A space
/// counts its cells in use: <see cref="LilCell.Fill"/> not <see cref="EnCellFill.Empty"/>, or owned.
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

  /// <summary>Build the counts from the map's grids and rewrite every stored <c>Bounds</c>.</summary>
  /// <param name="map">Map that passed the fundamental and reference checks.</param>
  /// <param name="paramName">Parameter name for the exception.</param>
  /// <exception cref="ArgumentException">The area parents form a cycle.</exception>
  public BoundsTracker(LilMap map, string paramName)
  {
    _map = map;
    CheckNoParentCycles(paramName);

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
  /// write; the space counts are updated separately (<see cref="UpdateInUse"/>).
  /// </summary>
  /// <param name="spaceId">Space of the cell.</param>
  /// <param name="cell">The cell.</param>
  /// <param name="oldOwner">Previous owner; 0 = none.</param>
  /// <param name="newOwner">New owner; 0 = none.</param>
  public void ChangeOwner(int spaceId, LilPoint cell, int oldOwner, int newOwner)
  {
    if (oldOwner == newOwner) return;
    if (oldOwner != 0) VisitCountedAreas(spaceId, oldOwner, area => ForArea(area.Id).Remove(cell), writeBounds: true);
    if (newOwner != 0) VisitCountedAreas(spaceId, newOwner, area => ForArea(area.Id).Add(cell), writeBounds: true);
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
    space.Bounds = counts.Box;
  }

  #region Build

  /// <summary>Count every non-empty cell of a space as in use.</summary>
  private void CountGeometry(LilSpace space)
  {
    foreach (var key in space.Geometry.SortedKeys)
    {
      if (!space.Geometry.TryGet(key, out var chunk)) continue;
      for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
      {
        if (chunk.Cells[index].Fill != EnCellFill.Empty) ForSpace(space.Id).Add(ChunkAddressing.CellAt(chunk.Origin, index));
      }
    }
  }

  /// <summary>Count every owned cell for its areas, and for the space when it was not counted as non-empty.</summary>
  private void CountOwners(LilSpace space)
  {
    foreach (var key in space.Owners.SortedKeys)
    {
      if (!space.Owners.TryGet(key, out var chunk)) continue;
      for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
      {
        var owner = chunk.Owner[index];
        if (owner == 0) continue;

        var cell = ChunkAddressing.CellAt(chunk.Origin, index);
        VisitCountedAreas(space.Id, owner, area => ForArea(area.Id).Add(cell), writeBounds: false);
        if (space.GetCell(cell).Fill == EnCellFill.Empty) ForSpace(space.Id).Add(cell);
      }
    }
  }

  /// <summary>Reject parent chains that loop, which would make ancestor walks endless.</summary>
  private void CheckNoParentCycles(string paramName)
  {
    var areas = _map.Areas;
    foreach (var area in areas)
    {
      var current = area;
      for (var steps = 0; current.ParentId != 0; steps++)
      {
        if (steps >= areas.Count)
          throw new ArgumentException($"The map is broken: the parents of area {area.Id} form a cycle. Run LevelMapValidation to list every issue.", paramName);
        current = areas[current.ParentId - 1];
      }
    }
  }

  #endregion

  #region Helpers

  /// <summary>
  /// Visit the areas that count an owned cell: the owner, then every live ancestor in the cell's space. An
  /// owner in another space than the cell is visited alone.
  /// </summary>
  private void VisitCountedAreas(int spaceId, int ownerId, Action<LilMapArea> visit, bool writeBounds)
  {
    var owner = _map.Areas[ownerId - 1];
    Visit(owner);
    if (owner.SpaceId != spaceId) return;

    for (var parentId = owner.ParentId; parentId != 0;)
    {
      var ancestor = _map.Areas[parentId - 1];
      if (ancestor.SpaceId == spaceId && !ancestor.Removed) Visit(ancestor);
      parentId = ancestor.ParentId;
    }

    void Visit(LilMapArea area)
    {
      visit(area);
      if (writeBounds) area.Bounds = ForArea(area.Id).Box;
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
