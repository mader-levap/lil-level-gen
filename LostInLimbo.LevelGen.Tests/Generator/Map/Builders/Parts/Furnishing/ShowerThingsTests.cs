using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;
using LostInLimbo.LevelGen.Support.Catalogs;
using LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Tests <see cref="ShowerThings"/>, and the space that screens, curtains and cabins of Home leave for them.</summary>
public sealed class ShowerThingsTests
{
  /// <summary>Seeds of tests that look at each room.</summary>
  private const int Seeds = 60;

  /// <summary>Role of a screen or a curtain.</summary>
  private const string Enclosure = "t.shower.enclosure";

  /// <summary>Key of the shower cabin that stands free.</summary>
  private const string Cabin = "home.bath.shower.cabin";

  /// <summary>Key of the soap bottle.</summary>
  private const string SoapBottle = "home.bath.soap.bottle";

  /// <summary>Key of the bottle of shower gel.</summary>
  private const string GelBottle = "home.bath.showergel";

  /// <summary>Key of the bottle of shampoo.</summary>
  private const string ShampooBottle = "home.bath.shampoo";

  /// <summary>Tuning that wants soap or gel, and shampoo, in every shower, and none at sinks.</summary>
  private static readonly RoomTuning Always = RoomTuning.Default with { SoapChance = 0f, ShowerSoapChance = 1f, ShampooChance = 1f };

  /// <summary>Build a bathroom; the result must be sound.</summary>
  private static RoomRun Build(RoomTuning tuning, long seed, string era = "modern", string[]? tags = null, ThmCatalog? catalog = null) =>
    RoomRun.Of(new BathroomBuilder(tuning), new LilPoint(4, 4, 3), seed, era, tags, catalog: catalog).AssertSound($"{era}, seed {seed}");

  /// <summary>Side of a tray whose rim something stands on, by its place in the frame of the tray.</summary>
  private static EnThmSides SideOf(Vector3 place) => MathF.Abs(place.X) > MathF.Abs(place.Y)
    ? place.X < 0 ? EnThmSides.XMinus : EnThmSides.XPlus
    : place.Y < 0 ? EnThmSides.YMinus : EnThmSides.YPlus;

  /// <summary>Everything that <see cref="ShowerThings"/> may put into a shower; the tuning wants none of it elsewhere.</summary>
  private static List<LilEntity> Things(RoomRun run) => [.. run.With(ShowerThings.Gel), .. run.With(SinkThings.Soap), .. run.With(ShowerThings.Shampoo)];

  /// <summary>The shower cabins of a room, whatever their walls.</summary>
  private static List<LilEntity> Cabins(RoomRun run) => [.. run.With(ShowerSet.Shower).Where(shower => !run.AssetOf(shower)!.Tags.Contains(ShowerThings.Tray))];

  /// <summary>Where something stands on its tray, in the frame of the tray.</summary>
  private static Vector3 PlaceOn(LilEntity tray, LilEntity thing) => Vector3.Transform(thing.Position - tray.Position, Quaternion.Inverse(tray.Rotation));

  /// <summary>Way from a side of a tray to its middle, in the frame of the tray.</summary>
  private static Vector3 WayIn(EnThmSides side) => side switch
  {
    EnThmSides.XMinus => Vector3.UnitX,
    EnThmSides.XPlus => -Vector3.UnitX,
    EnThmSides.YMinus => Vector3.UnitY,
    _ => -Vector3.UnitY,
  };

  /// <summary>Whether something stands in a shower without touching anything of it: the boxes of its enclosure, both without any turn.</summary>
  private static bool Fits(ThmAsset enclosure, LilLocalBox box, Vector3 place)
  {
    var (min, max) = (place + box.Min, place + box.Max);
    IReadOnlyList<LilMapCollision> taken = enclosure.MapCollisions.Count > 0 ? enclosure.MapCollisions : [new(enclosure.Box!.Min, enclosure.Box.Max)];
    return !taken.Any(other => MathF.Min(max.X, other.Max.X) - MathF.Max(min.X, other.Min.X) > 1e-4f
      && MathF.Min(max.Y, other.Max.Y) - MathF.Max(min.Y, other.Min.Y) > 1e-4f && MathF.Min(max.Z, other.Max.Z) - MathF.Max(min.Z, other.Min.Z) > 1e-4f);
  }

  [Theory]
  [InlineData("home.bath.shower.screen", SoapBottle)]
  [InlineData("home.bath.shower.curtain", SoapBottle)]
  [InlineData("home.bath.shower.screen", GelBottle)]
  [InlineData("home.bath.shower.curtain", GelBottle)]
  [InlineData("home.bath.shower.screen", ShampooBottle)]
  [InlineData("home.bath.shower.curtain", ShampooBottle)]
  public void Enclosures_LeaveTheRimFree_AtTheirWallsOnly(string key, string thing)
  {
    // Arrange: The enclosure with all its versions, the rim, and a bottle.
    var assets = HomeCatalog.Shared.Assets.Assets;
    var (tray, upright) = (assets["home.bath.shower.tray"], assets[thing].Box!);
    var versions = assets.Where(asset => asset.Key == key || asset.Value.VersionOf == key).ToList();
    Assert.Equal(8, versions.Count);

    foreach (var (name, version) in versions)
      foreach (var surface in tray.Surfaces)
      {
        // Arrange: The bottle faces the middle of the tray.
        var side = SideOf((surface.Min + surface.Max) / 2);
        var turn = (side & (EnThmSides.XMinus | EnThmSides.XPlus)) != 0 ? Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2) : Quaternion.Identity;
        var (min, max) = StackingRules.TurnedBounds(upright.Min, upright.Max, turn);
        var bottle = new LilLocalBox(min, max);

        // Act: Stand the bottle at many places along this side of the rim. The enclosure stands on the same height.
        var (from, to) = (surface.Min - bottle.Min, surface.Max - bottle.Max);
        var fitting = Enumerable.Range(0, 21).Count(step => Fits(version, bottle, Vector3.Lerp(from, to, step / 20f) with { Z = 0f }));

        // Assert: It fits nearly everywhere at a wall (not in a corner with glass or cloth), and nowhere else.
        Assert.True((version.NeedsWalls & side) != 0 ? fitting >= 15 : fitting == 0, $"{name}, {side}: fits at {fitting} of 21 places.");
      }
  }

  [Theory]
  [InlineData("modern")]
  [InlineData("old")]
  [InlineData("soviet")]
  public void Place_StandsThingsOnTheRimAtAWall(string era)
  {
    var isModern = era == "modern";
    var (trays, things, shampoos) = (0, 0, 0);
    var sides = new HashSet<EnThmSides>();
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A bathroom whose tuning wants something in the shower.
      var run = Build(Always, seed, era);

      // Assert: Modern homes have gel and shampoo, others soap only. All of it is in showers, never two of a kind in one.
      Assert.Empty(run.With(isModern ? SinkThings.Soap : ShowerThings.Gel));
      if (!isModern) Assert.Empty(run.With(ShowerThings.Shampoo));
      var standing = Things(run);
      Assert.Equal(standing.Count, standing.Select(thing => (thing.Support, run.KeyOf(thing))).Distinct().Count());
      var cabins = Cabins(run).Select(cabin => cabin.Id).ToHashSet();
      foreach (var thing in standing.Where(thing => !cabins.Contains(thing.Support)))
      {
        // Assert: It is at a wall that the enclosure is open at.
        var tray = Assert.Single(run.With(ShowerThings.Tray), tray => tray.Id == thing.Support);
        var place = PlaceOn(tray, thing);
        sides.Add(SideOf(place));
        if (run.With(Enclosure).SingleOrDefault(other => other.Support == tray.Id) is { } enclosure)
          Assert.NotEqual(EnThmSides.None, run.AssetOf(enclosure)!.NeedsWalls & SideOf(place));

        // Assert: Its front faces the middle of the tray. Only bars, which are too long for that, stand a quarter turn to it.
        var front = Vector3.Transform(Vector3.UnitY, Quaternion.Inverse(tray.Rotation) * thing.Rotation);
        var toMiddle = Vector3.Dot(front, WayIn(SideOf(place)));
        var isLong = run.AssetOf(thing)!.Box!.Max.Y - run.AssetOf(thing)!.Box!.Min.Y > 0.0625f;
        Assert.Equal(isLong ? 0f : 1f, toMiddle, 3);
      }

      // Act: Count the showers with a wall.
      foreach (var enclosure in run.With(Enclosure).Where(other => run.AssetOf(other)!.NeedsWalls != EnThmSides.None))
      {
        trays++;
        if (standing.Any(thing => thing.Support == enclosure.Support && !run.AssetOf(thing)!.Tags.Contains(ShowerThings.Shampoo))) things++;
        if (run.With(ShowerThings.Shampoo).Any(thing => thing.Support == enclosure.Support)) shampoos++;
      }
    }

    // Assert: There is room for both in all of these, but for a few unlucky tries.
    Assert.True(trays > 0 && things >= trays * 0.9f, $"{things} things on {trays} trays.");
    if (isModern) Assert.True(shampoos >= trays * 0.9f, $"{shampoos} bottles of shampoo on {trays} trays.");
    Assert.Contains(EnThmSides.YMinus, sides);
    Assert.True(sides.Count > 1, "Always at the wall behind.");
  }

  [Fact]
  public void Shelves_OfEachCabin_HoldBothBottles()
  {
    // Arrange: The cabin with all its versions, and both bottles.
    var assets = HomeCatalog.Shared.Assets.Assets;
    var (gel, shampoo) = (assets[GelBottle].Box!, assets[ShampooBottle].Box!);
    var versions = assets.Where(asset => asset.Key == Cabin || asset.Value.VersionOf == Cabin).ToList();
    Assert.Equal(8, versions.Count);

    foreach (var (name, version) in versions)
    {
      // Assert: Two shelves with the same size left and right, which are compartments.
      Assert.Equal(2, version.Surfaces.Count);
      Assert.Equal(version.Surfaces[0].Max.X, -version.Surfaces[1].Min.X, 4);
      foreach (var shelf in version.Surfaces)
      {
        // Assert: The bottles fit side by side, and below the upper end.
        var room = shelf.Max - shelf.Min;
        Assert.True(gel.Max.X - gel.Min.X + shampoo.Max.X - shampoo.Min.X < room.X, $"{name}: too narrow.");
        Assert.True(MathF.Max(gel.Max.Y - gel.Min.Y, shampoo.Max.Y - shampoo.Min.Y) < room.Y, $"{name}: not deep enough.");
        Assert.True(MathF.Max(gel.Max.Z - gel.Min.Z, shampoo.Max.Z - shampoo.Min.Z) < room.Z, $"{name}: too low.");
      }
    }
  }

  [Fact]
  public void Place_StandsBottlesOnTheShelvesOfCabins()
  {
    var (cabins, sides) = (0, new HashSet<int>());
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A modern bathroom whose tuning wants both bottles in every shower.
      var run = Build(Always, seed);
      foreach (var cabin in Cabins(run))
      {
        // Assert: One of each, and nothing else.
        var standing = run.Entities.Where(other => other.Support == cabin.Id && other.Kind == EnEntityKind.Prop).ToList();
        Assert.Equal([ShampooBottle, GelBottle], standing.Select(run.KeyOf).Order(StringComparer.Ordinal));
        foreach (var bottle in standing)
        {
          // Assert: It stands on a shelf, with its front toward the door.
          var (place, box) = (PlaceOn(cabin, bottle), run.AssetOf(bottle)!.Box!);
          Assert.Contains(run.AssetOf(cabin)!.Surfaces, shelf => MathF.Abs(place.Z + box.Min.Z - shelf.Min.Z) < 1e-3f
            && place.X + box.Min.X > shelf.Min.X - 1e-3f && place.X + box.Max.X < shelf.Max.X + 1e-3f
            && place.Y + box.Min.Y > shelf.Min.Y - 1e-3f && place.Y + box.Max.Y < shelf.Max.Y + 1e-3f);
          Assert.Equal(1f, Vector3.Dot(Vector3.Transform(Vector3.UnitY, Quaternion.Inverse(cabin.Rotation) * bottle.Rotation), Vector3.UnitY), 3);
          sides.Add(MathF.Sign(place.X));
        }
        cabins++;
      }
    }

    // Assert: There were cabins, and both of their shelves are used.
    Assert.True(cabins > 0, "No cabin was drawn.");
    Assert.Equal(2, sides.Count);
  }

  [Theory]
  [InlineData(ShowerThings.Gel)]
  [InlineData(ShowerThings.Shampoo)]
  [InlineData(SinkThings.ShavingFoam)]
  public void Bottles_DrawColorAndLabelIndependently(string role)
  {
    // Act: Realized bathrooms with such bottles, and the color and label of each bottle.
    var seen = new HashSet<(string Color, ThmPixelRect Label)>();
    for (var seed = 0; seed < Seeds; seed++)
    {
      var run = Build(Always with { ShavingFoamChance = 1f }, seed);
      var assets = run.World.Meta.Catalog!.Assets;
      foreach (var bottle in run.With(role))
      {
        var slots = run.AssetOf(bottle)!.MaterialSlots.ToDictionary(slot => slot.Slot, slot => assets.Materials[slot.Material!]);
        // A can has no label: its picture is printed on its body.
        var picture = slots.GetValueOrDefault("label", slots["body"]);
        var number = RealizerMaps.PieceOf(run.Map, EnPieceSource.Entity, bottle.Id).SetSeed;
        seen.Add((MaterialColorSets.ColorOf(assets, slots["body"], number)!, MaterialTextureSets.TextureOf(assets, picture, number)!.Value.Texture.Rect));
      }
    }

    // Assert: Several colors and labels, and more pairs than either, so that neither decides the other.
    var (colors, labels) = (seen.Select(look => look.Color).Distinct().Count(), seen.Select(look => look.Label).Distinct().Count());
    Assert.True(colors >= 3 && labels >= 3 && seen.Count > Math.Max(colors, labels), $"{colors} colors, {labels} labels, {seen.Count} pairs.");
  }

  [Fact]
  public void Place_AroundATrayThatIsClosedOnAllSides_PutsNothing()
  {
    // Arrange: No versions for walls, so every enclosure is the one that stands free.
    var catalog = ChangedHome.WithoutVersions(_ => true);
    var trays = 0;
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A bathroom whose tuning wants something in the shower.
      var run = Build(Always, seed, catalog: catalog);

      // Assert: There is no room for it.
      var closed = run.With(Enclosure).Select(enclosure => enclosure.Support).ToHashSet();
      Assert.DoesNotContain(Things(run), thing => closed.Contains(thing.Support));
      trays += closed.Count;
    }
    Assert.True(trays > 0, "No shower was drawn.");
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Place_WhenNobodyWantsIt_PutsNothing(bool isShared)
  {
    var trays = 0;
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A bathroom of several homes, or one whose tuning wants nothing there.
      var run = Build(isShared ? Always : Always with { ShowerSoapChance = 0f, ShampooChance = 0f }, seed, tags: isShared ? [BathroomBuilder.SharedTag] : null);

      // Assert: There is none.
      Assert.Empty(Things(run));
      trays += run.With(ShowerThings.Tray).Count;
    }
    Assert.True(trays > 0, "No shower was drawn.");
  }

  [Theory]
  [InlineData("modern")]
  [InlineData("old")]
  public void NothingElse_IsInAShower(string era)
  {
    var showers = 0;
    for (var seed = 0; seed < 2 * Seeds; seed++)
    {
      // Act: A bathroom that gets all it can.
      var run = Build(Always with { ExtraChance = new(1f, 1f), SecondPieceChance = new(1f, 1f) }, seed, era);

      foreach (var enclosure in run.With(Enclosure).Concat(Cabins(run)))
      {
        // Arrange: The space in it, a little smaller, so that things may touch its outside.
        var box = run.Map.EntityTypes[enclosure.Type].Box;
        var inside = OrientedBox.Of(enclosure, box.Min + new Vector3(0.01f), box.Max - new Vector3(0.01f));

        // Assert: Nothing reaches into it but soap, gel and shampoo.
        foreach (var other in run.Entities.Where(other => other.Kind != EnEntityKind.Reserve && other.Id != enclosure.Id && other.Id != enclosure.Support))
        {
          if (run.AssetOf(other) is not { } asset || asset.Tags.Contains(SinkThings.Soap) || asset.Tags.Contains(ShowerThings.Gel) || asset.Tags.Contains(ShowerThings.Shampoo)) continue;
          var drawn = run.Map.EntityTypes[other.Type].Box;
          Assert.False(StackingRules.BoxesOverlap(inside, OrientedBox.Of(other, drawn.Min, drawn.Max)), $"{era}, seed {seed}: {run.KeyOf(other)} is in {run.KeyOf(enclosure)}.");
        }
        showers++;
      }
    }
    Assert.True(showers > 0, "No shower was drawn.");
  }

  [Fact]
  public void InvalidInput_Throws()
  {
    // Act/Assert: A planner is needed.
    Assert.Throws<ArgumentNullException>(() => ShowerThings.Place(null!));
  }
}
