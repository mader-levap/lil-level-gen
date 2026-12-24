using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>What lies on the two sides of a face.</summary>
/// <param name="IsSolidA">Whether the cell on side A is solid.</param>
/// <param name="IsSolidB">Whether the cell on side B is solid.</param>
/// <param name="A">How the area on side A looks; null for free void and without a theme.</param>
/// <param name="B">How the area on side B looks; null for free void and without a theme.</param>
internal readonly record struct FaceSurroundings(bool IsSolidA, bool IsSolidB, AreaLook? A, AreaLook? B)
{
  /// <summary>The side nobody can see, since only its cell is solid; null when both or neither are.</summary>
  public EnFaceSide? BuriedSide => IsSolidA == IsSolidB ? null : IsSolidA ? EnFaceSide.A : EnFaceSide.B;

  /// <summary>Whether the cell on a side is solid.</summary>
  public bool IsSolid(EnFaceSide side) => side == EnFaceSide.A ? IsSolidA : IsSolidB;

  /// <summary>The look of the area on a side.</summary>
  public AreaLook? Of(EnFaceSide side) => side == EnFaceSide.A ? A : B;

  /// <summary>The side whose area decides what both share; null when neither has a theme.</summary>
  /// <param name="face">The face; it may name the side.</param>
  public EnFaceSide? DominantSide(LilFace face) => ThemeBorders.DominantSide(A?.Path, B?.Path, face.Dominant);

  /// <summary>The look of the dominant side's area; null when neither side has a theme.</summary>
  /// <param name="face">The face; it may name the side.</param>
  public AreaLook? Dominant(LilFace face) => DominantSide(face) is { } side ? Of(side) : null;
}

/// <summary>How one side of a face looks.</summary>
/// <param name="Area">The look of the area that dresses it; null when no theme is on either side.</param>
/// <param name="Scope">Decides the looks of its pieces; null without an area.</param>
/// <param name="Panels">The panels for the face's boundary type.</param>
/// <param name="Material">Its material, defaults resolved: index in the map's finishes, 0 for none.</param>
internal readonly record struct SideLook(AreaLook? Area, LookScope? Scope, PanelLook Panels, ushort Material);

/// <summary>
/// Finds how the sides of the faces of one space look: which path dresses each, its panels and its material. For one
/// realization; reads the map as it is. Deterministic.
/// </summary>
/// <remarks>A side against a solid cell can't be seen; it takes the look of the other side, so the face stays one piece.</remarks>
internal sealed class FaceLooks
{
  /// <summary>The map.</summary>
  private readonly LilMap _map;

  /// <summary>Looks of the areas.</summary>
  private readonly AreaLooks _areas;

  /// <summary>Reader of the space.</summary>
  private SpaceAccessor _space;

  /// <summary>Create for a space.</summary>
  /// <param name="map">The map.</param>
  /// <param name="space">The space.</param>
  /// <param name="areas">Looks of the areas.</param>
  public FaceLooks(LilMap map, LilSpace space, AreaLooks areas) => (_map, _areas, _space) = (map, areas, space.CreateAccessor());

  /// <summary>How the area owning a cell looks.</summary>
  /// <param name="cell">The cell.</param>
  /// <returns>Its look; null for free void and without a theme.</returns>
  public AreaLook? AreaAt(LilPoint cell) => _areas.Of(_space.GetOwner(cell));

  /// <summary>Read what lies on both sides of a face.</summary>
  /// <param name="at">Address of the face.</param>
  /// <returns>Its surroundings.</returns>
  public FaceSurroundings Around(LilFaceRef at)
  {
    var (a, b) = (at.Cell.Move(at.Axis, -1), at.Cell);
    return new FaceSurroundings(IsSolid(a), IsSolid(b), AreaAt(a), AreaAt(b));
  }

  /// <summary>How a side of a face looks.</summary>
  /// <param name="around">What lies on its sides.</param>
  /// <param name="face">The face; it has a boundary.</param>
  /// <param name="side">The side.</param>
  /// <returns>Its look.</returns>
  public SideLook Side(FaceSurroundings around, LilFace face, EnFaceSide side)
  {
    if (around.BuriedSide == side) side = side.Opposite();
    var type = _map.BoundaryTypes[face.BoundaryType];
    var isSeeThrough = (type.Flags & EnBoundaryFlags.BlocksSight) == 0;
    var role = ThemeBorders.SurfaceRoleOf(type.Kind, side, around.Of(side)?.Path);
    var finish = face.GetFinish(side);
    if (ThemeBorders.DressingSide(role, side, around.A?.Path, around.B?.Path, isSeeThrough, face.Dominant) is not { } dressing)
      return new SideLook(null, null, PanelLook.None, finish);
    var area = around.Of(dressing)!; // the dressing side has a path
    var scope = ThemeBorders.IsInterior(role) && !isSeeThrough ? area.Leaf : area.Exterior;
    return new SideLook(area, scope, area.Look.PanelsOf(face.BoundaryType), finish != 0 ? finish : area.Look.FinishOf(role));
  }

  /// <summary>The material of a side of a face, defaults resolved (a <see cref="SideFinish"/>).</summary>
  /// <param name="at">Address of the face.</param>
  /// <param name="face">The face; it has a boundary.</param>
  /// <param name="side">The side.</param>
  /// <returns>Index in the map's finishes; 0 for none.</returns>
  public ushort FinishOf(LilFaceRef at, LilFace face, EnFaceSide side)
  {
    // A buried side has no finish of its own, so one that has needs no look at its surroundings.
    var finish = face.GetFinish(side);
    return finish != 0 ? finish : Side(Around(at), face, side).Material;
  }

  /// <summary>Whether a cell is solid.</summary>
  private bool IsSolid(LilPoint cell) => _space.GetCell(cell).Fill == EnCellFill.Solid;
}
