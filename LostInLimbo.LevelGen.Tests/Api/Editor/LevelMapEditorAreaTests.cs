using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.RemovalHelpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.OneSpace;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests <see cref="LevelMapEditor.AddArea"/>, <see cref="LevelMapEditor.AdvanceArea"/>, <see cref="LevelMapEditor.FinalizeArea"/>,
/// <see cref="LevelMapEditor.ResetArea"/> and <see cref="LevelMapEditor.RemoveArea"/>: ids, links, depth,
/// seeds, strings, state transitions, and subtree removal with freed cells and tight bounds.
/// </summary>
public sealed class LevelMapEditorAreaTests
{

  /// <summary>Editor over a fresh <see cref="TestMaps.OneSpace"/> map (layout: see there).</summary>
  private static LevelMapEditor NewEditor() => TestMaps.OneSpace.CreateEditor();

  /// <summary>Spec of an area in space 1 under the given parent.</summary>
  private static LilAreaSpec Spec(int parentId = 0) => new() { SpaceId = 1, ParentId = parentId };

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
        Tags = ["s.storey", "s.flat", "m.entrance"], GraphNodeIds = [nodeA, nodeB], Degeneration = 12.5f, Wear = 0.25f,
      });

      // Assert: Fields copied; strings interned; tags sorted by string id, node ids sorted.
      var area = editor.Map.Areas[id - 1];
      Assert.Equal(3, area.Priority);
      Assert.Equal(EnAreaRole.Reserved, area.Role);
      Assert.Equal(["home", "flat", "kitchen", "simple"],
        new[] { area.Theme, area.Subtheme, area.Zone, area.Builder }.Select(stringId => editor.Map.Strings[stringId]));
      Assert.Equal(["s.storey", "s.flat", "m.entrance"], area.Tags.Select(stringId => editor.Map.Strings[stringId]));
      Assert.Equal(area.Tags.Order(), area.Tags);
      Assert.Equal([nodeB, nodeA], area.GraphNodeIds);
      Assert.Equal(12.5f, area.Degeneration);
      Assert.Equal(0.25f, area.Wear);
    }

    [Fact]
    public void AddArea_StoresPoiIdsSortedAsItsOwnCopy()
    {
      // Arrange: Two POIs out of order.
      var editor = NewEditor();
      Guid low = new("00000000-0000-0000-0000-000000000001"), high = new("00000000-0000-0000-0000-000000000002");
      var given = new List<Guid> { high, low };

      // Act: Add an area with them, and one without; then change the given list.
      var id = editor.AddArea(Spec() with { PoiIds = given });
      var without = editor.AddArea(Spec());
      given.Clear();

      // Assert: Sorted, and not the caller's list.
      Assert.Equal([low, high], editor.Map.Areas[id - 1].PoiIds);
      Assert.Empty(editor.Map.Areas[without - 1].PoiIds);
    }

    [Fact]
    public void AddArea_TagsInternedBeforeInAnotherOrder_AreSorted()
    {
      // Arrange: The later tag is already in the string table.
      var editor = NewEditor();
      editor.Intern("m.entrance");

      // Act: Add an area naming it last.
      var id = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.storey", "m.entrance"] });

      // Assert: Sorted by string id.
      Assert.Equal(["m.entrance", "s.storey"], editor.Map.Areas[id - 1].Tags.Select(stringId => editor.Map.Strings[stringId]));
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
        var root = editor.AddArea(Spec() with { Tags = ["s.storey"] });
        editor.AddArea(Spec(root) with { Theme = "home" });
      }

      void SecondHalf(LevelMapEditor editor)
      {
        editor.AddArea(Spec(1) with { Tags = ["s.flat"] });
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
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.FinalizeArea(root));
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.FinalizeArea(child));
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
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.FinalizeArea(root));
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
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.ResetArea(root));
    }

    [Fact]
    public void AddArea_UnderFinalizedParent_Throws()
    {
      // Arrange: A finalized root.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      editor.FinalizeArea(root);

      // Act/Assert: Reset it first.
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.AddArea(Spec(root)));
    }
  }

  /// <summary>Multi-step areas: AdvanceArea and the Building state.</summary>
  public sealed class AdvanceTests
  {
    [Fact]
    public void AdvanceArea_PlannedThenBuilding_CountsStages()
    {
      // Arrange: A planned root.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      var area = editor.Map.Areas[root - 1];

      // Act: Advance it twice.
      var first = editor.AdvanceArea(root);
      var stateAfterFirst = (area.State, area.Stage);
      var second = editor.AdvanceArea(root);

      // Assert: Building at stage 1, then 2; the returned stages match.
      Assert.True(stateAfterFirst == (EnAreaState.Building, 1) && first == 1, $"After the first: {stateAfterFirst}, returned {first}.");
      Assert.True((area.State, area.Stage) == (EnAreaState.Building, 2) && second == 2, $"After the second: {area.State} {area.Stage}, returned {second}.");
    }

    [Fact]
    public void AdvanceArea_ExpandedOrFinalized_Throws()
    {
      // Arrange: An expanded root and a finalized child.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      var child = editor.AddArea(Spec(root));
      editor.FinalizeArea(child);

      // Act/Assert: Neither can advance; nothing changes.
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.AdvanceArea(root));
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.AdvanceArea(child));
    }

    [Fact]
    public void AdvanceArea_PlannedAreaWithLiveChildren_Throws()
    {
      // Arrange: A hand-edited planned parent with a live child.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      editor.AddArea(Spec(root));
      editor.Map.Areas[root - 1].State = EnAreaState.Planned;

      // Act/Assert: Only a leaf can advance.
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.AdvanceArea(root));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    public void AdvanceArea_UnknownArea_ThrowsArgumentException(int id)
    {
      // Arrange: Editor with one root.
      var editor = NewEditor();
      editor.AddArea(Spec());

      // Act/Assert: The id is refused.
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.AdvanceArea(id));
    }

    [Fact]
    public void AdvanceArea_RemovedArea_ThrowsArgumentException()
    {
      // Arrange: A removed root.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      editor.RemoveArea(root);

      // Act/Assert: The id is refused.
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.AdvanceArea(root));
    }

    [Fact]
    public void FinalizeArea_Building_BecomesFinalizedAtStageZero()
    {
      // Arrange: A root building at stage 2.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      editor.AdvanceArea(root);
      editor.AdvanceArea(root);

      // Act: Finalize it.
      editor.FinalizeArea(root);

      // Assert: Finalized, stage 0.
      var area = editor.Map.Areas[root - 1];
      Assert.True((area.State, area.Stage) == (EnAreaState.Finalized, 0), $"{area.State} at stage {area.Stage}.");
    }

    [Fact]
    public void ResetArea_Building_BecomesPlannedAtStageZero()
    {
      // Arrange: A root building at stage 1.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      editor.AdvanceArea(root);

      // Act: Reset it.
      editor.ResetArea(root);

      // Assert: Planned, stage 0.
      var area = editor.Map.Areas[root - 1];
      Assert.True((area.State, area.Stage) == (EnAreaState.Planned, 0), $"{area.State} at stage {area.Stage}.");
    }

    [Fact]
    public void AddArea_UnderBuildingParent_Throws()
    {
      // Arrange: A building root.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      editor.AdvanceArea(root);

      // Act/Assert: Reset it first.
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.AddArea(Spec(root)));
    }
  }

  /// <summary>Outer walls of areas.</summary>
  public sealed class FacadeTests
  {
    /// <summary>A wall facing east, 7 cells long and 3 high, in three bays.</summary>
    private static LilFacade East() => new() { Rect = new LilFaceRect(EnDimension.X, 6, 0, 0, 7, 3), Front = EnFaceSide.B, Bays = [2, 3, 2] };

    /// <summary>The wall behind it, without bays.</summary>
    private static LilFacade West() => new() { Rect = new LilFaceRect(EnDimension.X, 0, 0, 0, 7, 3) };

    [Fact]
    public void SetFacades_StoresThemInOrderAsItsOwnCopy()
    {
      // Arrange: An area without facades, and two walls.
      var editor = NewEditor();
      var id = editor.AddArea(Spec());
      Assert.Empty(editor.Map.Areas[id - 1].Facades);
      var (east, west) = (East(), West());

      // Act: Set them, then change what was given.
      editor.SetFacades(id, [east, west]);
      east.Front = EnFaceSide.A;
      east.Bays.Clear();

      // Assert: The area has both walls as they were given.
      var facades = editor.Map.Areas[id - 1].Facades;
      Assert.True(facades.Count == 2, $"{facades.Count} facades.");
      Assert.Equal((East().Rect, EnFaceSide.B), (facades[0].Rect, facades[0].Front));
      Assert.Equal([2, 3, 2], facades[0].Bays);
      Assert.Equal((West().Rect, EnFaceSide.A), (facades[1].Rect, facades[1].Front));
      Assert.Empty(facades[1].Bays);
    }

    [Fact]
    public void SetFacades_Twice_ThrowsAlsoAfterReset()
    {
      // Arrange: An area with a facade; an empty list set before doesn't count.
      var editor = NewEditor();
      var id = editor.AddArea(Spec());
      editor.SetFacades(id, []);
      editor.SetFacades(id, [East()]);

      // Act/Assert: Its walls can't be described again.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.SetFacades(id, [West()]));

      // Act: Reset the area.
      editor.FinalizeArea(id);
      editor.ResetArea(id);

      // Assert: Its walls still stand, so its facades are still there.
      Assert.Single(editor.Map.Areas[id - 1].Facades);
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.SetFacades(id, [West()]));
    }

    [Fact]
    public void SetFacades_WithoutALiveAreaOrAList_Throws()
    {
      // Arrange: A live and a removed area.
      var editor = NewEditor();
      var id = editor.AddArea(Spec());
      var removed = editor.AddArea(Spec());
      editor.RemoveArea(removed);

      // Act/Assert: Unknown and removed areas are refused, and so is a missing list.
      foreach (var bad in new[] { 0, -1, 9, removed }) EditorAssert.Rejected<ArgumentException>(editor, () => editor.SetFacades(bad, [East()]));
      EditorAssert.Rejected<ArgumentNullException>(editor, () => editor.SetFacades(id, null!));
    }

    /// <summary>Lists with something wrong, by what it is.</summary>
    private static readonly Dictionary<string, Func<LilFacade[]>> InvalidFacades = new()
    {
      ["null facade"] = () => [East(), null!],
      ["null bays"] = () => [East() with { Bays = null! }],
      ["floor"] = () => [East() with { Rect = new LilFaceRect(EnDimension.Z, 0, 0, 0, 7, 3) }],
      ["empty rect"] = () => [new LilFacade()],
      ["bays too short"] = () => [East() with { Bays = [2, 2, 2] }],
      ["overlap"] = () => [East(), West(), East() with { Bays = [] }],
    };

    /// <summary>Names of <see cref="InvalidFacades"/>.</summary>
    public static TheoryData<string> InvalidNames => new(InvalidFacades.Keys);

    [Theory]
    [MemberData(nameof(InvalidNames))]
    public void SetFacades_Invalid_ThrowsAndChangesNothing(string name)
    {
      // Arrange: An area.
      var editor = NewEditor();
      var id = editor.AddArea(Spec());

      // Act/Assert: Refused as a whole, sound facades in the list included.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.SetFacades(id, InvalidFacades[name]()));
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

    /// <summary>
    /// Specs refused for their space (none, unknown, removed), parent (unknown, negative, removed), role, tags (null,
    /// null or empty entry, duplicate, no or unknown namespace, namespace not allowed on areas), graph nodes or POIs.
    /// </summary>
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
      new LilAreaSpec { SpaceId = 1, Tags = ["f.a", null!] },
      new LilAreaSpec { SpaceId = 1, Tags = ["f.a", ""] },
      new LilAreaSpec { SpaceId = 1, Tags = ["f.a", "m.b", "f.a"] },
      new LilAreaSpec { SpaceId = 1, Tags = ["f.a", "b"] },
      new LilAreaSpec { SpaceId = 1, Tags = ["x.a"] },
      new LilAreaSpec { SpaceId = 1, Tags = ["t.table"] },
      new LilAreaSpec { SpaceId = 1, Tags = ["g.secret"] },
      new LilAreaSpec { SpaceId = 1, Degeneration = -0.1f },
      new LilAreaSpec { SpaceId = 1, Degeneration = float.NaN },
      new LilAreaSpec { SpaceId = 1, Degeneration = float.PositiveInfinity },
      new LilAreaSpec { SpaceId = 1, Wear = -0.1f },
      new LilAreaSpec { SpaceId = 1, Wear = 1.1f },
      new LilAreaSpec { SpaceId = 1, Wear = float.NaN },
      new LilAreaSpec { SpaceId = 1, GraphNodeIds = null! },
      new LilAreaSpec { SpaceId = 1, GraphNodeIds = [Guid.Empty] },
      new LilAreaSpec { SpaceId = 1, GraphNodeIds = [new Guid("00000000-0000-0000-0000-000000000001"), new Guid("00000000-0000-0000-0000-000000000001")] },
      new LilAreaSpec { SpaceId = 1, PoiIds = null! },
      new LilAreaSpec { SpaceId = 1, PoiIds = [Guid.Empty] },
      new LilAreaSpec { SpaceId = 1, PoiIds = [new Guid("00000000-0000-0000-0000-000000000001"), new Guid("00000000-0000-0000-0000-000000000001")] },
      new LilAreaSpec { SpaceId = 1, PoiIds = [new Guid("00000000-0000-0000-0000-000000000001")], Role = EnAreaRole.Reserved },
    };

    [Theory]
    [MemberData(nameof(InvalidSpecs))]
    public void AddArea_InvalidSpec_ThrowsArgumentExceptionAndChangesNothing(LilAreaSpec spec)
    {
      // Arrange: Editor with tombstones to point at; the spec carries strings that must not be interned.
      var editor = EditorWithTombstones();
      var withStrings = spec with { Theme = "never.interned" };

      // Act/Assert: Rejected; no area, no link, no string added.
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.AddArea(withStrings));
    }

    [Theory]
    [InlineData("Theme")]
    [InlineData("Subtheme")]
    [InlineData("Zone")]
    [InlineData("Builder")]
    [InlineData("Tag")]
    public void AddArea_BrokenText_ThrowsArgumentExceptionAndChangesNothing(string field)
    {
      // Arrange: A planned root; a child spec with new valid texts, one of them replaced by a broken one.
      var editor = NewEditor();
      var root = editor.AddArea(Spec());
      const string broken = "f.a\uD83D";
      var valid = Spec(root) with { Tags = ["f.new"], Theme = "theme", Subtheme = "subtheme", Zone = "zone", Builder = "builder" };
      var spec = field switch
      {
        "Theme" => valid with { Theme = broken },
        "Subtheme" => valid with { Subtheme = broken },
        "Zone" => valid with { Zone = broken },
        "Builder" => valid with { Builder = broken },
        "Tag" => valid with { Tags = ["f.new", broken] },
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown field."),
      };

      // Act: Try to add the child; no area, link, parent state or string may change.
      var exception = EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddArea(spec));

      // Assert: The parameter and the field are named.
      Assert.True(exception.ParamName == "spec", $"{field}: parameter {exception.ParamName}.");
      Assert.True(exception.Message.StartsWith(field, StringComparison.Ordinal), $"{field}: message \"{exception.Message}\".");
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
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.FinalizeArea(id));
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.ResetArea(id));
    }
  }

  /// <summary>Removing areas.</summary>
  public sealed class RemoveAreaTests
  {
    /// <summary>Editor over a fresh <see cref="TestMaps.HouseTree"/> map (layout: see there).</summary>
    private static LevelMapEditor NewTreeEditor() => TestMaps.HouseTree.CreateEditor();

    [Fact]
    public void RemoveArea_RemovesWholeSubtree_FreesCellsInEverySpace_AndShrinksBounds()
    {
      // Arrange: Editor with the tree.
      var editor = NewTreeEditor();

      // Act: Remove the wing (bedroom in space 1, attic in space 2).
      editor.RemoveArea(TestMaps.HouseTree.Wing);

      // Assert: Wing, bedroom and attic are tombstones without bounds; their cells are free; the house
      // shrinks to the kitchen; space 2 is empty; the rest is untouched.
      var areas = editor.Map.Areas;
      foreach (var removed in new[] { TestMaps.HouseTree.Wing, TestMaps.HouseTree.Bedroom, TestMaps.HouseTree.Attic })
      {
        Assert.True(areas[removed - 1].Removed, $"Area {removed} should be removed.");
        Assert.Null(areas[removed - 1].Bounds);
      }
      Assert.False(areas[TestMaps.HouseTree.House - 1].Removed, "House area should stay live.");
      Assert.False(areas[TestMaps.HouseTree.Kitchen - 1].Removed, "Kitchen area should stay live.");
      Assert.Equal(0, editor.Map.Spaces[0].GetOwner(new LilPoint(3, 3, 0)));
      Assert.Equal(0, editor.Map.Spaces[1].GetOwner(new LilPoint(1, 1, 0)));
      Assert.Equal(Box(0, 0, 0, 1, 3, 0), areas[TestMaps.HouseTree.House - 1].Bounds);
      Assert.Null(editor.Map.Spaces[1].Bounds);
      Assert.Equal(Box(0, 0, 0, 5, 3, 0), editor.Map.Spaces[0].Bounds);
      Assert.Equal([TestMaps.HouseTree.Kitchen, TestMaps.HouseTree.Wing], areas[TestMaps.HouseTree.House - 1].ChildIds);
      Assert.Equal(EnAreaState.Expanded, areas[TestMaps.HouseTree.House - 1].State);
      AssertBoundsTightAndNoDanglingReferences(editor, TestMaps.HouseTree.WorldSeed);
    }

    [Fact]
    public void RemoveArea_Root_ShrinksSpaceBounds()
    {
      // Arrange: Editor with the tree.
      var editor = NewTreeEditor();

      // Act: Remove the house.
      editor.RemoveArea(TestMaps.HouseTree.House);

      // Assert: Only the yard is left in space 1.
      Assert.Equal(Box(4, 0, 0, 5, 3, 0), editor.Map.Spaces[0].Bounds);
      Assert.Equal(5, editor.Map.Areas.Count(area => area.Removed));
      AssertBoundsTightAndNoDanglingReferences(editor, TestMaps.HouseTree.WorldSeed);
    }

    [Theory]
    [InlineData(TestMaps.HouseTree.Yard, TestMaps.HouseTree.Attic)]
    [InlineData(TestMaps.HouseTree.Attic, TestMaps.HouseTree.Yard)]
    public void RemoveArea_WhilePassageRefersToSubtree_ThrowsUntilPassageRemoved(int areaA, int areaB)
    {
      // Arrange: A passage between the yard and the attic, deep in the house's subtree, listed in either order.
      var editor = NewTreeEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = areaA, AreaB = areaB, Kind = EnPassageKind.Portal });

      // Act/Assert: Removing the house, the wing or the attic is refused.
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.RemoveArea(TestMaps.HouseTree.House));
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.RemoveArea(TestMaps.HouseTree.Wing));
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.RemoveArea(TestMaps.HouseTree.Attic));

      // Act: Remove the passage, then the house.
      editor.RemovePassage(passage);
      editor.RemoveArea(TestMaps.HouseTree.House);

      // Assert: Removed.
      Assert.True(editor.Map.Areas[TestMaps.HouseTree.Attic - 1].Removed, "Attic area should be removed.");
      AssertBoundsTightAndNoDanglingReferences(editor, TestMaps.HouseTree.WorldSeed);
    }

    [Fact]
    public void RemoveArea_WithEntityAnchoredInside_Succeeds()
    {
      // Arrange: A prop in the kitchen.
      var editor = NewTreeEditor();
      editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = TestMaps.EntityType(editor, "prop.table"), SpaceId = 1, Anchor = new LilPoint(1, 1, 0),
        Position = new Vector3(1.5f, 1.5f, 0.5f),
      });

      // Act: Remove the kitchen.
      editor.RemoveArea(TestMaps.HouseTree.Kitchen);

      // Assert: Removed; the entity stays, its anchor now unowned (a validator error, not an editor one).
      Assert.True(editor.Map.Areas[TestMaps.HouseTree.Kitchen - 1].Removed, "Kitchen area should be removed.");
      Assert.False(editor.Map.Entities[0].Removed, "Entity in the removed area should stay live.");
      Assert.Equal(0, editor.Map.Spaces[0].GetOwner(new LilPoint(1, 1, 0)));
    }

    [Fact]
    public void ReExpansion_AfterRemovingChildren_KeepsSeedsAndIndicesAfterTombstones()
    {
      // Arrange: The house's children's seeds.
      var editor = NewTreeEditor();
      var house = editor.Map.Areas[TestMaps.HouseTree.House - 1];
      var kitchenSeed = editor.Map.Areas[TestMaps.HouseTree.Kitchen - 1].Seed;
      var wingSeed = editor.Map.Areas[TestMaps.HouseTree.Wing - 1].Seed;

      // Act: Remove both children, reset the house, add a new child.
      editor.RemoveArea(TestMaps.HouseTree.Kitchen);
      editor.RemoveArea(TestMaps.HouseTree.Wing);
      editor.ResetArea(TestMaps.HouseTree.House);
      var stateAfterReset = house.State;
      var hall = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = TestMaps.HouseTree.House });

      // Assert: Planned after reset; old seeds unchanged; the new child is index 2 and id Count.
      Assert.Equal(EnAreaState.Planned, stateAfterReset);
      Assert.Equal(kitchenSeed, editor.Map.Areas[TestMaps.HouseTree.Kitchen - 1].Seed);
      Assert.Equal(wingSeed, editor.Map.Areas[TestMaps.HouseTree.Wing - 1].Seed);
      Assert.Equal(SeedDerivation.Derive(house.Seed, 2), editor.Map.Areas[hall - 1].Seed);
      Assert.Equal(7, hall);
      Assert.Equal([TestMaps.HouseTree.Kitchen, TestMaps.HouseTree.Wing, hall], house.ChildIds);
      Assert.Equal(EnAreaState.Expanded, house.State);
    }

    [Fact]
    public void Live_AfterRemovals_SkipsRemovedInIdOrder()
    {
      // Arrange: Remove the kitchen and the attic.
      var editor = NewTreeEditor();
      editor.RemoveArea(TestMaps.HouseTree.Kitchen);
      editor.RemoveArea(TestMaps.HouseTree.Attic);

      // Act: Enumerate live areas.
      var live = editor.Map.Areas.Live().Select(area => area.Id).ToArray();

      // Assert: The others, ascending.
      Assert.Equal([TestMaps.HouseTree.House, TestMaps.HouseTree.Wing, TestMaps.HouseTree.Bedroom, TestMaps.HouseTree.Yard], live);
    }

    [Fact]
    public void RemoveArea_UnknownOrRemoved_ThrowsArgumentException()
    {
      // Arrange: A removed kitchen.
      var editor = NewTreeEditor();
      editor.RemoveArea(TestMaps.HouseTree.Kitchen);

      // Act/Assert: Rejected.
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.RemoveArea(TestMaps.HouseTree.Kitchen));
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.RemoveArea(0));
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.RemoveArea(99));
    }
  }
}
