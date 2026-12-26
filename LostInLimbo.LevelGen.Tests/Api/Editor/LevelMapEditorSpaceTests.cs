using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.RemovalHelpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.HouseTree;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests <see cref="LevelMapEditor.AddSpace"/> and <see cref="LevelMapEditor.RemoveSpace"/>: ids continue
/// after tombstones, and a space is removed only once its grids are empty and nothing lies in it.
/// </summary>
public sealed class LevelMapEditorSpaceTests
{
  #region Helpers

  /// <summary>Editor over a fresh <see cref="TestMaps.HouseTree"/> map (layout: see there).</summary>
  private static LevelMapEditor NewEditor() => TestMaps.HouseTree.CreateEditor();

  #endregion

  /// <summary>Adding spaces.</summary>
  public sealed class AddSpaceTests
  {
    [Fact]
    public void AddSpace_AssignsCountPlusOne()
    {
      // Arrange: A map that already holds a removed space.
      var map = new LilMap();
      map.Spaces.Add(new LilSpace { Id = 1, Removed = true });
      var editor = new LevelMapEditor(map, 0);

      // Act: Add two spaces.
      var first = editor.AddSpace();
      var second = editor.AddSpace();

      // Assert: Ids continue after the tombstone; new spaces are live and empty.
      Assert.Equal(2, first);
      Assert.Equal(3, second);
      Assert.False(map.Spaces[1].Removed, "New space should be live.");
      Assert.Null(map.Spaces[1].Bounds);
    }
  }

  /// <summary>Removing spaces.</summary>
  public sealed class RemoveSpaceTests
  {
    [Fact]
    public void RemoveSpace_WhileGridsHoldData_Throws()
    {
      // Arrange: Space 3 with a single solid cell, space 4 with a face only, space 2 with owned cells.
      var editor = NewEditor();
      var solid = editor.AddSpace();
      editor.SetCell(solid, new LilPoint(-20, 0, 3), LilCell.Solid());
      var face = editor.AddSpace();
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.1f });
      editor.SetFace(face, new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.Y), new LilFace(1, 0, 0, 0));

      // Act/Assert: Each is refused (space 2 also holds the attic).
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.RemoveSpace(solid));
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.RemoveSpace(face));
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.RemoveSpace(2));
    }

    [Fact]
    public void RemoveSpace_WithLiveObjectButEmptyGrids_Throws()
    {
      // Arrange: Space 3 holds only a planned area (no cells).
      var editor = NewEditor();
      var space = editor.AddSpace();
      editor.AddArea(new LilAreaSpec { SpaceId = space });

      // Act/Assert: Refused.
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.RemoveSpace(space));
    }

    [Theory]
    [InlineData("Opening")]
    [InlineData("Feature")]
    [InlineData("Entity")]
    [InlineData("Portal", true)]
    [InlineData("Portal", false)]
    public void RemoveSpace_OfALoadedMapWithALiveObjectLeftInIt_Throws_UntilItIsRemoved(string what, bool isFrom = false)
    {
      // Arrange: A space without cells or faces that an object of a loaded map still names.
      var editor = NewEditor();
      var map = editor.Map;
      var space = editor.AddSpace();
      var rect = new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 1);
      var (here, there) = (new LilPortalEnd(space, rect, EnFaceSide.A), new LilPortalEnd(1, rect, EnFaceSide.A));
      Action remove;
      switch (what)
      {
        case "Opening":
          var opening = new LilOpening { Id = map.Openings.Count + 1, SpaceId = space };
          map.Openings.Add(opening);
          remove = () => opening.Removed = true;
          break;
        case "Feature":
          var feature = new LilFeature { Id = map.Features.Count + 1, SpaceId = space };
          map.Features.Add(feature);
          remove = () => feature.Removed = true;
          break;
        case "Entity":
          var entity = new LilEntity { Id = map.Entities.Count + 1, SpaceId = space };
          map.Entities.Add(entity);
          remove = () => entity.Removed = true;
          break;
        default:
          var portal = new LilPortal { Id = map.Portals.Count + 1, From = isFrom ? here : there, To = isFrom ? there : here };
          map.Portals.Add(portal);
          remove = () => portal.Removed = true;
          break;
      }

      // Act/Assert: Refused, naming the object; a tombstone doesn't count.
      var error = Assert.Throws<InvalidOperationException>(() => editor.RemoveSpace(space));
      Assert.Contains(what, error.Message);
      Assert.False(map.Spaces[space - 1].Removed, "The refused space should stay.");
      remove();
      editor.RemoveSpace(space);
      Assert.True(map.Spaces[space - 1].Removed, "The empty space should be removed.");
    }

    [Fact]
    public void RemoveSpace_OnceCleared_RemovesItAndItsPieces()
    {
      // Arrange: Remove the attic and clear a written-then-cleared cell; a piece in space 2 and one in space 1.
      var editor = NewEditor();
      editor.RemoveArea(Attic);
      editor.SetCell(2, new LilPoint(5, 5, 5), LilCell.Solid());
      editor.SetCell(2, new LilPoint(5, 5, 5), LilCell.Empty);
      var asset = editor.Intern("asset");
      editor.Map.Pieces.Add(new LilPiece { AssetKey = asset, SpaceId = 2 });
      editor.Map.Pieces.Add(new LilPiece { AssetKey = asset, SpaceId = 1 });

      // Act: Remove space 2.
      editor.RemoveSpace(2);

      // Assert: Tombstone without bounds; only the space-1 piece is left; the next space id is Count + 1.
      Assert.True(editor.Map.Spaces[1].Removed, "Space 2 should be removed.");
      Assert.Null(editor.Map.Spaces[1].Bounds);
      Assert.Equal(1, Assert.Single(editor.Map.Pieces).SpaceId);
      Assert.Equal(3, editor.AddSpace());
      AssertBoundsTightAndNoDanglingReferences(editor, WorldSeed);
    }

    [Fact]
    public void RemoveSpace_UnknownOrRemoved_ThrowsArgumentException()
    {
      // Arrange: An empty space, removed.
      var editor = NewEditor();
      var space = editor.AddSpace();
      editor.RemoveSpace(space);

      // Act/Assert: Rejected.
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.RemoveSpace(space));
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.RemoveSpace(0));
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.RemoveSpace(9));
    }
  }
}
