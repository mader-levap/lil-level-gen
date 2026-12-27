using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Tests <see cref="Radiators"/>.</summary>
public sealed class RadiatorsTests
{
  /// <summary>Seeds of tests that draw.</summary>
  private const int Seeds = 20;

  /// <summary>Build a room and let a test furnish it; the result must be sound.</summary>
  private static RoomRun Furnish(Action<PlacementPlanner> furnish, LilPoint size, long seed, EnWindowWish windows) =>
    RoomRun.Of(new PlannedRoomBuilder("bathroom", windows, furnish), size, seed).AssertSound($"{size}, seed {seed}");

  [Fact]
  public void Place_HangsOneUnderEachWindow_AllAlike()
  {
    var isRow = false;
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Heat a long room with windows.
      var run = Furnish(planner => Radiators.Place(planner), new(6, 6, 3), seed, EnWindowWish.Large);

      // Assert: One per window, in the middle under it; two openings of one bay are one window.
      var radiators = run.With(Radiators.Radiator);
      var openings = run.Map.Openings.Where(opening => opening.Kind == EnOpeningKind.Window).OrderBy(opening => opening.Rect.MinU).ToList();
      var windows = new List<(float From, float To)>();
      foreach (var opening in openings)
      {
        var (from, to) = (opening.Rect.MinU + opening.Inset.MinU, opening.Rect.MaxU - opening.Inset.MaxU);
        if (windows.Count > 0 && windows[^1].To == from) windows[^1] = (windows[^1].From, to);
        else windows.Add((from, to));
      }
      isRow |= windows.Count > 1 && windows.Count < openings.Count;
      Assert.Equal(windows.Count, radiators.Count);
      Assert.Single(radiators.Select(radiator => radiator.Type).Distinct());
      var rect = openings[0].Rect;
      foreach (var (from, to) in windows)
        Assert.True(radiators.Any(radiator => radiator.Position.Z < 1
          && MathF.Abs((rect.Axis == EnDimension.X ? radiator.Position.Y : radiator.Position.X) - (from + to) / 2) < 1e-3f
          && MathF.Abs((rect.Axis == EnDimension.X ? radiator.Position.X : radiator.Position.Y) - rect.Plane) < 1e-3f),
          $"Seed {seed}: none under {from} to {to}. {run.Describe()}");
    }
    Assert.True(isRow, "No room had several windows and a double one.");
  }

  [Fact]
  public void Place_WithoutAWindow_HangsOneAnywhere()
  {
    var walls = new HashSet<EnMount>();
    for (var seed = 0; seed < Seeds; seed++)
      walls.Add(Assert.Single(Furnish(planner => Radiators.Place(planner), new(3, 3, 3), seed, EnWindowWish.None).With(Radiators.Radiator)).Mount); // Act

    // Assert: On different walls.
    Assert.True(walls.Count > 2, string.Join(", ", walls));
  }

  [Fact]
  public void Place_WhereTheWallUnderAWindowIsTaken_HangsItElsewhere()
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Arrange: Mirrors hang low under the window.
      var run = Furnish(planner =>
      {
        var window = planner.Brief.Envelope.First(face => face.OpeningId > 0 && planner.Context.Map.Openings[face.OpeningId - 1].Kind == EnOpeningKind.Window);
        var spot = window.Face.GetCell(window.Inside) with { Z = 0 };
        var facade = planner.Brief.Facades[0].Rect;
        var wall = facade.Axis == EnDimension.X ? facade.Plane == 0 ? EnMount.XMinus : EnMount.XPlus : facade.Plane == 0 ? EnMount.YMinus : EnMount.YPlus;
        Assert.NotNull(planner.Hang("home.bath.mirror", wall, spot, (facade.Axis == EnDimension.X ? spot.Y : spot.X) + 0.5f, 0.55f));

        // Act: Heat the room.
        Radiators.Place(planner);
      }, new(2, 3, 3), seed, EnWindowWish.High);

      // Assert: Still heated, and the radiator isn't in front of the mirror (the map is sound).
      Assert.Single(run.With(Radiators.Radiator));
    }
  }

  [Fact]
  public void PlaceBathRadiator_HangsItLow_OnlyInAModernLook()
  {
    var walls = new HashSet<EnMount>();
    foreach (var era in new[] { "modern", "soviet", "old" })
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: Hang one in an empty room.
        var run = RoomRun.Of(new PlannedRoomBuilder("bathroom", EnWindowWish.None, planner => Radiators.PlaceBathRadiator(planner)), new(3, 3, 3), seed, era)
          .AssertSound($"{era}, seed {seed}");

        // Assert: One just above the floor, on different walls; none where the look has no such asset, and never an ordinary one.
        Assert.Empty(run.With(Radiators.Radiator));
        var radiators = run.With(Radiators.BathRadiator);
        Assert.True(radiators.Count == (era == "modern" ? 1 : 0), $"{era}, seed {seed}: {radiators.Count}.");
        foreach (var radiator in radiators)
        {
          walls.Add(radiator.Mount);
          Assert.Equal(0.25f, radiator.Position.Z + run.AssetOf(radiator)!.BoxMin!.Value.Z, 3);
        }
      }
    Assert.True(walls.Count > 2, string.Join(", ", walls));
  }

  [Fact]
  public void Place_InAModernLook_NeverTakesTheOneForBathrooms()
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Heat an ordinary room.
      var run = RoomRun.Of(new PlannedRoomBuilder("bathroom", EnWindowWish.None, planner => Radiators.Place(planner)), new(3, 3, 3), seed, "modern");

      // Assert: With an ordinary radiator.
      Assert.True(run.With(Radiators.Radiator).Count == 1 && run.With(Radiators.BathRadiator).Count == 0, $"Seed {seed}: {run.Describe()}");
    }
  }

  [Theory]
  [InlineData(Radiators.Radiator)]
  [InlineData(Radiators.TowelRail)]
  [InlineData(Radiators.BathRadiator)]
  public void NothingStandsAgainstARadiator(string role)
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      var refused = 0;
      var run = RoomRun.Of(new PlannedRoomBuilder("bathroom", EnWindowWish.None, planner =>
      {
        // Arrange: Every place of a shower cabin at the walls that the empty room takes, then the radiator.
        var cabin = LayoutItem.Of("home.bath.shower.cabin", planner.Context.Catalog.Assets.Assets["home.bath.shower.cabin"]);
        var places = new List<LayoutPlace>();
        new FixtureLayout(planner.Room, 1000, null, place =>
        {
          if (planner.Accepts(place)) places.Add(place);
          return false;
        }).Find([[cabin]]);
        Assert.NotEmpty(places);
        var id = role switch
        {
          Radiators.TowelRail => Radiators.PlaceTowelRail(planner),
          Radiators.BathRadiator => Radiators.PlaceBathRadiator(planner),
          _ => Radiators.Place(planner).Single(),
        };
        var radiator = planner.Context.Map.Entities[id!.Value - 1];

        // Act/Assert: Places whose back covers the radiator are refused, those at other walls aren't, and the floor before it stays free.
        foreach (var place in places)
        {
          var isAtItsWall = place.Wall == radiator.Mount && Along(place.Wall, place.Position) is var middle
            && MathF.Abs(middle - Along(place.Wall, radiator.Position)) < 0.45f;
          if (isAtItsWall) Assert.False(planner.Accepts(place), $"Seed {seed}: {place.Position} covers the radiator at {radiator.Position}.");
          if (isAtItsWall) refused++;
        }
        Assert.DoesNotContain(planner.Room.Floor, cell => planner.Editor.IsVolumeHeld(1, cell));
      }), new(3, 3, 3), seed, "modern").AssertSound($"Seed {seed}");
      Assert.True(refused > 0 || run.With(role).Any(), $"Seed {seed}: nothing was checked.");
    }

    static float Along(EnMount wall, Vector3 position) => WallFrame.Along(wall) == EnDimension.X ? position.X : position.Y;
  }

  [Fact]
  public void InvalidInput_Throws()
  {
    // Act/Assert: No planner.
    Assert.Throws<ArgumentNullException>(() => Radiators.Place(null!));
    Assert.Throws<ArgumentNullException>(() => Radiators.PlaceTowelRail(null!));
    Assert.Throws<ArgumentNullException>(() => Radiators.PlaceBathRadiator(null!));
  }
}
