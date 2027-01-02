using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;
using LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Tests <see cref="SinkThings"/>.</summary>
public sealed class SinkThingsTests
{
  /// <summary>Seeds of tests that look at each room.</summary>
  private const int Seeds = 60;

  /// <summary>Rooms of tests that count how often something happens.</summary>
  private const int ManyRooms = 400;

  /// <summary>Slack when comparing positions, meters.</summary>
  private const float Tolerance = 0.002f;

  /// <summary>Roles of everything that is put at sinks.</summary>
  private static readonly string[] Roles = [SinkThings.Soap, SinkThings.Cup, SinkThings.Detergent, SinkThings.ShavingFoam];

  /// <summary>Tuning that wants everything at sinks, and nothing in showers.</summary>
  private static readonly RoomTuning Always = RoomTuning.Default with { SoapChance = 1f, ShowerSoapChance = 0f, ShampooChance = 0f, CupChance = 1f, DetergentChance = 1f, ShavingFoamChance = 1f };

  /// <summary>Build a bathroom, or a separate toilet; the result must be sound.</summary>
  private static RoomRun Build(RoomTuning tuning, long seed, string era, bool isToilet = false, string[]? tags = null) =>
    RoomRun.Of(isToilet ? new ToiletBuilder(tuning) : new BathroomBuilder(tuning), isToilet ? null : new LilPoint(3, 3, 3), seed, era, tags)
      .AssertSound($"{era}, {(isToilet ? "toilet" : "bathroom")}, seed {seed}");

  /// <summary>Where a thing stands in the frame of its sink.</summary>
  private static Vector3 Local(LilEntity sink, LilEntity thing) => Vector3.Transform(thing.Position - sink.Position, Quaternion.Inverse(sink.Rotation));

  /// <summary>Assert that a count is as likely as a chance says, whatever the seeds.</summary>
  private static void AssertOften(int count, int all, float chance, string what)
  {
    var slack = 5 * MathF.Sqrt(all * chance * (1 - chance));
    Assert.True(all > 0 && MathF.Abs(count - all * chance) <= slack, $"{what}: {count} of {all}, expected {chance:P0}.");
  }

  [Theory]
  [InlineData("modern", false)]
  [InlineData("modern", true)]
  [InlineData("soviet", false)]
  [InlineData("soviet", true)]
  [InlineData("old", false)]
  [InlineData("old", true)]
  public void Place_StandsThingsWhereTheyBelong(string era, bool isToilet)
  {
    var (sinks, cabinets, roomySinks, roomyCans) = (0, 0, 0, 0);
    var counts = Roles.ToDictionary(role => role, _ => 0);
    var sides = Roles.ToDictionary(role => role, _ => new HashSet<bool>());
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A room whose tuning wants everything.
      var what = $"{era}, toilet {isToilet}, seed {seed}";
      var run = Build(Always, seed, era, isToilet);

      foreach (var sink in run.With(BathroomFixtures.Sink))
      {
        sinks++;
        var surfaces = run.Map.EntityTypes[sink.Type].Surfaces;
        if (surfaces.Any(surface => !surface.IsOpenAbove)) cabinets++;
        var things = Roles.SelectMany(role => run.With(role).Where(thing => thing.Support == sink.Id).Select(thing => (Role: role, Entity: thing))).ToList();
        if (run.KeyOf(sink) != "home.bath.handbasin") // soap and a cup can fill that one
        {
          roomySinks++;
          roomyCans += things.Count(thing => thing.Role == SinkThings.ShavingFoam);
        }
        foreach (var (role, thing) in things)
        {
          // Assert: All of it is on one surface: in the cabinet only what belongs there, everything else on top.
          var (place, box) = (Local(sink, thing), run.Map.EntityTypes[thing.Type].Box);
          var (min, max) = (place + box.Min, place + box.Max);
          Assert.Contains(surfaces, surface => surface.IsOpenAbove == (role != SinkThings.Detergent) && MathF.Abs(min.Z - surface.Min.Z) < Tolerance
            && (surface.IsOpenAbove || max.Z <= surface.Max.Z) && min.X >= surface.Min.X - Tolerance && max.X <= surface.Max.X + Tolerance
            && min.Y >= surface.Min.Y - Tolerance && max.Y <= surface.Max.Y + Tolerance);
          counts[role]++;
          sides[role].Add(place.X > 0);

          // Assert: It doesn't reach into another thing.
          foreach (var (_, other) in things.Where(other => other.Entity != thing))
            Assert.False(StackingRules.BoxesOverlap(thing, run.Map.EntityTypes[thing.Type], other, run.Map.EntityTypes[other.Type]), $"{what}: {run.Describe()}");
        }

        // Assert: Never two of a kind, and a bar and a bottle are the same kind.
        Assert.All(Roles, role => Assert.True(things.Count(thing => thing.Role == role) <= 1, $"{what}: {role} twice."));
      }

      // Assert: Nothing of it stands anywhere else.
      Assert.All(Roles.SelectMany(run.With), thing => Assert.Contains(run.With(BathroomFixtures.Sink), sink => sink.Id == thing.Support));
    }

    // Assert: Every sink can hold what belongs there, and things stand on both sides.
    Assert.True(sinks > Seeds / 2, $"Only {sinks} sinks.");
    Assert.True(counts[SinkThings.Soap] >= sinks * 0.95f, $"{counts[SinkThings.Soap]} soaps at {sinks} sinks.");
    Assert.Equal(2, sides[SinkThings.Soap].Count);
    if (isToilet)
      Assert.Equal(0, counts[SinkThings.Cup]);
    else
    {
      Assert.True(counts[SinkThings.Cup] >= sinks * 0.95f, $"{counts[SinkThings.Cup]} cups at {sinks} sinks.");
      Assert.Equal(2, sides[SinkThings.Cup].Count);
    }
    if (isToilet || era != "modern")
      Assert.Equal(0, counts[SinkThings.ShavingFoam]);
    else
    {
      Assert.True(roomySinks > 0 && roomyCans >= roomySinks * 0.95f, $"{roomyCans} cans at {roomySinks} sinks.");
      Assert.Equal(2, sides[SinkThings.ShavingFoam].Count);
    }
    Assert.Equal(cabinets, counts[SinkThings.Detergent]);
    Assert.Equal(cabinets > 0, era == "modern" && !isToilet);
    if (cabinets > 0) Assert.Equal(2, sides[SinkThings.Detergent].Count);
  }

  [Fact]
  public void Place_ByDefault_PutsThemAsOftenAsTheChancesSay()
  {
    // Act: Modern bathrooms with the usual tuning.
    var tuning = RoomTuning.Default with { ShowerSoapChance = 0f, ShampooChance = 0f };
    var (sinks, soaps, cups, cabinets, detergents, cans) = (0, 0, 0, 0, 0, 0);
    for (var seed = 0; seed < ManyRooms; seed++)
    {
      var run = RoomRun.Of(new BathroomBuilder(tuning), new LilPoint(3, 3, 3), seed, "modern");
      var at = run.With(BathroomFixtures.Sink);
      sinks += at.Count;
      cabinets += at.Count(sink => run.Map.EntityTypes[sink.Type].Surfaces.Any(surface => !surface.IsOpenAbove));
      (soaps, cups, detergents) = (soaps + run.With(SinkThings.Soap).Count, cups + run.With(SinkThings.Cup).Count, detergents + run.With(SinkThings.Detergent).Count);
      cans += run.With(SinkThings.ShavingFoam).Count;
    }

    // Assert: The chances hold.
    AssertOften(soaps, sinks, tuning.SoapChance, "Soap");
    AssertOften(cups, sinks, tuning.CupChance, "Cups");
    AssertOften(detergents, cabinets, tuning.DetergentChance, "Detergent");
    AssertOften(cans, sinks, tuning.ShavingFoamChance, "Shaving foam");
  }

  [Theory]
  [InlineData("modern", 0.75f)]
  [InlineData("soviet", 0f)]
  [InlineData("old", 0f)]
  public void Place_TakesBottlesOnlyInModernHomes(string era, float chance)
  {
    // Act: Separate toilets that all want soap.
    var soaps = Enumerable.Range(0, ManyRooms).Select(seed => RoomRun.Of(new ToiletBuilder(Always), null, seed, era))
      .SelectMany(run => run.With(SinkThings.Soap).Select(run.KeyOf)).ToList();

    // Assert: Mostly bottles in modern homes, only bars in the others.
    AssertOften(soaps.Count(key => key == "home.bath.soap.bottle"), soaps.Count, chance, era);
    Assert.All(soaps, key => Assert.Contains(key, new[] { "home.bath.soap", "home.bath.soap.bottle" }));
  }

  [Fact]
  public void Place_WithoutChances_PutsNothing()
  {
    var never = RoomTuning.Default with { SoapChance = 0f, ShowerSoapChance = 0f, ShampooChance = 0f, CupChance = 0f, DetergentChance = 0f, ShavingFoamChance = 0f };
    for (var seed = 0; seed < Seeds; seed++)
      foreach (var isToilet in new[] { false, true })
      {
        // Act: A room whose tuning wants none of it.
        var run = Build(never, seed, "modern", isToilet);

        // Assert: There is none.
        Assert.All(Roles, role => Assert.Empty(run.With(role)));
      }
  }

  [Theory]
  [InlineData("old")]
  [InlineData("modern")]
  public void Place_InASharedBathroom_LeavesNothingOfAnyones(string era)
  {
    var soaps = 0;
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A bathroom of several homes that would like everything.
      var run = Build(Always, seed, era, tags: [BathroomBuilder.SharedTag]);

      // Assert: Nobody's cup or shaving foam.
      Assert.Empty(run.With(SinkThings.Cup));
      Assert.Empty(run.With(SinkThings.ShavingFoam));
      soaps += run.With(SinkThings.Soap).Count;
    }

    // Assert: But soap.
    Assert.True(soaps > Seeds / 2, $"Only {soaps}.");
  }

  [Fact]
  public void SoapAndCups_DrawTheirOwnColors()
  {
    // Act: Realized bathrooms with soap and a cup, and the colors of both.
    var colors = new Dictionary<string, HashSet<string>> { [SinkThings.Soap] = [], [SinkThings.Cup] = [] };
    for (var seed = 0; seed < Seeds; seed++)
    {
      var run = Build(Always, seed, "modern");
      var assets = run.World.Meta.Catalog!.Assets;
      foreach (var (role, seen) in colors)
        foreach (var thing in run.With(role))
        {
          var material = assets.Materials[run.AssetOf(thing)!.MaterialSlots.Single(slot => slot.Slot == "body").Material!];
          seen.Add(MaterialColorSets.ColorOf(assets, material, RealizerMaps.PieceOf(run.Map, EnPieceSource.Entity, thing.Id).SetSeed)!);
        }
    }

    // Assert: Several colors of each.
    Assert.All(colors, pair => Assert.True(pair.Value.Count >= 3, $"{pair.Key}: {string.Join(", ", pair.Value)}"));
  }

  [Fact]
  public void Bottles_DrawColorAndLabelIndependently()
  {
    // Act: Realized bathrooms with detergent and soap, and the color and label of each bottle.
    var looks = new Dictionary<string, HashSet<(string Color, ThmPixelRect Label)>> { [SinkThings.Soap] = [], [SinkThings.Detergent] = [] };
    for (var seed = 0; seed < Seeds; seed++)
    {
      var run = Build(Always, seed, "modern");
      var assets = run.World.Meta.Catalog!.Assets;
      foreach (var (role, seen) in looks)
        foreach (var thing in run.With(role))
        {
          var slots = run.AssetOf(thing)!.MaterialSlots.ToDictionary(slot => slot.Slot, slot => assets.Materials[slot.Material!]);
          if (!slots.TryGetValue("label", out var label)) continue; // a bar of soap
          var number = RealizerMaps.PieceOf(run.Map, EnPieceSource.Entity, thing.Id).SetSeed;
          seen.Add((MaterialColorSets.ColorOf(assets, slots["body"], number)!, MaterialTextureSets.TextureOf(assets, label, number)!.Value.Texture.Rect));
        }
    }

    // Assert: Several colors and labels of each, and more pairs than either, so that neither decides the other.
    Assert.All(looks, pair =>
    {
      var (colors, labels) = (pair.Value.Select(look => look.Color).Distinct().Count(), pair.Value.Select(look => look.Label).Distinct().Count());
      Assert.True(colors >= 3 && labels >= 3 && pair.Value.Count > Math.Max(colors, labels), $"{pair.Key}: {colors} colors, {labels} labels, {pair.Value.Count} pairs.");
    });
  }

  [Fact]
  public void InvalidInput_Throws()
  {
    // Act/Assert: A planner is needed.
    Assert.Throws<ArgumentNullException>(() => SinkThings.Place(null!, true));
  }
}
