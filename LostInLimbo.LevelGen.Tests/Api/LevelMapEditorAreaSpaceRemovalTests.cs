using System.Numerics;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api;

/// <summary>
/// Tests <see cref="LevelMapEditor.RemoveArea"/> and <see cref="LevelMapEditor.RemoveSpace"/>: subtree
/// removal with freed cells and tight bounds, refusals, re-expansion seeds, and tombstone ids.
/// </summary>
public sealed class LevelMapEditorAreaSpaceRemovalTests
{
  #region Helpers

  /// <summary>World seed of <see cref="NewEditor"/>.</summary>
  private const long WorldSeed = 41;

  /// <summary>
  /// Area ids of <see cref="NewEditor"/>: House (root, space 1) with children Kitchen and Wing; Wing with
  /// children Bedroom (space 1) and Attic (space 2); Yard (root, space 1).
  /// </summary>
  private const int House = 1, Kitchen = 2, Wing = 3, Bedroom = 4, Attic = 5, Yard = 6;

  /// <summary>
  /// Editor with two spaces and the tree above. Owned cells: Kitchen (0..1, 0..3, 0), Bedroom (2..3, 0..3, 0),
  /// Attic (0..1, 0..1, 0) in space 2, Yard (4..5, 0..3, 0).
  /// </summary>
  private static LevelMapEditor NewEditor()
  {
    var editor = new LevelMapEditor(new LilMap(), WorldSeed);
    editor.AddSpace();
    editor.AddSpace();
    var house = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
    var kitchen = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = house });
    var wing = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = house });
    var bedroom = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = wing });
    var attic = editor.AddArea(new LilAreaSpec { SpaceId = 2, ParentId = wing });
    var yard = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
    editor.FillOwners(1, Box(0, 0, 0, 1, 3, 0), kitchen);
    editor.FillOwners(1, Box(2, 0, 0, 3, 3, 0), bedroom);
    editor.FillOwners(2, Box(0, 0, 0, 1, 1, 0), attic);
    editor.FillOwners(1, Box(4, 0, 0, 5, 3, 0), yard);
    return editor;
  }

  /// <summary>Box from min and max corner (both inclusive).</summary>
  private static LilBox Box(int x0, int y0, int z0, int x1, int y1, int z1) =>
    new(new LilPoint(x0, y0, z0), new LilPoint(x1 - x0 + 1, y1 - y0 + 1, z1 - z0 + 1));

  /// <summary>Asserts that an action throws <typeparamref name="TException"/> and leaves the map unchanged.</summary>
  private static void AssertRejected<TException>(LevelMapEditor editor, Action act) where TException : Exception
  {
    var before = WorldCopy.Copy(new LilWorld { Map = editor.Map })!.Map;
    Assert.Throws<TException>(act);
    DeepAssert.Equal(before, editor.Map);
  }

  /// <summary>
  /// Asserts that stored bounds equal those a fresh editor rebuilds from the grids (construction rewrites
  /// every bounds tightly), and that a fresh editor constructs (no reference to a removed object is left).
  /// </summary>
  private static void AssertBoundsTightAndNoDanglingReferences(LevelMapEditor editor)
  {
    var copy = WorldCopy.Copy(new LilWorld { Map = editor.Map })!.Map;
    _ = new LevelMapEditor(copy, WorldSeed);
    DeepAssert.Equal(copy, editor.Map);
  }

  #endregion

  /// <summary>Removing areas.</summary>
  public sealed class RemoveAreaTests
  {
    [Fact]
    public void RemoveArea_RemovesWholeSubtree_FreesCellsInEverySpace_AndShrinksBounds()
    {
      // Arrange: Editor with the tree.
      var editor = NewEditor();

      // Act: Remove the wing (bedroom in space 1, attic in space 2).
      editor.RemoveArea(Wing);

      // Assert: Wing, bedroom and attic are tombstones without bounds; their cells are free; the house
      // shrinks to the kitchen; space 2 is empty; the rest is untouched.
      var areas = editor.Map.Areas;
      foreach (var removed in new[] { Wing, Bedroom, Attic })
      {
        Assert.True(areas[removed - 1].Removed);
        Assert.Null(areas[removed - 1].Bounds);
      }
      Assert.False(areas[House - 1].Removed);
      Assert.False(areas[Kitchen - 1].Removed);
      Assert.Equal(0, editor.Map.Spaces[0].GetOwner(new LilPoint(3, 3, 0)));
      Assert.Equal(0, editor.Map.Spaces[1].GetOwner(new LilPoint(1, 1, 0)));
      Assert.Equal(Box(0, 0, 0, 1, 3, 0), areas[House - 1].Bounds);
      Assert.Null(editor.Map.Spaces[1].Bounds);
      Assert.Equal(Box(0, 0, 0, 5, 3, 0), editor.Map.Spaces[0].Bounds);
      Assert.Equal([Kitchen, Wing], areas[House - 1].ChildIds);
      Assert.Equal(EnAreaState.Expanded, areas[House - 1].State);
      AssertBoundsTightAndNoDanglingReferences(editor);
    }

    [Fact]
    public void RemoveArea_Root_ShrinksSpaceBounds()
    {
      // Arrange: Editor with the tree.
      var editor = NewEditor();

      // Act: Remove the house.
      editor.RemoveArea(House);

      // Assert: Only the yard is left in space 1.
      Assert.Equal(Box(4, 0, 0, 5, 3, 0), editor.Map.Spaces[0].Bounds);
      Assert.Equal(5, editor.Map.Areas.Count(area => area.Removed));
      AssertBoundsTightAndNoDanglingReferences(editor);
    }

    [Fact]
    public void RemoveArea_WhilePassageRefersToSubtree_ThrowsUntilPassageRemoved()
    {
      // Arrange: A passage from the yard to the attic, deep in the house's subtree.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Yard, AreaB = Attic, Kind = EnPassageKind.Portal });

      // Act/Assert: Removing the house, the wing or the attic is refused.
      AssertRejected<InvalidOperationException>(editor, () => editor.RemoveArea(House));
      AssertRejected<InvalidOperationException>(editor, () => editor.RemoveArea(Wing));
      AssertRejected<InvalidOperationException>(editor, () => editor.RemoveArea(Attic));

      // Act: Remove the passage, then the house.
      editor.RemovePassage(passage);
      editor.RemoveArea(House);

      // Assert: Removed.
      Assert.True(editor.Map.Areas[Attic - 1].Removed);
      AssertBoundsTightAndNoDanglingReferences(editor);
    }

    [Fact]
    public void RemoveArea_WithEntityAnchoredInside_Succeeds()
    {
      // Arrange: A prop in the kitchen.
      var editor = NewEditor();
      editor.AddEntity(new LilEntitySpec { Kind = EnEntityKind.Prop, Key = "prop.table", SpaceId = 1, Anchor = new LilPoint(1, 1, 0), Position = new Vector3(1.5f, 1.5f, 0.5f) });

      // Act: Remove the kitchen.
      editor.RemoveArea(Kitchen);

      // Assert: Removed; the entity stays, its anchor now unowned (a validator error, not an editor one).
      Assert.True(editor.Map.Areas[Kitchen - 1].Removed);
      Assert.False(editor.Map.Entities[0].Removed);
      Assert.Equal(0, editor.Map.Spaces[0].GetOwner(new LilPoint(1, 1, 0)));
    }

    [Fact]
    public void ReExpansion_AfterRemovingChildren_KeepsSeedsAndIndicesAfterTombstones()
    {
      // Arrange: The house's children's seeds.
      var editor = NewEditor();
      var house = editor.Map.Areas[House - 1];
      var kitchenSeed = editor.Map.Areas[Kitchen - 1].Seed;
      var wingSeed = editor.Map.Areas[Wing - 1].Seed;

      // Act: Remove both children, reset the house, add a new child.
      editor.RemoveArea(Kitchen);
      editor.RemoveArea(Wing);
      editor.ResetArea(House);
      var stateAfterReset = house.State;
      var hall = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = House });

      // Assert: Planned after reset; old seeds unchanged; the new child is index 2 and id Count.
      Assert.Equal(EnAreaState.Planned, stateAfterReset);
      Assert.Equal(kitchenSeed, editor.Map.Areas[Kitchen - 1].Seed);
      Assert.Equal(wingSeed, editor.Map.Areas[Wing - 1].Seed);
      Assert.Equal(SeedDerivation.Derive(house.Seed, 2), editor.Map.Areas[hall - 1].Seed);
      Assert.Equal(7, hall);
      Assert.Equal([Kitchen, Wing, hall], house.ChildIds);
      Assert.Equal(EnAreaState.Expanded, house.State);
    }

    [Fact]
    public void Live_AfterRemovals_SkipsRemovedInIdOrder()
    {
      // Arrange: Remove the kitchen and the attic.
      var editor = NewEditor();
      editor.RemoveArea(Kitchen);
      editor.RemoveArea(Attic);

      // Act: Enumerate live areas.
      var live = editor.Map.Areas.Live().Select(area => area.Id).ToArray();

      // Assert: The others, ascending.
      Assert.Equal([House, Wing, Bedroom, Yard], live);
    }

    [Fact]
    public void RemoveArea_UnknownOrRemoved_ThrowsArgumentException()
    {
      // Arrange: A removed kitchen.
      var editor = NewEditor();
      editor.RemoveArea(Kitchen);

      // Act/Assert: Rejected.
      AssertRejected<ArgumentException>(editor, () => editor.RemoveArea(Kitchen));
      AssertRejected<ArgumentException>(editor, () => editor.RemoveArea(0));
      AssertRejected<ArgumentException>(editor, () => editor.RemoveArea(99));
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
      AssertRejected<InvalidOperationException>(editor, () => editor.RemoveSpace(solid));
      AssertRejected<InvalidOperationException>(editor, () => editor.RemoveSpace(face));
      AssertRejected<InvalidOperationException>(editor, () => editor.RemoveSpace(2));
    }

    [Fact]
    public void RemoveSpace_WithLiveObjectButEmptyGrids_Throws()
    {
      // Arrange: Space 3 holds only a planned area (no cells).
      var editor = NewEditor();
      var space = editor.AddSpace();
      editor.AddArea(new LilAreaSpec { SpaceId = space });

      // Act/Assert: Refused.
      AssertRejected<InvalidOperationException>(editor, () => editor.RemoveSpace(space));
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
      Assert.True(editor.Map.Spaces[1].Removed);
      Assert.Null(editor.Map.Spaces[1].Bounds);
      Assert.Equal(1, Assert.Single(editor.Map.Pieces).SpaceId);
      Assert.Equal(3, editor.AddSpace());
      AssertBoundsTightAndNoDanglingReferences(editor);
    }

    [Fact]
    public void RemoveSpace_UnknownOrRemoved_ThrowsArgumentException()
    {
      // Arrange: An empty space, removed.
      var editor = NewEditor();
      var space = editor.AddSpace();
      editor.RemoveSpace(space);

      // Act/Assert: Rejected.
      AssertRejected<ArgumentException>(editor, () => editor.RemoveSpace(space));
      AssertRejected<ArgumentException>(editor, () => editor.RemoveSpace(0));
      AssertRejected<ArgumentException>(editor, () => editor.RemoveSpace(9));
    }
  }
}
