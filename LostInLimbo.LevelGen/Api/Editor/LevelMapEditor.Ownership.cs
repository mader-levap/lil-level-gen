using System;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Api.Editor;

/// <summary>Ownership writes: cell owners, keeping area and space bounds tight.</summary>
public sealed partial class LevelMapEditor
{
  #region Owners

  /// <summary>
  /// Set the owner of one cell: the single ownership write. Keeps the bounds of the old and new owner, their
  /// ancestors in this space, and the space tight.
  /// </summary>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="cell">Cell coordinates within the coordinate limits.</param>
  /// <param name="areaId">0 (free void), or a live leaf area of this space.</param>
  /// <exception cref="ArgumentException">The space or area is unknown or removed, or the area lies in another space.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The cell lies outside the coordinate limits.</exception>
  /// <exception cref="InvalidOperationException">The area has live children (only leaves own cells).</exception>
  public void SetOwner(int spaceId, LilPoint cell, int areaId)
  {
    var space = GetLiveSpace(spaceId, nameof(spaceId));
    CheckCellInLimits(cell, nameof(cell));
    CheckOwner(spaceId, areaId);
    WriteOwnerTracked(space, cell, areaId);
  }

  /// <summary>Set the owner of every cell of a box; see <see cref="SetOwner"/>.</summary>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="box">Box within the coordinate limits.</param>
  /// <param name="areaId">0 (free void), or a live leaf area of this space.</param>
  /// <exception cref="ArgumentException">The space or area is unknown or removed, the area lies in another space, or
  /// the box is invalid or outside the limits.</exception>
  /// <exception cref="InvalidOperationException">The area has live children.</exception>
  public void FillOwners(int spaceId, LilBox box, int areaId)
  {
    var space = GetLiveSpace(spaceId, nameof(spaceId));
    CheckBox(box, nameof(box));
    CheckOwner(spaceId, areaId);
    var owner = new ConstantOwner(areaId);
    _bounds.BeginBatch();
    try
    {
      foreach (var (key, part) in ChunkAddressing.ChunkParts(box)) WriteOwnersInPart(space, key, part, ref owner);
    }
    finally
    {
      _bounds.EndBatch();
    }
  }

  /// <summary>Decides the new owner of each cell of a per-part owner write.</summary>
  private interface IOwnerDecider
  {
    /// <summary>The new owner of a cell; <paramref name="current"/> for no change.</summary>
    /// <param name="cell">The cell.</param>
    /// <param name="current">Its current owner.</param>
    int Decide(LilPoint cell, int current);
  }

  /// <summary>Every cell gets one owner.</summary>
  private readonly struct ConstantOwner(int areaId) : IOwnerDecider
  {
    /// <inheritdoc/>
    public int Decide(LilPoint cell, int current) => areaId;
  }

  /// <summary>
  /// Write the owners a decider picks for the cells of one chunk part, with the bookkeeping of
  /// <see cref="WriteOwnerTracked"/>: the chunks are looked up once, and the part's chunk is stamped once if anything
  /// changed. Call inside a bounds batch. Cells are visited in (Z, Y, X) order within the part.
  /// </summary>
  /// <typeparam name="TDecider">The decider (a struct, so calls are not virtual).</typeparam>
  /// <param name="space">A live space.</param>
  /// <param name="key">The part's chunk key.</param>
  /// <param name="part">Cells inside that chunk, within the coordinate limits.</param>
  /// <param name="decider">Picks each cell's new owner (0 or a checked leaf of the space).</param>
  private void WriteOwnersInPart<TDecider>(LilSpace space, LilPoint key, LilBox part, ref TDecider decider) where TDecider : struct, IOwnerDecider
  {
    var owners = space.Owners.TryGet(key, out var ownerChunk) ? ownerChunk.Owner : null;
    var cells = space.Geometry.TryGet(key, out var geometryChunk) ? geometryChunk.Cells : null;
    var changed = false;
    var (min, max) = (part.Min, part.Max);
    for (var z = min.Z; z < max.Z; z++)
    for (var y = min.Y; y < max.Y; y++)
    {
      var row = ChunkAddressing.LocalIndex(new LilPoint(min.X, y, z)) - min.X;
      for (var x = min.X; x < max.X; x++)
      {
        var index = row + x;
        var current = owners is null ? 0 : owners[index];
        var cell = new LilPoint(x, y, z);
        var target = decider.Decide(cell, current);
        if (target == current) continue;
        // A change from a missing chunk (owner 0) writes a non-zero owner, so the chunk is created only when needed.
        owners ??= space.Owners.GetOrCreate(key).Owner;
        var filled = cells is not null && cells[index].Fill != EnCellFill.Empty;
        _bounds.ChangeOwner(space.Id, cell, current, target);
        owners[index] = target;
        _bounds.UpdateInUse(space, cell, filled || current != 0, filled || target != 0);
        changed = true;
      }
    }
    if (changed) space.MarkChunk(key, Map.Revision);
  }

  /// <summary>Write a checked owner and update the area and space counts.</summary>
  private void WriteOwnerTracked(LilSpace space, LilPoint cell, int areaId)
  {
    var current = space.GetOwner(cell);
    if (current == areaId) return;
    var filled = space.GetCell(cell).Fill != EnCellFill.Empty;
    _bounds.ChangeOwner(space.Id, cell, current, areaId);
    space.WriteOwner(cell, areaId);
    _bounds.UpdateInUse(space, cell, filled || current != 0, filled || areaId != 0);
    Touch(space, cell);
  }

  /// <summary>Reject an owner that is not 0 or a live leaf of the space.</summary>
  private void CheckOwner(int spaceId, int areaId)
  {
    if (areaId == 0) return;
    var area = GetLiveArea(areaId, nameof(areaId));
    if (area.SpaceId != spaceId)
      throw new ArgumentException(Invariant($"Area {areaId} lies in space {area.SpaceId}, not {spaceId}."), nameof(areaId));
    CheckLeaf(area);
  }

  #endregion
}
