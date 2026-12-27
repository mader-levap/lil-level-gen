using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;

/// <summary>
/// Writes walls and slabs around an area, each of the type its themes have for such a place. No finishes: realization takes those
/// from the themes too. Deterministic, without random draws.
/// </summary>
internal static class ShellWriter
{
  /// <summary>
  /// Write outer faces of an area. A face that has a boundary by now is left alone. Where the themes have no boundary type for a
  /// role, the face stays open and the run fails (<see cref="MapBuildContext.Fail"/>).
  /// </summary>
  /// <param name="context">Context of the step.</param>
  /// <param name="area">Brief of the area.</param>
  /// <param name="faces">Which of its outer faces (<see cref="AreaBrief.Envelope"/>).</param>
  /// <param name="role">Role of all these faces; null for the one that follows from the themes of both sides (<see cref="ThemeBorders.RoleOf"/>).</param>
  /// <exception cref="ArgumentNullException">A required argument is null.</exception>
  public static void Write(MapBuildContext context, AreaBrief area, IEnumerable<EnvelopeFace> faces, EnBoundaryRole? role = null)
  {
    if (context is null) throw new ArgumentNullException(nameof(context));
    if (area is null) throw new ArgumentNullException(nameof(area));
    if (faces is null) throw new ArgumentNullException(nameof(faces));

    var (editor, spaceId) = (context.Editor, area.Area.SpaceId);
    var space = context.Map.Spaces[spaceId - 1];
    // Most faces have the same neighbor, so each question is asked only once.
    var types = new Dictionary<(int AreaId, bool IsSlab, EnFaceSide Inside), ushort>();
    foreach (var face in faces)
    {
      if (space.GetFace(face.Face).BoundaryType != 0) continue;
      var place = (face.AreaId, face.Face.Axis == EnDimension.Z, face.Inside);
      if (!types.TryGetValue(place, out var type)) types.Add(place, type = TypeOf(context, area, face, role));
      if (type != 0) editor.SetFace(spaceId, face.Face, new LilFace(type, 0, 0, 0));
    }
  }

  /// <summary>Boundary type of a face; 0 when the themes have none.</summary>
  private static ushort TypeOf(MapBuildContext context, AreaBrief area, EnvelopeFace face, EnBoundaryRole? given)
  {
    var beyond = area.Neighbors.TryGetValue(face.AreaId, out var neighbor) ? neighbor.Path : null;
    var (a, b) = face.Inside == EnFaceSide.A ? (area.Path, beyond) : (beyond, area.Path);
    var role = given ?? ThemeBorders.RoleOf(face.Face.Axis == EnDimension.Z ? EnBoundaryKind.Slab : EnBoundaryKind.Wall, a, b);
    if (ThemeBorders.BorderBoundaryType(a, b, role) is { } key) return CatalogEntries.AddBoundaryType(context.Editor, context.Catalog, key);
    context.Fail($"The theme {ThemeBorders.Dominant(a, b)?.Path.ToString() ?? "(none)"} has no boundary type for {role}.");
    return 0;
  }
}
