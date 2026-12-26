using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.OwnedRoot;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests <see cref="LevelMapEditor.FillChildren"/>: the default fill rule (child over parent, priority, lower
/// id on ties), leftovers, taking other areas' cells, growth, bounds and rejected claims.
/// </summary>
public sealed class LevelMapEditorDefaultFillTests
{
  #region Helpers

  /// <summary>
  /// Editor over <see cref="TestMaps.OwnedRoot"/> (a root leaf owning <see cref="ParentBox"/>), then expanded
  /// into children with the given priorities (ids 2, 3, ...). The expanded root still owns its cells: the
  /// state <c>FillChildren</c> resolves, so the result is not a valid map on purpose.
  /// </summary>
  private static (LevelMapEditor Editor, int[] Children) WithChildren(params int[] priorities)
  {
    var editor = OwnedRoot.CreateEditor();
    var root = Root;
    var children = priorities.Select(priority => editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = root, Priority = priority })).ToArray();
    return (editor, children);
  }

  /// <summary>Owner of a cell in space 1.</summary>
  private static int OwnerAt(LevelMapEditor editor, int x, int y, int z = 0) => editor.Map.Spaces[0].GetOwner(new LilPoint(x, y, z));

  #endregion

  /// <summary>Who gets a cell.</summary>
  public sealed class RuleTests
  {
    [Fact]
    public void FillChildren_ChildOverridesParent_AndLeftoversBecomeFree()
    {
      // Arrange: One child claiming the left half.
      var (editor, children) = WithChildren(0);

      // Act: Fill.
      editor.FillChildren(1, [new LilOwnerClaim(children[0], Box(0, 0, 0, 4, 3, 0))]);

      // Assert: The left half is the child's, the right half free; the parent owns nothing.
      Assert.Equal(children[0], OwnerAt(editor, 0, 0));
      Assert.Equal(children[0], OwnerAt(editor, 4, 3));
      Assert.Equal(0, OwnerAt(editor, 5, 0));
      Assert.Equal(0, OwnerAt(editor, 9, 3));
      editor.Map.Spaces[0].ForEachOwner(ParentBox, (_, owner) => Assert.NotEqual(1, owner));
    }

    [Fact]
    public void FillChildren_ClaimReachingChunksWithoutOwners_FillsThem()
    {
      // Arrange: One child; nobody owns anything beyond the first chunk.
      var (editor, children) = WithChildren(0);
      var far = 2 * ChunkAddressing.ChunkSizeX;

      // Act: Claim a strip across three chunks.
      editor.FillChildren(1, [new LilOwnerClaim(children[0], Box(0, 0, 0, far, 0, 0))]);

      // Assert: The whole strip is the child's, nothing beside it.
      for (var x = 0; x <= far; x++) Assert.True(OwnerAt(editor, x, 0) == children[0], $"Cell {x}: owner {OwnerAt(editor, x, 0)}.");
      Assert.Equal(0, OwnerAt(editor, far + 1, 0));
      Assert.Equal(0, OwnerAt(editor, far, 1));
    }

    [Fact]
    public void FillChildren_AcrossNegativeCoordinates_FillsEveryCell()
    {
      // Arrange: One child claiming a box far below the origin on every axis.
      var (editor, children) = WithChildren(0);
      var claim = Box(-20, -19, -18, -3, -2, -1);

      // Act: Fill.
      editor.FillChildren(1, [new LilOwnerClaim(children[0], claim)]);

      // Assert: The child owns the box and nothing else; the parent's own cells are free.
      var owned = 0;
      editor.Map.Spaces[0].ForEachOwner(Box(-24, -24, -24, 12, 12, 2), (cell, owner) =>
      {
        Assert.True(owner == (claim.Contains(cell) ? children[0] : 0), $"Cell {cell}: owner {owner}.");
        if (owner != 0) owned++;
      });
      Assert.True(owned == claim.Size.X * claim.Size.Y * claim.Size.Z, $"{owned} cells owned.");
    }

    [Fact]
    public void FillChildren_HigherPriorityWins()
    {
      // Arrange: A low-priority child over everything, a high-priority one in the middle.
      var (editor, children) = WithChildren(0, 5);

      // Act: Fill.
      editor.FillChildren(1, [new LilOwnerClaim(children[0], ParentBox), new LilOwnerClaim(children[1], Box(3, 0, 0, 5, 3, 0))]);

      // Assert: The middle belongs to the higher priority, the rest to the other child.
      Assert.Equal(children[1], OwnerAt(editor, 4, 2));
      Assert.Equal(children[0], OwnerAt(editor, 2, 2));
      Assert.Equal(children[0], OwnerAt(editor, 6, 2));
    }

    [Fact]
    public void FillChildren_EqualPriority_LowerIdWins()
    {
      // Arrange: Two equal children claiming the same box.
      var (editor, children) = WithChildren(1, 1);

      // Act: Fill, listing the higher id first.
      editor.FillChildren(1, [new LilOwnerClaim(children[1], ParentBox), new LilOwnerClaim(children[0], ParentBox)]);

      // Assert: The lower id owns every cell.
      editor.Map.Spaces[0].ForEachOwner(ParentBox, (_, owner) => Assert.Equal(children[0], owner));
    }

    [Fact]
    public void FillChildren_ReservedChild_KeepsGapOwned()
    {
      // Arrange: A room and a reserved duct child.
      var editor = OwnedRoot.CreateEditor();
      var root = Root;
      var room = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = root });
      var duct = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = root, Role = EnAreaRole.Reserved });

      // Act: The room takes most, the duct the last column.
      editor.FillChildren(root, [new LilOwnerClaim(room, Box(0, 0, 0, 8, 3, 0)), new LilOwnerClaim(duct, Box(9, 0, 0, 9, 3, 0))]);

      // Assert: No free cell is left.
      editor.Map.Spaces[0].ForEachOwner(ParentBox, (_, owner) => Assert.NotEqual(0, owner));
      Assert.Equal(duct, OwnerAt(editor, 9, 1));
    }

    [Fact]
    public void FillChildren_TakesOtherAreasCellsAndFreeVoid()
    {
      // Arrange: A neighbor root owning cells next to the parent; a child claiming over both and beyond.
      var (editor, children) = WithChildren(0);
      var stranger = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      editor.FillOwners(1, Box(10, 0, 0, 11, 3, 0), stranger);

      // Act: The child claims from the parent's volume across the stranger into free void.
      editor.FillChildren(1, [new LilOwnerClaim(children[0], Box(0, 0, 0, 13, 0, 0))]);

      // Assert: The claimed row is the child's, the stranger's cells included; the stranger keeps the rest and its bounds shrink.
      for (var x = 0; x <= 13; x++) Assert.Equal(children[0], OwnerAt(editor, x, 0));
      Assert.Equal(stranger, OwnerAt(editor, 10, 1));
      Assert.Equal(Box(10, 1, 0, 11, 3, 0), editor.Map.Areas[stranger - 1].Bounds);
    }

    [Fact]
    public void FillChildren_ResultDoesNotDependOnClaimOrder()
    {
      // Arrange: Two editors with three overlapping children of mixed priorities.
      var (first, children) = WithChildren(2, 0, 2);
      var (second, _) = WithChildren(2, 0, 2);
      LilOwnerClaim[] claims =
      [
        new(children[0], Box(0, 0, 0, 5, 3, 0)),
        new(children[1], Box(0, 0, 0, 9, 3, 0)),
        new(children[2], Box(4, 1, 0, 12, 2, 0)),
      ];

      // Act: Fill with the claims in two orders.
      first.FillChildren(1, claims);
      second.FillChildren(1, claims.Reverse().ToArray());

      // Assert: Identical maps.
      DeepAssert.Equal(first.Map, second.Map);
    }
  }

  /// <summary>Bounds after filling.</summary>
  public sealed class BoundsTests
  {
    [Fact]
    public void FillChildren_LeavesBoundsTight()
    {
      // Arrange: Two children, one claiming outside the parent's old volume.
      var (editor, children) = WithChildren(0, 1);

      // Act: Fill.
      editor.FillChildren(1, [new LilOwnerClaim(children[0], Box(0, 0, 0, 3, 1, 0)), new LilOwnerClaim(children[1], Box(2, 0, 0, 4, 5, 1))]);

      // Assert: Children have tight boxes; the parent covers both; the right part of the old volume is free.
      var areas = editor.Map.Areas;
      Assert.Equal(Box(0, 0, 0, 1, 1, 0), areas[children[0] - 1].Bounds);
      Assert.Equal(Box(2, 0, 0, 4, 5, 1), areas[children[1] - 1].Bounds);
      Assert.Equal(Box(0, 0, 0, 4, 5, 1), areas[0].Bounds);
      Assert.Equal(Box(0, 0, 0, 4, 5, 1), editor.Map.Spaces[0].Bounds);
    }

    [Fact]
    public void FillChildren_EmptyClaims_FreesParentCells()
    {
      // Arrange: A parent whose child claims nothing.
      var (editor, _) = WithChildren(0);

      // Act: Fill with no claims.
      editor.FillChildren(1, []);

      // Assert: Everything is free; all bounds are gone.
      Assert.Null(editor.Map.Areas[0].Bounds);
      Assert.Null(editor.Map.Spaces[0].Bounds);
    }
  }

  /// <summary>Rejected claims.</summary>
  public sealed class RejectionTests
  {
    [Fact]
    public void FillChildren_BadClaims_ThrowAndChangeNothing()
    {
      // Arrange: Children 2 and 3; 3 gets a child of its own; a removed child 5; a root 6; a child 7 in space 2.
      var (editor, children) = WithChildren(0, 0);
      var grandchild = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = children[1] });
      var removed = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = 1 });
      editor.Map.Areas[removed - 1].Removed = true;
      var otherRoot = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      var space2 = editor.AddSpace();
      var elsewhere = editor.AddArea(new LilAreaSpec { SpaceId = space2, ParentId = 1 });
      var good = new LilOwnerClaim(children[0], Box(0, 0, 0, 1, 1, 0));
      var map = editor.Map;

      // Act/Assert: Each bad claim (listed after a good one) is rejected before anything is written.
      EditorAssert.Rejected<ArgumentException>(map, () => editor.FillChildren(1, [good, new LilOwnerClaim(99, ParentBox)]));
      EditorAssert.Rejected<ArgumentException>(map, () => editor.FillChildren(1, [good, new LilOwnerClaim(removed, ParentBox)]));
      EditorAssert.Rejected<ArgumentException>(map, () => editor.FillChildren(1, [good, new LilOwnerClaim(otherRoot, ParentBox)]));
      EditorAssert.Rejected<ArgumentException>(map, () => editor.FillChildren(1, [good, new LilOwnerClaim(grandchild, ParentBox)]));
      EditorAssert.Rejected<ArgumentException>(map, () => editor.FillChildren(1, [good, new LilOwnerClaim(elsewhere, ParentBox)]));
      EditorAssert.Rejected<ArgumentException>(map,
        () => editor.FillChildren(1, [good, new LilOwnerClaim(children[0], new LilBox(default, new LilPoint(0, 1, 1)))]));
      EditorAssert.Rejected<InvalidOperationException>(map, () => editor.FillChildren(1, [good, new LilOwnerClaim(children[1], ParentBox)]));
      EditorAssert.Rejected<ArgumentException>(map, () => editor.FillChildren(99, [good]));
      Assert.Throws<ArgumentNullException>(() => editor.FillChildren(1, null!));
    }
  }
}
