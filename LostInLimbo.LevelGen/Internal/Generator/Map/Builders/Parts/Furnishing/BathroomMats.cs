using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// Small mats on the floor of bathrooms: one around the foot of a toilet, the same at a bidet, and one where somebody steps out of the bath. They keep nothing
/// clear and block nobody. Deterministic for the same map and random sequence.
/// </summary>
internal static class BathroomMats
{
  /// <summary>
  /// Role of a mat that lies at a toilet or a bidet. Its pivot belongs under the middle of the front edge of these, so what lies
  /// behind it is under the bowl.
  /// </summary>
  public const string ToiletMat = "t.mat.toilet";

  /// <summary>Tag of a <see cref="ToiletMat"/> with a cutout for the foot of a toilet or bidet.</summary>
  public const string CutoutMat = "t.mat.toilet.cutout";

  /// <summary>Tag of a <see cref="ToiletMat"/> without a cutout, for toilets and bidets that have no foot.</summary>
  public const string WholeMat = "t.mat.toilet.whole";

  /// <summary>Role of a mat to step on, wet; its pivot is in its middle.</summary>
  public const string BathMat = "t.mat.bath";

  /// <summary>Space between a bath and the mat in front of it, meters.</summary>
  private const float BathGap = 0.05f;

  /// <summary>
  /// Lay a mat at each toilet: around its foot, or one without a cutout where it hangs on a wall. Those for the same kind of toilet are alike where
  /// they fit.
  /// </summary>
  /// <param name="planner">Planner of the area.</param>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static void LayAtToilets(PlacementPlanner planner)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    foreach (var kind in planner.Find(BathroomFixtures.Toilet).GroupBy(found => found.Asset.Tags.Contains(BathroomFixtures.HungToilet)))
    {
      var choice = planner.Choose([ToiletMat, kind.Key ? WholeMat : CutoutMat]);
      foreach (var (toilet, asset) in kind) LayBefore(planner, toilet, asset, choice, _ => 0f, toilet.Id);
    }
  }

  /// <summary>
  /// Lay a mat at each bidet, of the same kinds as at toilets: <see cref="LayAtToilets"/>. If a toilet has one already, which has to be laid before, that of
  /// the bidet is alike where it fits.
  /// </summary>
  /// <param name="planner">Planner of the area.</param>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static void LayAtBidets(PlacementPlanner planner)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    var laid = planner.Find(ToiletMat).Select(found => planner.ModelOf(found.Entity)).ToHashSet();
    foreach (var (bidet, asset) in planner.Find(BathroomFixtures.Bidet))
    {
      var choice = planner.Choose([ToiletMat, asset.Tags.Contains(BathroomFixtures.HungBidet) ? WholeMat : CutoutMat]);
      LayBefore(planner, bidet, asset, choice.OrderByDescending(mat => laid.Contains(mat.Key)).ToList(), _ => 0f, bidet.Id);
    }
  }

  /// <summary>Lay a mat in front of each bath and shower where one fits.</summary>
  /// <param name="planner">Planner of the area.</param>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static void LayAtBath(PlacementPlanner planner)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    var choice = planner.Choose([BathMat]);
    foreach (var (bath, asset) in planner.Find(BathroomFixtures.Tub).Concat(planner.Find(ShowerSet.Shower)))
      LayBefore(planner, bath, asset, choice, mat => BathGap - mat.Box!.Min.Y);
  }

  /// <summary>Lay the first mat that fits in front of a piece of furniture, in the middle.</summary>
  /// <param name="planner">Planner of the area.</param>
  /// <param name="entity">The furniture.</param>
  /// <param name="asset">Its asset.</param>
  /// <param name="choice">The mats in the order to try them.</param>
  /// <param name="distance">How far the pivot of a mat lies from the front edge of the furniture, meters.</param>
  /// <param name="coveredBy">Id of the entity that may stand on it; 0 for none.</param>
  private static void LayBefore(PlacementPlanner planner, LilEntity entity, ThmAsset asset, IReadOnlyList<ThmCandidate<ThmAsset>> choice,
    Func<ThmAsset, float> distance, int coveredBy = 0)
  {
    var (min, max) = asset.Box!;
    var drawnAt = entity.Position + DrawnFit.Of(planner.Context.Map, entity).Shift;
    foreach (var mat in choice)
    {
      var front = new Vector3((min.X + max.X) / 2, max.Y + distance(mat.Entry), 0);
      var position = (drawnAt + Vector3.Transform(front, entity.Rotation)) with { Z = entity.Anchor.Z };
      var spec = new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Position = position, Rotation = entity.Rotation, Mount = EnMount.Floor,
        Anchor = new LilPoint((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), entity.Anchor.Z),
      };
      if (planner.Room.IsFloor(spec.Anchor) && IsClear(planner, mat.Key, spec, coveredBy) && planner.Add(mat.Key, spec) is not null) return;
    }
  }

  /// <summary>
  /// Whether a mat would lie on the floor of the area, and nothing but one entity would stand on it. The map itself lets anything stand on
  /// something flat, but here a mat half under a shower would look wrong.
  /// </summary>
  private static bool IsClear(PlacementPlanner planner, string key, LilEntitySpec spec, int coveredBy)
  {
    var map = planner.Context.Map;
    var type = map.EntityTypes[CatalogEntries.AddEntityType(planner.Editor, planner.Context.Catalog, key)];
    var mat = new LilEntity
    {
      Kind = spec.Kind, Type = type.Id, SpaceId = planner.SpaceId, Position = spec.Position, Rotation = spec.Rotation, Anchor = spec.Anchor,
      Mount = spec.Mount,
    };
    if (!planner.FloorCellsOf(mat).SequenceEqual(EntityFootprint.Cells(mat, type).Cells())) return false;
    var (min, max) = DrawnBox(map, mat);
    foreach (var other in planner.LiveEntities())
    {
      if (other.Id == coveredBy || other.Support != 0 || other.Kind == EnEntityKind.Reserve
        || (map.EntityTypes[other.Type].Occupancy & EnOccupancy.Body) == 0) continue;
      var (otherMin, otherMax) = DrawnBox(map, other);
      const float epsilon = MapTolerances.PositionEpsilon;
      if (otherMin.X < max.X - epsilon && otherMax.X > min.X + epsilon && otherMin.Y < max.Y - epsilon && otherMax.Y > min.Y + epsilon
        && otherMin.Z < max.Z + epsilon) return false;
    }
    return true;
  }

  /// <summary>The box of an entity on the grid where it is drawn.</summary>
  private static (Vector3 Min, Vector3 Max) DrawnBox(LilMap map, LilEntity entity)
  {
    var shift = DrawnFit.Of(map, entity).Shift;
    var (min, max) = EntityFootprint.WorldBox(entity, map.EntityTypes[entity.Type]);
    return (min + shift, max + shift);
  }
}
