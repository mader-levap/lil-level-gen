using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;
using LostInLimbo.LevelGen.Support.Catalogs;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Structure;

/// <summary>Tests <see cref="FaceSides"/>.</summary>
public sealed class FaceSidesTests
{
  /// <summary>Both sides of a scene's wall.</summary>
  private static FaceSides SidesOf(WallScene scene) => FaceSides.Of(scene.Context, WallScene.SpaceId, scene.Wall.GetFace(0, 0));

  [Fact]
  public void HigherZone_IsNeverASideWithoutATheme()
  {
    // Arrange: A hall, whose rank is the lowest, and the same place with its neighbor's theme gone.
    var both = SidesOf(new WallScene("hall", "hall"));

    // Act/Assert: The side with a theme wins; with none at all, side A does.
    Assert.Equal(EnFaceSide.A, both.HigherZone);
    Assert.Equal(EnFaceSide.B, (both with { A = null }).HigherZone);
    Assert.Equal(EnFaceSide.A, (both with { B = null }).HigherZone);
    Assert.Equal(EnFaceSide.A, (both with { A = null, B = null }).HigherZone);
  }

  [Fact]
  public void Query_AsksForTheDominantArea()
  {
    foreach (var isTurned in new[] { false, true })
    {
      // Arrange: A room beside a balcony, on either side; only the enclosed room decides about their wall.
      var scene = isTurned ? new WallScene("balcony", "living") : new WallScene("living", "balcony");
      var room = isTurned ? WallScene.RoomB : WallScene.RoomA;
      scene.Context.Map.Degeneration = 10f;
      scene.Context.Map.Areas[room - 1].Degeneration = 40f;

      // Act: Make the query.
      var query = SidesOf(scene).Query(scene.Context, EnThmAssetKind.Opening);

      // Assert: Everything is the room's.
      Assert.Equal((EnThmAssetKind.Opening, "living", 40f), (query.Kind, query.Path!.Value.Zone, query.Degeneration));
      Assert.Equal(["f.living"], query.AreaTags);
    }
  }

  [Fact]
  public void Query_BesideNothing_TakesTheMap()
  {
    // Arrange: A wall with no area on either side.
    var scene = new WallScene("living", null);
    scene.Context.Map.Degeneration = 10f;
    var sides = FaceSides.Of(scene.Context, WallScene.SpaceId, new LilFaceRef(new LilPoint(50, 0, 0), EnDimension.X));

    // Act: Make the query.
    var query = sides.Query(scene.Context, EnThmAssetKind.Opening);

    // Assert: No look, no tags, and the map's degeneration.
    Assert.Null(query.Path);
    Assert.Empty(query.AreaTags);
    Assert.Equal(10f, query.Degeneration);
  }
}
