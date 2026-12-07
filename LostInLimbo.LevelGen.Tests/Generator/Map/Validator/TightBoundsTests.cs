using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.HouseTree;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Validator;

/// <summary>
/// Tests <see cref="TightBounds.OfAreas"/> on <see cref="TestMaps.HouseTree"/>: House (1) → Kitchen (2), Wing (3)
/// → Bedroom (4), Attic (5, space 2); Yard (6), a root.
/// </summary>
public sealed class TightBoundsTests
{
  /// <summary>A box from inclusive min and max corners.</summary>
  private static LilBox Box(int x0, int y0, int z0, int x1, int y1, int z1) => TestMaps.Box(x0, y0, z0, x1, y1, z1);

  /// <summary>Asserts the box of one area.</summary>
  private static void AssertBox(LilBox?[] boxes, int areaId, LilBox? expected)
  {
    // Assert: The area's box matches.
    Assert.True(boxes[areaId - 1] == expected, $"Area {areaId}: expected {expected?.ToString() ?? "null"}, got {boxes[areaId - 1]?.ToString() ?? "null"}.");
  }

  [Fact]
  public void OfAreas_NestedTree_AncestorsInCellSpaceCoverDescendants()
  {
    // Arrange: The house tree as built.
    var map = Create();

    // Act: Compute the boxes.
    var boxes = TightBounds.OfAreas(map, CancellationToken.None);

    // Assert: Leaves own their cells; Wing covers Bedroom but not Attic (space 2); House covers both rooms.
    AssertBox(boxes, Kitchen, Box(0, 0, 0, 1, 3, 0));
    AssertBox(boxes, Bedroom, Box(2, 0, 0, 3, 3, 0));
    AssertBox(boxes, Attic, Box(0, 0, 0, 1, 1, 0));
    AssertBox(boxes, Wing, Box(2, 0, 0, 3, 3, 0));
    AssertBox(boxes, House, Box(0, 0, 0, 3, 3, 0));
    AssertBox(boxes, Yard, Box(4, 0, 0, 5, 3, 0));
  }

  [Fact]
  public void OfAreas_OwnerCellsInSeveralChunks_MergesThem()
  {
    // Arrange: A far kitchen cell in another chunk, and a negative one.
    var map = Create();
    map.Spaces[0].WriteOwner(new LilPoint(40, 1, 0), Kitchen);
    map.Spaces[0].WriteOwner(new LilPoint(-20, 2, 1), Kitchen);

    // Act: Compute the boxes.
    var boxes = TightBounds.OfAreas(map, CancellationToken.None);

    // Assert: Kitchen and House span all chunks.
    AssertBox(boxes, Kitchen, Box(-20, 0, 0, 40, 3, 1));
    AssertBox(boxes, House, Box(-20, 0, 0, 40, 3, 1));
  }

  [Fact]
  public void OfAreas_OwnerInOtherSpaceThanCell_CountsForOwnerAlone()
  {
    // Arrange: A cell of space 1 owned by Attic (space 2), as a broken map may have it.
    var map = Create();
    map.Spaces[0].WriteOwner(new LilPoint(7, 1, 0), Attic);

    // Act: Compute the boxes.
    var boxes = TightBounds.OfAreas(map, CancellationToken.None);

    // Assert: Attic's box takes the cell; its ancestors in space 1 do not.
    AssertBox(boxes, Attic, Box(0, 0, 0, 7, 1, 0));
    AssertBox(boxes, Wing, Box(2, 0, 0, 3, 3, 0));
    AssertBox(boxes, House, Box(0, 0, 0, 3, 3, 0));
  }

  [Fact]
  public void OfAreas_AncestorInOtherSpace_SkippedWalkGoesOn()
  {
    // Arrange: Bedroom hangs under Attic (space 2), which hangs under Wing.
    var map = Create();
    map.Areas[Bedroom - 1].ParentId = Attic;

    // Act: Compute the boxes.
    var boxes = TightBounds.OfAreas(map, CancellationToken.None);

    // Assert: Attic keeps its own cells; Wing and House above it still cover Bedroom.
    AssertBox(boxes, Attic, Box(0, 0, 0, 1, 1, 0));
    AssertBox(boxes, Wing, Box(2, 0, 0, 3, 3, 0));
    AssertBox(boxes, House, Box(0, 0, 0, 3, 3, 0));
  }

  [Fact]
  public void OfAreas_RemovedOrEmptyArea_HasNoBox()
  {
    // Arrange: Yard is marked removed (its cells stay); a new area owns nothing.
    var map = Create();
    map.Areas[Yard - 1].Removed = true;
    map.Areas.Add(new LilMapArea { Id = map.Areas.Count + 1, SpaceId = 1 });

    // Act: Compute the boxes.
    var boxes = TightBounds.OfAreas(map, CancellationToken.None);

    // Assert: Neither has a box.
    AssertBox(boxes, Yard, null);
    AssertBox(boxes, map.Areas.Count, null);
  }

  [Fact]
  public void OfAreas_WhenCancelled_ThrowsOperationCanceledException()
  {
    // Arrange: Already cancelled token.
    var map = Create();
    using var cancellation = new CancellationTokenSource();
    cancellation.Cancel();

    // Act + Assert: Cancellation respected.
    Assert.ThrowsAny<OperationCanceledException>(() => TightBounds.OfAreas(map, cancellation.Token));
  }
}
