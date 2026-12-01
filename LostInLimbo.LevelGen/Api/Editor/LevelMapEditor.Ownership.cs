using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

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
  /// <exception cref="ArgumentException">The space or area is unknown or removed, the area lies in another space, or the box is invalid or outside the limits.</exception>
  /// <exception cref="InvalidOperationException">The area has live children.</exception>
  public void FillOwners(int spaceId, LilBox box, int areaId)
  {
    var space = GetLiveSpace(spaceId, nameof(spaceId));
    CheckBox(box, nameof(box));
    CheckOwner(spaceId, areaId);
    ForEachCellIn(box, cell => WriteOwnerTracked(space, cell, areaId));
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
  }

  /// <summary>Reject an owner that is not 0 or a live leaf of the space.</summary>
  private void CheckOwner(int spaceId, int areaId)
  {
    if (areaId == 0) return;
    var area = GetLiveArea(areaId, nameof(areaId));
    if (area.SpaceId != spaceId)
      throw new ArgumentException($"Area {areaId} lies in space {area.SpaceId}, not {spaceId}.", nameof(areaId));
    if (HasLiveChildren(area))
      throw new InvalidOperationException($"Area {areaId} has live children; only leaves own cells.");
  }

  #endregion
}
