using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Editor;

/// <summary>
/// Tests <see cref="AreaTree"/> on hand-made area trees: the bounded ancestor walk, depths and "under", including
/// broken maps whose parents form a cycle.
/// </summary>
public sealed class AreaTreeTests
{
  /// <summary>
  /// Map whose areas have the given parents: area <c>i + 1</c> has parent <c>parents[i]</c> (0 for a root).
  /// Only ids and parents are set; child lists are not needed by the walks.
  /// </summary>
  private static LilMap Tree(params int[] parents)
  {
    var map = new LilMap();
    for (var index = 0; index < parents.Length; index++)
      map.Areas.Add(new LilMapArea { Id = index + 1, ParentId = parents[index] });
    return map;
  }

  /// <summary>Collects a walk into a list.</summary>
  private static List<int> Walk(LilMap map, int areaId)
  {
    var ids = new List<int>();
    foreach (var id in AreaTree.Ancestors(map, areaId)) ids.Add(id);
    return ids;
  }

  /// <summary>The ancestor walk.</summary>
  public sealed class AncestorsTests
  {
    [Fact]
    public void Ancestors_OfRoot_IsEmpty()
    {
      // Arrange: A lone root.
      var map = Tree(0);

      // Act/Assert: A root has no ancestors.
      Assert.Empty(Walk(map, 1));
    }

    [Fact]
    public void Ancestors_OfChain_AreNearestFirst()
    {
      // Arrange: 3 → 2 → 1 (root).
      var map = Tree(0, 1, 2);

      // Act/Assert: Parent first, root last; the start is not included.
      Assert.Equal([2, 1], Walk(map, 3));
    }

    [Fact]
    public void Ancestors_OnCycle_StopAfterAreaCount()
    {
      // Arrange: 1 ↔ 2.
      var map = Tree(2, 1);

      // Act: Walk up from area 1.
      var walk = AreaTree.Ancestors(map, 1);
      var ids = new List<int>();
      while (walk.MoveNext()) ids.Add(walk.Current);

      // Assert: Two steps (the area count), then the walk ends without passing a root.
      Assert.Equal([2, 1], ids);
      Assert.False(walk.ReachedRoot, "Walk should end without reaching a root.");
    }

    [Fact]
    public void Ancestors_UnderCycle_StopAfterAreaCount()
    {
      // Arrange: 3 hangs under the cycle 1 ↔ 2.
      var map = Tree(2, 1, 1);

      // Act/Assert: Three steps (the area count), cycling through 1 and 2.
      Assert.Equal([1, 2, 1], Walk(map, 3));
    }

    [Fact]
    public void Ancestors_SelfParent_StopAfterAreaCount()
    {
      // Arrange: Area 1 is its own parent, next to a root.
      var map = Tree(1, 0);

      // Act/Assert: Two steps, both on area 1.
      Assert.Equal([1, 1], Walk(map, 1));
    }
  }

  /// <summary>Depth and cycle detection.</summary>
  public sealed class TryGetDepthTests
  {
    [Fact]
    public void TryGetDepth_Root_IsZero()
    {
      // Act: Depth of a lone root.
      var found = AreaTree.TryGetDepth(Tree(0), 1, out var depth);

      // Assert: Reaches a root at once.
      Assert.True(found, "Depth of a root was not found.");
      Assert.Equal(0, depth);
    }

    [Fact]
    public void TryGetDepth_Chain_CountsAncestors()
    {
      // Act: Depth of the leaf of 3 → 2 → 1.
      var found = AreaTree.TryGetDepth(Tree(0, 1, 2), 3, out var depth);

      // Assert: Two ancestors.
      Assert.True(found, "Depth was not found.");
      Assert.Equal(2, depth);
    }

    [Fact]
    public void TryGetDepth_LongestPossibleChain_ReachesRoot()
    {
      // Arrange: One chain through all five areas: 5 → 4 → 3 → 2 → 1.
      var map = Tree(0, 1, 2, 3, 4);

      // Act: Depth of the deepest area.
      var found = AreaTree.TryGetDepth(map, 5, out var depth);

      // Assert: Depth Count − 1 still fits the step bound.
      Assert.True(found, "Depth was not found.");
      Assert.Equal(4, depth);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void TryGetDepth_OnOrUnderCycle_IsFalse(int areaId)
    {
      // Arrange: 3 hangs under the cycle 1 ↔ 2.
      var map = Tree(2, 1, 1);

      // Act/Assert: No root is reached.
      Assert.False(AreaTree.TryGetDepth(map, areaId, out _), $"Area {areaId} should have no depth.");
    }

    [Fact]
    public void TryGetDepth_SelfParent_IsFalse()
    {
      // Act/Assert: An area that is its own parent never reaches a root.
      Assert.False(AreaTree.TryGetDepth(Tree(1), 1, out _), "Self-parented area should have no depth.");
    }
  }

  /// <summary>Whether an area is under another.</summary>
  public sealed class IsUnderTests
  {
    /// <summary>Root 1 with children 2 and 3; 4 under 2.</summary>
    private static LilMap Sample() => Tree(0, 1, 1, 2);

    [Fact]
    public void IsUnder_Self_IsTrue()
    {
      // Act/Assert: An area is under itself.
      Assert.True(AreaTree.IsUnder(Sample(), 2, 2), "An area should be under itself.");
    }

    [Fact]
    public void IsUnder_AncestorAndRoot_AreTrue()
    {
      // Act/Assert: 4 is under its parent 2 and the root 1.
      Assert.True(AreaTree.IsUnder(Sample(), 4, 2), "Area 4 should be under area 2.");
      Assert.True(AreaTree.IsUnder(Sample(), 4, 1), "Area 4 should be under area 1.");
    }

    [Fact]
    public void IsUnder_ChildOrSibling_IsFalse()
    {
      // Act/Assert: 2 is not under its child 4 nor its sibling 3.
      Assert.False(AreaTree.IsUnder(Sample(), 2, 4), "Area 2 should not be under area 4.");
      Assert.False(AreaTree.IsUnder(Sample(), 2, 3), "Area 2 should not be under area 3.");
    }

    [Fact]
    public void IsUnder_NoOwner_IsFalse()
    {
      // Act/Assert: Id 0 (no owner) is under nothing, not even 0.
      Assert.False(AreaTree.IsUnder(Sample(), 0, 1), "No owner (0) should not be under area 1.");
      Assert.False(AreaTree.IsUnder(Sample(), 0, 0), "No owner (0) should not be under itself.");
    }

    [Fact]
    public void IsUnder_OnCycle_EndsAndFindsCycleMembers()
    {
      // Arrange: 3 hangs under the cycle 1 ↔ 2; 4 is a separate root.
      var map = Tree(2, 1, 1, 0);

      // Act/Assert: Areas on the cycle are under each other; nothing is under the separate root.
      Assert.True(AreaTree.IsUnder(map, 1, 2), "Area 1 should be under area 2.");
      Assert.True(AreaTree.IsUnder(map, 2, 1), "Area 2 should be under area 1.");
      Assert.True(AreaTree.IsUnder(map, 3, 2), "Area 3 should be under area 2.");
      Assert.False(AreaTree.IsUnder(map, 3, 4), "Area 3 should not be under area 4.");
    }
  }
}
