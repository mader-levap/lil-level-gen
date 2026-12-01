using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.PlannedTree;

using static LostInLimbo.LevelGen.Tests.Helpers.BoundsHelpers;
namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests the ownership writes of <see cref="LevelMapEditor"/> (<c>SetOwner</c>, <c>FillOwners</c>): area and
/// space bounds stay tight, and rejected writes change nothing.
/// </summary>
public sealed class LevelMapEditorOwnershipTests
{
  #region Helpers

  /// <summary>Editor over a fresh <see cref="TestMaps.PlannedTree"/> map (layout: see there).</summary>
  private static LevelMapEditor NewEditor() => TestMaps.PlannedTree.CreateEditor();

  /// <summary>Asserts that an action throws <typeparamref name="TException"/> and leaves the map unchanged.</summary>
  private static void AssertRejected<TException>(LilMap map, Action act) where TException : Exception
  {
    var before = WorldCopy.Copy(new LilWorld { Map = map })!.Map;
    Assert.Throws<TException>(act);
    DeepAssert.Equal(before, map);
  }

  #endregion

  /// <summary>Area and space bounds on ownership writes.</summary>
  public sealed class OwnershipBoundsTests
  {
    [Fact]
    public void SetOwner_Claiming_GrowsLeafEveryAncestorAndSpace()
    {
      // Arrange: Editor with the tree.
      var editor = NewEditor();
      var areas = editor.Map.Areas;

      // Act: B1 claims two cells far apart.
      editor.SetOwner(1, new LilPoint(-3, 0, 0), LeafB1);
      editor.SetOwner(1, new LilPoint(4, 2, -1), LeafB1);

      // Assert: B1, B, the root and the space share the tight box; A has none.
      var expected = Box(-3, 0, -1, 4, 2, 0);
      Assert.Equal(expected, areas[LeafB1 - 1].Bounds);
      Assert.Equal(expected, areas[NodeB - 1].Bounds);
      Assert.Equal(expected, areas[Root - 1].Bounds);
      Assert.Equal(expected, editor.Map.Spaces[0].Bounds);
      Assert.Null(areas[LeafA - 1].Bounds);
    }

    [Fact]
    public void SetOwner_LosingCells_ShrinksAndEndsAtNull()
    {
      // Arrange: B1 owns two cells.
      var editor = NewEditor();
      editor.SetOwner(1, new LilPoint(0, 0, 0), LeafB1);
      editor.SetOwner(1, new LilPoint(9, 0, 0), LeafB1);

      // Act: Free the far cell, then the last one.
      editor.SetOwner(1, new LilPoint(9, 0, 0), 0);
      var afterFirst = editor.Map.Areas[LeafB1 - 1].Bounds;
      editor.SetOwner(1, new LilPoint(0, 0, 0), 0);

      // Assert: Shrunk to one cell, then gone everywhere.
      Assert.Equal(LilBox.FromCell(default), afterFirst);
      Assert.All(editor.Map.Areas, area => Assert.Null(area.Bounds));
      Assert.Null(editor.Map.Spaces[0].Bounds);
    }

    [Fact]
    public void SetOwner_MovingCellBetweenSiblings_UpdatesBothAndKeepsParent()
    {
      // Arrange: B1 and B2 each own one cell.
      var editor = NewEditor();
      editor.SetOwner(1, new LilPoint(0, 0, 0), LeafB1);
      editor.SetOwner(1, new LilPoint(5, 0, 0), LeafB2);
      var parentBefore = editor.Map.Areas[NodeB - 1].Bounds;

      // Act: Hand B2's cell to B1.
      editor.SetOwner(1, new LilPoint(5, 0, 0), LeafB1);

      // Assert: B1 grew, B2 lost everything, the common parent is unchanged.
      Assert.Equal(Box(0, 0, 0, 5, 0, 0), editor.Map.Areas[LeafB1 - 1].Bounds);
      Assert.Null(editor.Map.Areas[LeafB2 - 1].Bounds);
      Assert.Equal(parentBefore, editor.Map.Areas[NodeB - 1].Bounds);
    }

    [Fact]
    public void SetOwner_InChildSpace_SkipsAncestorsInOtherSpaces()
    {
      // Arrange: A leaf in space 2 under A... A is a leaf in space 1, so add a child to it in space 2.
      var editor = NewEditor();
      var inside = editor.AddArea(new LilAreaSpec { SpaceId = 2, ParentId = LeafA });

      // Act: The space-2 leaf claims a cell.
      editor.SetOwner(2, new LilPoint(1, 1, 1), inside);

      // Assert: It and space 2 get bounds; its space-1 ancestors don't.
      Assert.Equal(LilBox.FromCell(new LilPoint(1, 1, 1)), editor.Map.Areas[inside - 1].Bounds);
      Assert.Equal(LilBox.FromCell(new LilPoint(1, 1, 1)), editor.Map.Spaces[1].Bounds);
      Assert.Null(editor.Map.Areas[LeafA - 1].Bounds);
      Assert.Null(editor.Map.Areas[Root - 1].Bounds);
      Assert.Null(editor.Map.Spaces[0].Bounds);
    }

    [Fact]
    public void FillOwners_ClaimsWholeBox()
    {
      // Arrange: Editor with the tree.
      var editor = NewEditor();
      var box = Box(-17, -1, -2, 2, 3, 5);

      // Act: A claims a box across chunk borders.
      editor.FillOwners(1, box, LeafA);

      // Assert: Owner and bounds cover the box.
      Assert.Equal(box, editor.Map.Areas[LeafA - 1].Bounds);
      Assert.Equal(LeafA, editor.Map.Spaces[0].GetOwner(new LilPoint(-17, 3, 5)));
      AssertBoundsTight(editor.Map);
    }

    [Fact]
    public void CellStillInUse_KeepsSpaceBounds()
    {
      // Arrange: A solid cell owned by A.
      var editor = NewEditor();
      var cell = new LilPoint(3, 3, 3);
      editor.SetCell(1, cell, LilCell.Solid());
      editor.SetOwner(1, cell, LeafA);

      // Act: Swap the owner, then empty the cell while it stays owned.
      editor.SetOwner(1, cell, LeafB1);
      editor.SetCell(1, cell, LilCell.Empty);
      var stillOwned = editor.Map.Spaces[0].Bounds;
      editor.SetOwner(1, cell, 0);

      // Assert: In use while owned or solid; free and empty at the end.
      Assert.Equal(LilBox.FromCell(cell), stillOwned);
      Assert.Null(editor.Map.Spaces[0].Bounds);
    }
  }


  /// <summary>Rejected ownership writes.</summary>
  public sealed class RejectionTests
  {
    [Fact]
    public void OwnerWrites_InvalidArea_Throw()
    {
      // Arrange: Editor with the tree, a removed leaf and a leaf in space 2.
      var editor = NewEditor();
      var removed = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = NodeB });
      editor.Map.Areas[removed - 1].Removed = true;
      var inside = editor.AddArea(new LilAreaSpec { SpaceId = 2 });
      var cell = new LilPoint(0, 0, 0);

      // Act/Assert: Unknown, removed and foreign-space areas, and non-leaves.
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetOwner(1, cell, 99));
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetOwner(1, cell, removed));
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetOwner(1, cell, inside));
      AssertRejected<InvalidOperationException>(editor.Map, () => editor.SetOwner(1, cell, NodeB));
      AssertRejected<InvalidOperationException>(editor.Map, () => editor.FillOwners(1, Box(0, 0, 0, 2, 2, 2), Root));
    }

    [Fact]
    public void OwnerWrites_OutsideLimitsOrInBadSpace_Throw()
    {
      // Arrange: Editor with the tree and a removed space 3.
      var editor = NewEditor();
      var removed = editor.AddSpace();
      editor.Map.Spaces[removed - 1].Removed = true;
      var beyond = new LilPoint(CoordinateLimits.MaxCoordinate, 0, 0);
      var tooBig = new LilBox(new LilPoint(CoordinateLimits.MaxCoordinate - 1, 0, 0), new LilPoint(2, 1, 1));

      // Act/Assert: Coordinates beyond the limits.
      AssertRejected<ArgumentOutOfRangeException>(editor.Map, () => editor.SetOwner(1, beyond, LeafA));
      AssertRejected<ArgumentException>(editor.Map, () => editor.FillOwners(1, tooBig, LeafA));

      // Act/Assert: Unknown and removed spaces.
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetOwner(9, default, 0));
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetOwner(removed, default, 0));
    }
  }
}
