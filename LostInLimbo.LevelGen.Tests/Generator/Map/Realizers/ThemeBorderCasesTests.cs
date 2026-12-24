using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.RealizerMaps;
using Catalog = LostInLimbo.LevelGen.Tests.Helpers.TestCatalogs.Realizer;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>
/// Who dresses a wall, slab or railing between two kinds of places, and whose door stands in it: one case per everyday situation, from a
/// facade on a street to a bridge over a path.
/// </summary>
public sealed class ThemeBorderCasesTests
{
  #region Helpers

  /// <summary>Structural ranks of the other theme: weaker and stronger than <see cref="Catalog.Main"/>, whose rank is 10.</summary>
  private const int Weaker = 0, Stronger = 20;

  /// <summary>Railing finish of the other theme here, so the two can be told apart.</summary>
  private const string OtherRailing = Catalog.OtherMass;

  /// <summary>A catalog where both themes have their own doors, by wall role: those of <see cref="Catalog.Main"/> are Wide and Left.</summary>
  private static Catalog Create(EnEnclosure main, EnEnclosure other, int otherRank)
  {
    var catalog = new Catalog { MainEnclosure = main, OtherEnclosure = other, OtherRank = otherRank };
    catalog.Defaults = catalog.Defaults with { Openings = Doors(Catalog.WideDoor, Catalog.LeftDoor) };
    catalog.OtherDefaults = catalog.OtherDefaults with
    {
      Openings = Doors(Catalog.SecretDoor, Catalog.RightDoor),
      Finishes = new Dictionary<EnSurfaceRole, string>(catalog.OtherDefaults.Finishes) { [EnSurfaceRole.Railing] = OtherRailing },
    };
    return catalog;
  }

  /// <summary>Doors for walls inside and outside.</summary>
  private static Dictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>> Doors(string interior, string exterior) => new()
  {
    [EnOpeningKind.Doorway] = new Dictionary<EnBoundaryRole, string> { [EnBoundaryRole.InteriorWall] = interior, [EnBoundaryRole.ExteriorWall] = exterior },
  };

  /// <summary>Two places that meet at plane 0 of an axis.</summary>
  private static ThemePlan Meet(EnDimension axis, Catalog catalog, string? themeA, string? themeB) =>
    new ThemePlan(catalog.Create()).Split(axis, themeA, themeB);

  /// <summary>
  /// Assert what covers the face at the corner of plane 0: one piece with a panel key, or, with two keys, a half panel per side; and
  /// the materials seen on sides A and B.
  /// </summary>
  private static void AssertLook(ThemePlan plan, EnDimension axis, string[] keys, string materialA, string materialB)
  {
    var panels = plan.Panels(axis, 0, 0, 0);
    Assert.Equal(keys, panels.OrderBy(panel => System.Numerics.Vector3.Dot(FacingOf(panel), Unit(axis))).Select(plan.KeyOf));
    foreach (var (sign, material) in new[] { (-1, materialA), (1, materialB) })
    {
      var panel = panels.Length == 1 ? panels[0] : panels.Single(piece => System.Numerics.Vector3.Dot(FacingOf(piece), sign * Unit(axis)) > 0.5f);
      Assert.Equal(material, plan.MaterialToward(panel, sign * Unit(axis)));
    }
  }

  /// <summary>Put a door into the wall on plane Y = 0 and return the asset it is drawn with.</summary>
  private static string DoorOf(ThemePlan plan, EnFaceSide? dominant = null)
  {
    plan.Fill(EnDimension.Y, 0, 4, 0, 2, 3, plan.Wall, dominant: dominant);
    var door = plan.Open(new LilFaceRect(EnDimension.Y, 0, 4, 0, 2, 2), change: spec => spec with { Inset = new LilInset(0.6f, 0.1f, 0.6f, 0.1f) });
    plan.Realize();
    return plan.KeyOf(ModelOf(plan.Map, door));
  }

  #endregion

  #region Walls and railings

  /// <summary>What stands between two places side by side.</summary>
  public sealed class WallTests
  {
    [Theory]
    [InlineData(null)]
    [InlineData(EnEnclosure.Open)]
    [InlineData(EnEnclosure.Attached)]
    public void Facade_BelongsToTheRoom_WhateverIsOutside(EnEnclosure? outside)
    {
      // Arrange: A room on side B; on side A free void, or a street, balcony or garden of a stronger theme.
      var catalog = Create(EnEnclosure.Enclosed, outside ?? EnEnclosure.Open, Stronger);
      var plan = Meet(EnDimension.Y, catalog, outside is null ? null : Catalog.Other, Catalog.Main);
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall);

      // Act: Realize, with a front door.
      var door = DoorOf(plan);

      // Assert: One panel of the room's theme, and its door for outer walls.
      AssertLook(plan, EnDimension.Y, [Catalog.Wall], DebugKeys.Facade, DebugKeys.Wallpaper);
      Assert.Equal(Catalog.LeftDoor, door);
    }

    [Fact]
    public void GardenFence_OnAStreet_BelongsToTheGarden()
    {
      // Arrange: A garden on side A, a street of a stronger theme on side B.
      var plan = Meet(EnDimension.Y, Create(EnEnclosure.Attached, EnEnclosure.Open, Stronger), Catalog.Main, Catalog.Other);
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall);

      // Act/Assert: The garden dresses both sides, and has its gate.
      Assert.Equal(Catalog.LeftDoor, DoorOf(plan));
      AssertLook(plan, EnDimension.Y, [Catalog.Wall], DebugKeys.Facade, DebugKeys.Facade);
    }

    [Theory]
    [InlineData(Weaker, Catalog.Wall, DebugKeys.Facade, Catalog.LeftDoor)]
    [InlineData(Stronger, Catalog.OtherWall, Catalog.OtherFacade, Catalog.RightDoor)]
    public void WallBetweenTwoStreets_BelongsToTheStrongerTheme(int otherRank, string panel, string facade, string door)
    {
      // Arrange: Two streets.
      var plan = Meet(EnDimension.Y, Create(EnEnclosure.Open, EnEnclosure.Open, otherRank), Catalog.Main, Catalog.Other);
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall);

      // Act/Assert: One piece in one look.
      Assert.Equal(door, DoorOf(plan));
      AssertLook(plan, EnDimension.Y, [panel], facade, facade);
    }

    [Theory]
    [InlineData(Weaker, Catalog.WideDoor)]
    [InlineData(Stronger, Catalog.SecretDoor)]
    public void WallBetweenTwoRooms_ShowsEachItsOwnSide_WithTheStrongerThemesDoor(int otherRank, string door)
    {
      // Arrange: Two rooms.
      var plan = Meet(EnDimension.Y, Create(EnEnclosure.Enclosed, EnEnclosure.Enclosed, otherRank), Catalog.Main, Catalog.Other);
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall);

      // Act/Assert: Two half panels; the door is one for inner walls.
      Assert.Equal(door, DoorOf(plan));
      AssertLook(plan, EnDimension.Y, [Catalog.Half, Catalog.OtherHalf], DebugKeys.Wallpaper, Catalog.OtherWallpaper);
    }

    [Theory]
    [InlineData(EnEnclosure.Open)]
    [InlineData(null)]
    public void BalconyRailing_OverAStreet_BelongsToTheBalcony(EnEnclosure? outside)
    {
      // Arrange: A balcony on side B; on side A the air over a street of a stronger theme, or free void.
      var plan = Meet(EnDimension.Y, Create(EnEnclosure.Attached, EnEnclosure.Open, Stronger), outside is null ? null : Catalog.Other, Catalog.Main);
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Railing).Realize();

      // Assert: One piece in the balcony's look on both sides.
      AssertLook(plan, EnDimension.Y, [Catalog.Railing], DebugKeys.RailingFinish, DebugKeys.RailingFinish);
    }

    [Theory]
    [InlineData(null, Catalog.LeftDoor, Catalog.Wall, DebugKeys.Facade)]
    [InlineData(EnFaceSide.A, Catalog.LeftDoor, Catalog.Wall, DebugKeys.Facade)]
    [InlineData(EnFaceSide.B, Catalog.RightDoor, Catalog.OtherWall, Catalog.OtherFacade)]
    public void ChosenDominantSide_DressesTheWall_AndPicksTheDoor_AndItsThreshold(EnFaceSide? chosen, string door, string panel, string facade)
    {
      // Arrange: Two streets with floors, the stronger theme on side A.
      var plan = Meet(EnDimension.Y, Create(EnEnclosure.Open, EnEnclosure.Open, Weaker), Catalog.Main, Catalog.Other);
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall, dominant: chosen).Fill(EnDimension.Z, 0, -4, -4, 12, 8, plan.ThickSlab);
      plan.Fill(EnDimension.Y, 0, 4, 0, 2, 3, plan.Wall, dominant: chosen);

      // Act: A door above the floors, so a threshold is needed.
      var id = plan.Open(new LilFaceRect(EnDimension.Y, 0, 4, 0, 2, 2), change: spec => spec with { Inset = new LilInset(0.6f, 0.25f, 0.6f, 0.05f) });
      plan.Realize();

      // Assert: The named side gives all of them.
      Assert.Equal(door, plan.KeyOf(ModelOf(plan.Map, id)));
      AssertLook(plan, EnDimension.Y, [panel], facade, facade);
      var threshold = chosen == EnFaceSide.B ? Catalog.OtherThreshold : DebugKeys.ThresholdSeam;
      Assert.Contains(threshold, PiecesOfOpening(plan.Map, id).Select(plan.KeyOf));
    }
  }

  #endregion

  #region Slabs

  /// <summary>What lies between two places one above the other.</summary>
  public sealed class SlabTests
  {
    /// <summary>A slab with <see cref="Catalog.Other"/> below and <see cref="Catalog.Main"/> above it.</summary>
    private static ThemePlan Slab(EnEnclosure below, EnEnclosure above, int otherRank)
    {
      var plan = Meet(EnDimension.Z, Create(above, below, otherRank), Catalog.Other, Catalog.Main);
      return plan.Fill(EnDimension.Z, 0, 0, 0, 1, 1, plan.Slab).Realize();
    }

    [Theory]
    [InlineData(EnEnclosure.Open, EnEnclosure.Attached)] // a balcony over a street
    [InlineData(EnEnclosure.Attached, EnEnclosure.Attached)] // a balcony over a neighbor's garden
    [InlineData(EnEnclosure.Attached, EnEnclosure.Enclosed)] // a porch under a room
    [InlineData(EnEnclosure.Open, EnEnclosure.Open)] // a bridge over a forest path
    [InlineData(EnEnclosure.Attached, EnEnclosure.Open)] // a street over somebody's garden
    public void Underside_BelongsToThePlaceAbove_HoweverStrongTheOneBelowIs(EnEnclosure below, EnEnclosure above)
    {
      // Act: Realize with a stronger theme below.
      var plan = Slab(below, above, Stronger);

      // Assert: One piece of the place above, with its floor and underside.
      AssertLook(plan, EnDimension.Z, [Catalog.Slab], DebugKeys.Fundament, DebugKeys.WoodFloor);
    }

    [Theory]
    [InlineData(Weaker)]
    [InlineData(Stronger)]
    public void TerraceOnARoom_HasItsFloor_AndTheRoomItsCeiling(int otherRank)
    {
      // Act: Realize a room with a terrace above.
      var plan = Slab(EnEnclosure.Enclosed, EnEnclosure.Attached, otherRank);

      // Assert: Two half panels, each side its own.
      AssertLook(plan, EnDimension.Z, [Catalog.OtherHalf, Catalog.Half], Catalog.OtherCeiling, DebugKeys.WoodFloor);
    }
  }

  #endregion

  #region Strength

  /// <summary>Which of two places in one theme decides what they share.</summary>
  public sealed class StrengthTests
  {
    /// <summary>Subthemes and zones, whose first letter tells the door they have.</summary>
    private const string StrongSubtheme = "z.strong", FirstSubtheme = "a.first", SecondSubtheme = "b.second", StrongZone = "z.zone", FirstZone = "a.zone",
      SecondZone = "b.zone", OpenZone = "y.open";

    /// <summary>The door each names.</summary>
    private static readonly Dictionary<string, string> Named = new()
    {
      [StrongSubtheme] = Catalog.WideDoor, [FirstSubtheme] = Catalog.LeftDoor, [SecondSubtheme] = Catalog.RightDoor,
      [StrongZone] = Catalog.WideDoor, [FirstZone] = Catalog.LeftDoor, [SecondZone] = Catalog.RightDoor, [OpenZone] = Catalog.SecretDoor,
    };

    [Theory]
    // The higher rank of the subtheme, whatever the zones' ranks are.
    [InlineData(StrongSubtheme, null, FirstSubtheme, null, StrongSubtheme)]
    [InlineData(StrongSubtheme, FirstZone, FirstSubtheme, StrongZone, FirstZone)]
    // The first key of two subthemes of one rank.
    [InlineData(FirstSubtheme, null, SecondSubtheme, null, FirstSubtheme)]
    // In one subtheme, the higher rank of the zone, then its first key.
    [InlineData(FirstSubtheme, StrongZone, FirstSubtheme, FirstZone, StrongZone)]
    [InlineData(FirstSubtheme, FirstZone, FirstSubtheme, SecondZone, FirstZone)]
    // Enclosure before all of it.
    [InlineData(StrongSubtheme, OpenZone, SecondSubtheme, null, SecondSubtheme)]
    public void OneTheme_IsDecidedByEnclosure_ThenSubtheme_ThenZone(string subthemeA, string? zoneA, string subthemeB, string? zoneB, string expected)
    {
      // Arrange: Places of one theme that name different doors; one zone is open.
      var catalog = new Catalog();
      ThmDefaults Door(string key) => new() { Openings = Doors(Named[key], Named[key]) };
      foreach (var (key, rank) in new[] { (StrongSubtheme, 5), (FirstSubtheme, 1), (SecondSubtheme, 1) })
        catalog.MoreSubthemes[key] = new ThmSubtheme { Name = key, Rank = rank, Defaults = Door(key) };
      foreach (var (key, rank) in new[] { (StrongZone, 5), (FirstZone, 1), (SecondZone, 1), (OpenZone, 9) })
        catalog.MoreZones[key] = new ThmZone { Name = key, Rank = rank, Defaults = Door(key), Enclosure = key == OpenZone ? EnEnclosure.Open : null };

      foreach (var isSwapped in new[] { false, true })
      {
        // Act: Realize with the two on either side of a wall.
        var plan = new ThemePlan(catalog.Create());
        var (low, high) = (new LilBox(new LilPoint(-8, -8, -8), new LilPoint(16, 8, 16)), new LilBox(new LilPoint(-8, 0, -8), new LilPoint(16, 8, 16)));
        plan.Area(isSwapped ? high : low, subtheme: subthemeA, zone: zoneA);
        plan.Area(isSwapped ? low : high, subtheme: subthemeB, zone: zoneB);

        // Assert: The door of the dominant one, whichever side it is on.
        Assert.Equal(Named[expected], DoorOf(plan));
      }
    }
  }

  #endregion
}
