using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// Sanitary ware and what belongs to it: toilet, sink and bath or shower as one layout, then a mirror over each sink, a bidet, a cabinet and
/// paper at the toilet. Deterministic for the same map and random sequence.
/// </summary>
internal static class BathroomFixtures
{
  /// <summary>Role of a toilet.</summary>
  public const string Toilet = "t.toilet";

  /// <summary>Tag of a <see cref="Toilet"/> that hangs on a wall or a box, so the floor below it is free.</summary>
  public const string HungToilet = "t.toilet.hung";

  /// <summary>Role of a bidet.</summary>
  public const string Bidet = "t.bidet";

  /// <summary>Tag of a <see cref="Bidet"/> that hangs like a <see cref="HungToilet"/>.</summary>
  public const string HungBidet = "t.bidet.hung";

  /// <summary>Role of a sink of any size.</summary>
  public const string Sink = "t.sink";

  /// <summary>Role of a bathtub.</summary>
  public const string Tub = "t.tub";

  /// <summary>Role of a washing machine.</summary>
  public const string WashingMachine = "t.washingmachine";

  /// <summary>Role of a mirror.</summary>
  public const string Mirror = "t.mirror";

  /// <summary>Role of a mirror as large as a person, for a free wall; it has no tag <see cref="Mirror"/>, so it never hangs over a sink.</summary>
  public const string LargeMirror = "t.mirror.large";

  /// <summary>Role of a small cabinet on a wall.</summary>
  public const string Cabinet = "t.wallcabinet";

  /// <summary>Role of a small shelf on a wall.</summary>
  public const string WallShelf = "t.wallshelf";

  /// <summary>Role of a holder for toilet paper. It has a place for a roll, which is an entity of its own.</summary>
  public const string PaperHolder = "t.paperholder";

  /// <summary>Role of a roll on a holder that still has paper.</summary>
  public const string UsedRoll = "t.paperroll.used";

  /// <summary>Role of a used up roll on a holder: only its cardboard tube.</summary>
  public const string PaperTube = "t.paperroll.tube";

  /// <summary>Role of a roll of toilet paper that stands on something.</summary>
  public const string PaperRoll = "t.paperroll";

  /// <summary>Height of the middle of a mirror or cabinet above the floor's plane, meters.</summary>
  public const float EyeHeight = 1.6f;

  /// <summary>Height of the middle of a wall shelf above the floor's plane, meters.</summary>
  private const float ShelfHeight = 1.5f;

  /// <summary>Height of the middle of a paper holder above the floor's plane, meters.</summary>
  private const float PaperHeight = 0.75f;

  /// <summary>Height of the lower edge of a large mirror above the floor's plane, meters.</summary>
  private const float LargeMirrorBottom = 0.25f;

  /// <summary>Space between a toilet and the paper beside it, meters.</summary>
  private const float PaperGap = 0.05f;

  /// <summary>Space between a toilet and the bidet beside it, meters: the least, and the one it is to have if possible.</summary>
  private const float LeastBidetGap = 0.15f, BidetGap = 0.25f;

  /// <summary>What another wall than that of the toilet counts for a bidet, as so much more distance, meters.</summary>
  private const float OtherWall = 100f;

  /// <summary>Height of a room the smallest size is worked out for, meters: three cells less the slabs.</summary>
  private const float UsualHeight = 2.7f;

  #region Fixtures

  /// <summary>Place the fixtures an area needs, as many as fit: toilet, sink, and bath or shower.</summary>
  /// <param name="planner">Planner of the area.</param>
  /// <param name="hasBath">Whether a bath or a shower belongs to it.</param>
  /// <param name="kind">Index of the only one to place; null for all of them.</param>
  /// <returns>Whether each has a place, in that order; one entry when only one was asked for.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static IReadOnlyList<bool> Place(PlacementPlanner planner, bool hasBath, int? kind = null)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    var showers = new ShowerSet(planner);
    var fixtures = Items(role => planner.Candidates([role]), planner.FirstDrawn, hasBath);
    // A sink wants a mirror, so not where a window is in its way if there is another place.
    var mirrors = planner.Candidates([Mirror]);
    fixtures[1] = fixtures[1].Select(item => item with { Rank = place => planner.HasWallAbove(place, mirrors, EyeHeight) ? 0 : 1 }).ToList();
    if (kind is { } only) fixtures = [fixtures[only]];
    fixtures = fixtures.Select(choice => (IReadOnlyList<LayoutItem>)choice.Select(showers.WithEnclosure).ToList()).ToList();
    var places = planner.Lay(fixtures, showers.Accepts);
    return places.Select(place => place is not null && showers.Add(place) is not null).ToArray();
  }

  /// <summary>Size in cells of the smallest room that holds the fixtures wherever its door is.</summary>
  /// <param name="context">Context of the query; its random generator isn't used.</param>
  /// <param name="request">The room asked about.</param>
  /// <param name="hasBath">Whether a bath or a shower belongs to it.</param>
  /// <param name="tuning">Tuning of the room's builder.</param>
  /// <returns>The size; null when the theme has no assets for them.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static LilPoint? SmallestSize(MapBuildContext context, DemandRequest request, bool hasBath, RoomTuning tuning)
  {
    if (context is null) throw new ArgumentNullException(nameof(context));
    if (request is null) throw new ArgumentNullException(nameof(request));
    var usual = new Vector3(float.MaxValue, float.MaxValue, UsualHeight);
    var fixtures = Items(role => Candidates(role, usual), candidates => candidates, hasBath);
    return SmallestRoom.Of(fixtures.Select(choice => (IReadOnlyList<LayoutItem>)choice.Select(WithAnyEnclosure).ToList()).ToList(), tuning);

    LayoutItem WithAnyEnclosure(LayoutItem item) =>
      ShowerSet.WithAnyEnclosure(item, context.Catalog.Assets.Assets[item.Key], size => Candidates(ShowerSet.Enclosure, size));

    IReadOnlyList<ThmCandidate<ThmAsset>> Candidates(string role, Vector3 maxBox) => context.Themes.Candidates(new ThmQuery
    {
      Kind = EnThmAssetKind.Entity, Path = request.Path, AreaTags = request.Tags, Degeneration = context.Map.Degeneration, Require = [role],
      MaxBox = maxBox,
    });
  }

  /// <summary>The fixtures, the most important first, and what each may be: toilet, sink, and either kind of bath.</summary>
  private static List<IReadOnlyList<LayoutItem>> Items(Func<string, IReadOnlyList<ThmCandidate<ThmAsset>>> candidatesOf,
    Func<IReadOnlyList<ThmCandidate<ThmAsset>>, IReadOnlyList<ThmCandidate<ThmAsset>>> order, bool hasBath)
  {
    var fixtures = new List<IReadOnlyList<LayoutItem>> { ItemsOf(candidatesOf(Toilet), false), ItemsOf(candidatesOf(Sink), false) };
    if (hasBath) fixtures.Add(ItemsOf([.. candidatesOf(Tub), .. candidatesOf(ShowerSet.Shower)], true));
    return fixtures;

    IReadOnlyList<LayoutItem> ItemsOf(IReadOnlyList<ThmCandidate<ThmAsset>> candidates, bool prefersCorner) =>
      order(candidates).Select(candidate => LayoutItem.Of(candidate.Key, candidate.Entry) with { PrefersCorner = prefersCorner }).ToList();
  }

  #endregion

  #region What belongs to them

  /// <summary>Hang a mirror over each sink, all alike; none where a window is in the way.</summary>
  /// <param name="planner">Planner of the area.</param>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static void HangMirrors(PlacementPlanner planner) => HangOver(planner, Sink, Mirror, EyeHeight);

  /// <summary>
  /// Sometimes place a bidet beside the toilet, of the same kind: one that hangs beside one that hangs, otherwise one with a foot. It stands somewhere else
  /// when there is no room beside it. A large room with several toilets has at most one bidet, at the first of them: this has to be called after each toilet.
  /// </summary>
  /// <param name="planner">Planner of the area.</param>
  /// <returns>Id of the bidet; null when none was drawn, the look has none, or there is no room.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static int? PlaceBidet(PlacementPlanner planner)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    var chance = planner.Tuning.BidetChance.At(planner.Spaciousness);
    if (chance <= 0 || planner.Find(Toilet) is not [var (toilet, asset)] || planner.Find(Bidet).Count > 0
      || planner.WallBehind(toilet) is not { } wall) return null;
    var candidates = planner.Candidates([Bidet]).Where(candidate => candidate.Entry.Tags.Contains(HungBidet) == asset.Tags.Contains(HungToilet)).ToList();
    // Nothing is drawn where there can't be one, so those rooms don't change with the chance.
    if (candidates.Count == 0 || !planner.Random.NextBool(chance)) return null;
    var toiletWidth = asset.Box!.Max.X - asset.Box.Min.X;
    return planner.PlaceAtWall(
      planner.FirstDrawn(candidates).Select(candidate => LayoutItem.Of(candidate.Key, candidate.Entry) with { Rank = RankOf }).ToList(),
      place => place.Wall != wall || GapTo(place) >= LeastBidetGap - MapTolerances.PositionEpsilon);

    float GapTo(LayoutPlace place) => Vector3.Distance(place.Position, toilet.Position) - (toiletWidth + place.Item.Width) / 2;

    int RankOf(LayoutPlace place)
    {
      const float centimeters = 100f;
      return (int)MathF.Round((MathF.Abs(GapTo(place) - BidetGap) + (place.Wall == wall ? 0f : OtherWall)) * centimeters);
    }
  }

  /// <summary>Hang a cabinet over the toilet.</summary>
  /// <param name="planner">Planner of the area.</param>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  /// <returns>True when at least one hangs there.</returns>
  public static bool HangCabinet(PlacementPlanner planner) => HangOver(planner, Toilet, Cabinet, EyeHeight);

  /// <summary>Hang a shelf over the toilet.</summary>
  /// <param name="planner">Planner of the area.</param>
  /// <returns>True when at least one hangs there.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static bool HangShelf(PlacementPlanner planner) => HangOver(planner, Toilet, WallShelf, ShelfHeight);

  /// <summary>Hang a cabinet or a shelf anywhere on the walls.</summary>
  /// <param name="planner">Planner of the area.</param>
  /// <param name="isShelf">Whether it is a shelf.</param>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static void HangAnywhere(PlacementPlanner planner, bool isShelf)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    planner.HangAtFirst(planner.Choose([isShelf ? WallShelf : Cabinet]), planner.ShuffledWallSpots(), isShelf ? ShelfHeight : EyeHeight);
  }

  /// <summary>Hang a second cabinet or shelf anywhere on the walls, the same model as the first; none where there is no first.</summary>
  /// <param name="planner">Planner of the area.</param>
  /// <param name="isShelf">Whether it is a shelf.</param>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static void HangAnother(PlacementPlanner planner, bool isShelf)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    var role = isShelf ? WallShelf : Cabinet;
    if (planner.Find(role) is not [var (first, _), ..]) return;
    var same = planner.Candidates([role]).Where(candidate => candidate.Key == planner.ModelOf(first)).ToList();
    planner.HangAtFirst(same, planner.ShuffledWallSpots(), isShelf ? ShelfHeight : EyeHeight);
  }

  /// <summary>
  /// Sometimes hang a large mirror on a wall with nothing in front of it. How often depends on the size of the area and how well it suits: a theme that
  /// likes luxury four times as much as usual makes it four times as likely.
  /// </summary>
  /// <param name="planner">Planner of the area.</param>
  /// <returns>Id of the mirror; null when none was drawn, or none fits.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static int? HangLargeMirror(PlacementPlanner planner)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    var candidates = planner.Candidates([LargeMirror]);
    if (candidates.Count == 0) return null;
    var liking = candidates.Max(candidate => candidate.Weight) / (float)SelectionWeights.WeightScale;
    var chance = planner.Tuning.LargeMirrorChance.At(planner.Spaciousness) * liking;
    if (!planner.Random.NextBool(MathF.Min(chance, planner.Tuning.MostLargeMirrorChance))) return null;
    var spots = planner.ShuffledWideWallSpots();
    foreach (var mirror in planner.FirstDrawn(candidates))
      if (planner.HangAtFirst([mirror], spots, LargeMirrorBottom - mirror.Entry.Box!.Min.Z) is { } id) return id;
    return null;
  }

  /// <summary>Hang a paper holder at each toilet: beside it, otherwise on a side wall in front of it. Most hold a roll of paper, a few only its tube.</summary>
  /// <param name="planner">Planner of the area.</param>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static void HangPaper(PlacementPlanner planner)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    foreach (var (toilet, asset) in planner.Find(Toilet))
    {
      if (planner.WallBehind(toilet) is not { } wall) continue;
      if (planner.Choose([PaperHolder]) is not [var holder, ..]) continue;
      var root = DrawnFit.Of(planner.Context.Map, toilet).Shift + toilet.Position;
      var width = holder.Entry.Box!.Max.X - holder.Entry.Box.Min.X;
      var middle = DrawnFit.Get(root, WallFrame.Along(wall));
      var beside = (asset.Box!.Max.X - asset.Box.Min.X + width) / 2 + PaperGap;
      var front = root + WallFrame.Turn(wall, new Vector3(0, asset.Box.Max.Y + width / 2 + PaperGap, 0));
      List<WallSpot> spots = [new(wall, toilet.Anchor, middle - beside), new(wall, toilet.Anchor, middle + beside)];
      foreach (var side in WallFrame.Walls)
        if (WallFrame.Along(side) != WallFrame.Along(wall) && planner.Room.WallDepth(toilet.Anchor, side) is not null)
          spots.Add(new WallSpot(side, toilet.Anchor, DrawnFit.Get(front, WallFrame.Along(side))));
      if (planner.HangAtFirst([holder], spots, PaperHeight) is not { } id) continue;
      var drawn = planner.Random.NextFloat(1f);
      var role = drawn < planner.Tuning.PaperOnHolderChance ? UsedRoll : drawn < planner.Tuning.PaperOnHolderChance + planner.Tuning.PaperTubeChance ? PaperTube : null;
      if (role is null) continue;
      for (var hold = 0; hold < holder.Entry.Holds.Count; hold++) planner.PutInHold(planner.Context.Map.Entities[id - 1], hold, role);
    }
  }

  /// <summary>Sometimes stand a roll of toilet paper on a toilet; only on those with a surface for it.</summary>
  /// <param name="planner">Planner of the area.</param>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static void StandPaper(PlacementPlanner planner)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    foreach (var (toilet, asset) in planner.Find(Toilet))
      if (asset.Surfaces.Count > 0 && planner.Random.NextBool(planner.Tuning.PaperRollChance) && planner.Choose([PaperRoll]) is [var roll, ..])
        planner.StandOn(toilet, roll);
  }

  /// <summary>Hang something in the middle of the wall over each piece of furniture of a role; whether any hangs.</summary>
  private static bool HangOver(PlacementPlanner planner, string role, string what, float height)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    var below = planner.Find(role);
    if (below.Count == 0) return false;
    var choice = planner.Choose([what]);
    var hangs = false;
    foreach (var (entity, _) in below)
    {
      if (planner.WallBehind(entity) is not { } wall) continue;
      var middle = DrawnFit.Get(DrawnFit.Of(planner.Context.Map, entity).Shift + entity.Position, WallFrame.Along(wall));
      hangs |= planner.HangAtFirst(choice, [new WallSpot(wall, entity.Anchor, middle)], height) is not null;
    }
    return hangs;
  }

  #endregion
}
