using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Tests <see cref="BathroomMats"/>.</summary>
public sealed class BathroomMatsTests
{
  /// <summary>Seeds of tests that draw.</summary>
  private const int Seeds = 60;

  /// <summary>Slack when comparing positions, meters.</summary>
  private const float Tolerance = 0.002f;

  /// <summary>Build a room with fixtures and mats; the result must be sound.</summary>
  private static RoomRun Furnish(LilPoint size, long seed, bool hasBath, string era = "modern") => RoomRun.Of(new PlannedRoomBuilder("bathroom", EnWindowWish.None, planner =>
  {
    BathroomFixtures.Place(planner, hasBath);
    BathroomMats.LayAtToilets(planner);
    if (hasBath) BathroomMats.LayAtBath(planner);
  }), size, seed, era).AssertSound($"{size}, seed {seed}, {era}");

  /// <summary>Build a large bathroom of a rich home with fixtures, a bidet and mats; the result must be sound.</summary>
  private static RoomRun FurnishWithBidet(LilPoint size, long seed, string era, bool hasToiletMat = true) => RoomRun.Of(new PlannedRoomBuilder("bathroom", EnWindowWish.None, planner =>
  {
    BathroomFixtures.Place(planner, true);
    BathroomFixtures.PlaceBidet(planner);
    if (hasToiletMat) BathroomMats.LayAtToilets(planner);
    BathroomMats.LayAtBath(planner);
    BathroomMats.LayAtBidets(planner);
  }, RoomTuning.Default with { BidetChance = ChanceRange.Always(1f) }), size, seed, era, wealth: "rich").AssertSound($"{size}, seed {seed}, {era}");

  /// <summary>Where something is drawn, without its height.</summary>
  private static (Vector2 Min, Vector2 Max) Drawn(RoomRun run, LilEntity entity)
  {
    var (min, max) = EntityFootprint.WorldBox(entity, run.Map.EntityTypes[entity.Type]);
    var shift = DrawnFit.Of(run.Map, entity).Shift;
    return (new Vector2(min.X + shift.X, min.Y + shift.Y), new Vector2(max.X + shift.X, max.Y + shift.Y));
  }

  /// <summary>Whether two rectangles overlap.</summary>
  private static bool Overlap((Vector2 Min, Vector2 Max) a, (Vector2 Min, Vector2 Max) b) =>
    a.Min.X < b.Max.X - Tolerance && a.Max.X > b.Min.X + Tolerance && a.Min.Y < b.Max.Y - Tolerance && a.Max.Y > b.Min.Y + Tolerance;

  /// <summary>Where a mat lies in the frame of a piece of furniture: X to its side, Y to its front, from its drawn pivot.</summary>
  private static Vector2 Offset(RoomRun run, LilEntity furniture, LilEntity mat)
  {
    var between = mat.Position + DrawnFit.Of(run.Map, mat).Shift - furniture.Position - DrawnFit.Of(run.Map, furniture).Shift;
    var local = Vector3.Transform(between, Quaternion.Conjugate(furniture.Rotation));
    return new Vector2(local.X, local.Y);
  }

  [Fact]
  public void LayAtToilets_LaysItUnderTheFrontOfTheToilet()
  {
    foreach (var (size, hasBath) in new[] { (new LilPoint(1, 2, 3), false), (new LilPoint(2, 2, 3), true), (new LilPoint(3, 4, 3), true) })
    {
      var laid = 0;
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: Furnish a room.
        var run = Furnish(size, seed, hasBath);
        var toilet = run.With("t.toilet").Single();
        var mats = run.With(BathroomMats.ToiletMat);
        laid += mats.Count;

        // Assert: At most one, its middle at the toilet's front edge (a wall beside it may push it a little), turned like the toilet.
        Assert.True(mats.Count <= 1, $"{size}, seed {seed}: {mats.Count} mats.");
        foreach (var mat in mats)
        {
          var offset = Offset(run, toilet, mat);
          var front = run.Map.EntityTypes[toilet.Type].Box.Max.Y;
          Assert.True(MathF.Abs(offset.X) < 0.06f && MathF.Abs(offset.Y - front) < Tolerance, $"{size}, seed {seed}: the mat is at {offset}.");
          Assert.Equal(toilet.Rotation, mat.Rotation);
        }
      }

      // Assert: Nearly every toilet has room for one.
      Assert.True(laid > Seeds * 4 / 5, $"{size}: {laid} of {Seeds}.");
    }
  }

  [Fact]
  public void LayAtToilets_LaysOneWithACutoutOnlyAroundAFoot()
  {
    var laid = (Hung: 0, Standing: 0);
    foreach (var era in new[] { "modern", "old", "soviet" })
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: Furnish a small toilet.
        var run = Furnish(new LilPoint(1, 2, 3), seed, false, era);
        var isHung = run.With(BathroomFixtures.HungToilet).Count > 0;
        var (all, whole, cutout) = (run.With(BathroomMats.ToiletMat), run.With(BathroomMats.WholeMat), run.With(BathroomMats.CutoutMat));
        laid = isHung ? laid with { Hung = laid.Hung + all.Count } : laid with { Standing = laid.Standing + all.Count };

        // Assert: Only mats of the right kind.
        Assert.Equal(all, isHung ? whole : cutout);
        Assert.Empty(isHung ? cutout : whole);
      }

    // Assert: Both kinds of toilets had mats.
    Assert.True(laid is { Hung: > 0, Standing: > 0 }, $"{laid}");
  }

  [Fact]
  public void LayAtBath_LaysItInFrontOfTheBath()
  {
    for (var seed = 0; seed < Seeds; seed++)
      foreach (var size in new LilPoint[] { new(2, 2, 3), new(3, 4, 3) })
      {
        // Act: Furnish a bathroom.
        var run = Furnish(size, seed, true);

        // Assert: One mat just in front of the bath or shower, in the middle (a wall beside it may push it a little).
        var mat = Assert.Single(run.With(BathroomMats.BathMat));
        var bath = run.With("t.tub").Concat(run.With("t.shower")).Single();
        var offset = Offset(run, bath, mat);
        var gap = offset.Y + run.Map.EntityTypes[mat.Type].Box.Min.Y - run.Map.EntityTypes[bath.Type].Box.Max.Y;
        Assert.True(MathF.Abs(offset.X) < 0.06f && gap is > 0 and < 0.1f, $"{size}, seed {seed}: the mat is at {offset}. {run.Describe()}");
      }
  }

  [Fact]
  public void Mats_LieUnderNothingButTheToilet()
  {
    for (var seed = 0; seed < Seeds; seed++)
      foreach (var size in new LilPoint[] { new(2, 2, 3), new(2, 3, 3), new(9, 8, 3) })
      {
        // Act: Furnish a bathroom.
        var run = Furnish(size, seed, true);

        // Assert: No mat reaches under furniture, but for the toilet's own, and no two mats meet.
        var mats = run.With("t.mat");
        var standing = new[] { "t.toilet", "t.sink", "t.tub", "t.shower" }.SelectMany(role => run.With(role).Select(entity => (role, entity))).ToList();
        foreach (var mat in mats)
        {
          var isToilets = run.With(BathroomMats.ToiletMat).Contains(mat);
          foreach (var (role, entity) in standing.Where(thing => !isToilets || thing.role != "t.toilet"))
            Assert.False(Overlap(Drawn(run, mat), Drawn(run, entity)), $"{size}, seed {seed}: a mat lies under {role} {entity.Id}. {run.Describe()}");
          Assert.DoesNotContain(mats, other => other != mat && Overlap(Drawn(run, mat), Drawn(run, other)));
        }
      }
  }

  [Theory]
  [InlineData("modern")]
  [InlineData("old")]
  [InlineData("soviet")]
  public void LayAtBidets_LaysItUnderTheFront_LikeThatOfTheToilet(string era)
  {
    var (bidets, laid, pairs, alike) = (0, 0, 0, 0);
    for (var seed = 0; seed < Seeds; seed++)
      foreach (var size in new LilPoint[] { new(4, 4, 3), new(5, 4, 3) })
      {
        // Act: Furnish a bathroom with a bidet, if there is room for one.
        var what = $"{era}, {size}, seed {seed}";
        var run = FurnishWithBidet(size, seed, era);
        if (run.With(BathroomFixtures.Bidet) is not [var bidet]) continue;
        bidets++;
        var toilet = run.With(BathroomFixtures.Toilet).Single();
        var mats = run.With(BathroomMats.ToiletMat);
        var front = run.Map.EntityTypes[bidet.Type].Box.Max.Y;
        var own = mats.Where(mat => mat.Rotation == bidet.Rotation && (Offset(run, bidet, mat) - new Vector2(0, front)).Length() < 0.06f).ToList();

        // Assert: At most one for each of the two, with a cutout only around a foot.
        Assert.True(own.Count <= 1 && mats.Count - own.Count <= 1, $"{what}: {own.Count} of {mats.Count} mats at the bidet. {run.Describe()}");
        if (own is not [var at]) continue;
        laid++;
        Assert.Contains(at, run.With(run.With(BathroomFixtures.HungBidet).Count > 0 ? BathroomMats.WholeMat : BathroomMats.CutoutMat));

        // Assert: It lies under nothing but the bidet, and on no other mat.
        foreach (var other in new[] { "t.toilet", "t.sink", "t.tub", "t.shower", "t.mat" }.SelectMany(run.With).Where(other => other != at))
          Assert.False(Overlap(Drawn(run, at), Drawn(run, other)), $"{what}: the mat meets {run.AssetOf(other)!.Tags[1]} {other.Id}. {run.Describe()}");

        if (mats.FirstOrDefault(mat => mat != at) is not { } toilets) continue;
        pairs++;
        Assert.True(MathF.Abs(Offset(run, toilet, toilets).X) < 0.06f, $"{what}: the other mat isn't at the toilet.");
        if (at.Type == toilets.Type) alike++;
      }

    // Assert: Nearly every bidet has room for one, and nearly always it is like that of the toilet.
    Assert.True(bidets > Seeds / 2, $"{era}: {bidets} bidets.");
    Assert.True(laid > bidets * 4 / 5, $"{era}: {laid} mats at {bidets} bidets.");
    Assert.True(alike > pairs * 4 / 5, $"{era}: {alike} of {pairs} pairs are alike.");
  }

  [Fact]
  public void LayAtBidets_NeedsNoMatAtTheToilet_AndDoesNothingWithoutABidet()
  {
    var laid = 0;
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A bathroom with a bidet whose toilet has no mat, if there is room for a bidet.
      var run = FurnishWithBidet(new(4, 4, 3), seed, "modern", hasToiletMat: false);
      var (bidets, mats) = (run.With(BathroomFixtures.Bidet).Count, run.With(BathroomMats.ToiletMat).Count);

      // Assert: No mat without a bidet.
      Assert.True(mats <= bidets, $"Seed {seed}: {mats} mats, {bidets} bidets.");
      laid += mats;
    }

    // Assert: There were some.
    Assert.True(laid > Seeds / 2, $"{laid} of {Seeds}.");
  }

  [Fact]
  public void InvalidInput_Throws()
  {
    // Act/Assert: A planner is needed.
    Assert.Throws<ArgumentNullException>(() => BathroomMats.LayAtToilets(null!));
    Assert.Throws<ArgumentNullException>(() => BathroomMats.LayAtBath(null!));
    Assert.Throws<ArgumentNullException>(() => BathroomMats.LayAtBidets(null!));
  }
}
