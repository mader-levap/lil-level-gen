using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;
using LostInLimbo.LevelGen.Support.Catalogs;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Tests <see cref="BathroomFixtures"/> and <see cref="ShowerSet"/>.</summary>
public sealed class BathroomFixturesTests
{
  /// <summary>Seeds of tests that draw.</summary>
  private const int Seeds = 40;

  /// <summary>Build a room and let a test furnish it; the result must be sound.</summary>
  private static RoomRun Furnish(Action<PlacementPlanner> furnish, LilPoint size, long seed, EnWindowWish windows = EnWindowWish.None,
    ThmCatalog? catalog = null, string? era = null) => RoomRun.Of(new PlannedRoomBuilder("bathroom", windows, furnish), size, seed, era, catalog: catalog)
    .AssertSound($"{size}, seed {seed}");

  /// <summary>Where something is along its wall.</summary>
  private static float Along(EnMount wall, Vector3 position) => WallFrame.Along(wall) == EnDimension.X ? position.X : position.Y;

  /// <summary>The wall behind something that stands with its back to it.</summary>
  private static EnMount WallOf(LilEntity entity) => WallFrame.Walls.Single(wall =>
    Vector3.Distance(Vector3.Transform(Vector3.UnitY, entity.Rotation), WallFrame.Turn(wall, Vector3.UnitY)) < 0.01f);

  [Fact]
  public void HangMirrors_HangsOneOverEachSink_WhereTheWallIsFree()
  {
    var bare = 0;
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Two sinks, one of them perhaps under the window.
      List<int> free = [];
      var run = Furnish(planner =>
      {
        var mirrors = planner.Candidates(["t.mirror"]);
        var items = planner.Choose(["t.sink"]).Select(candidate => LayoutItem.Of(candidate.Key, candidate.Entry)).ToList();
        foreach (var place in new FixtureLayout(planner.Room, 1000, planner.Context.Random, planner.Accepts).Find([items, items]))
          if (planner.HasWallAbove(place!, mirrors, BathroomFixtures.EyeHeight)) free.Add(planner.Add(place!)!.Value);
          else planner.Add(place!);
        BathroomFixtures.HangMirrors(planner);
      }, new(4, 4, 3), seed, EnWindowWish.Large);

      // Assert: One in the middle over each sink with a wall above it, at eye height, all alike; none under the window. Two sinks in the
      // same corner may have fewer: a mirror doesn't hang in the space for the head of who washes at the other sink.
      var (sinks, mirrors) = (run.With("t.sink"), run.With("t.mirror"));
      Assert.Equal(2, sinks.Count);
      var shareCorner = WallOf(sinks[0]) != WallOf(sinks[1]) && Vector3.Distance(sinks[0].Position, sinks[1].Position) < 1;
      var least = shareCorner ? 0 : free.Count;
      Assert.True(mirrors.Count <= sinks.Count && mirrors.Count >= least, $"Seed {seed}: {mirrors.Count} mirrors. {run.Describe()}");
      foreach (var sink in sinks.Where(sink => free.Contains(sink.Id) && !shareCorner))
        Assert.Single(mirrors, mirror => mirror.Mount == WallOf(sink)
          && MathF.Abs(Along(mirror.Mount, mirror.Position) - Along(mirror.Mount, sink.Position)) < 0.16f);
      Assert.All(mirrors, mirror => Assert.Equal(1.6f, mirror.Position.Z, 1e-3f));
      if (free.Count < 2) bare++;
    }
    Assert.True(bare > 0, "No sink stood under the window.");
  }

  [Fact]
  public void Place_PrefersASinkThatCanHaveAMirror()
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A spacious room with a window.
      var run = Furnish(planner =>
      {
        BathroomFixtures.Place(planner, true);
        BathroomFixtures.HangMirrors(planner);
      }, new(4, 4, 3), seed, EnWindowWish.Large);

      // Assert: The sink is never under it.
      Assert.Single(run.With("t.mirror"));
    }
  }

  [Fact]
  public void HangLargeMirror_HangsItOnAFreeWall()
  {
    var hung = 0;
    foreach (var size in new LilPoint[] { new(1, 1, 3), new(2, 2, 3), new(3, 3, 3), new(4, 4, 2) })
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: A furnished room whose tuning always wants one.
        var tuning = RoomTuning.Default with { LargeMirrorChance = ChanceRange.Always(100f), MostLargeMirrorChance = 1f };
        var run = RoomRun.Of(new BathroomBuilder(tuning), size, seed).AssertSound($"{size}, seed {seed}");
        var mirrors = run.With(BathroomFixtures.LargeMirror);
        hung += mirrors.Count;

        // Assert: At most one, and none in a room too narrow or too low for it.
        Assert.True(mirrors.Count <= (size.X == 1 || size.Z == 2 ? 0 : 1), $"{size}, seed {seed}: {mirrors.Count}.");
        foreach (var mirror in mirrors)
        {
          Assert.True(mirror.Position.Z is > 1.14f and < 1.16f, $"{size}, seed {seed}: it hangs at {mirror.Position}.");
          var (min, max) = EntityFootprint.WorldBox(mirror, run.Map.EntityTypes[mirror.Type]);

          // Assert: Nothing stands or hangs right in front of it.
          foreach (var other in run.Entities.Where(other => other.Id != mirror.Id && other.Kind != EnEntityKind.Reserve))
          {
            var (otherMin, otherMax) = EntityFootprint.WorldBox(other, run.Map.EntityTypes[other.Type]);
            var isInFront = otherMin.X < max.X - 0.01f && otherMax.X > min.X + 0.01f && otherMin.Y < max.Y - 0.01f && otherMax.Y > min.Y + 0.01f
              && otherMin.Z < max.Z - 0.01f && otherMax.Z > min.Z + 0.01f;
            Assert.False(isInFront, $"{size}, seed {seed}: {run.KeyOf(other)} is in front of the mirror. {run.Describe()}");
          }
        }
      }
    Assert.True(hung > Seeds / 8, $"Only {hung}.");
  }

  [Fact]
  public void HangPaper_HangsItAtTheToilet()
  {
    var hung = 0;
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A bathroom with paper.
      var run = Furnish(planner =>
      {
        BathroomFixtures.Place(planner, true);
        BathroomFixtures.HangPaper(planner);
      }, new(3, 3, 3), seed);

      // Assert: At most one, within arm's reach of the toilet.
      var (toilet, holders) = (run.With("t.toilet").Single(), run.With("t.paperholder"));
      Assert.True(holders.Count <= 1, $"Seed {seed}: {holders.Count}.");
      Assert.All(holders, holder => Assert.True(Vector3.Distance(holder.Position, toilet.Position with { Z = 0.75f }) < 1.3f,
        $"Seed {seed}: {holder.Position}, toilet {toilet.Position}."));
      hung += holders.Count;
    }
    Assert.True(hung > Seeds * 3 / 4, $"Only {hung} of {Seeds}.");
  }

  [Fact]
  public void Place_TellsWhatIsLeftOut()
  {
    // Act: One free cell for toilet, sink and bath; the same without a bath, and only one kind.
    IReadOnlyList<bool> all = [], small = [], bath = [];
    var with = Furnish(planner => all = BathroomFixtures.Place(planner, true), new(1, 2, 3), 1);
    Furnish(planner => small = BathroomFixtures.Place(planner, false), new(1, 2, 3), 1);
    Furnish(planner => bath = BathroomFixtures.Place(planner, true, 2), new(1, 2, 3), 1);

    // Assert: The bath goes first, though it fits alone.
    Assert.Equal([true, true, false], all);
    Assert.Equal([true, true], small);
    Assert.Equal([true], bath);
    Assert.Single(with.With("t.toilet"));
    Assert.Single(with.With("t.sink"));
  }

  [Theory]
  [InlineData("modern", "home.bath.shower.curtain", "home.bath.shower.cabin", "home.bath.shower.screen", "home.bath.shower.tray", "home.bath.tub")]
  [InlineData("soviet", null, "home.bath.shower.curtain", "home.bath.shower.tray", "home.bath.tub", "home.bath.tub.freestanding")]
  [InlineData("old", null, "home.bath.shower.curtain", "home.bath.shower.tray", "home.bath.tub", "home.bath.tub.freestanding")]
  public void Place_DrawsBathsAndShowers_TraysWithSomethingAroundThem(string era, string? rare, params string[] expected)
  {
    var seen = new HashSet<string>();
    for (var seed = 0; seed < 4 * Seeds; seed++)
    {
      // Act: Furnish a bathroom where everything fits.
      var run = Furnish(planner => BathroomFixtures.Place(planner, true), new(4, 4, 3), seed, era: era);

      // Assert: A tray carries one screen or curtain; nothing else has any.
      var (trays, enclosures) = (run.With("t.shower.tray"), run.With("t.shower.enclosure"));
      Assert.Equal(trays.Select(tray => tray.Id), enclosures.Select(enclosure => enclosure.Support));
      seen.UnionWith(run.With("t.tub").Concat(run.With("t.shower")).Select(run.KeyOf));
      seen.UnionWith(enclosures.Select(enclosure => WithoutWalls(run.KeyOf(enclosure))));
    }

    // Assert: All of the era turn up, and nothing else; what is rare may be missing.
    Assert.Equal(expected, seen.Where(key => key != rare).Order(StringComparer.Ordinal));
  }

  [Fact]
  public void Tray_InALowRoom_StaysOpen()
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: 1.725 m high: too low for a cabin or a screen.
      var run = Furnish(planner => BathroomFixtures.Place(planner, true), new(3, 3, 2), seed);

      // Assert: Still complete, and nothing stands on a tray that is higher than the room.
      Assert.Equal(0, run.World.Stats.FixturesLeftOut);
      Assert.Empty(run.With("t.shower.enclosure"));
    }
  }

  [Fact]
  public void Tray_GetsAnEnclosureOfItsSize()
  {
    // Arrange: Curtains for a larger tray; the screen fits.
    var catalog = ChangedHome.Change("t.shower.enclosure", asset => asset.Tags.Contains("c.modern")
      ? asset : asset with { Box = asset.Box! with { Max = asset.Box.Max + new Vector3(0.1f, 0.1f, 0) } });
    var trays = 0;
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Furnish a bathroom.
      var run = Furnish(planner => BathroomFixtures.Place(planner, true), new(4, 4, 3), seed, catalog: catalog);

      // Assert: Every tray has the screen.
      Assert.Equal(run.With("t.shower.tray").Select(tray => (tray.Id, "home.bath.shower.screen")),
        run.With("t.shower.enclosure").Select(enclosure => (enclosure.Support, WithoutWalls(run.KeyOf(enclosure)))));
      trays += run.With("t.shower.tray").Count;
    }
    Assert.True(trays > 0, "No tray was drawn.");
  }

  /// <summary>Key of an enclosure without the walls its version is for: that of the one that fits anywhere.</summary>
  private static string WithoutWalls(string key) => string.Join('.', key.Split('.').Take(4));

  /// <summary>
  /// What the key of an enclosure should end with, worked out from the plan of a room without inner walls: the sides where its drawn box ends at the
  /// surface of an outer wall.
  /// </summary>
  private static string WallsAround(RoomRun run, LilEntity enclosure, LilPoint size)
  {
    var tray = run.Map.Entities[enclosure.Support - 1];
    var (min, max) = DrawnFit.DrawnBox(run.Map, enclosure, run.Map.EntityTypes[enclosure.Type], tray);
    var half = run.Map.BoundaryTypes[run.Map.Spaces[0].GetFace(new LilFaceRef(new(0, 0, 1), EnDimension.X)).BoundaryType].Thickness / 2;
    Assert.True(half > 0, "The room has no outer walls.");
    var ends = "";
    foreach (var (name, side) in new[] { ("back", -Vector3.UnitY), ("left", -Vector3.UnitX), ("right", Vector3.UnitX) })
    {
      var toward = Vector3.Transform(side, enclosure.Rotation);
      var gap = toward.X < -0.5f ? min.X : toward.X > 0.5f ? size.X - max.X : toward.Y < -0.5f ? min.Y : size.Y - max.Y;
      if (MathF.Abs(gap - half) < 0.002f) ends += $".{name}";
    }
    return ends;
  }

  [Fact]
  public void Enclosure_IsTheVersionForTheWallsAroundIt()
  {
    var seen = new HashSet<string>();
    foreach (var size in new LilPoint[] { new(2, 3, 3), new(3, 3, 3), new(4, 4, 3) })
      for (var seed = 0; seed < 2 * Seeds; seed++)
      {
        // Act: Furnish a bathroom.
        var run = Furnish(planner => BathroomFixtures.Place(planner, true), size, seed);

        // Assert: Glass or a curtain on every side without a wall, and none at a wall.
        foreach (var enclosure in run.With("t.shower.enclosure"))
        {
          var key = run.KeyOf(enclosure);
          Assert.Equal(WithoutWalls(key) + WallsAround(run, enclosure, size), key);
          seen.Add(key[WithoutWalls(key).Length..]);
        }
      }

    // Assert: Showers stood in corners of both hands.
    Assert.Superset(new HashSet<string> { ".back.left", ".back.right" }, seen);
  }

  [Theory]
  [InlineData("screen")]
  [InlineData("curtain")]
  public void Home_HasAVersionOfEachEnclosureForAllWalls(string kind)
  {
    // Act: All versions of one kind.
    var assets = HomeCatalog.Shared.Assets.Assets;
    var versions = assets.Where(asset => asset.Value.Tags.Contains(ShowerSet.KindPrefix + kind)).ToList();

    // Assert: One for each combination of three walls, all as large, and named after its walls.
    Assert.Equal(8, versions.Count);
    foreach (var (key, asset) in versions)
    {
      var walls = new[] { "back", "left", "right" }.Where(wall => asset.Tags.Contains(ShowerSet.WallPrefix + wall));
      Assert.Equal(string.Join('.', walls.Prepend($"home.bath.shower.{kind}")), key);
      Assert.Contains(ShowerSet.Enclosure, asset.Tags);
      Assert.Equal(assets[$"home.bath.shower.{kind}"].Box, asset.Box);
    }
  }

  [Fact]
  public void Enclosure_InTheMiddle_HasNoWallBehindIt()
  {
    var (free, all) = (0, 0);
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Many trays, more than there is room for at the walls.
      var size = new LilPoint(5, 5, 3);
      var run = Furnish(planner =>
      {
        var showers = new ShowerSet(planner);
        var tray = LayoutItem.Of("home.bath.shower.tray", planner.Context.Catalog.Assets.Assets["home.bath.shower.tray"]);
        foreach (var wall in WallFrame.Walls)
          foreach (var from in new[] { 2.1f, 3f })
            if (new LayoutPlace(showers.WithEnclosure(tray), wall, 2, 0, from, 0, false) is var place && showers.Accepts(place)) showers.Add(place);
      }, size, seed);

      // Assert: The version without any wall.
      foreach (var enclosure in run.With("t.shower.enclosure"))
      {
        all++;
        if (WallsAround(run, enclosure, size) != "") continue;
        Assert.Equal(WithoutWalls(run.KeyOf(enclosure)), run.KeyOf(enclosure));
        free++;
      }
    }
    Assert.True(free > 0 && all == free, $"{free} of {all} stood free.");
  }

  [Fact]
  public void Enclosure_WithoutAVersionForItsWalls_FitsAnywhere()
  {
    // Arrange: No version for a wall behind the tray.
    var catalog = ChangedHome.Without("t.shower.wall.back");
    var enclosures = 0;
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Furnish a bathroom.
      var run = Furnish(planner => BathroomFixtures.Place(planner, true), new(4, 4, 3), seed, catalog: catalog);

      // Assert: The version without any wall, never one that lacks a wall.
      Assert.All(run.With("t.shower.enclosure"), enclosure => Assert.Equal(WithoutWalls(run.KeyOf(enclosure)), run.KeyOf(enclosure)));
      enclosures += run.With("t.shower.enclosure").Count;
    }
    Assert.True(enclosures > 0, "No tray was drawn.");
  }

  [Fact]
  public void WithEnclosure_KeepsTheEnclosureOutOfTheSpaceOverAToilet()
  {
    Furnish(planner =>
    {
      // Arrange: A toilet, and a tray right beside it at the same wall. Who sits there needs more room at head height than the toilet is wide.
      LayoutItem ItemOf(string key) => LayoutItem.Of(key, planner.Context.Catalog.Assets.Assets[key]);
      var (toilet, tray) = (ItemOf("home.bath.toilet"), ItemOf("home.bath.shower.tray"));
      var toiletPlace = new LayoutPlace(toilet, EnMount.YMinus, 0, 0, 0, 0, false);
      var needed = toilet.MapCollisions.Max(collision => collision.Max.X) - toilet.Box.Min.X;
      LayoutPlace At(LayoutItem item, float from) => new(item, EnMount.YMinus, 0, 0, from, 0, false);

      // Act: The tray with its enclosure.
      var showers = new ShowerSet(planner);
      var enclosed = showers.WithEnclosure(tray);

      // Assert: The tray alone would fit; with something around it only from the end of that space on.
      Assert.True(needed > toilet.Width + 0.01f, "This toilet needs no more room than it is wide.");
      Assert.True(toiletPlace.FitsBeside(At(tray, toilet.Width)), "The tray is lower than the space over the toilet.");
      Assert.False(toiletPlace.FitsBeside(At(enclosed, toilet.Width)), "The enclosure reaches into the space over the toilet.");
      Assert.True(toiletPlace.FitsBeside(At(enclosed, needed)), "The enclosure is beside the space over the toilet.");

      // Assert: The enclosure starts on the tray, and nothing else changes; what isn't a tray stays as it is.
      Assert.Equal(tray.MapCollisions[0], enclosed.MapCollisions[0]);
      Assert.Equal(tray.Box.Max.Z, enclosed.MapCollisions[1].Min.Z, 1e-4f);
      Assert.Equal(tray, enclosed with { MapCollisions = tray.MapCollisions });
      Assert.Same(toilet, showers.WithEnclosure(toilet));
    }, new(4, 4, 3), 0);
  }

  [Fact]
  public void Tray_NeverStandsWhereItsEnclosureDoesNotFit()
  {
    for (var seed = 0; seed < Seeds; seed++)
      Furnish(planner =>
      {
        // Arrange: Every place in a room with a window that takes a tray alone.
        var showers = new ShowerSet(planner);
        var tray = LayoutItem.Of("home.bath.shower.tray", planner.Context.Catalog.Assets.Assets["home.bath.shower.tray"]);
        var places = new List<LayoutPlace>();
        new FixtureLayout(planner.Room, 1000, null, place =>
        {
          if (planner.Accepts(place)) places.Add(place);
          return false;
        }).Find([[tray]]);

        // Act/Assert: Those with the window right above are refused, the others aren't.
        var enclosure = planner.Candidates(["t.shower.enclosure"]);
        var blocked = places.Where(place => !planner.HasWallAbove(place, enclosure, 0.3f)).ToList();
        Assert.NotEmpty(blocked);
        Assert.All(blocked, place => Assert.False(showers.Accepts(place), $"Seed {seed}: {place.Position}."));
        Assert.Contains(places, showers.Accepts);
      }, new(4, 4, 3), seed, EnWindowWish.Large);
  }

  [Fact]
  public void IsWallAt_NeedsAWallThatTouchesAllOfTheBox()
  {
    var (walls, openings) = (0, 0);
    Furnish(planner =>
    {
      var space = planner.Context.Map.Spaces[planner.SpaceId - 1];
      foreach (var cell in planner.Room.Floor)
        foreach (var wall in WallFrame.Walls)
        {
          // Arrange: A box 1.9 m high and nearly as wide as the cell, right at that side of it.
          var (face, _) = FaceAddressing.FaceOf(cell, wall);
          var inward = -DrawnFit.Outward(wall);
          var surface = WallFrame.Point(wall, WallFrame.Plane(cell, wall), Along(wall, new(cell.X, cell.Y, 0)) + 0.5f, 0)
            + inward * (planner.Context.Map.BoundaryTypes[space.GetFace(face).BoundaryType].Thickness / 2);
          var across = Vector3.One - Vector3.Abs(inward) - Vector3.UnitZ;
          var (a, b) = (surface - across * 0.45f, surface + across * 0.45f + inward * 0.5f);
          var (min, max) = (Vector3.Min(a, b) with { Z = 0.2f }, Vector3.Max(a, b) with { Z = 2.1f });
          var isOpen = new[] { 0, 1, 2 }.Any(z => space.GetFace(FaceAddressing.FaceOf(cell.Move(EnDimension.Z, z), wall).Face).Opening != 0);

          // Act/Assert: Wall and no opening counts; not when there is a gap, or when the box is higher than the room.
          Assert.Equal(planner.Room.WallDepth(cell, wall) is not null && !isOpen, planner.IsWallAt(wall, min, max));
          Assert.False(planner.IsWallAt(wall, min + inward * 0.01f, max + inward * 0.01f), $"{cell} {wall}: there is a gap.");
          Assert.False(planner.IsWallAt(wall, min, max with { Z = 3.5f }), $"{cell} {wall}: the wall is lower.");
          if (planner.Room.WallDepth(cell, wall) is null) continue;
          if (isOpen) openings++;
          else walls++;
        }
    }, new(4, 4, 3), 1, EnWindowWish.Large);
    Assert.True(walls > 0 && openings > 0, $"{walls} walls, {openings} openings.");
  }

  [Fact]
  public void HasWallAbove_AgreesWithTheMap()
  {
    var beside = 0;
    foreach (var windows in new[] { EnWindowWish.High, EnWindowWish.Large })
      for (var seed = 0; seed < Seeds / 2; seed++)
        Furnish(planner =>
        {
          // Arrange: Every place of a sink in a room with a window, and one mirror.
          var sink = planner.Choose(["t.sink"])[0];
          var mirror = planner.Candidates(["t.mirror"]).Take(1).ToList();
          var type = CatalogEntries.AddEntityType(planner.Editor, planner.Context.Catalog, mirror[0].Key);
          var places = new List<LayoutPlace>();
          new FixtureLayout(planner.Room, 1000, null, place =>
          {
            places.Add(place);
            return false;
          }).Find([[LayoutItem.Of(sink.Key, sink.Entry)]]);

          // Act/Assert: Nothing hangs through the ceiling.
          Assert.All(places, place => Assert.False(planner.HasWallAbove(place, mirror, 2.9f), $"Seed {seed}: {place.Position}."));

          foreach (var place in places)
            foreach (var height in new[] { BathroomFixtures.EyeHeight, 2.05f, 2.15f })
            {
              // Act: Ask the planner and the map.
              var position = WallFrame.Point(place.Wall, WallFrame.Plane(place.Anchor, place.Wall), Along(place.Wall, place.Position), height);
              var anchor = place.Anchor with { Z = (int)height };
              var conflicts = planner.Editor.FindEntityConflicts(new LilEntitySpec
              {
                Kind = EnEntityKind.Prop, Type = type, SpaceId = planner.SpaceId, Position = position, Rotation = place.Rotation,
                Anchor = anchor, Mount = place.Wall,
              });
              var hasWall = planner.HasWallAbove(place, mirror, height);

              // Assert: They agree about openings.
              Assert.True(hasWall != conflicts.Any(issue => issue.Code is EnIssueCode.MapEntityBlocksOpening or EnIssueCode.MapEntityMountContactLow),
                $"Seed {seed}, {position}: {hasWall}, but {string.Join("; ", conflicts.Select(issue => issue.Message))}");
              var (face, _) = FaceAddressing.FaceOf(anchor, place.Wall);
              if (hasWall && planner.Context.Map.Spaces[planner.SpaceId - 1].GetFace(face).Opening != 0) beside++;
            }
        }, new(4, 4, 3), seed, windows);
    Assert.True(beside > 0, "No mirror fitted into a face with an opening.");
  }

  [Fact]
  public void InvalidInput_Throws()
  {
    // Act/Assert: No planner.
    Assert.Throws<ArgumentNullException>(() => BathroomFixtures.Place(null!, true));
    Assert.Throws<ArgumentNullException>(() => BathroomFixtures.HangMirrors(null!));
    Assert.Throws<ArgumentNullException>(() => BathroomFixtures.HangPaper(null!));
    Assert.Throws<ArgumentNullException>(() => new ShowerSet(null!));
  }
}
