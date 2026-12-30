using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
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

  /// <summary>How far a casement lies on the frame on every side, m.</summary>
  private const float Overlap = 0.015f;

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
    // Arrange: The leaf, whose pivot is its hinge, beside the clear area on the front of the frame.
    var assets = HomeCatalog.Shared.Assets.Assets;
    var door = assets[key];
    var component = Assert.Single(door.Components, part => part.Asset.Contains(".leaf", StringComparison.Ordinal));
    var leaf = assets[component.Asset];
    var hinge = component.Anchor!.Value.X * door.Clear!.Value.Width;
    var offset = component.Hinge!.Offset;
    Assert.Equal(new Vector3(0f, door.FrameProtrusion, 0f), offset);

    // Act/Assert: Exactly as large as the clear area, and movable.
    Assert.Equal((0f, door.Clear.Value.Width), (hinge + leaf.Box!.Min.X, hinge + leaf.Box!.Max.X));
    Assert.Equal((0f, door.Clear.Value.Height), (leaf.Box.Min.Z, leaf.Box.Max.Z));
    Assert.True(component.Moves, "The leaf doesn't move.");

    // Assert: Behind the front of the frame, and inside even the thinnest wall.
    Assert.True(leaf.Box.Max.Y < 0f, "The leaf stands out of the frame.");
    Assert.True(offset.Y + leaf.Box.Min.Y > -HomeCatalog.Shared.Assets.BoundaryTypes[Partition].Thickness, "The leaf stands out of the wall's back.");
  }

  [Theory]
  [InlineData("home.door.interior")]
  [InlineData("home.door.interior.mirrored")]
  [InlineData("home.door.bathroom")]
  [InlineData("home.door.bathroom.mirrored")]
  public void FloorSeam_FitsUnderTheClosedDoor(string key)
  {
    // Arrange: A door without a threshold, its leaf, and the strip between different floors, in the middle of the wall.
    var assets = HomeCatalog.Shared.Assets.Assets;
    var door = assets[key];
    var component = Assert.Single(door.Components, part => part.Asset.Contains(".leaf", StringComparison.Ordinal));
    var leaf = assets[component.Asset].Box!;
    Assert.All(HomeCatalog.Shared.Themes.Values, theme => Assert.Null(theme.Defaults?.Seams?.Threshold));
    Assert.Null(door.Threshold);
    var strip = assets[HomeCatalog.Shared.Themes["home"].Defaults!.Seams!.Floor!].Box!;

    // Assert: Lower than the gap under the door, and behind its leaf even in the thinnest wall, so it shows as one strip.
    Assert.InRange(strip.Max.Y, 0.001f, OpeningMargins.ThresholdLift / 2);
    var hinge = HomeCatalog.Shared.Assets.BoundaryTypes[Partition].Thickness / 2 + component.Hinge!.Offset.Y;
    Assert.True(MathF.Max(strip.Max.Z, -strip.Min.Z) < hinge + leaf.Min.Y, "The leaf stands on the strip.");
  }

  [Theory]
  [InlineData("home.window.1x2", 0f)]
  [InlineData("home.window.2x2", PostWidth)]
  [InlineData("home.window.small", 0f)]
  [InlineData("home.window.high", 0f)]
  public void Casements_OverlapTheFrame(string key, float post)
  {
    // Arrange: The casements from -X to +X, with the place of their pivot, which is at their hinge, in the clear area and in depth.
    var assets = HomeCatalog.Shared.Assets.Assets;
    var window = assets[key];
    var clear = window.Clear!.Value;
    var casements = window.Components.Where(part => part.Asset.Contains(".casement", StringComparison.Ordinal))
      .Select(part => (Part: part, Asset: assets[part.Asset], Hinge: new Vector3(part.Anchor!.Value.X * clear.Width, 0f, 0f) + part.Hinge!.Offset))
      .OrderBy(casement => casement.Hinge.X + casement.Asset.Box!.Min.X).ToList();

    // Assert: They lie on the frame on both sides, and on the post between them.
    Assert.NotEmpty(casements);
    Assert.Equal(-Overlap, casements[0].Hinge.X + casements[0].Asset.Box!.Min.X, Tolerance);
    Assert.Equal(clear.Width + Overlap, casements[^1].Hinge.X + casements[^1].Asset.Box!.Max.X, Tolerance);
    Assert.Equal(clear.Width - post + 2 * Overlap * casements.Count, casements.Sum(casement => casement.Asset.Box!.Max.X - casement.Asset.Box.Min.X), Tolerance);
    Assert.True(post == 0f || post > 2 * Overlap, "The casements meet on the post.");
    Assert.All(casements, casement =>
    {
      // Assert: They lie on it above and below as well, movable, and with as many looks as the window, because parts take theirs by number.
      var (min, max) = (casement.Hinge + casement.Asset.Box!.Min, casement.Hinge + casement.Asset.Box.Max);
      Assert.Equal(-Overlap, min.Z, Tolerance);
      Assert.Equal(clear.Height + Overlap, max.Z, Tolerance);
      Assert.True(casement.Part.Moves, $"{casement.Part.Asset} doesn't move.");
      Assert.Equal(window.Variants.Count, casement.Asset.Variants.Count);

      // Assert: The hinge is at the inner edge, in front of the frame, so that it opens inwards without cutting into it.
      Assert.Equal((0f, 0f), (casement.Asset.Box.Min.Y, casement.Asset.Box.Min.Z));
      Assert.True(min.Y < -window.Depth / 2 && max.Y > -window.Depth / 2 && max.Y <= window.Depth / 2, $"{casement.Part.Asset} doesn't lie on the frame.");

      // Assert: It opens to the inside: what is far from the hinge goes toward -Y first.
      var hinge = casement.Part.Hinge!;
      var axis = hinge.Axis == EnDimension.X ? Vector3.UnitX : Vector3.UnitZ;
      var far = new Vector3(MathF.Abs(casement.Asset.Box.Max.X) > Tolerance ? casement.Asset.Box.Max.X : casement.Asset.Box.Min.X, 0f, casement.Asset.Box.Max.Z);
      Assert.True((MathF.Sign(hinge.OpenAngle) * Vector3.Cross(axis, far)).Y < 0f, $"{casement.Part.Asset} opens to the outside.");
    });
  }

  [Fact]
  public void EverythingThatMoves_HasAHinge_AndPartsAtOneAnchorTheSame()
  {
    // Arrange: Every opening with parts that move.
    var openings = HomeCatalog.Shared.Assets.Assets.Where(pair => pair.Value.Components.Any(part => part.Moves)).ToList();
    Assert.NotEmpty(openings);
    foreach (var (key, asset) in openings)
      foreach (var together in asset.Components.Where(part => part.Moves).GroupBy(part => part.Anchor))
      {
        // Assert: A leaf and its handle turn together.
        Assert.True(together.All(part => part.Hinge is not null), $"Something of {key} moves without a hinge.");
        Assert.True(together.Select(part => part.Hinge).Distinct().Count() == 1, $"Parts of {key} at {together.Key} turn apart.");
      }
  }

  [Theory]
  [InlineData("home.door.interior")]
  [InlineData("home.door.bathroom")]
  public void DoorTwins_OpenTheOtherWayRound(string key)
  {
    // Arrange: The leaves of both.
    var assets = HomeCatalog.Shared.Assets.Assets;
    ThmHinge HingeOf(string door) => Assert.Single(assets[door].Components, part => part.Asset.Contains(".leaf", StringComparison.Ordinal)).Hinge!;

    // Act/Assert: Both toward the front: +X turns there about +Z, and -X about -Z.
    Assert.True(HingeOf(key).OpenAngle > 0f, "It doesn't open toward its front.");
    Assert.Equal(-HingeOf(key).OpenAngle, HingeOf(assets[key].Mirror!).OpenAngle);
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
