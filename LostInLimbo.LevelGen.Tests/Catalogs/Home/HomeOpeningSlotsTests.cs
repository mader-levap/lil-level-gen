using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Support.Catalogs;

namespace LostInLimbo.LevelGen.Tests.Catalogs.Home;

/// <summary>
/// Tests that home's doors and windows fit the places they are made for: a storey of three cells, with every pair of walls
/// that may stand beside them. Thicknesses are those of the catalog.
/// </summary>
public sealed class HomeOpeningSlotsTests
{
  /// <summary>Keys of the walls, none for an open side.</summary>
  private const string None = "", Partition = "wall.partition", Party = "wall.party", Exterior = "wall.exterior";

  /// <summary>Height of a storey, cells; rows of a tall window; row of the small and the high one.</summary>
  private const int StoreyHeight = 3, TallWindowHeight = 2, LowWindowHeight = 1;

  /// <summary>Width of the post between the casements of the large window, m.</summary>
  private const float PostWidth = 0.06f;

  /// <summary>How far a sill may stand out of the wall, m.</summary>
  private const float MinOverhang = 0.005f, MaxOverhang = 0.03f;

  /// <summary>Largest error of sums of sizes, m.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Every pair of walls beside an opening, and whether a door and a narrow window have room between them in one cell.</summary>
  public static TheoryData<string, string, bool> WallPairs => new()
  {
    { None, None, true }, { None, Partition, true }, { None, Party, true }, { None, Exterior, true },
    { Partition, Partition, true }, { Partition, Party, true }, { Partition, Exterior, false },
    { Party, Party, false }, { Party, Exterior, false }, { Exterior, Exterior, false },
  };

  /// <summary>Half the thickness of a wall or slab: how far it reaches into the cells beside it.</summary>
  private static float HalfOf(string key) => key == None ? 0f : HomeCatalog.Shared.Assets.BoundaryTypes[key].Thickness / 2;

  /// <summary>Whether an opening fits a wall between two others, either way round.</summary>
  private static bool Fits(string key, EnOpeningKind kind, string wall, int width, int height, string left, string right, float bottom, float top)
  {
    var assets = HomeCatalog.Shared.Assets;
    bool FitsBetween(string min, string max) => OpeningFit.Fits(assets.Assets, assets.Assets[key],
      new OpeningSlot(kind, EnBoundaryKind.Wall, assets.BoundaryTypes[wall].Thickness, width, height, new LilInset(HalfOf(min), bottom, HalfOf(max), top)));
    var fits = FitsBetween(left, right);
    // All but the ends of a row have the same frame on both sides.
    Assert.Equal(fits, FitsBetween(right, left));
    return fits;
  }

  [Theory]
  [MemberData(nameof(WallPairs))]
  public void Doors_FitBetweenWalls(string left, string right, bool hasRoom)
  {
    // Arrange: On a floor with its threshold, right under a slab.
    var bottom = HalfOf("slab.floor") + OpeningMargins.ThresholdLift;
    foreach (var door in new[] { "home.door.interior", "home.door.interior.mirrored", "home.door.bathroom", "home.door.bathroom.mirrored" })
      foreach (var wall in new[] { Partition, Party, Exterior })
        foreach (var slab in new[] { "slab.floor", "slab.roof" })
        {
          // Act: Try the door.
          var fits = Fits(door, EnOpeningKind.Doorway, wall, 1, StoreyHeight, left, right, bottom, HalfOf(slab));

          // Assert: The side walls decide, never the wall it is in or the slab above.
          Assert.True(fits == hasRoom, $"{door} in {wall} under {slab}, between \"{left}\" and \"{right}\": {fits}.");
        }
  }

  [Theory]
  [MemberData(nameof(WallPairs))]
  public void Windows_FitOuterWalls(string left, string right, bool hasRoom)
  {
    // Arrange: The two upper rows of a storey, under a roof.
    bool FitsUnderRoof(string key, int width, int height) => Fits(key, EnOpeningKind.Window, Exterior, width, height, left, right, 0f, HalfOf("slab.roof"));

    // Act/Assert: The large and the high one fit between any two walls, the others in one cell only where a door does.
    Assert.True(FitsUnderRoof("home.window.2x2", 2, TallWindowHeight), "The large window doesn't fit.");
    Assert.True(FitsUnderRoof("home.window.high", 2, LowWindowHeight), "The window under the ceiling doesn't fit.");
    Assert.Equal(hasRoom, FitsUnderRoof("home.window.1x2", 1, TallWindowHeight));
    if (hasRoom) Assert.True(FitsUnderRoof("home.window.small", 1, LowWindowHeight), "The small window doesn't fit.");
  }

  [Theory]
  [InlineData(None)]
  [InlineData(Partition)]
  [InlineData(Party)]
  [InlineData(Exterior)]
  public void JoinedWindows_FitBesideAnyWall(string wall)
  {
    // Arrange: The ends of a row have a neighbor on one side and a wall on the other; the middle has two neighbors.
    var assets = HomeCatalog.Shared.Assets;
    var parts = assets.Assets["home.window.1x2"].Parts!;
    var thickness = assets.BoundaryTypes[Exterior].Thickness;
    bool FitsAt(string key, string left, string right) => OpeningFit.Fits(assets.Assets, assets.Assets[key],
      new OpeningSlot(EnOpeningKind.Window, EnBoundaryKind.Wall, thickness, 1, TallWindowHeight,
        new LilInset(HalfOf(left), 0f, HalfOf(right), HalfOf("slab.roof"))));

    // Act/Assert: Each part fits its place.
    Assert.True(FitsAt(parts.Left, wall, None), "The left end doesn't fit.");
    Assert.True(FitsAt(parts.Middle, None, None), "The middle doesn't fit.");
    Assert.True(FitsAt(parts.Right, None, wall), "The right end doesn't fit.");
  }

  [Theory]
  [InlineData("home.door.interior")]
  [InlineData("home.door.interior.mirrored")]
  [InlineData("home.door.bathroom")]
  [InlineData("home.door.bathroom.mirrored")]
  public void DoorLeaf_FillsTheClearArea(string key)
  {
    // Arrange: The leaf, whose pivot is its hinge.
    var assets = HomeCatalog.Shared.Assets.Assets;
    var door = assets[key];
    var component = Assert.Single(door.Components, part => part.Asset.Contains(".leaf", StringComparison.Ordinal));
    var leaf = assets[component.Asset];
    var hinge = component.Anchor!.Value.X * door.Clear!.Value.Width;

    // Act/Assert: Exactly as large as the clear area, and movable.
    Assert.Equal((0f, door.Clear.Value.Width), (hinge + leaf.Box!.Min.X, hinge + leaf.Box!.Max.X));
    Assert.Equal((0f, door.Clear.Value.Height), (leaf.Box.Min.Z, leaf.Box.Max.Z));
    Assert.True(component.Moves, "The leaf doesn't move.");

    // Assert: Behind the front of the frame, and inside even the thinnest wall.
    Assert.True(leaf.Box.Max.Y < door.FrameProtrusion, "The leaf stands out of the frame.");
    Assert.True(leaf.Box.Min.Y > -HomeCatalog.Shared.Assets.BoundaryTypes[Partition].Thickness, "The leaf stands out of the wall's back.");
  }

  [Theory]
  [InlineData("home.window.1x2", 0f)]
  [InlineData("home.window.2x2", PostWidth)]
  [InlineData("home.window.small", 0f)]
  [InlineData("home.window.high", 0f)]
  public void Casements_FillTheClearArea(string key, float post)
  {
    // Arrange: The casements from -X to +X, with the place of their pivot, which is at their hinge.
    var assets = HomeCatalog.Shared.Assets.Assets;
    var window = assets[key];
    var clear = window.Clear!.Value;
    var casements = window.Components.Where(part => part.Asset.Contains(".casement", StringComparison.Ordinal))
      .Select(part => (Part: part, Asset: assets[part.Asset], Hinge: part.Anchor!.Value.X * clear.Width))
      .OrderBy(casement => casement.Hinge + casement.Asset.Box!.Min.X).ToList();

    // Assert: They reach from edge to edge, with nothing but the post between them.
    Assert.NotEmpty(casements);
    Assert.Equal(0f, casements[0].Hinge + casements[0].Asset.Box!.Min.X, Tolerance);
    Assert.Equal(clear.Width, casements[^1].Hinge + casements[^1].Asset.Box!.Max.X, Tolerance);
    Assert.Equal(clear.Width - post, casements.Sum(casement => casement.Asset.Box!.Max.X - casement.Asset.Box.Min.X), Tolerance);
    Assert.All(casements, casement =>
    {
      // Assert: As high as the clear area, movable, and with as many looks as the window, because parts take theirs by number.
      Assert.Equal((0f, clear.Height), (casement.Asset.Box!.Min.Z, casement.Asset.Box.Max.Z));
      Assert.True(casement.Part.Moves, $"{casement.Part.Asset} doesn't move.");
      Assert.Equal(window.Variants.Count, casement.Asset.Variants.Count);

      // Assert: In the outer half of the frame, so that it opens inwards without cutting into it.
      Assert.True(casement.Asset.Box.Min.Y >= 0f && casement.Asset.Box.Max.Y <= window.Depth / 2, $"{casement.Part.Asset} leaves the frame's outer half.");
    });
  }

  [Theory]
  [InlineData("home.window.1x2")]
  [InlineData("home.window.2x2")]
  [InlineData("home.window.small")]
  [InlineData("home.window.high")]
  public void WindowHandles_StayOnTheirCasement(string key)
  {
    // Arrange: Each handle with its casement, which is named alike.
    var assets = HomeCatalog.Shared.Assets.Assets;
    var components = assets[key].Components;
    var handles = components.Where(part => part.Asset.Contains(".handle", StringComparison.Ordinal)).ToList();
    Assert.NotEmpty(handles);
    Assert.All(handles, handle =>
    {
      var casement = Assert.Single(components, part => part.Asset == handle.Asset.Replace(".handle", ".casement", StringComparison.Ordinal));
      var (box, sash) = (assets[handle.Asset].Box!, assets[casement.Asset].Box!);

      // Assert: It moves around the same hinge, on the inside and within the casement's outline.
      Assert.True(handle.Moves, $"{handle.Asset} doesn't move.");
      Assert.Equal(casement.Anchor, handle.Anchor);
      Assert.Equal(sash.Min.Y, box.Max.Y);
      Assert.True(box.Min.X > sash.Min.X && box.Max.X < sash.Max.X && box.Min.Z > sash.Min.Z && box.Max.Z < sash.Max.Z,
        $"{handle.Asset} leaves its casement.");
    });
  }

  [Theory]
  [InlineData("home.window.1x2")]
  [InlineData("home.window.1x2.left")]
  [InlineData("home.window.1x2.middle")]
  [InlineData("home.window.1x2.right")]
  [InlineData("home.window.2x2")]
  public void Sills_FollowTheThicknessOfTheWall(string key)
  {
    // Arrange: The sill, whose box is that in a wall 1 m thick.
    var assets = HomeCatalog.Shared.Assets.Assets;
    var window = assets[key];
    var component = Assert.Single(window.Components, part => part.Asset.EndsWith(".sill", StringComparison.Ordinal));
    var sill = assets[component.Asset];
    Assert.Equal((EnOpeningPlace.Through, EnThmAxes.Y), (component.Place, sill.Stretch));
    foreach (var thickness in new[] { 0.2f, 0.3f, 0.4f, 0.5f, 0.6f })
    {
      // Act: Scale it to the wall.
      var (inner, outer) = (sill.Box!.Min.Y * thickness, sill.Box.Max.Y * thickness);

      // Assert: No gap at the frame, which it doesn't pierce, and a small overhang in front of the wall's inner surface.
      Assert.True(MathF.Abs(outer) < window.Depth / 2, $"The sill doesn't start inside the frame in a wall of {thickness} m.");
      Assert.InRange(-inner - thickness / 2, MinOverhang, MaxOverhang);
    }
  }
}
