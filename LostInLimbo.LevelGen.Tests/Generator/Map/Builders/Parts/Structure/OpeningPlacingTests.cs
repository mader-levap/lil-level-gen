using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Support.Catalogs;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Structure;

/// <summary>Tests <see cref="OpeningPlacing"/>.</summary>
public sealed class OpeningPlacingTests
{
  /// <summary>A door in the scene's wall.</summary>
  private static LilOpeningSpec Door(WallScene scene, int u, bool isMirrored = false, string key = "home.door.interior") =>
    OpeningPlacing.Fit(scene.Context.Map, scene.Catalog, WallScene.SpaceId, scene.Wall with { MinU = u, SizeU = 1 }, EnOpeningKind.Doorway, key, EnFaceSide.A,
      isMirrored: isMirrored) ?? throw new InvalidOperationException($"The door doesn't fit column {u}.");

  [Fact]
  public void Fit_CopiesTheAsset()
  {
    // Act: Place a door whose key is written in another way, as its mirrored twin.
    var door = Door(new WallScene("living", "hall"), 2, isMirrored: true, key: "HOME.door.interior");

    // Assert: Clear size and frame of the asset, its key as the catalog has it, and the twin noted apart from the key.
    Assert.Equal("home.door.interior", door.Asset);
    Assert.True(door.Mirrored, "The door isn't mirrored.");
    Assert.Equal(0.74f, 1 - door.Inset.MinU - door.Inset.MaxU, 4);
    Assert.Equal(2f, 3 - door.Inset.MinV - door.Inset.MaxV, 4);
    Assert.Equal((0.02f, EnFaceSide.A, EnOpeningPass.Both, 0), (door.FrameProtrusion, door.Front, door.PassableFrom, door.PassageId));
    Assert.Equal(new LilInset(0.05f, 0f, 0.05f, 0.05f), door.Frame);
  }

  [Fact]
  public void Fit_OfJoinedWindows_HasNoFrameAtTheJoint()
  {
    // Arrange: A wall, and a window of a row.
    var scene = new WallScene("living", null, wall: "wall.exterior");
    LilOpeningSpec Window(JoinedSides joined, EnFaceSide front) => OpeningPlacing.Fit(scene.Context.Map, scene.Catalog, WallScene.SpaceId,
      scene.Wall with { MinU = 1, SizeU = 1, MinV = 1, SizeV = 2 }, EnOpeningKind.Window, "home.window.1x2", front, joined, OpeningPlacing.AlignToward(joined))
      ?? throw new InvalidOperationException("The window doesn't fit.");

    foreach (var front in new[] { EnFaceSide.A, EnFaceSide.B })
    {
      // Act: Place it alone, and with a neighbor at either side.
      var alone = Window(default, front).Frame;
      var (atMin, atMax) = (Window(new JoinedSides(true, false), front).Frame, Window(new JoinedSides(false, true), front).Frame);

      // Assert: The frame is missing on the neighbor's side, whichever way the window looks.
      Assert.True(alone.MinU > 0 && alone.MaxU > 0, $"{front}, alone: {alone}");
      Assert.True(atMin.MinU == 0 && atMin.MaxU > 0, $"{front}, neighbor at the low end: {atMin}");
      Assert.True(atMax.MinU > 0 && atMax.MaxU == 0, $"{front}, neighbor at the high end: {atMax}");
    }
  }

  [Fact]
  public void Fit_WithoutRoom_IsNull()
  {
    // Arrange: A corridor of one cell between two outer walls.
    var scene = new WallScene("living", "hall", length: 1, atMin: "wall.exterior", atMax: "wall.exterior");

    // Act/Assert: No door.
    Assert.Null(OpeningPlacing.Fit(scene.Context.Map, scene.Catalog, 1, scene.Wall, EnOpeningKind.Doorway, "home.door.interior", EnFaceSide.A));
  }

  [Theory]
  [InlineData(false, false, EnOpeningAlign.Middle)]
  [InlineData(true, true, EnOpeningAlign.Middle)]
  [InlineData(true, false, EnOpeningAlign.Min)]
  [InlineData(false, true, EnOpeningAlign.Max)]
  internal void AlignToward_IsTheSideWithTheOnlyNeighbor(bool isAtMin, bool isAtMax, EnOpeningAlign expected)
  {
    // Act/Assert: No strip of wall is left between the two.
    Assert.Equal(expected, OpeningPlacing.AlignToward(new JoinedSides(isAtMin, isAtMax)));
  }

  [Fact]
  public void Dress_SetsOneSide_WithItsDepth()
  {
    // Arrange: A door.
    var scene = new WallScene("living", "hall");
    var door = Door(scene, 2);

    // Act: Dress each side with something else.
    var dressed = OpeningPlacing.Dress(scene.Catalog, OpeningPlacing.Dress(scene.Catalog, door, "home.dress.curtains", isBack: true),
      "home.dress.blinds", isBack: false);

    // Assert: Each with its own depth; the rest is unchanged.
    Assert.Equal(("home.dress.blinds", 0.05f, "home.dress.curtains", 0.1f),
      (dressed.DressingFront, dressed.DressingFrontDepth, dressed.DressingBack, dressed.DressingBackDepth));
    Assert.Equal(door, dressed with { DressingFront = null, DressingFrontDepth = 0, DressingBack = null, DressingBackDepth = 0 });
  }

  [Fact]
  public void Dress_OfAJoinedWindow_HasTheDepthOfThePartDrawnThere()
  {
    // Arrange: Curtains whose left part is deeper than the right one, and the first window of a row. It is turned round, since its
    // front is side A of a wall along X, so its left end as seen from the front is at +U.
    var home = HomeCatalog.Shared;
    var assets = home.Assets.Assets.ToDictionary(entry => entry.Key, entry => entry.Value);
    assets["home.dress.row"] = assets["home.dress.curtains"] with
    {
      Parts = new ThmOpeningParts { Left = "home.dress.curtains", Middle = "home.dress.blinds", Right = "home.dress.blinds" },
    };
    var catalog = ThmCatalog.Create(home.Assets with { Assets = assets }, home.Degeneration, home.Themes.Values);
    var window = new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 2), Kind = EnOpeningKind.Window, Front = EnFaceSide.A };
    var joined = new JoinedSides(Min: false, Max: true);

    // Act: Dress both sides.
    var dressed = OpeningPlacing.Dress(catalog, window, "home.dress.row", isBack: false, joined);
    dressed = OpeningPlacing.Dress(catalog, dressed, "home.dress.row", isBack: true, joined);

    // Assert: The right part on the front, and the left one on the back, which is seen from the other side.
    Assert.Equal((0.05f, 0.1f), (dressed.DressingFrontDepth, dressed.DressingBackDepth));
  }

  [Fact]
  public void Add_BindsTheClearances_AndKnowsEveryKey()
  {
    // Arrange: A door between two rooms.
    var scene = new WallScene("living", "hall");

    // Act: Add it.
    var id = OpeningPlacing.Add(scene.Editor, scene.Catalog, Door(scene, 2));

    // Assert: One reservation on each side, in the door's column; the twin's keys are there too, since realization adds none.
    Assert.Equal([new LilPoint(2, 2, 0), new LilPoint(3, 2, 0)], scene.Context.Map.Entities.Select(entity => entity.Anchor).OrderBy(cell => cell.X));
    Assert.Contains("home.door.interior.leaf.mirrored", scene.Context.Map.Strings);

    // Assert: They go with the door.
    scene.Editor.RemoveOpening(id);
    Assert.All(scene.Context.Map.Entities, entity => Assert.True(entity.Removed, $"Reservation {entity.Id} stays."));
  }
}
