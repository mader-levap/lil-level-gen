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

  [Fact]
  public void InvalidInput_Throws()
  {
    // Act/Assert: A planner is needed.
    Assert.Throws<ArgumentNullException>(() => BathroomMats.LayAtToilets(null!));
    Assert.Throws<ArgumentNullException>(() => BathroomMats.LayAtBath(null!));
  }
}
