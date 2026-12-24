using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>How the floor on one side of a door looks, as its threshold continues it.</summary>
/// <param name="Material">Its material: index in the map's finishes, 0 for none.</param>
/// <param name="Area">The look of the area that dresses it; null without a slab that seams may join.</param>
internal readonly record struct FloorLook(ushort Material, AreaLook? Area)
{
  /// <summary>Read the floor beside an opening's bottom row, in the first column that has one.</summary>
  /// <param name="context">What the realization knows.</param>
  /// <param name="opening">An opening in a wall.</param>
  /// <param name="side">The side of the wall.</param>
  /// <returns>Its look; without a material and an area when there is no floor.</returns>
  public static FloorLook Of(PieceContext context, LilOpening opening, EnFaceSide side)
  {
    var (map, rect) = (context.Map, opening.Rect);
    var cells = map.Spaces[opening.SpaceId - 1].CreateAccessor();
    for (var column = rect.MinU; column < rect.MaxU; column++)
    {
      if (DoorFloors.TopAt(map, ref cells, rect, side, column) is null) continue;
      var cell = DoorFloors.CellAt(rect, side, column);
      var at = new LilFaceRef(cell, EnDimension.Z);
      var floor = cells.GetFace(at);
      if (floor.BoundaryType == 0) return new FloorLook(cells.GetCell(cell.Move(EnDimension.Z, -1)).Material, null);
      var faces = context.FacesOf(opening.SpaceId);
      var look = faces.Side(faces.Around(at), floor, EnFaceSide.B);
      return new FloorLook(look.Material, SeamPieces.IsSurface(map.BoundaryTypes[floor.BoundaryType]) ? look.Area : null);
    }
    return default;
  }
}
