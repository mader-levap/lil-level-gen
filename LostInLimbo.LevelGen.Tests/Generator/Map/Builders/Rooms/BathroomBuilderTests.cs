using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;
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
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Two bathrooms, one of them the room for the washing.
      var with = RoomRun.Of(Bathroom, new(3, 3, 3), seed, tags: [BathroomBuilder.WashingTag]).AssertSound($"Seed {seed}");
      var without = RoomRun.Of(Bathroom, new(3, 3, 3), seed);

      // Assert: One machine, only there, and nothing left out for it.
      Assert.Single(with.With("t.washingmachine"));
      Assert.Equal(0, with.World.Stats.FixturesLeftOut);
      Assert.Empty(without.With("t.washingmachine"));
    }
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
  public void Bathroom_HasATowelRail_AndSometimesMore()
  {
    var extras = new Dictionary<string, int> { ["t.laundrybasket"] = 0, ["t.wallcabinet"] = 0, ["t.wallshelf"] = 0 };
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A usual bathroom.
      var run = RoomRun.Of(Bathroom, new(3, 3, 3), seed);
      Assert.Single(run.With("t.towelrail"));
      foreach (var role in extras.Keys.ToList()) extras[role] += run.With(role).Count;
    }

    // Assert: What a bathroom can do without is there in some.
    Assert.All(extras, extra => Assert.True(extra.Value is > Seeds / 5 and < Seeds * 9 / 10, $"{extra.Key}: {extra.Value} of {Seeds}."));
  }

  [Fact]
  public void Bathroom_RarelyHasAWindow_ToiletNever()
  {
    const int rooms = 400;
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

  [Fact]
  public void Builders_WithoutTuning_Throw() => Assert.Throws<ArgumentNullException>(() => new BathroomBuilder(null!)); // Act/Assert
}
