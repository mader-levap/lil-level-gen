using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;

/// <summary>
/// The reservations (<see cref="EnEntityKind.Reserve"/>) that keep the space clear an asset asks for, for an item or an opening
/// about to be added. Adds their entity types to the map, but not the reservations: the builder checks them first, adds them
/// with their owner and binds them to it (<see cref="EnObjectLinkKind.Bound"/>). Deterministic.
/// </summary>
internal static class Clearances
{
  /// <summary>Start of every type key.</summary>
  private const string KeyPrefix = "reserve.clearance.";

  /// <summary>Start of the type keys of reservations beside openings; their size along X, Y and Z in millimeters follows.</summary>
  public const string OpeningKeyPrefix = KeyPrefix + "opening.";

  /// <summary>Millimeters in a meter.</summary>
  private const float MillimetersPerMeter = 1000f;

  /// <summary>
  /// The reservations of an entity asset's <see cref="ThmAsset.Clearance"/>, one per box, turned with the item. All or nothing:
  /// where one can't be held, the item doesn't fit either. That is so when this returns null, and when the editor refuses one
  /// (a wall through it, no room, no mount for a surface).
  /// </summary>
  /// <remarks>
  /// <para>
  /// A clearance usually covers other cells than the item, so its type has a pivot of its own, the middle of its box. One that
  /// claims a surface takes the item's mount and must have its pivot on that plane; its key then ends with the box's local
  /// axis across the mount, since that depends on how the asset hangs.
  /// </para>
  /// <para>
  /// A box in the cells beside the item could be held behind a wall, where it keeps nothing clear for the item. The editor
  /// sees one entity at a time and can't tell, so that is checked here.
  /// </para>
  /// </remarks>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="catalog">The catalog.</param>
  /// <param name="item">The item to be added; its type is in the map already.</param>
  /// <param name="assetKey">Key of its asset.</param>
  /// <returns>
  /// The reservations, in the order of the asset's boxes; empty when it has none; null when a movement-blocking face lies
  /// between the cells of the item and those of a box.
  /// </returns>
  /// <exception cref="ArgumentException">The catalog has no <see cref="EnThmAssetKind.Entity"/> asset of that key.</exception>
  public static IReadOnlyList<LilEntitySpec>? Of(LevelMapEditor editor, ThmCatalog catalog, LilEntitySpec item, string assetKey)
  {
    var asset = CatalogEntries.Find(catalog, assetKey, EnThmAssetKind.Entity);
    var result = new List<LilEntitySpec>(asset.Clearance.Count);
    for (var index = 0; index < asset.Clearance.Count; index++)
    {
      var clearance = asset.Clearance[index];
      var key = string.Format(CultureInfo.InvariantCulture, "{0}{1}.{2}", KeyPrefix, assetKey, index);
      var reservation = ItemReservation(editor, item, clearance, key);
      if (IsWalledOff(editor.Map, item, reservation)) return null;
      result.Add(reservation);
    }
    return result;
  }

  /// <summary>
  /// The reservations of an opening asset's <see cref="ThmAsset.OpeningClearance"/>: on each side of the opening, a box as wide and high
  /// as the opening with its frame (<see cref="OpeningOutline"/>) and as deep as the asset says, measured from the wall's plane. It keeps
  /// <see cref="PathKeeper.Inset"/> off the faces around its cells, so it claims no surface. It ends before the first layer of cells that
  /// can't be held: a cell outside the limits, unowned or solid, or a movement-blocking face between its cells or before it.
  /// </summary>
  /// <param name="editor">Editor of the map, with the geometry around the opening in place.</param>
  /// <param name="catalog">The catalog.</param>
  /// <param name="opening">The opening to be added; its inset and frame must be valid for its rect.</param>
  /// <param name="assetKey">Key of its asset.</param>
  /// <param name="front">Side the asset's front looks toward.</param>
  /// <returns>At most one reservation per side, the front one first; none where no box is left. Equal boxes share a type.</returns>
  /// <exception cref="ArgumentException">
  /// The catalog has no <see cref="EnThmAssetKind.Opening"/> asset of that key, or the inset leaves no clear area or no room for the frame.
  /// </exception>
  public static IReadOnlyList<LilEntitySpec> Of(LevelMapEditor editor, ThmCatalog catalog, LilOpeningSpec opening, string assetKey,
    EnFaceSide front = EnFaceSide.A)
  {
    var asset = CatalogEntries.Find(catalog, assetKey, EnThmAssetKind.Opening);
    if (asset.OpeningClearance is not { } clearance) return [];
    if (OpeningOutline.Of(opening.Kind, opening.Rect, opening.Inset, opening.Frame) is not { } outline)
      throw new ArgumentException("The opening's inset leaves no clear area, or no room for its frame.", nameof(opening));

    var taken = TakenFaces(opening.Rect, outline);
    var result = new List<LilEntitySpec>(2);
    foreach (var (side, depth) in new[] { (front, clearance.Front), (front.Opposite(), clearance.Back) })
      if (HeldCells(editor.Map, opening.SpaceId, taken, side, depth) is { } cells
        && BoxReservation(editor, opening.SpaceId, cells, outline, taken, side, depth) is { } reservation) result.Add(reservation);
    return result;
  }

  #region Items

  /// <summary>The reservation of one box beside an item.</summary>
  private static LilEntitySpec ItemReservation(LevelMapEditor editor, LilEntitySpec item, ThmClearance clearance, string key)
  {
    var pivot = (clearance.BoxMin + clearance.BoxMax) / 2;
    var mount = (clearance.Occupancy & EnOccupancy.Surface) != 0 ? item.Mount : EnMount.None;
    if (mount != EnMount.None)
    {
      var localAxis = LocalAxisAcross(mount, item.Rotation);
      pivot = DrawnFit.With(pivot, localAxis, 0f);
      key += localAxis switch { EnDimension.X => ".x", EnDimension.Y => ".y", _ => ".z" };
    }

    var position = item.Position + Vector3.Transform(pivot, item.Rotation);
    var anchor = new LilPoint((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), (int)MathF.Floor(position.Z));
    if (mount != EnMount.None)
    {
      // On the mount's plane exactly, and in the item's layer of cells: rounding may put the position on either side of it.
      var axis = DrawnFit.MountAxis(mount);
      position = DrawnFit.With(position, axis, DrawnFit.Get(item.Position, axis));
      anchor = anchor.Move(axis, DrawnFit.Get(item.Anchor, axis) - DrawnFit.Get(anchor, axis));
    }
    return new LilEntitySpec
    {
      Kind = EnEntityKind.Reserve,
      Type = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = key, BoxMin = clearance.BoxMin - pivot, BoxMax = clearance.BoxMax - pivot, Occupancy = clearance.Occupancy,
      }),
      SpaceId = item.SpaceId, Position = position, Rotation = item.Rotation, Anchor = anchor, Mount = mount,
    };
  }

  /// <summary>Whether a movement-blocking face lies between a cell of the item and a cell of its reservation.</summary>
  private static bool IsWalledOff(LilMap map, LilEntitySpec item, LilEntitySpec reservation)
  {
    var space = map.Spaces[item.SpaceId - 1];
    var (own, kept) = (CellsOf(map, item), CellsOf(map, reservation));
    foreach (var cell in own.Cells())
    {
      if (kept.Contains(cell)) continue;
      foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
      {
        if (kept.Contains(cell.Move(axis, -1)) && Blocks(map, space, new LilFaceRef(cell, axis))) return true;
        if (kept.Contains(cell.Move(axis, 1)) && Blocks(map, space, new LilFaceRef(cell.Move(axis, 1), axis))) return true;
      }
    }
    return false;
  }

  /// <summary>The cells an entity to be added covers.</summary>
  private static LilBox CellsOf(LilMap map, LilEntitySpec spec) => EntityFootprint.Cells(
    new LilEntity { Position = spec.Position, Rotation = spec.Rotation, Anchor = spec.Anchor, Mount = spec.Mount }, map.EntityTypes[spec.Type]);

  /// <summary>The local axis of a turned box that points most across a mount.</summary>
  private static EnDimension LocalAxisAcross(EnMount mount, Quaternion rotation)
  {
    var across = Vector3.Abs(Vector3.Transform(DrawnFit.Outward(mount), Quaternion.Conjugate(rotation)));
    return across.X > across.Y && across.X > across.Z ? EnDimension.X : across.Y > across.Z ? EnDimension.Y : EnDimension.Z;
  }

  #endregion

  #region Openings

  /// <summary>The part of an opening's rect whose columns and rows its outline overlaps.</summary>
  private static LilFaceRect TakenFaces(LilFaceRect rect, PlaneSpan outline)
  {
    var (minU, maxU) = Range(outline.MinU - rect.MinU, outline.MaxU - rect.MinU, rect.SizeU);
    var (minV, maxV) = Range(outline.MinV - rect.MinV, outline.MaxV - rect.MinV, rect.SizeV);
    return rect with { MinU = rect.MinU + minU, SizeU = maxU - minU, MinV = rect.MinV + minV, SizeV = maxV - minV };

    static (int Min, int Max) Range(float from, float to, int size)
    {
      var min = Math.Clamp((int)MathF.Floor(from + MapTolerances.PositionEpsilon), 0, size - 1);
      return (min, Math.Clamp((int)MathF.Ceiling(to - MapTolerances.PositionEpsilon), min + 1, size));
    }
  }

  /// <summary>The cells kept clear on one side of an opening; null when the depth is 0 or the first layer can't be held.</summary>
  private static LilBox? HeldCells(LilMap map, int spaceId, LilFaceRect taken, EnFaceSide side, float depth)
  {
    var space = map.Spaces[spaceId - 1];
    var first = taken.GetCells(side);
    var step = side == EnFaceSide.A ? -1 : 1;
    var layers = 0;
    while (layers < depth - MapTolerances.PositionEpsilon && CanHold(map, space, MoveLayer(first, layers), taken.Axis, side, layers > 0)) layers++;
    if (layers == 0) return null;

    var last = MoveLayer(first, layers - 1);
    return new LilBox(side == EnFaceSide.A ? last.Min : first.Min, first.Size.Move(taken.Axis, layers - 1));

    LilBox MoveLayer(LilBox cells, int count) => new(cells.Min.Move(taken.Axis, step * count), cells.Size);
  }

  /// <summary>Whether a layer of cells, one deep along an axis, can belong to a reservation.</summary>
  /// <param name="map">The map.</param>
  /// <param name="space">The space.</param>
  /// <param name="layer">The cells.</param>
  /// <param name="axis">Axis of the opening.</param>
  /// <param name="side">Side of the opening the layer is on.</param>
  /// <param name="hasLayerBefore">Whether another layer lies between it and the opening.</param>
  private static bool CanHold(LilMap map, LilSpace space, LilBox layer, EnDimension axis, EnFaceSide side, bool hasLayerBefore)
  {
    foreach (var cell in layer.Cells())
    {
      if (!CoordinateLimits.IsCellInLimits(cell) || space.GetOwner(cell) == 0 || space.GetCell(cell).Fill == EnCellFill.Solid) return false;
      if (hasLayerBefore && Blocks(map, space, new LilFaceRef(side == EnFaceSide.A ? cell.Move(axis, 1) : cell, axis))) return false;
      foreach (var across in new[] { axis.GetU(), axis.GetV() })
        if (DrawnFit.Get(cell, across) > DrawnFit.Get(layer.Min, across) && Blocks(map, space, new LilFaceRef(cell, across))) return false;
    }
    return true;
  }

  /// <summary>The reservation in front of an opening on one side, or null when nothing of its box is left.</summary>
  /// <param name="editor">The editor.</param>
  /// <param name="spaceId">The space.</param>
  /// <param name="cells">The cells it may use.</param>
  /// <param name="outline">What the opening takes of its plane.</param>
  /// <param name="taken">The faces it takes a part of.</param>
  /// <param name="side">Side of the opening.</param>
  /// <param name="depth">How far it reaches from the opening's plane, meters.</param>
  private static LilEntitySpec? BoxReservation(LevelMapEditor editor, int spaceId, LilBox cells, PlaneSpan outline, LilFaceRect taken, EnFaceSide side,
    float depth)
  {
    var (near, far) = side == EnFaceSide.A ? (taken.Plane - depth, (float)taken.Plane) : (taken.Plane, taken.Plane + depth);
    var inset = new Vector3(PathKeeper.Inset);
    var min = Vector3.Max(PanelFrame.ToWorld(taken.Axis, near, outline.MinU, outline.MinV), ToVector(cells.Min) + inset);
    var max = Vector3.Min(PanelFrame.ToWorld(taken.Axis, far, outline.MaxU, outline.MaxV), ToVector(cells.Max) - inset);

    // In whole millimeters, so openings of one asset share a type wherever they are.
    var (x, y, z) = (Millimeters(max.X - min.X), Millimeters(max.Y - min.Y), Millimeters(max.Z - min.Z));
    if (x <= 0 || y <= 0 || z <= 0) return null;
    return new LilEntitySpec
    {
      Kind = EnEntityKind.Reserve,
      Type = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = string.Format(CultureInfo.InvariantCulture, "{0}{1}x{2}x{3}", OpeningKeyPrefix, x, y, z), BoxMin = Vector3.Zero,
        BoxMax = new Vector3(x, y, z) / MillimetersPerMeter, Occupancy = EnOccupancy.Body | EnOccupancy.Exact,
      }),
      SpaceId = spaceId, Position = min, Mount = EnMount.None,
      Anchor = new LilPoint((int)MathF.Floor(min.X), (int)MathF.Floor(min.Y), (int)MathF.Floor(min.Z)),
    };

    static int Millimeters(float meters) => (int)MathF.Round(meters * MillimetersPerMeter);
    static Vector3 ToVector(LilPoint point) => new(point.X, point.Y, point.Z);
  }

  #endregion

  /// <summary>Whether a face has a movement-blocking boundary, whatever opening cuts it.</summary>
  private static bool Blocks(LilMap map, LilSpace space, LilFaceRef face) =>
    (map.BoundaryTypes[space.GetFace(face).BoundaryType].Flags & EnBoundaryFlags.BlocksMovement) != 0;
}
