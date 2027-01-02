using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Support.Catalogs;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Rooms;

/// <summary>Tests what only <see cref="BathroomBuilder"/> and <see cref="ToiletBuilder"/> do; the rest is in <see cref="RoomBuilderTests"/>.</summary>
public sealed class BathroomBuilderTests
{
  /// <summary>Seeds of tests that draw.</summary>
  private const int Seeds = 40;

  /// <summary>How far from a wall's plane something still counts as standing at it, meters.</summary>
  private const float WallReach = 0.3f;

  /// <summary>The bathroom.</summary>
  private static readonly BathroomBuilder Bathroom = new(RoomTuning.Default);

  [Fact]
  public void Bathroom_WithTheTag_HasAWashingMachine()
  {
    var never = new BathroomBuilder(RoomTuning.Default with { WashingChance = 0f });
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Two bathrooms, one of them the room for the washing.
      var with = RoomRun.Of(never, new(3, 3, 3), seed, tags: [BathroomBuilder.WashingTag]).AssertSound($"Seed {seed}");
      var without = RoomRun.Of(never, new(3, 3, 3), seed);

      // Assert: One machine, only there, and nothing left out for it.
      Assert.Single(with.With("t.washingmachine"));
      Assert.Equal(0, with.World.Stats.FixturesLeftOut);
      Assert.Empty(without.With("t.washingmachine"));
    }
  }

  [Fact]
  public void ModernBathrooms_HaveTraysAboutAsOftenAsCabins()
  {
    const int rooms = 400;

    // Act: Modern bathrooms, and how many have which shower.
    var (trays, cabins) = (0, 0);
    for (var seed = 0; seed < rooms; seed++)
    {
      var run = RoomRun.Of(Bathroom, new(3, 3, 3), seed, "modern");
      var showers = run.With(ShowerSet.Shower).Select(shower => run.AssetOf(shower)!.Tags.Contains(ShowerSet.Tray)).ToList();
      if (showers.Contains(true)) trays++;
      if (showers.Contains(false)) cabins++;
    }

    // Assert: Both are common, and neither is much more so.
    Assert.True(trays > rooms / 5 && cabins > rooms / 5, $"{trays} trays and {cabins} cabins in {rooms} rooms.");
    Assert.True(MathF.Abs(trays - cabins) < rooms * 0.12f, $"{trays} trays and {cabins} cabins in {rooms} rooms.");
  }

  [Fact]
  public void Bathroom_GeneratedAlone_SometimesHasAWashingMachine()
  {
    const int rooms = 500;

    // Act: Bathrooms that nobody gave the tag.
    var count = Enumerable.Range(0, rooms).Count(seed => RoomRun.Of(Bathroom, new(3, 3, 3), seed).With("t.washingmachine").Count == 1);

    // Assert: About as many as the chance says.
    Assert.True(MathF.Abs(count / (float)rooms - RoomTuning.Default.WashingChance) < 0.1f, $"{count} of {rooms}.");
  }

  [Fact]
  public void Rooms_HaveTheVersionOfEverythingForTheWallsAroundIt()
  {
    // Arrange: Small rooms, where most things stand in corners, and a large one, where some stand free. Old toilets and some sinks have versions.
    (string Era, LilPoint Size)[] cases = [("old", new(2, 3, 3)), ("old", new(3, 3, 3)), ("old", new(9, 8, 3)), ("modern", new(2, 3, 3)), ("modern", new(3, 3, 3))];
    var seen = new HashSet<string>();
    var versions = new WallVersions(HomeCatalog.Shared.Assets.Assets);
    foreach (var (era, size) in cases)
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: A bathroom. The map's own check, too, finds every wall that is needed.
        var run = RoomRun.Of(Bathroom, size, seed, era).AssertSound($"{era}, {size}, seed {seed}");

        // Assert: Whatever has versions is the one for its walls.
        foreach (var entity in run.Entities.Where(entity => entity.Kind == EnEntityKind.Prop && versions.HasVersions(run.KeyOf(entity))))
        {
          var walls = WallContact.SidesOf(run.Map, entity);
          Assert.True(versions.For(run.KeyOf(entity), walls) == run.KeyOf(entity), $"{era}, {size}, seed {seed}: {run.KeyOf(entity)} with walls at {walls}.");
          seen.Add(run.KeyOf(entity));
        }
      }

    // Assert: Tubs stood in corners of both hands, toilets both at a wall and free, and sinks at a wall.
    Assert.Superset(new HashSet<string>
    {
      "home.bath.tub.back.left", "home.bath.tub.back.right", "home.bath.toilet.highcistern", "home.bath.toilet.highcistern.back",
      "home.bath.sink.cabinet.back", "home.bath.sink.iron.back",
    }, seen);
  }

  [Fact]
  public void Rooms_HaveAMirrorOverTheSink()
  {
    // Arrange: Smallest and usual sizes.
    (RoomBuilder, LilPoint)[] cases = [(Bathroom, new(2, 2, 3)), (Bathroom, new(2, 3, 3)), (new ToiletBuilder(RoomTuning.Default), new(1, 2, 3))];
    for (var seed = 0; seed < Seeds; seed++)
      foreach (var (builder, size) in cases)
      {
        // Act/Assert: One sink and one mirror in the rooms of usual sizes.
        var run = RoomRun.Of(builder, size, seed);
        Assert.True((run.With("t.sink").Count, run.With("t.mirror").Count) == (1, 1), $"{builder.Name} {size}, seed {seed}: {run.Describe()}");
      }
  }

  [Fact]
  public void Bathroom_IsHeated_AndSometimesHasMore()
  {
    const int rooms = 200;
    var extras = new Dictionary<string, int> { ["t.laundrybasket"] = 0, ["t.wallcabinet"] = 0, ["t.wallshelf"] = 0 };
    for (var seed = 0; seed < rooms; seed++)
    {
      // Act: A usual bathroom.
      var run = RoomRun.Of(Bathroom, new(3, 3, 3), seed);
      Assert.True(run.With(Radiators.TowelRail).Count + run.With(Radiators.BathRadiator).Count > 0, $"Seed {seed}: not heated.");
      foreach (var role in extras.Keys.ToList()) extras[role] += Math.Min(run.With(role).Count, 1);
    }

    // Assert: What a bathroom can do without is there in some.
    Assert.All(extras, extra => Assert.True(extra.Value is > rooms / 5 and < rooms * 9 / 10, $"{extra.Key}: {extra.Value} of {rooms}."));
  }

  [Fact]
  public void Bathroom_WhenSpacious_HasMoreThings()
  {
    const int rooms = 150;
    string[] roles = ["t.wallcabinet", "t.wallshelf", "t.laundrybasket"];
    var kinds = roles.Concat(["t.mat.toilet", "t.mat.bath"]).ToList();
    (Dictionary<string, int> Any, Dictionary<string, int> Second) Count(LilPoint size, params string[] tags)
    {
      var (any, second) = (kinds.ToDictionary(role => role, _ => 0), roles.ToDictionary(role => role, _ => 0));
      for (var seed = 0; seed < rooms; seed++)
      {
        var run = RoomRun.Of(Bathroom, size, seed, tags: tags).AssertSound($"{size}, seed {seed}");
        foreach (var kind in kinds) any[kind] += Math.Min(run.With(kind).Count, 1);
        foreach (var role in roles)
        {
          // Assert: Two of a kind at most, and alike.
          var things = run.With(role);
          Assert.True(things.Count <= 2 && things.Select(run.KeyOf).Distinct().Count() <= 1, $"{size}, seed {seed}: {role}. {run.Describe()}");
          if (things.Count == 2) second[role]++;
        }
      }
      return (any, second);
    }

    // Act: Bathrooms of the usual size and spacious ones; those are large on purpose, or they would get a second set.
    var (usual, spacious) = (Count(new(2, 3, 3)), Count(new(4, 4, 3), BathroomBuilder.GrandTag));

    // Assert: Nearly always each thing in spacious ones, often two; never two in usual ones.
    foreach (var kind in kinds)
      Assert.True(spacious.Any[kind] > usual.Any[kind] + rooms / 10, $"{kind}: {usual.Any[kind]} usual, {spacious.Any[kind]} spacious ones.");
    foreach (var role in roles)
    {
      Assert.True(spacious.Any[role] > rooms * 85 / 100, $"{role}: {spacious.Any[role]} of {rooms}.");
      Assert.Equal(0, usual.Second[role]);
      Assert.True(spacious.Second[role] > rooms * 35 / 100 && spacious.Second[role] < rooms * 75 / 100, $"Two of {role}: {spacious.Second[role]} of {rooms}.");
    }
  }

  [Fact]
  public void Bathroom_LargeOnPurpose_HasFewerSets()
  {
    int Sets(LilPoint? size, long seed, params string[] tags) =>
      RoomRun.Of(Bathroom, size, seed, tags: tags).AssertSound($"{size}, seed {seed}").With("t.toilet").Count;
    for (var seed = 0; seed < Seeds / 2; seed++)
    {
      // Act/Assert: One set where others of the size have several, and two when it is too large even so.
      foreach (var size in new LilPoint[] { new(4, 4, 3), new(5, 5, 3), new(5, 6, 3), new(4, 8, 3) })
        Assert.True(Sets(size, seed, BathroomBuilder.GrandTag) == 1, $"{size}, seed {seed}: not one set.");
      Assert.True(Sets(new(4, 4, 3), seed) == 2, $"Seed {seed}: not two sets without the tag.");
      Assert.True(Sets(new(6, 6, 3), seed, BathroomBuilder.GrandTag) == 2, $"Seed {seed}: not two sets at 6 x 6.");
    }
  }

  [Fact]
  public void Bathroom_LargeOnPurpose_IsLargerWhenGeneratedAlone()
  {
    // Act: Bathrooms without a given size.
    int Floor(params string[] tags)
    {
      var space = RoomRun.Of(Bathroom, tags: tags).Map.Spaces[0];
      return new LilBox(default, new LilPoint(10, 10, 1)).Cells().Count(cell => space.GetOwner(cell) != 0);
    }

    // Assert: The usual size of each.
    Assert.Equal((6, 16), (Floor(), Floor(BathroomBuilder.GrandTag)));
  }

  [Fact]
  public void Bathroom_SecondPieces_AreTheSameModelAsTheFirst()
  {
    // Arrange: Home with two models of each piece, and a tuning that always wants two.
    string[] roles = ["t.wallcabinet", "t.wallshelf", "t.laundrybasket"];
    var home = HomeCatalog.Shared;
    var assets = new Dictionary<string, ThmAsset>(home.Assets.Assets);
    foreach (var (key, asset) in home.Assets.Assets)
      if (roles.Any(asset.Tags.Contains)) assets.Add($"{key}.other", asset);
    var catalog = ThmCatalog.Create(home.Assets with { Assets = assets }, home.Degeneration, [home.Themes[HomeCatalog.ThemeKey]]);
    var builder = new BathroomBuilder(RoomTuning.Default with { ExtraChance = ChanceRange.Always(1f), SecondPieceChance = ChanceRange.Always(1f) });
    var models = new HashSet<string>();
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A spacious bathroom.
      var run = RoomRun.Of(builder, new(4, 4, 3), seed, catalog: catalog, tags: [BathroomBuilder.GrandTag]).AssertSound($"Seed {seed}");

      // Assert: Pairs are alike.
      foreach (var role in roles)
      {
        var keys = run.With(role).Select(run.KeyOf).Distinct().ToList();
        Assert.True(keys.Count <= 1, $"Seed {seed}: {string.Join(", ", keys)}.");
        models.UnionWith(keys);
      }
    }
    Assert.True(models.Count >= 2 * roles.Length, $"Only {string.Join(", ", models)}.");
  }

  [Fact]
  public void Toilet_SometimesHasACabinetOrShelf_MoreOftenWhenLarger()
  {
    const int rooms = 200;
    (int Any, int Both, int Shelves) Count(LilPoint size)
    {
      var (any, both, shelves) = (0, 0, 0);
      for (var seed = 0; seed < rooms; seed++)
      {
        var run = RoomRun.Of(new ToiletBuilder(RoomTuning.Default), size, seed).AssertSound($"{size}, seed {seed}");
        var (cabinet, shelf) = (run.With("t.wallcabinet").Count, run.With("t.wallshelf").Count);
        Assert.True(cabinet <= 1 && shelf <= 1, $"{size}, seed {seed}: {run.Describe()}");
        if (cabinet + shelf > 0) any++;
        if (cabinet + shelf == 2) both++;
        shelves += shelf;
      }
      return (any, both, shelves);
    }

    // Act: Toilets of the usual size and larger ones.
    var (usual, larger) = (Count(new(1, 2, 3)), Count(new(2, 2, 3)));

    // Assert: Either kind in some of the usual ones, never both; most of the larger ones have something, some both.
    Assert.True(usual.Any is > rooms / 20 and < rooms * 4 / 10 && usual.Both == 0, $"Usual: {usual}.");
    Assert.True(usual.Shelves > 0 && usual.Shelves < usual.Any, $"Usual: {usual}.");
    Assert.True(larger.Any is > rooms / 2 and < rooms * 97 / 100 && larger.Both > 0, $"Larger: {larger}.");
  }

  /// <summary>The box something is drawn in. What stands on something else, such as a curtain on a shower tray, is drawn with its shift.</summary>
  private static (Vector3 Min, Vector3 Max) DrawnBoxOf(RoomRun run, LilEntity entity) =>
    DrawnFit.DrawnBox(run.Map, entity, run.Map.EntityTypes[entity.Type], StackingRules.SoundRootOf(run.Map, entity)!); // sound: the map is valid

  [Fact]
  public void NothingHangsRightOverABasketOrABath_OrBeforeAMirror()
  {
    var (baskets, mirrors, hung) = (0, 0, 0);
    foreach (var size in new LilPoint[] { new(2, 2, 3), new(2, 3, 3), new(3, 3, 3) })
      for (var seed = 0; seed < 60; seed++)
      {
        // Act: A furnished bathroom.
        var run = RoomRun.Of(new BathroomBuilder(RoomTuning.Default), size, seed).AssertSound($"{size}, seed {seed}");
        baskets += run.With("t.laundrybasket").Count;
        mirrors += run.With("t.mirror").Count;
        (Vector3 Min, Vector3 Max) BoxOf(LilEntity entity) => DrawnBoxOf(run, entity);

        foreach (var other in run.Entities.Where(entity => entity.Kind == EnEntityKind.Prop && entity.Mount.IsWall()))
        {
          hung++;
          var (min, max) = BoxOf(other);

          // Assert: The 0.35 m above a basket and a bath, and the 0.3 m before a mirror, are free of what hangs on a wall.
          foreach (var low in run.With("t.laundrybasket").Concat(run.With("t.tub")))
          {
            var (lowMin, lowMax) = BoxOf(low);
            Assert.False(Overlaps(min, max, lowMin, lowMax + new Vector3(0, 0, 0.35f)), $"{size}, seed {seed}: {run.KeyOf(other)} over {run.KeyOf(low)}.");
          }
          foreach (var mirror in run.With("t.mirror").Where(mirror => mirror.Id != other.Id))
          {
            var (mirrorMin, mirrorMax) = BoxOf(mirror);
            var front = Vector3.Transform(new Vector3(0, 0.29f, 0), mirror.Rotation);
            Assert.False(Overlaps(min, max, Vector3.Min(mirrorMin, mirrorMin + front), Vector3.Max(mirrorMax, mirrorMax + front)),
              $"{size}, seed {seed}: {run.KeyOf(other)} before a mirror.");
          }
        }

        // Assert: Every sink still has its mirror.
        Assert.True(run.With("t.mirror").Count >= run.With("t.sink").Count, $"{size}, seed {seed}: a sink without a mirror. {run.Describe()}");
      }
    Assert.True(baskets > 40 && mirrors > 100 && hung > 400, $"{baskets} baskets, {mirrors} mirrors, {hung} hung things.");
  }

  [Theory]
  [InlineData("modern")]
  [InlineData("soviet")]
  [InlineData("old")]
  public void NothingIsWhereOneSitsOrWashes(string era)
  {
    var (people, hung, overToilet) = (0, 0, 0);
    foreach (var (builder, size) in new (RoomBuilder, LilPoint)[]
      { (new ToiletBuilder(RoomTuning.Default), new(1, 2, 3)), (new ToiletBuilder(RoomTuning.Default), new(2, 2, 3)), (Bathroom, new(2, 2, 3)), (Bathroom, new(2, 3, 3)) })
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: A furnished room.
        var what = $"{builder.Name} {size}, {era}, seed {seed}";
        var run = RoomRun.Of(builder, size, seed, era).AssertSound(what);
        var props = run.Entities.Where(entity => entity.Kind == EnEntityKind.Prop).ToList();

        // Assert: Head and shoulders of who sits on the toilet or stands at the sink are free. A high cistern hangs behind, in its own box.
        foreach (var fixture in run.With("t.toilet").Concat(run.With("t.sink")))
        {
          var isToilet = run.AssetOf(fixture)!.Tags.Contains("t.toilet");
          var box = run.Map.EntityTypes[fixture.Type].Box;
          var back = isToilet ? box.Min.Y + 0.2f : box.Max.Y;
          var (a, b) = (new Vector3(-0.17f, back, 1f), new Vector3(0.17f, isToilet ? box.Max.Y : back + 0.35f, 1.75f));
          (a, b) = (Vector3.Transform(a, fixture.Rotation), Vector3.Transform(b, fixture.Rotation));
          var drawn = DrawnBoxOf(run, fixture).Min
            - EntityFootprint.WorldBox(fixture, run.Map.EntityTypes[fixture.Type]).Min + fixture.Position;
          people++;
          foreach (var other in props.Where(other => other.Id != fixture.Id))
          {
            foreach (var (min, max) in SolidBoxesOf(run, other))
              Assert.False(Overlaps(min, max, Vector3.Min(a, b) + drawn, Vector3.Max(a, b) + drawn), $"{what}: {run.KeyOf(other)} before {run.KeyOf(fixture)}.");
          }
        }

        // Assert: Nothing needed is missing for it.
        Assert.True(run.World.Stats.FixturesLeftOut == 0, $"{what}: {run.World.Stats.FixturesLeftOut} left out.");
        Assert.True(run.With("t.mirror").Count >= run.With("t.sink").Count, $"{what}: a sink without a mirror.");
        var pieces = run.With("t.wallcabinet").Concat(run.With("t.wallshelf")).ToList();
        hung += pieces.Count;
        overToilet += pieces.Count(piece => piece.Rotation == run.With("t.toilet")[0].Rotation);
      }

    // Assert: Things still hang there, also on the wall behind the toilet.
    Assert.True(people > 4 * Seeds && hung > Seeds && overToilet > Seeds / 4, $"{people} fixtures, {hung} hung things, {overToilet} behind the toilet.");
  }

  /// <summary>Home with a much more frequent subtheme that likes luxury by a factor.</summary>
  private static ThmCatalog WithLuxury(float factor)
  {
    var home = HomeCatalog.Shared;
    var theme = home.Themes[HomeCatalog.ThemeKey];
    var subtheme = new ThmSubtheme { Weight = 100_000f, Context = new ThmContext { Prefer = new Dictionary<string, float> { ["c.luxury"] = factor } } };
    var subthemes = new Dictionary<string, ThmSubtheme>(theme.Subthemes) { ["villa"] = subtheme };
    return ThmCatalog.Create(home.Assets, home.Degeneration, [theme with { Subthemes = subthemes }]);
  }

  /// <summary>
  /// The parts of an entity that are really there, as they are drawn: the box behind a modern toilet reaches higher than its bowl, for example. Its whole
  /// box when the catalog doesn't tell.
  /// </summary>
  private static IEnumerable<(Vector3 Min, Vector3 Max)> SolidBoxesOf(RoomRun run, LilEntity entity)
  {
    var type = run.Map.EntityTypes[entity.Type];
    var (drawnMin, drawnMax) = DrawnBoxOf(run, entity);
    var solid = type.MapCollisions.Where(collision => !collision.Clear).ToList();
    if (solid.Count == 0) return [(drawnMin, drawnMax)];
    var place = drawnMin - EntityFootprint.WorldBox(entity, type).Min + entity.Position;
    return solid.Select(box =>
    {
      var (a, b) = (Vector3.Transform(box.Min, entity.Rotation), Vector3.Transform(box.Max, entity.Rotation));
      return (Vector3.Min(a, b) + place, Vector3.Max(a, b) + place);
    });
  }

  /// <summary>Whether two boxes share space.</summary>
  private static bool Overlaps(Vector3 min, Vector3 max, Vector3 otherMin, Vector3 otherMax)
  {
    var overlap = Vector3.Min(max, otherMax) - Vector3.Max(min, otherMin);
    return overlap.X > 0.002f && overlap.Y > 0.002f && overlap.Z > 0.002f;
  }

  [Fact]
  public void Bathroom_SometimesHasARadiator_OnlyInAModernLook()
  {
    const int rooms = 150;
    int Count(RoomBuilder builder, string era, ChanceRange chance)
    {
      var count = 0;
      for (var seed = 0; seed < rooms; seed++)
      {
        var run = RoomRun.Of(builder is ToiletBuilder ? builder : new BathroomBuilder(RoomTuning.Default with { BathRadiatorChance = chance }),
          new(3, 3, 3), seed, era).AssertSound($"{era}, seed {seed}");
        var radiators = run.With(Radiators.BathRadiator);
        count += radiators.Count;

        // Assert: Nothing stands or hangs right in front of one, and without one there is a towel rail.
        Assert.True(builder is ToiletBuilder || radiators.Count == 1 || run.With(Radiators.TowelRail).Count == 1, $"{era}, seed {seed}: not heated.");
        foreach (var radiator in radiators)
        {
          var (min, max) = DrawnBoxOf(run, radiator);
          var front = Vector3.Transform(new Vector3(0, 0.21f, 0), radiator.Rotation);
          (min, max) = (Vector3.Min(min, min + front), Vector3.Max(max, max + front));
          foreach (var other in run.Entities.Where(entity => entity.Kind == EnEntityKind.Prop && entity.Id != radiator.Id))
          {
            var (otherMin, otherMax) = DrawnBoxOf(run, other);
            Assert.False(Overlaps(min, max, otherMin, otherMax), $"{era}, seed {seed}: {run.KeyOf(other)} before the radiator.");
          }
        }
      }
      return count;
    }

    // Act: Bathrooms of each era, those that always want a radiator, and toilets.
    var (modern, always) = (Count(Bathroom, "modern", RoomTuning.Default.BathRadiatorChance), Count(Bathroom, "modern", ChanceRange.Always(1f)));
    var others = new[] { "soviet", "old" }.Sum(era => Count(Bathroom, era, ChanceRange.Always(1f)))
      + Count(new ToiletBuilder(RoomTuning.Default), "modern", ChanceRange.Always(1f));

    // Assert: Some modern ones have it, and nearly always there is a wall for one. Others never do.
    Assert.True(modern is > rooms / 5 and < rooms * 2 / 3, $"Modern: {modern} of {rooms}.");
    Assert.True(always > rooms * 8 / 10, $"Fits: {always} of {rooms}.");
    Assert.Equal(0, others);
  }

  [Fact]
  public void Bathroom_WithARadiator_SeldomHasATowelRailToo()
  {
    // Act: Modern bathrooms that want a radiator.
    var builder = new BathroomBuilder(RoomTuning.Default with { BathRadiatorChance = ChanceRange.Always(1f) });
    var runs = Enumerable.Range(0, 200).Select(seed => RoomRun.Of(builder, new(3, 3, 3), seed, "modern").AssertSound($"Seed {seed}"))
      .Where(run => run.With(Radiators.BathRadiator).Count == 1).ToList();
    var both = runs.Count(run => run.With(Radiators.TowelRail).Count == 1);

    // Assert: Some have both, most don't.
    Assert.True(runs.Count > 150 && both > runs.Count / 10 && both < runs.Count / 2, $"{both} of {runs.Count} have both.");
  }

  [Fact]
  public void Bathroom_RarelyHasALargeMirror_OftenWhereLuxuryIsLiked()
  {
    const int rooms = 200;
    int Count(ThmCatalog? catalog, RoomTuning? tuning = null) => Enumerable.Range(0, rooms).Sum(seed =>
      RoomRun.Of(new BathroomBuilder(tuning ?? RoomTuning.Default), new(4, 4, 3), seed, catalog: catalog, tags: [BathroomBuilder.GrandTag])
        .AssertSound($"Seed {seed}").With("t.mirror.large").Count);

    // Act: Spacious bathrooms of a block, of a subtheme without preferences, and of one that likes luxury as much as a mansion.
    var (block, neutral, luxury) = (Count(null), Count(WithLuxury(1)), Count(WithLuxury(4)));
    var fits = Count(null, RoomTuning.Default with { LargeMirrorChance = ChanceRange.Always(100f), MostLargeMirrorChance = 1f });

    // Assert: The chances grow with the liking; there is nearly always a wall for one.
    Assert.True(fits > rooms * 95 / 100, $"Fits: {fits} of {rooms}.");
    Assert.True(block is > 0 and < rooms * 28 / 100, $"Block: {block} of {rooms}.");
    Assert.True(neutral is > rooms * 40 / 100 and < rooms * 75 / 100, $"Neutral: {neutral} of {rooms}.");
    Assert.True(luxury is > rooms * 65 / 100 and < rooms * 95 / 100 && luxury > neutral, $"Luxury: {luxury} of {rooms}.");
  }

  [Theory]
  [InlineData("modern", 45)] // sometimes the mirror is in the way
  [InlineData("soviet", 20)] // a high cistern takes the wall over the toilet
  [InlineData("old", 5)]
  public void Toilet_OfTheUsualSize_HasRoomForACabinetOrShelf_OnlyOverTheToilet(string era, int leastPercent)
  {
    const int rooms = 300;
    var builder = new ToiletBuilder(RoomTuning.Default with { ToiletExtraChance = ChanceRange.Always(1f) });
    var (any, shelves, overToilet) = (0, 0, 0);
    for (var seed = 0; seed < rooms; seed++)
    {
      // Act: A toilet that always wants one of the two.
      var run = RoomRun.Of(builder, new(1, 2, 3), seed, era).AssertSound($"{era}, seed {seed}");
      var pieces = run.With("t.wallcabinet").Concat(run.With("t.wallshelf")).ToList();

      // Assert: One at most, and never where one walks in.
      Assert.True(pieces.Count <= 1, $"{era}, seed {seed}: {run.Describe()}");
      foreach (var piece in pieces)
      {
        Assert.DoesNotContain(piece.Anchor with { Z = 0 }, run.DoorCells);
        any++;
        shelves += run.With("t.wallshelf").Count;
        if (piece.Rotation == run.With("t.toilet")[0].Rotation) overToilet++;
      }
    }

    // Assert: Some have one, not only cabinets, and never on a side wall, where one sits or washes.
    Assert.True(any * 100 >= rooms * leastPercent, $"{era}: {any} of {rooms}.");
    Assert.True(shelves > any / 10 && shelves < any * 9 / 10, $"{era}: {shelves} shelves of {any}.");
    Assert.True(overToilet == any, $"{era}: {overToilet} of {any} over the toilet.");
  }

  [Fact]
  public void Toilet_MayHaveALargeMirror()
  {
    // Act: Toilets with room for one, whose tuning always wants it.
    const int rooms = 200;
    var builder = new ToiletBuilder(RoomTuning.Default with { LargeMirrorChance = ChanceRange.Always(100f), MostLargeMirrorChance = 1f });
    var count = Enumerable.Range(0, rooms).Sum(seed => RoomRun.Of(builder, new(2, 2, 3), seed).AssertSound($"Seed {seed}").With("t.mirror.large").Count);

    // Assert: Most have it.
    Assert.True(count > rooms * 8 / 10, $"{count} of {rooms}.");
  }

  [Fact]
  public void Rooms_SometimesHaveMats()
  {
    const int rooms = 200;
    int Count(RoomBuilder builder, LilPoint size, string role) =>
      Enumerable.Range(0, rooms).Count(seed => RoomRun.Of(builder, size, seed).AssertSound($"{size}, seed {seed}").With(role).Count > 0);
    var toilet = new ToiletBuilder(RoomTuning.Default);

    // Act/Assert: Either kind in some bathrooms, the one for the toilet also in some toilets; never a bath mat without a bath.
    foreach (var (builder, size) in new (RoomBuilder, LilPoint)[] { (Bathroom, new(2, 2, 3)), (Bathroom, new(2, 3, 3)), (toilet, new(1, 2, 3)) })
    {
      var count = Count(builder, size, "t.mat.toilet");
      Assert.True(count is > rooms / 5 and < rooms / 2, $"{builder.Name} {size}: {count} of {rooms} have a mat at the toilet.");
    }
    var atBath = Count(Bathroom, new(2, 3, 3), "t.mat.bath");
    Assert.True(atBath is > rooms / 5 and < rooms / 2, $"{atBath} of {rooms} have a mat at the bath.");
    Assert.Equal(0, Count(toilet, new(2, 2, 3), "t.mat.bath"));
  }

  [Fact]
  public void Bidets_HaveMats_AsOftenAsTheTuningSays()
  {
    // Arrange: Large bathrooms of a rich home that always want a bidet, and never a mat, one as often as usual, or always.
    const int rooms = 200;
    (int Bidets, int Mats) Count(ChanceRange mats)
    {
      var builder = new BathroomBuilder(RoomTuning.Default with { BidetChance = ChanceRange.Always(1f), MatChance = mats });
      var (bidets, atBidets) = (0, 0);
      for (var seed = 0; seed < rooms; seed++)
      {
        // Act: The mat of the bidet is the one whose middle is under its front edge.
        var run = RoomRun.Of(builder, new(4, 4, 3), seed, "modern", [BathroomBuilder.GrandTag], wealth: "rich").AssertSound($"Seed {seed}");
        if (run.With(BathroomFixtures.Bidet) is not [var bidet]) continue;
        bidets++;
        var front = bidet.Position + Vector3.Transform(new(0, run.Map.EntityTypes[bidet.Type].Box.Max.Y, 0), bidet.Rotation);
        if (run.With(BathroomMats.ToiletMat).Any(mat => Vector3.Distance(mat.Position, front) < 0.1f)) atBidets++;
      }
      return (bidets, atBidets);
    }
    var (never, usual, always) = (Count(ChanceRange.Always(0f)), Count(RoomTuning.Default.MatChance), Count(ChanceRange.Always(1f)));

    // Assert: The share is the chance, out of the bidets with room for one.
    Assert.Equal(0, never.Mats);
    Assert.True(always.Mats > always.Bidets * 4 / 5, $"{always}");
    var expected = (float)always.Mats / always.Bidets * RoomTuning.Default.MatChance.At(1f);
    Assert.True(MathF.Abs((float)usual.Mats / usual.Bidets - expected) < 0.15f, $"{usual} instead of a share of {expected:P0}.");
  }

  [Fact]
  public void Bathroom_RarelyHasAWindow_ToiletNever()
  {
    const int rooms = 1500;
    int CountWindows(RoomBuilder builder) => Enumerable.Range(0, rooms).Count(seed =>
      RoomRun.Of(builder, new(2, 3, 3), seed, steps: 1).Map.Openings.Any(opening => opening.Kind == EnOpeningKind.Window));

    // Act/Assert: About as many as the chance says.
    var share = CountWindows(Bathroom) / (float)rooms;
    Assert.True(MathF.Abs(share - RoomTuning.Default.BathroomWindowChance) < 0.05f, $"{share:P0} of the bathrooms have a window.");
    Assert.Equal(0, CountWindows(new ToiletBuilder(RoomTuning.Default)));
  }

  [Fact]
  public void Bathroom_WithAWindow_HasAllItNeeds()
  {
    // Arrange: Bathrooms that always get one.
    var builder = new BathroomBuilder(RoomTuning.Default with { BathroomWindowChance = 1f });
    foreach (var size in new LilPoint[] { new(2, 2, 3), new(2, 3, 3), new(3, 4, 3) })
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: Build it.
        var what = $"{size}, seed {seed}";
        var run = RoomRun.Of(builder, size, seed).AssertSound(what);

        // Assert: One window under the ceiling, a full set of fixtures, and nothing in the way of the mirror.
        var window = Assert.Single(run.Map.Openings, opening => opening.Kind == EnOpeningKind.Window);
        Assert.Equal("home.window.high", run.Map.Strings[window.Asset]);
        Assert.True(run.World.Stats.FixturesLeftOut == 0, $"{what}: {run.World.Stats.FixturesLeftOut} left out.");
        Assert.True(run.With("t.mirror").Count == 1, $"{what}: {run.Describe()}");

        // Assert: Bath or shower in a corner, also under the window: it ends below the frame.
        var bath = Assert.Single(run.With("t.tub").Concat(run.With("t.shower")));
        var (min, max) = EntityFootprint.WorldBox(bath, run.Map.EntityTypes[bath.Type]);
        Assert.True((min.X < WallReach || max.X > size.X - WallReach) && (min.Y < WallReach || max.Y > size.Y - WallReach), $"{what}: {min}..{max}.");
      }
  }

  [Theory]
  [InlineData("modern")]
  [InlineData("old")]
  [InlineData("soviet")]
  public void Bathroom_Large_MayHaveOneBidet_OfTheKindOfItsToilet(string era)
  {
    var builder = new BathroomBuilder(RoomTuning.Default with { BidetChance = ChanceRange.Always(1f) });
    LilPoint[] sizes = [new(4, 4, 3), new(5, 4, 3), new(6, 6, 3)];
    var (rooms, bidets, beside) = (0, 0, 0);
    foreach (var size in sizes)
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: A large bathroom of a rich home that always wants a bidet.
        var what = $"{era}, {size}, seed {seed}";
        var run = RoomRun.Of(builder, size, seed, era, [BathroomBuilder.GrandTag], wealth: "rich").AssertSound(what);
        var found = run.With(BathroomFixtures.Bidet);
        var toilets = run.With(BathroomFixtures.Toilet);
        rooms++;

        // Assert: Never more than one, also with several toilets; it matches a toilet, and everything needed is still there.
        Assert.True(found.Count <= 1, $"{what}: {found.Count} bidets.");
        Assert.True(run.World.Stats.FixturesLeftOut == 0, $"{what}: {run.World.Stats.FixturesLeftOut} left out.");
        if (found.Count == 0) continue;
        bidets++;
        Assert.Contains(toilets, toilet => IsHung(run, toilet, BathroomFixtures.HungToilet) == IsHung(run, found[0], BathroomFixtures.HungBidet));
        if (toilets.Any(toilet => toilet.Rotation == found[0].Rotation && Vector3.Distance(toilet.Position, found[0].Position) < 1f)) beside++;
      }

    // Assert: Mostly there is room for one, and mostly beside the toilet.
    Assert.True(bidets > rooms / 2, $"{era}: {bidets} bidets in {rooms} rooms.");
    Assert.True(beside > bidets / 2, $"{era}: {beside} of {bidets} beside the toilet.");

    static bool IsHung(RoomRun run, LilEntity entity, string tag) => run.AssetOf(entity)!.Tags.Contains(tag);
  }

  [Fact]
  public void Bidets_AreNotInUsualBathrooms_Toilets_OrHomesThatAreNotRich()
  {
    var always = RoomTuning.Default with { BidetChance = ChanceRange.Always(1f) };
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A bathroom of the usual size as it is, a large separate toilet, and large bathrooms of other homes that always want one.
      var usual = RoomRun.Of(Bathroom, seed: seed, era: "modern", wealth: "rich");
      var toilet = RoomRun.Of(new ToiletBuilder(always), new(4, 4, 3), seed, "modern", wealth: "rich");
      var others = new[] { "poor", "middle" }.Select(wealth => RoomRun.Of(new BathroomBuilder(always), new(4, 4, 3), seed, "modern", [BathroomBuilder.GrandTag], wealth: wealth));

      // Assert: None has a bidet.
      Assert.All(others.Append(usual).Append(toilet), run => Assert.Empty(run.AssertSound($"Seed {seed}").With(BathroomFixtures.Bidet)));
    }
  }

  [Fact]
  public void Bathroom_HasABidet_AsOftenAsTheTuningSays()
  {
    const int rooms = 200;
    int Count(RoomTuning tuning) => Enumerable.Range(0, rooms).Sum(seed =>
      RoomRun.Of(new BathroomBuilder(tuning), new(4, 4, 3), seed, "modern", [BathroomBuilder.GrandTag], wealth: "rich").With(BathroomFixtures.Bidet).Count);

    // Act: Spacious bathrooms of a rich home, that never want one, want one as often as usual, and always.
    var (never, usual, always) = (Count(RoomTuning.Default with { BidetChance = ChanceRange.Always(0f) }), Count(RoomTuning.Default),
      Count(RoomTuning.Default with { BidetChance = ChanceRange.Always(1f) }));

    // Assert: The share is the chance, out of the rooms with a place for one.
    var expected = always * RoomTuning.Default.BidetChance.At(1f);
    Assert.Equal(0, never);
    Assert.True(always > rooms / 2, $"Only {always} of {rooms} have a place for one.");
    Assert.True(MathF.Abs(usual - expected) < rooms * 0.12f, $"{usual} instead of about {expected} of {rooms}.");
  }

  [Fact]
  public void Builders_WithoutTuning_Throw() => Assert.Throws<ArgumentNullException>(() => new BathroomBuilder(null!)); // Act/Assert
}
