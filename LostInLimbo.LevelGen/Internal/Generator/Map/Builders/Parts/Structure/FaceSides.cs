using System;
using System.Linq;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;

/// <summary>What lies on both sides of a face of a wall, for whoever cuts an opening there.</summary>
/// <param name="AreaA">Leaf area on side A; 0 for none.</param>
/// <param name="AreaB">Leaf area on side B; 0 for none.</param>
/// <param name="A">Theme path of side A; null without a theme.</param>
/// <param name="B">Theme path of side B; null without a theme.</param>
/// <param name="Role">Role of the wall.</param>
internal sealed record FaceSides(int AreaA, int AreaB, ResolvedPath? A, ResolvedPath? B, EnBoundaryRole Role)
{
  /// <summary>Look at a face.</summary>
  /// <param name="context">Context of the step.</param>
  /// <param name="spaceId">Space of the face.</param>
  /// <param name="face">The face; a wall.</param>
  /// <param name="role">Role of the wall; null for the usual one (<see cref="ThemeBorders.RoleOf"/>).</param>
  /// <returns>Both sides.</returns>
  public static FaceSides Of(MapBuildContext context, int spaceId, LilFaceRef face, EnBoundaryRole? role = null)
  {
    var space = context.Map.Spaces[spaceId - 1];
    var (areaA, areaB) = (space.GetOwner(face.GetCell(EnFaceSide.A)), space.GetOwner(face.GetCell(EnFaceSide.B)));
    var (a, b) = (AreaBriefs.PathOf(context, areaA), AreaBriefs.PathOf(context, areaB));
    return new FaceSides(areaA, areaB, a, b, role ?? ThemeBorders.RoleOf(EnBoundaryKind.Wall, a, b));
  }

  /// <summary>The side that decides what an opening looks like.</summary>
  public EnFaceSide Dominant => ThemeBorders.DominantSide(A, B) ?? EnFaceSide.A;

  /// <summary>The path of <see cref="Dominant"/>; null when neither side has a theme.</summary>
  public ResolvedPath? Path => ThemeBorders.Dominant(A, B);

  /// <summary>The side that looks away from the building, for an outer wall.</summary>
  public EnFaceSide Outside => Dominant.Opposite();

  /// <summary>The side with the higher zone rank; side A when both have the same. A side without a theme never is.</summary>
  public EnFaceSide HigherZone =>
    A is null && B is not null ? EnFaceSide.B
    : A is not null && B is not null && (B.Zone?.Rank ?? 0) > (A.Zone?.Rank ?? 0) ? EnFaceSide.B
    : EnFaceSide.A;

  /// <summary>A catalog query for this place, as the area of <see cref="Dominant"/> sees it.</summary>
  /// <param name="context">Context of the step.</param>
  /// <param name="kind">Kind of asset.</param>
  /// <returns>The query; add what the asset must be.</returns>
  public ThmQuery Query(MapBuildContext context, EnThmAssetKind kind)
  {
    var (map, areaId) = (context.Map, Dominant == EnFaceSide.A ? AreaA : AreaB);
    return new ThmQuery
    {
      Kind = kind,
      Path = Path?.Path,
      AreaTags = areaId == 0 ? [] : map.Areas[areaId - 1].Tags.Select(id => map.Strings[id]).ToArray(),
      Degeneration = areaId == 0 ? map.Degeneration : LevelMapQueries.ResolveDegeneration(map, areaId),
    };
  }
}
