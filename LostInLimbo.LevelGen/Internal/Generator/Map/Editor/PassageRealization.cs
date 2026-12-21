using LostInLimbo.LevelGen.Api.Map;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Editor;

/// <summary>
/// The realization table: whether a passage's linked elements realize its kind. Strict: at least one
/// required element, and every linked element of the type the table names fits the kind. Removed
/// elements are ignored. Shared by <see cref="LevelMapEditor.MarkPassageRealized"/> and the validator.
/// </summary>
/// <remarks>
/// <list type="table">
/// <item><term>Door</term><description>≥ 1 opening; every opening a <c>Doorway</c>, <c>Arch</c> or <c>Hole</c> on X/Y faces.</description></item>
/// <item><term>Vent</term><description>≥ 1 opening; every opening a <c>Vent</c>.</description></item>
/// <item><term>Open</term><description>No linked openings; at least one face without an opening (of any passage) that doesn't block movement between a non-solid cell under <c>AreaA</c> and a non-solid cell under <c>AreaB</c>, among the faces of <c>Region</c> or, without one, the faces of the cells in <c>AreaA</c>'s bounds (in <c>AreaA</c>'s space).</description></item>
/// <item><term>Stairs</term><description>≥ 1 feature; every feature <c>Stairs</c> or <c>Ramp</c>.</description></item>
/// <item><term>Climb</term><description>≥ 1 feature; every feature <c>Ladder</c> or <c>Rope</c>; every opening a <c>Hatch</c> or <c>Hole</c>.</description></item>
/// <item><term>Drop</term><description>≥ 1 opening; every opening a <c>Hole</c> or <c>Hatch</c> on Z faces with all cells above under <c>AreaA</c> and all below under <c>AreaB</c>; no <c>Ladder</c> or <c>Rope</c> feature.</description></item>
/// <item><term>Portal</term><description>≥ 1 portal (openings, e.g. the portals' doorways, allowed).</description></item>
/// </list>
/// Deterministic; reads only.
/// </remarks>
internal static class PassageRealization
{
  /// <summary>Find why a passage's elements don't realize its kind.</summary>
  /// <param name="map">The map; references must be sound.</param>
  /// <param name="passage">The passage.</param>
  /// <returns><see langword="null"/> when realized; otherwise a message naming the first problem.</returns>
  public static string? FindProblem(LilMap map, LilPassage passage)
  {
    var openings = map.Openings.LiveByIds(passage.OpeningIds).ToList();
    var features = map.Features.LiveByIds(passage.FeatureIds).ToList();
    return passage.Kind switch
    {
      EnPassageKind.Door => NeedOne(openings, "opening")
        ?? Every(openings, opening => opening.Kind is EnOpeningKind.Doorway or EnOpeningKind.Arch or EnOpeningKind.Hole && opening.Rect.Axis != EnDimension.Z,
          "is not a doorway, arch or hole on a wall"),
      EnPassageKind.Vent => NeedOne(openings, "opening") ?? Every(openings, opening => opening.Kind == EnOpeningKind.Vent, "is not a vent"),
      EnPassageKind.Open => openings.Count > 0
        ? $"Opening {openings[0].Id} is linked, but an Open passage has no openings."
        : HasOpenFace(map, passage) ? null : $"No face without an opening between areas {passage.AreaA} and {passage.AreaB} lets movement through.",
      EnPassageKind.Stairs => NeedOne(features, "feature") ?? Every(features, feature => feature.Kind is EnFeatureKind.Stairs or EnFeatureKind.Ramp, "is not stairs or a ramp"),
      EnPassageKind.Climb => NeedOne(features, "feature")
        ?? Every(features, feature => feature.Kind is EnFeatureKind.Ladder or EnFeatureKind.Rope, "is not a ladder or rope")
        ?? Every(openings, opening => opening.Kind is EnOpeningKind.Hatch or EnOpeningKind.Hole, "is not a hatch or hole"),
      EnPassageKind.Drop => NeedOne(openings, "opening")
        ?? Every(openings, opening => IsDropOpening(map, passage, opening), "is not a hole or hatch in a floor with AreaA above and AreaB below")
        ?? Every(features, feature => feature.Kind is not (EnFeatureKind.Ladder or EnFeatureKind.Rope), "is a climbing feature, which a drop can't have"),
      EnPassageKind.Portal => map.Portals.AnyLive(passage.PortalIds) ? null : "A Portal passage needs at least one portal.",
      _ => $"Unknown passage kind {passage.Kind}.",
    };
  }

  /// <summary>Message when a list is empty.</summary>
  private static string? NeedOne<T>(List<T> items, string what) =>
    items.Count > 0 ? null : $"At least one {what} is needed.";

  /// <summary>Message naming the first item failing a rule.</summary>
  private static string? Every<T>(List<T> items, System.Func<T, bool> rule, string failure) where T : IMapObject
  {
    foreach (var item in items)
    {
      if (!rule(item)) return $"{typeof(T).Name.Substring(3)} {item.Id} {failure}.";
    }
    return null;
  }

  /// <summary>A hole or hatch on Z faces with every cell above under AreaA and every cell below under AreaB.</summary>
  private static bool IsDropOpening(LilMap map, LilPassage passage, LilOpening opening)
  {
    if (opening.Kind is not (EnOpeningKind.Hole or EnOpeningKind.Hatch) || opening.Rect.Axis != EnDimension.Z) return false;
    var space = map.Spaces[opening.SpaceId - 1];
    return MapRules.AreAllCellsUnder(map, space, opening.Rect.GetCells(EnFaceSide.B), passage.AreaA)
      && MapRules.AreAllCellsUnder(map, space, opening.Rect.GetCells(EnFaceSide.A), passage.AreaB);
  }

  /// <summary>Whether some face without an opening between a non-solid cell under AreaA and one under AreaB lets movement through (Open passages).</summary>
  private static bool HasOpenFace(LilMap map, LilPassage passage)
  {
    var areaA = map.Areas[passage.AreaA - 1];
    var space = map.Spaces[areaA.SpaceId - 1];
    if (passage.Region is { } region)
    {
      foreach (var face in region.Faces())
      {
        if (IsOpenBetween(map, space, passage, face)) return true;
      }
      return false;
    }

    if (areaA.Bounds is not { } bounds) return false;
    var found = false;
    space.ForEachOwner(bounds, (cell, owner) =>
    {
      if (found || !AreaTree.IsUnder(map, owner, passage.AreaA)) return;
      foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
      {
        found |= IsOpenBetween(map, space, passage, new LilFaceRef(cell, axis))
          || IsOpenBetween(map, space, passage, new LilFaceRef(cell.Move(axis, 1), axis));
      }
    });
    return found;
  }

  /// <summary>
  /// Whether a face lies between a non-solid cell under AreaA and one under AreaB, has no opening and doesn't block
  /// movement. A doorway lets movement through, but it may be locked and isn't an open border. A face against solid
  /// cells may have no boundary, so the cells are checked too.
  /// </summary>
  private static bool IsOpenBetween(LilMap map, LilSpace space, LilPassage passage, LilFaceRef face)
  {
    var cellA = face.GetCell(EnFaceSide.A);
    var cellB = face.GetCell(EnFaceSide.B);
    if (!CoordinateLimits.IsCellInLimits(cellA) || !CoordinateLimits.IsCellInLimits(cellB)) return false;
    if (space.GetFace(face).Opening != 0) return false;
    if (space.GetCell(cellA).Fill == EnCellFill.Solid || space.GetCell(cellB).Fill == EnCellFill.Solid) return false;
    var ownerA = space.GetOwner(cellA);
    var ownerB = space.GetOwner(cellB);
    var between = MapRules.AreOwnersBetween(map, ownerA, ownerB, passage);
    return between && !LevelMapQueries.BlocksMovement(map, space.Id, face);
  }
}
