using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps;
using House = LostInLimbo.LevelGen.Tests.Helpers.TestMaps.HouseTree;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Editor;

/// <summary>
/// Tests <see cref="BoundsTracker"/>: construction rebuilds tight bounds from the grids (which areas count a cell),
/// and owner changes keep them tight. Uses <see cref="HouseTree"/>: House (1) → Kitchen (2), Wing (3) → Bedroom (4),
/// Attic (5, space 2); root Yard (6).
/// </summary>
public sealed class BoundsTrackerTests
{
  /// <summary>Construction from the grids.</summary>
  public sealed class BuildTests
  {
    [Fact]
    public void New_NestedAreas_AncestorBoundsCoverDescendantCells()
    {
      // Arrange: The house tree with every stored bounds wiped.
      var map = WipedHouse();

      // Act: Rebuild the counts.
      _ = new BoundsTracker(map, "map");

      // Assert: Leaves cover their cells; House covers Kitchen and Bedroom.
      Assert.True(Box(0, 0, 0, 1, 3, 0) == Area(map, House.Kitchen).Bounds, "Kitchen covers its own cells.");
      Assert.True(Box(2, 0, 0, 3, 3, 0) == Area(map, House.Bedroom).Bounds, "Bedroom covers its own cells.");
      Assert.True(Box(0, 0, 0, 3, 3, 0) == Area(map, House.House).Bounds, "House covers both descendants in its space.");
      Assert.True(Box(4, 0, 0, 5, 3, 0) == Area(map, House.Yard).Bounds, "Root Yard covers its cells.");
      BoundsHelpers.AssertBoundsTight(map);
    }

    [Fact]
    public void New_AncestorInOtherSpace_NotCounted()
    {
      // Arrange: The house tree with wiped bounds; Attic (space 2) lies under Wing (space 1).
      var map = WipedHouse();

      // Act: Rebuild the counts.
      _ = new BoundsTracker(map, "map");

      // Assert: Wing covers Bedroom only; Attic counts for itself and for space 2.
      Assert.True(Box(2, 0, 0, 3, 3, 0) == Area(map, House.Wing).Bounds, "Wing ignores the cells of Attic in another space.");
      Assert.True(Box(0, 0, 0, 1, 1, 0) == Area(map, House.Attic).Bounds, "Attic covers its own cells.");
      Assert.True(Box(0, 0, 0, 1, 1, 0) == map.Spaces[1].Bounds, "Space 2 covers Attic's owned cells.");
    }

    [Fact]
    public void New_RemovedMiddleAncestor_SkippedButGrandparentCounts()
    {
      // Arrange: Wing removed by hand while Bedroom still points to it.
      var map = WipedHouse();
      Area(map, House.Wing).Removed = true;

      // Act: Rebuild the counts.
      _ = new BoundsTracker(map, "map");

      // Assert: Wing has no bounds; House still counts Bedroom through it.
      Assert.Null(Area(map, House.Wing).Bounds);
      Assert.True(Box(0, 0, 0, 3, 3, 0) == Area(map, House.House).Bounds, "House still counts Bedroom's cells past the removed Wing.");
    }

    [Fact]
    public void New_OwnerInOtherSpaceThanCell_CountedForItselfOnly()
    {
      // Arrange: A space-2 cell owned by Bedroom (a space-1 area): a broken map.
      var map = WipedHouse();
      map.Spaces[1].WriteOwner(new LilPoint(5, 5, 0), House.Bedroom);

      // Act: Rebuild the counts.
      _ = new BoundsTracker(map, "map");

      // Assert: Bedroom grows to the stray cell; its ancestors do not.
      Assert.True(Box(2, 0, 0, 5, 5, 0) == Area(map, House.Bedroom).Bounds, "Bedroom counts the stray cell for itself.");
      Assert.True(Box(2, 0, 0, 3, 3, 0) == Area(map, House.Wing).Bounds, "Wing does not count the stray cell.");
      Assert.True(Box(0, 0, 0, 3, 3, 0) == Area(map, House.House).Bounds, "House does not count the stray cell.");
      Assert.True(Box(0, 0, 0, 5, 5, 0) == map.Spaces[1].Bounds, "Space 2 counts the stray cell as in use.");
    }

    [Fact]
    public void New_OwnerInOtherSpaceThanCell_AncestorsInCellSpaceNotCounted()
    {
      // Arrange: A space-1 cell owned by Attic (a space-2 area under Wing and House, both in space 1): a broken map.
      var map = WipedHouse();
      map.Spaces[0].WriteOwner(new LilPoint(9, 9, 0), House.Attic);

      // Act: Rebuild the counts.
      _ = new BoundsTracker(map, "map");

      // Assert: Attic counts the stray cell; Wing and House, though in the cell's space, do not.
      Assert.True(Box(0, 0, 0, 9, 9, 0) == Area(map, House.Attic).Bounds, "Attic counts the stray cell for itself.");
      Assert.True(Box(2, 0, 0, 3, 3, 0) == Area(map, House.Wing).Bounds, "Wing does not count the stray cell.");
      Assert.True(Box(0, 0, 0, 3, 3, 0) == Area(map, House.House).Bounds, "House does not count the stray cell.");
    }

    [Fact]
    public void New_OwnedEmptyCell_CountsForSpace()
    {
      // Arrange: The house tree has owned cells but no geometry.
      var map = WipedHouse();

      // Act: Rebuild the counts.
      _ = new BoundsTracker(map, "map");

      // Assert: Space 1 covers every owned cell.
      Assert.True(Box(0, 0, 0, 5, 3, 0) == map.Spaces[0].Bounds, "Owned empty cells are in use.");
    }

    [Fact]
    public void New_FilledOwnedCell_CountedOnceForSpace()
    {
      // Arrange: A filled cell inside Yard and an unowned filled cell; then a fresh editor rebuilds the counts.
      var editor = House.CreateEditor();
      editor.SetCell(1, new LilPoint(5, 3, 0), LilCell.Solid());
      editor.SetCell(1, new LilPoint(-2, 0, 0), LilCell.Solid());
      editor = new LevelMapEditor(editor.Map, House.WorldSeed);

      // Act: Free Yard's cells and empty the filled one inside it.
      editor.FillOwners(1, Box(4, 0, 0, 5, 3, 0), 0);
      editor.SetCell(1, new LilPoint(5, 3, 0), LilCell.Empty);

      // Assert: Space 1 shrinks back past the freed columns; a double count would keep it.
      Assert.True(Box(-2, 0, 0, 3, 3, 0) == editor.Map.Spaces[0].Bounds, "The filled owned cell was counted once.");
      BoundsHelpers.AssertBoundsTight(editor.Map);
    }
  }

  /// <summary>Incremental updates.</summary>
  public sealed class ChangeTests
  {
    [Fact]
    public void ChangeOwner_MovesCellsBetweenSubtrees_UpdatesBothBounds()
    {
      // Arrange: The house tree.
      var editor = House.CreateEditor();

      // Act: Give Kitchen's cells to Bedroom.
      editor.FillOwners(1, Box(0, 0, 0, 1, 3, 0), House.Bedroom);

      // Assert: Kitchen is empty; Wing grows; House is unchanged.
      Assert.Null(Area(editor.Map, House.Kitchen).Bounds);
      Assert.True(Box(0, 0, 0, 3, 3, 0) == Area(editor.Map, House.Wing).Bounds, "Wing gains Kitchen's former cells.");
      Assert.True(Box(0, 0, 0, 3, 3, 0) == Area(editor.Map, House.House).Bounds, "House keeps the same cells.");
      BoundsHelpers.AssertBoundsTight(editor.Map);
    }
  }

  /// <summary>The house tree with every stored bounds set to null.</summary>
  private static LilMap WipedHouse()
  {
    var map = House.Create();
    map.Areas.ForEach(area => area.Bounds = null);
    map.Spaces.ForEach(space => space.Bounds = null);
    return map;
  }

  /// <summary>Area by id.</summary>
  private static LilMapArea Area(LilMap map, int id) => map.Areas[id - 1];
}
