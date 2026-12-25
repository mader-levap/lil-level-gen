using System;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Theme;

/// <summary>
/// Who decides where two theme paths meet at a face, and what the face is for the building. A side is null when no theme is
/// there (free void). Pure and deterministic.
/// </summary>
internal static class ThemeBorders
{
  /// <summary>
  /// The side whose path is dominant, so it decides what both sides share. The first difference decides:
  /// <list type="number">
  /// <item>the higher enclosure, so a facade belongs to its building and not to the street;</item>
  /// <item>the theme with the higher structural rank, then the first theme key;</item>
  /// <item>the higher subtheme rank, then the first subtheme key;</item>
  /// <item>the higher zone rank, then the first zone key.</item>
  /// </list>
  /// Keys compare in key order (<see cref="CatalogKeys"/>); an unset level has rank 0 and comes before every key.
  /// </summary>
  /// <param name="a">Path of side A.</param>
  /// <param name="b">Path of side B.</param>
  /// <param name="chosen">The side a builder names instead of the rule; ignored when null or without a theme.</param>
  /// <returns>The side; A when both paths are the same; null when neither side has a theme.</returns>
  public static EnFaceSide? DominantSide(ResolvedPath? a, ResolvedPath? b, EnFaceSide? chosen = null)
  {
    if (a is null) return b is null ? null : EnFaceSide.B;
    if (b is null) return EnFaceSide.A;
    return chosen ?? (Compare(a, b) <= 0 ? EnFaceSide.A : EnFaceSide.B);
  }

  /// <summary>The dominant path; see <see cref="DominantSide"/>.</summary>
  /// <param name="a">Path of side A.</param>
  /// <param name="b">Path of side B.</param>
  /// <param name="chosen">The side a builder names instead of the rule; ignored when null or without a theme.</param>
  /// <returns>The path; null when neither side has a theme.</returns>
  public static ResolvedPath? Dominant(ResolvedPath? a, ResolvedPath? b, EnFaceSide? chosen = null) =>
    DominantSide(a, b, chosen) == EnFaceSide.B ? b : a;

  /// <summary>
  /// The role of a face: a wall is an interior one between two enclosed sides, otherwise an exterior one; a slab is a roof
  /// when only the side below it is enclosed, otherwise a floor.
  /// </summary>
  /// <param name="kind">Kind of its boundary; not <see cref="EnBoundaryKind.None"/>.</param>
  /// <param name="a">Path of side A; for a slab, the one below.</param>
  /// <param name="b">Path of side B; for a slab, the one above.</param>
  /// <returns>The role.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> names no boundary.</exception>
  public static EnBoundaryRole RoleOf(EnBoundaryKind kind, ResolvedPath? a, ResolvedPath? b)
  {
    var (isAEnclosed, isBEnclosed) = (a?.Enclosure == EnEnclosure.Enclosed, b?.Enclosure == EnEnclosure.Enclosed);
    return kind switch
    {
      EnBoundaryKind.Wall => isAEnclosed && isBEnclosed ? EnBoundaryRole.InteriorWall : EnBoundaryRole.ExteriorWall,
      EnBoundaryKind.Slab => isAEnclosed && !isBEnclosed ? EnBoundaryRole.RoofSlab : EnBoundaryRole.FloorSlab,
      EnBoundaryKind.Railing => EnBoundaryRole.Railing,
      _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The face needs a boundary to have a role."),
    };
  }

  /// <summary>
  /// Where a side of a face is: a wall's by whether its own space is enclosed; a slab's top by whether anything lies above it,
  /// its bottom by whether the space below is enclosed.
  /// </summary>
  /// <param name="kind">Kind of the face's boundary; not <see cref="EnBoundaryKind.None"/>.</param>
  /// <param name="side">The side; of a slab, A is the bottom and B the top.</param>
  /// <param name="path">Path of the space on that side; null for free void.</param>
  /// <returns>The role.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> names no boundary.</exception>
  public static EnSurfaceRole SurfaceRoleOf(EnBoundaryKind kind, EnFaceSide side, ResolvedPath? path)
  {
    var isEnclosed = path?.Enclosure == EnEnclosure.Enclosed;
    return kind switch
    {
      EnBoundaryKind.Wall => isEnclosed ? EnSurfaceRole.WallInterior : EnSurfaceRole.WallExterior,
      EnBoundaryKind.Slab when side == EnFaceSide.B => path is null ? EnSurfaceRole.Roof : EnSurfaceRole.Floor,
      EnBoundaryKind.Slab => isEnclosed ? EnSurfaceRole.Ceiling : EnSurfaceRole.Underside,
      EnBoundaryKind.Railing => EnSurfaceRole.Railing,
      _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The face needs a boundary to have surfaces."),
    };
  }

  /// <summary>Whether a surface belongs to the space it faces: a wall seen from inside, a floor or a ceiling.</summary>
  /// <param name="role">The role.</param>
  /// <returns>True for the interior roles.</returns>
  public static bool IsInterior(EnSurfaceRole role) => role is EnSurfaceRole.WallInterior or EnSurfaceRole.Floor or EnSurfaceRole.Ceiling;

  /// <summary>
  /// The side whose path dresses a side of a face, so gives its panel, default finish and wall fill:
  /// <list type="bullet">
  /// <item>of a see-through face, the dominant side for both, so it is one object;</item>
  /// <item>an interior surface: its own side;</item>
  /// <item>an underside: the side above, whose floor it is, unless that is free void or a builder chose a side;</item>
  /// <item>any other exterior surface: the dominant side.</item>
  /// </list>
  /// </summary>
  /// <param name="role">Role of the surface (<see cref="SurfaceRoleOf"/>).</param>
  /// <param name="side">The side it is on.</param>
  /// <param name="a">Path of side A.</param>
  /// <param name="b">Path of side B.</param>
  /// <param name="isSeeThrough">Whether one sees through the face's boundary.</param>
  /// <param name="chosen">The dominant side a builder names; ignored when null or without a theme.</param>
  /// <returns>The side; null when neither has a theme.</returns>
  public static EnFaceSide? DressingSide(EnSurfaceRole role, EnFaceSide side, ResolvedPath? a, ResolvedPath? b, bool isSeeThrough, EnFaceSide? chosen = null)
  {
    if (!isSeeThrough && IsInterior(role)) return side;
    if (!isSeeThrough && role == EnSurfaceRole.Underside && b is not null && (chosen is null || a is null)) return EnFaceSide.B;
    return DominantSide(a, b, chosen);
  }

  /// <summary>The boundary type for a face with a role: the dominant path's default.</summary>
  /// <param name="a">Path of side A.</param>
  /// <param name="b">Path of side B.</param>
  /// <param name="role">Role of the face.</param>
  /// <param name="chosen">The side a builder names instead of the rule; ignored when null or without a theme.</param>
  /// <returns>Key of the boundary type; null when there is no path or no default.</returns>
  public static string? BorderBoundaryType(ResolvedPath? a, ResolvedPath? b, EnBoundaryRole role, EnFaceSide? chosen = null) =>
    Dominant(a, b, chosen) is { } path && path.Defaults.BoundaryTypes.TryGetValue(role, out var key) ? key : null;

  /// <summary>Compare two paths by dominance; negative when the first one is dominant.</summary>
  private static int Compare(ResolvedPath a, ResolvedPath b)
  {
    var order = b.Enclosure.CompareTo(a.Enclosure);
    if (order == 0) order = Compare(a.Theme.StructuralRank, a.Path.Theme, b.Theme.StructuralRank, b.Path.Theme);
    if (order == 0) order = Compare(a.Subtheme?.Rank ?? 0, a.Path.Subtheme, b.Subtheme?.Rank ?? 0, b.Path.Subtheme);
    if (order == 0) order = Compare(a.Zone?.Rank ?? 0, a.Path.Zone, b.Zone?.Rank ?? 0, b.Path.Zone);
    return order;
  }

  /// <summary>Compare one level: the higher rank first, then the first key; null comes before every key.</summary>
  private static int Compare(int rankA, string? keyA, int rankB, string? keyB)
  {
    var order = rankB.CompareTo(rankA);
    return order != 0 ? order : CatalogKeys.Comparer.Compare(keyA, keyB);
  }
}
