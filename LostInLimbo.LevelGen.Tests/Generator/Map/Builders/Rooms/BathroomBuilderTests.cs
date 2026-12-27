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
  public void Builders_WithoutTuning_Throw() => Assert.Throws<ArgumentNullException>(() => new BathroomBuilder(null!)); // Act/Assert
}
