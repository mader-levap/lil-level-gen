using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api;

/// <summary>
/// Tests <see cref="LevelMapEditor.AddArea"/>, <see cref="LevelMapEditor.FinalizeArea"/> and
/// <see cref="LevelMapEditor.ResetArea"/>: ids, links, depth, seeds, strings and state transitions.
/// </summary>
public sealed class LevelMapEditorAreaTests
{
  /// <summary>World seed shared by the tests.</summary>
  private const long WorldSeed = 1234;

  /// <summary>Editor on a new map with one space (id 1).</summary>
  private static LevelMapEditor NewEditor()
  {
    var editor = new LevelMapEditor(new LilMap(), WorldSeed);
    editor.AddSpace();
    return editor;
  }

  /// <summary>Spec of an area in space 1 under the given parent.</summary>
  private static LilAreaSpec Spec(int parentId = 0) => new() { SpaceId = 1, ParentId = parentId };

  /// <summary>Asserts that an action throws <typeparamref name="TException"/> and leaves the map unchanged.</summary>
  private static void AssertRejected<TException>(LilMap map, Action act) where TException : Exception
  {
    var before = WorldCopy.Copy(new LilWorld { Map = map })!.Map;
    Assert.Throws<TException>(act);
    DeepAssert.Equal(before, map);
  }

  /// <summary>Ids, links and depth.</summary>
  public sealed class LinkTests
  {
    [Fact]
    public void AddArea_AssignsIdsDepthAndChildLinks()
    {
      // Arrange: Editor with one space.
      var editor = NewEditor();

      // Act: A root with two children and a grandchild.
      var root = editor.AddArea(Spec());
      var first = editor.AddArea(Spec(root));
      var second = editor.AddArea(Spec(root));
      var grandchild = editor.AddArea(Spec(first));

      // Assert: Ids are Count + 1, depths follow the tree, children are appended in order.
      Assert.Equal([1, 2, 3, 4], new[] { root, first, second, grandchild });
      var areas = editor.Map.Areas;
      Assert.Equal([0, 1, 1, 2], areas.Select(area => area.Depth));
      Assert.Equal([0, 1, 1, 2], areas.Select(area => area.ParentId));
      Assert.Equal([2, 3], areas[0].ChildIds);
      Assert.Equal([4], areas[1].ChildIds);
      Assert.Empty(areas[2].ChildIds);
    }

    [Fact]
    public void AddArea_ChildInAnotherSpace_IsAllowed()
    {
      // Arrange: Editor with two spaces and a root in space 1.
      var editor = NewEditor();
      var inside = editor.AddSpace();
      var root = editor.AddArea(Spec());

      // Act: A child in space 2 (a room bigger on the inside).
      var child = editor.AddArea(new LilAreaSpec { SpaceId = inside, ParentId = root });

      // Assert: Linked like any child.
      Assert.Equal(inside, editor.Map.Areas[child - 1].SpaceId);
      Assert.Equal([child], editor.Map.Areas[root - 1].ChildIds);
    }

    [Fact]
    public void AddArea_CopiesSpecFieldsAndInternsStrings()
    {
      // Arrange: Editor with one space.
      var editor = NewEditor();
      var nodeA = new Guid("00000000-0000-0000-0000-000000000002");
      var nodeB = new Guid("00000000-0000-0000-0000-000000000001");

      // Act: An area with every caller-set field.
      var id = editor.AddArea(new LilAreaSpec
      {
        SpaceId = 1, Priority = 3, Role = EnAreaRole.Reserved, Theme = "home", Subtheme = "flat", Zone = "kitchen", Builder = "simple",
        Tags = ["storey", "flat", "entrance"], GraphNodeIds = [nodeA, nodeB],
      });

      // Assert: Fields copied; strings interned; tags sorted by string id, node ids sorted.
      var area = editor.Map.Areas[id - 1];
      Assert.Equal(3, area.Priority);
      Assert.Equal(EnAreaRole.Reserved, area.Role);
      Assert.Equal(["home", "flat", "kitchen", "simple"], new[] { area.Theme, area.Subtheme, area.Zone, area.Builder }.Select(stringId => editor.Map.Strings[stringId]));
      Assert.Equal(["storey", "flat", "entrance"], area.Tags.Select(stringId => editor.Map.Strings[stringId]));
      Assert.Equal(area.Tags.Order(), area.Tags);
      Assert.Equal([nodeB, nodeA], area.GraphNodeIds);
    }

    [Fact]
    public void AddArea_UnsetStrings_AreZero()
    {
      // Arrange: Editor with one space.
      var editor = NewEditor();

      // Act: An area with null and empty strings.
      var id = editor.AddArea(Spec() with { Theme = "", Zone = null });

      // Assert: Nothing set, nothing interned.
      var area = editor.Map.Areas[id - 1];
      Assert.Equal(0, area.Theme + area.Subtheme + area.Zone + area.Builder);
      Assert.Single(editor.Map.Strings);
    }
  }

  /// <summary>Seed derivation.</summary>
  public sealed class SeedTests
  {
    [Fact]
    public void AddArea_RootSeeds_DeriveFromWorldSeedAndRootIndex()
    {
      // Arrange: Editor with one space.
      var editor = NewEditor();

      // Act: Two roots with a child between them.
      var first = editor.AddArea(Spec());
      editor.AddArea(Spec(first));
      var second = editor.AddArea(Spec());

      // Assert: Root indices 0 and 1, whatever their ids.
      Assert.Equal(SeedDerivation.Derive(WorldSeed, SeedChannels.Map, 0), editor.Map.Areas[first - 1].Seed);
      Assert.Equal(SeedDerivation.Derive(WorldSeed, SeedChannels.Map, 1), editor.Map.Areas[second - 1].Seed);
    }

    [Fact]
    public void AddArea_RootIndex_CountsRemovedRoots()
    {
      // Arrange: A map whose first root is a tombstone.
      var map = new LilMap();
      map.Spaces.Add(new LilSpace { Id = 1 });
      map.Areas.Add(new LilMapArea { Id = 1, Removed = true, SpaceId = 1 });
      var editor = new LevelMapEditor(map, WorldSeed);

      // Act: Add a root.
      var root = editor.AddArea(Spec());

      // Assert: It is root index 1.
      Assert.Equal(SeedDerivation.Derive(WorldSeed, SeedChannels.Map, 1), map.Areas[root - 1].Seed);
    }

    [Fact]
    public void AddArea_ChildSeeds_DeriveFromParentSeedAndChildIndex()
    {
      // Arrange: A root whose first child is removed.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      var removed = editor.AddArea(Spec(root));
      editor.Map.Areas[removed - 1].Removed = true;

      // Act: Add another child.
      var child = editor.AddArea(Spec(root));

      // Assert: Index 1 in ChildIds (the tombstone keeps index 0), derived from the parent's seed.
      var rootSeed = editor.Map.Areas[root - 1].Seed;
      Assert.Equal(SeedDerivation.Derive(rootSeed, 0), editor.Map.Areas[removed - 1].Seed);
      Assert.Equal(SeedDerivation.Derive(rootSeed, 1), editor.Map.Areas[child - 1].Seed);
    }

    [Fact]
    public void AddArea_AfterResume_GivesSameIdsAndSeedsAsUninterruptedRun()
    {
      // Arrange: The same sequence, once in one editor and once split across two editors.
      void FirstHalf(LevelMapEditor editor)
      {
        var root = editor.AddArea(Spec() with { Tags = ["storey"] });
        editor.AddArea(Spec(root) with { Theme = "home" });
      }

      void SecondHalf(LevelMapEditor editor)
      {
        editor.AddArea(Spec(1) with { Tags = ["flat"] });
        editor.AddArea(Spec());
        editor.AddArea(Spec(2) with { Zone = "kitchen" });
      }

      var straight = NewEditor();
      FirstHalf(straight);
      SecondHalf(straight);

      var paused = NewEditor();
      FirstHalf(paused);

      // Act: Resume with a new editor on the paused map.
      SecondHalf(new LevelMapEditor(paused.Map, WorldSeed));

      // Assert: Identical maps (ids, seeds, strings, links).
      DeepAssert.Equal(straight.Map, paused.Map);
    }
  }

  /// <summary>State transitions.</summary>
  public sealed class StateTests
  {
    [Fact]
    public void AddArea_StartsPlanned_AndExpandsPlannedParent()
    {
      // Arrange: Editor with one root.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      Assert.Equal(EnAreaState.Planned, editor.Map.Areas[root - 1].State);

      // Act: Add a child.
      var child = editor.AddArea(Spec(root));

      // Assert: The parent is expanded, the child planned.
      Assert.Equal(EnAreaState.Expanded, editor.Map.Areas[root - 1].State);
      Assert.Equal(EnAreaState.Planned, editor.Map.Areas[child - 1].State);
    }

    [Fact]
    public void FinalizeArea_PlannedLeaf_BecomesFinalized()
    {
      // Arrange: Editor with one root.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());

      // Act: Finalize it.
      editor.FinalizeArea(root);

      // Assert: Finalized.
      Assert.Equal(EnAreaState.Finalized, editor.Map.Areas[root - 1].State);
    }

    [Fact]
    public void FinalizeArea_WithLiveChildrenOrNotPlanned_Throws()
    {
      // Arrange: An expanded root and a finalized child.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      var child = editor.AddArea(Spec(root));
      editor.FinalizeArea(child);

      // Act/Assert: Neither can be finalized (again).
      AssertRejected<InvalidOperationException>(editor.Map, () => editor.FinalizeArea(root));
      AssertRejected<InvalidOperationException>(editor.Map, () => editor.FinalizeArea(child));
    }

    [Fact]
    public void FinalizeArea_PlannedAreaWithLiveChildren_Throws()
    {
      // Arrange: A hand-edited planned parent with a live child.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      editor.AddArea(Spec(root));
      editor.Map.Areas[root - 1].State = EnAreaState.Planned;

      // Act/Assert: Only a leaf can be finalized.
      AssertRejected<InvalidOperationException>(editor.Map, () => editor.FinalizeArea(root));
    }

    [Fact]
    public void ResetArea_FinalizedLeaf_BecomesPlannedAndCanExpand()
    {
      // Arrange: A finalized root.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      editor.FinalizeArea(root);

      // Act: Reset it and subdivide it.
      editor.ResetArea(root);
      var stateAfterReset = editor.Map.Areas[root - 1].State;
      editor.AddArea(Spec(root));

      // Assert: Planned after reset, expanded after the new child.
      Assert.Equal(EnAreaState.Planned, stateAfterReset);
      Assert.Equal(EnAreaState.Expanded, editor.Map.Areas[root - 1].State);
    }

    [Fact]
    public void ResetArea_ExpandedWithOnlyRemovedChildren_BecomesPlanned()
    {
      // Arrange: An expanded root whose only child is a tombstone.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      var child = editor.AddArea(Spec(root));
      editor.Map.Areas[child - 1].Removed = true;

      // Act: Reset it.
      editor.ResetArea(root);

      // Assert: Planned again; the tombstone stays listed.
      Assert.Equal(EnAreaState.Planned, editor.Map.Areas[root - 1].State);
      Assert.Equal([child], editor.Map.Areas[root - 1].ChildIds);
    }

    [Fact]
    public void ResetArea_WithLiveChildren_Throws()
    {
      // Arrange: An expanded root with a live child.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      editor.AddArea(Spec(root));

      // Act/Assert: Children must be removed first.
      AssertRejected<InvalidOperationException>(editor.Map, () => editor.ResetArea(root));
    }

    [Fact]
    public void AddArea_UnderFinalizedParent_Throws()
    {
      // Arrange: A finalized root.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      editor.FinalizeArea(root);

      // Act/Assert: Reset it first.
      AssertRejected<InvalidOperationException>(editor.Map, () => editor.AddArea(Spec(root)));
    }
  }

  /// <summary>Rejected input.</summary>
  public sealed class InputTests
  {
    /// <summary>Editor with a live root (1), a removed root (2) and a removed space (2).</summary>
    private static LevelMapEditor EditorWithTombstones()
    {
      var editor = NewEditor();
      editor.AddArea(Spec());
      var removed = editor.AddArea(Spec());
      editor.Map.Areas[removed - 1].Removed = true;
      var space = editor.AddSpace();
      editor.Map.Spaces[space - 1].Removed = true;
      return editor;
    }

    public static TheoryData<LilAreaSpec> InvalidSpecs => new()
    {
      new LilAreaSpec { SpaceId = 0 },
      new LilAreaSpec { SpaceId = 3 },
      new LilAreaSpec { SpaceId = 2 },
      new LilAreaSpec { SpaceId = 1, ParentId = 9 },
      new LilAreaSpec { SpaceId = 1, ParentId = -1 },
      new LilAreaSpec { SpaceId = 1, ParentId = 2 },
      new LilAreaSpec { SpaceId = 1, Role = (EnAreaRole)99 },
      new LilAreaSpec { SpaceId = 1, Tags = null! },
      new LilAreaSpec { SpaceId = 1, Tags = ["a", null!] },
      new LilAreaSpec { SpaceId = 1, Tags = ["a", ""] },
      new LilAreaSpec { SpaceId = 1, Tags = ["a", "b", "a"] },
      new LilAreaSpec { SpaceId = 1, GraphNodeIds = null! },
      new LilAreaSpec { SpaceId = 1, GraphNodeIds = [Guid.Empty] },
      new LilAreaSpec { SpaceId = 1, GraphNodeIds = [new Guid("00000000-0000-0000-0000-000000000001"), new Guid("00000000-0000-0000-0000-000000000001")] },
    };

    [Theory]
    [MemberData(nameof(InvalidSpecs))]
    public void AddArea_InvalidSpec_ThrowsArgumentExceptionAndChangesNothing(LilAreaSpec spec)
    {
      // Arrange: Editor with tombstones to point at; the spec carries strings that must not be interned.
      var editor = EditorWithTombstones();
      var withStrings = spec with { Theme = "never.interned" };

      // Act/Assert: Rejected; no area, no link, no string added.
      AssertRejected<ArgumentException>(editor.Map, () => editor.AddArea(withStrings));
    }

    [Fact]
    public void AddArea_NullSpec_ThrowsArgumentNullException()
    {
      // Act/Assert: Missing spec.
      Assert.Throws<ArgumentNullException>(() => NewEditor().AddArea(null!));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(9)]
    public void FinalizeAndReset_UnknownOrRemovedArea_ThrowArgumentException(int id)
    {
      // Arrange: Editor with a live root (1) and a removed root (2).
      var editor = EditorWithTombstones();

      // Act/Assert: Both reject the id.
      AssertRejected<ArgumentException>(editor.Map, () => editor.FinalizeArea(id));
      AssertRejected<ArgumentException>(editor.Map, () => editor.ResetArea(id));
    }
  }
}
