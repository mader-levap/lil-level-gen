using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests <see cref="LevelMapEditor"/> construction, string interning, and the boundary type and finish
/// tables.
/// </summary>
public sealed class LevelMapEditorConstructionTests
{
  /// <summary>A valid boundary type spec.</summary>
  private static readonly LilBoundaryTypeSpec Wall = new()
  {
    Key = "wall.interior", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = 0.2f,
  };

  /// <summary>Construction and its checks.</summary>
  public sealed class ConstructionTests
  {
    [Fact]
    public void New_NullMap_ThrowsArgumentNullException()
    {
      // Act/Assert: A missing map is rejected.
      Assert.Throws<ArgumentNullException>("map", () => new LevelMapEditor(null!, 0));
    }

    [Fact]
    public void New_MapWithBadReference_ThrowsArgumentException()
    {
      // Arrange: An area in a missing space.
      var map = new LilMap();
      map.Areas.Add(new LilMapArea { Id = 1, SpaceId = 4 });

      // Act: Construct an editor.
      var exception = Assert.Throws<ArgumentException>("map", () => new LevelMapEditor(map, 0));

      // Assert: The parameter and the first issue are named.
      Assert.Contains("SpaceId 4", exception.Message);
    }

    [Fact]
    public void New_FullyPopulatedMap_ConstructsAndIndexesPortals()
    {
      // Arrange: The fully populated map.
      var map = TestMaps.FullyPopulated.Create();

      // Act: Construct an editor.
      var editor = new LevelMapEditor(map, 42);

      // Assert: It wraps the map, keeps the seed and holds the same portal index as the query helper.
      Assert.Same(map, editor.Map);
      Assert.Equal(42, editor.WorldSeed);
      Assert.Equal(LevelMapQueries.GetPortalIndex(map).OrderBy(pair => pair.Key.ToString()), editor.PortalIndex.OrderBy(pair => pair.Key.ToString()));
      Assert.NotEmpty(editor.PortalIndex);
    }

    [Fact]
    public void New_ChangesOnlyBounds()
    {
      // Arrange: The fully populated map with stale bounds on every live space and area.
      var map = TestMaps.FullyPopulated.Create();
      var stale = new LilBox(new LilPoint(7, 7, 7), new LilPoint(1, 1, 1));
      foreach (var space in map.Spaces.Where(space => !space.Removed)) space.Bounds = stale;
      foreach (var area in map.Areas.Where(area => !area.Removed)) area.Bounds = stale;

      // Act: Construct an editor.
      _ = new LevelMapEditor(map, 0);

      // Assert: Apart from the rewritten bounds, nothing changed.
      var expected = TestMaps.FullyPopulated.Create();
      foreach (var m in new[] { expected, map })
      {
        m.Areas.ForEach(area => area.Bounds = null);
        m.Spaces.ForEach(space => space.Bounds = null);
      }
      DeepAssert.Equal(expected, map);
    }

    [Fact]
    public void New_OnMapWithTightBounds_ChangesNothing()
    {
      // Arrange: The fully populated map (built through the editor, so its bounds are tight).
      var map = TestMaps.FullyPopulated.Create();
      var before = EditorAssert.CopyMap(map);

      // Act: Construct a second editor.
      _ = new LevelMapEditor(map, 0);

      // Assert: Construction only reads a consistent map.
      DeepAssert.Equal(before, map);
    }

    [Theory]
    [InlineData(nameof(LilMap.Strings), "string")]
    [InlineData(nameof(LilMap.BoundaryTypes), "boundary type")]
    [InlineData(nameof(LilMap.Finishes), "finish")]
    [InlineData(nameof(LilMap.EntityTypes), "entity type")]
    public void New_MapWithEmptyTable_ThrowsArgumentException(string table, string name)
    {
      // Arrange: A map whose table lost its reserved entry 0; the first added entry would take its place.
      var map = new LilMap();
      MapEdits.ClearTable(map, table);

      // Act: Build an editor on it.
      var exception = Assert.Throws<ArgumentException>("map", () => new LevelMapEditor(map, 0));

      // Assert: The message names the table.
      Assert.True(exception.Message.Contains($"{name} table has no entries", StringComparison.OrdinalIgnoreCase), exception.Message);
    }

    [Fact]
    public void New_ParentCycle_ThrowsArgumentExceptionAndChangesNothing()
    {
      // Arrange: Two areas that are each other's parent (the reference checks accept them: both references are live).
      var map = new LilMap();
      map.Spaces.Add(new LilSpace { Id = 1, Bounds = LilBox.FromCell(default) });
      map.Areas.Add(new LilMapArea { Id = 1, ParentId = 2, SpaceId = 1, ChildIds = [2] });
      map.Areas.Add(new LilMapArea { Id = 2, ParentId = 1, SpaceId = 1, ChildIds = [1] });

      // Act: Construct an editor; rejected without touching the stale space bounds.
      var exception = EditorAssert.Rejected<ArgumentException>(map, () => new LevelMapEditor(map, 0));

      // Assert: The cycle is named.
      Assert.Equal("map", exception.ParamName);
      Assert.Contains("cycle", exception.Message);
    }
  }

  /// <summary>String interning.</summary>
  public sealed class StringTests
  {
    [Fact]
    public void Intern_AssignsIdsInFirstUseOrderAndDeduplicates()
    {
      // Arrange: Editor on a new map.
      var editor = new LevelMapEditor(new LilMap(), 0);

      // Act: Intern strings, one twice.
      var first = editor.Intern("storey");
      var second = editor.Intern("flat");
      var again = editor.Intern("storey");

      // Assert: Ids follow first use; the repeat returns the same id; "" is 0.
      Assert.Equal(1, first);
      Assert.Equal(2, second);
      Assert.Equal(first, again);
      Assert.Equal(0, editor.Intern(""));
      Assert.Equal(["", "storey", "flat"], editor.Map.Strings);
    }

    [Fact]
    public void Intern_IsOrdinal()
    {
      // Arrange: Editor on a new map.
      var editor = new LevelMapEditor(new LilMap(), 0);

      // Act: Intern strings differing only in case.
      var lower = editor.Intern("hall");
      var upper = editor.Intern("Hall");

      // Assert: Different strings, different ids.
      Assert.NotEqual(lower, upper);
    }

    [Fact]
    public void Intern_OnExistingMap_ContinuesWithSameIds()
    {
      // Arrange: A map interned through a first editor.
      var map = new LilMap();
      var first = new LevelMapEditor(map, 0);
      first.Intern("a");
      first.Intern("b");

      // Act: A second editor on the same map interns a known and a new string.
      var second = new LevelMapEditor(map, 0);
      var known = second.Intern("b");
      var added = second.Intern("c");

      // Assert: The known string keeps its id; the new one is appended.
      Assert.Equal(2, known);
      Assert.Equal(3, added);
    }

    [Fact]
    public void Intern_OnMapWithDuplicateStrings_UsesLowestId()
    {
      // Arrange: A hand-edited map holding a string twice.
      var map = new LilMap();
      map.Strings.AddRange(["x", "x"]);

      // Act: Intern it through an editor.
      var id = new LevelMapEditor(map, 0).Intern("x");

      // Assert: The lowest id wins and nothing is appended.
      Assert.Equal(1, id);
      Assert.Equal(3, map.Strings.Count);
    }

    [Fact]
    public void TryGetStringId_SeesInternedStringsWithoutAdding()
    {
      // Arrange: Editor with one interned string.
      var editor = new LevelMapEditor(new LilMap(), 0);
      var id = editor.Intern("room");

      // Act: Look up a known and an unknown string.
      var found = editor.TryGetStringId("room", out var foundId);
      var missing = editor.TryGetStringId("hall", out var missingId);

      // Assert: Found with its id; the unknown one is not interned.
      Assert.True(found, "Interned string id was not found.");
      Assert.Equal(id, foundId);
      Assert.False(missing, "Unknown string should not be interned.");
      Assert.Equal(0, missingId);
      Assert.Equal(2, editor.Map.Strings.Count);
    }

    [Fact]
    public void Intern_Null_ThrowsArgumentNullException()
    {
      // Arrange: Editor on a new map.
      var editor = new LevelMapEditor(new LilMap(), 0);

      // Act/Assert: Null is rejected by both methods.
      Assert.Throws<ArgumentNullException>(() => editor.Intern(null!));
      Assert.Throws<ArgumentNullException>(() => editor.TryGetStringId(null!, out _));
    }

    [Theory]
    [MemberData(nameof(BrokenTexts.Names), MemberType = typeof(BrokenTexts))]
    public void Intern_BrokenText_ThrowsArgumentExceptionAndChangesNothing(string name)
    {
      // Arrange: Editor on a new map.
      var editor = new LevelMapEditor(new LilMap(), 0);
      var text = BrokenTexts.Get(name);

      // Act: Try to intern it.
      var exception = EditorAssert.Rejected<ArgumentException>(editor, () => editor.Intern(text));

      // Assert: The parameter is named; looking the text up doesn't throw, it is just not there.
      Assert.True(exception.ParamName == "value", $"{name}: parameter {exception.ParamName}.");
      Assert.False(editor.TryGetStringId(text, out _), $"{name}: the text should not be found.");
    }
  }

  /// <summary>Boundary type and finish tables.</summary>
  public sealed class TableTests
  {
    [Fact]
    public void AddBoundaryType_StoresFieldsAndReturnsNextIndex()
    {
      // Arrange: Editor on a new map.
      var editor = new LevelMapEditor(new LilMap(), 0);

      // Act: Add a boundary type with flags.
      var index = editor.AddBoundaryType(Wall);

      // Assert: Index 1, fields and flags read back, key interned.
      Assert.Equal(1, index);
      var entry = editor.Map.BoundaryTypes[index];
      Assert.Equal(new LilBoundaryType { Id = 1, Kind = EnBoundaryKind.Wall, Flags = Wall.Flags, Thickness = 0.2f, Key = editor.Intern("wall.interior") },
        entry);
    }

    [Fact]
    public void AddBoundaryType_SameEntryTwice_ReturnsSameIndex()
    {
      // Arrange: Editor with the wall added.
      var editor = new LevelMapEditor(new LilMap(), 0);
      var first = editor.AddBoundaryType(Wall);

      // Act: Add an identical spec again.
      var second = editor.AddBoundaryType(Wall with { });

      // Assert: Deduplicated.
      Assert.Equal(first, second);
      Assert.Equal(2, editor.Map.BoundaryTypes.Count);
    }

    [Fact]
    public void AddBoundaryType_SameKeyDifferentFields_ThrowsAndChangesNothing()
    {
      // Arrange: Editor with the wall added.
      var editor = new LevelMapEditor(new LilMap(), 0);
      editor.AddBoundaryType(Wall);

      // Act/Assert: Under the same key, any other field is a conflict: a thicker wall, a slab, a wall that blocks nothing.
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.AddBoundaryType(Wall with { Thickness = 0.3f }));
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.AddBoundaryType(Wall with { Kind = EnBoundaryKind.Slab }));
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.AddBoundaryType(Wall with { Flags = EnBoundaryFlags.None }));
    }

    /// <summary>Specs refused for an empty key, a missing or unknown kind, unknown flags, or a thickness outside (0, 1) m.</summary>
    public static TheoryData<LilBoundaryTypeSpec> InvalidSpecs => new()
    {
      Wall with { Key = "" },
      Wall with { Kind = EnBoundaryKind.None },
      Wall with { Kind = (EnBoundaryKind)200 },
      Wall with { Flags = (EnBoundaryFlags)0x80 },
      Wall with { Thickness = 0f },
      Wall with { Thickness = 1f },
      Wall with { Thickness = -0.1f },
      Wall with { Thickness = float.NaN },
      Wall with { Thickness = float.PositiveInfinity },
    };

    [Theory]
    [MemberData(nameof(InvalidSpecs))]
    public void AddBoundaryType_InvalidSpec_ThrowsArgumentExceptionAndChangesNothing(LilBoundaryTypeSpec spec)
    {
      // Arrange: Editor on a new map.
      var editor = new LevelMapEditor(new LilMap(), 0);

      // Act/Assert: Rejected without interning the key or adding an entry.
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.AddBoundaryType(spec));
    }

    [Fact]
    public void AddBoundaryType_NullSpecOrKey_ThrowsArgumentNullException()
    {
      // Arrange: Editor on a new map.
      var editor = new LevelMapEditor(new LilMap(), 0);

      // Act/Assert: Missing spec and missing key are rejected.
      Assert.Throws<ArgumentNullException>(() => editor.AddBoundaryType(null!));
      Assert.Throws<ArgumentNullException>(() => editor.AddBoundaryType(Wall with { Key = null! }));
    }

    [Theory]
    [MemberData(nameof(BrokenTexts.Names), MemberType = typeof(BrokenTexts))]
    public void AddBoundaryType_BrokenKey_ThrowsArgumentExceptionAndChangesNothing(string name)
    {
      // Arrange: Editor on a new map; a key with broken Unicode.
      var editor = new LevelMapEditor(new LilMap(), 0);
      var key = BrokenTexts.Get(name);

      // Act: Try to add it.
      var exception = EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddBoundaryType(Wall with { Key = key }));

      // Assert: The caller's parameter is named.
      Assert.True(exception.ParamName == "spec", $"{name}: parameter {exception.ParamName}.");
    }

    [Fact]
    public void AddFinish_DeduplicatesByKey()
    {
      // Arrange: Editor on a new map.
      var editor = new LevelMapEditor(new LilMap(), 0);

      // Act: Add two finishes, one twice.
      var plaster = editor.AddFinish("plaster.white");
      var tile = editor.AddFinish("tile.bathroom");
      var again = editor.AddFinish("plaster.white");

      // Assert: Indices 1 and 2; the repeat returns the first.
      Assert.Equal(1, plaster);
      Assert.Equal(2, tile);
      Assert.Equal(plaster, again);
      Assert.Equal(3, editor.Map.Finishes.Count);
    }

    [Fact]
    public void Tables_FindKeysInAnySpelling()
    {
      // Arrange: Entries added through one editor, looked up through a second one on the same map.
      var map = new LilMap();
      var first = new LevelMapEditor(map, 0);
      var (wall, finish) = (first.AddBoundaryType(Wall), first.AddFinish("tile.bathRoom"));
      var second = new LevelMapEditor(map, 0);
      var strings = map.Strings.Count;

      // Act/Assert: Upper and lower case make no difference, and the first spelling stays the only one.
      Assert.Equal(wall, second.AddBoundaryType(Wall with { Key = Wall.Key.ToUpperInvariant() }));
      Assert.Equal(finish, second.AddFinish("tile.bathroom"));
      Assert.True(second.TryGetFinish("TILE.bathroom", out var found) && found == finish, "Another spelling wasn't found.");
      Assert.Equal(strings, map.Strings.Count);
      Assert.Throws<InvalidOperationException>(() => second.AddBoundaryType(Wall with { Key = Wall.Key.ToUpperInvariant(), Thickness = 0.5f }));
    }

    [Fact]
    public void AddFinish_EmptyOrNullKey_Throws()
    {
      // Arrange: Editor on a new map.
      var editor = new LevelMapEditor(new LilMap(), 0);

      // Act/Assert: Empty and null keys are rejected.
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.AddFinish(""));
      Assert.Throws<ArgumentNullException>(() => editor.AddFinish(null!));
    }

    [Theory]
    [MemberData(nameof(BrokenTexts.Names), MemberType = typeof(BrokenTexts))]
    public void AddFinish_BrokenKey_ThrowsArgumentExceptionAndChangesNothing(string name)
    {
      // Arrange: Editor on a new map; a key with broken Unicode.
      var editor = new LevelMapEditor(new LilMap(), 0);
      var key = BrokenTexts.Get(name);

      // Act: Try to add it.
      var exception = EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFinish(key));

      // Assert: The caller's parameter is named.
      Assert.True(exception.ParamName == "key", $"{name}: parameter {exception.ParamName}.");
    }

    [Fact]
    public void TryGet_FindsEntriesAddedBeforeConstruction()
    {
      // Arrange: A map filled through a first editor.
      var map = new LilMap();
      var first = new LevelMapEditor(map, 0);
      var wall = first.AddBoundaryType(Wall);
      var tile = first.AddFinish("tile");

      // Act: Look them up through a new editor.
      var second = new LevelMapEditor(map, 0);
      var foundWall = second.TryGetBoundaryType("wall.interior", out var wallIndex);
      var foundTile = second.TryGetFinish("tile", out var tileIndex);
      var foundMissing = second.TryGetFinish("brick", out var missingIndex);

      // Assert: Both found with their indices; the unknown key is not.
      Assert.True(foundWall, "Wall key was not found.");
      Assert.Equal(wall, wallIndex);
      Assert.True(foundTile, "Tile key was not found.");
      Assert.Equal(tile, tileIndex);
      Assert.False(foundMissing, "Unknown key should not be found.");
      Assert.Equal(0, missingIndex);
    }

    [Fact]
    public void TryGet_KeyOfOtherTable_IsNotFound()
    {
      // Arrange: A finish whose key is a known string but no boundary type.
      var editor = new LevelMapEditor(new LilMap(), 0);
      editor.AddFinish("shared");

      // Act/Assert: The boundary type table does not have it.
      Assert.False(editor.TryGetBoundaryType("shared", out _), "A finish key should not be found as a boundary type.");
    }

    [Fact]
    public void AddBoundaryType_PastTableMaximum_Throws()
    {
      // Arrange: A boundary type table filled to the maximum through the editor.
      var editor = new LevelMapEditor(new LilMap(), 0);
      var spec = new LilBoundaryTypeSpec { Key = "first", Kind = EnBoundaryKind.Wall, Thickness = 0.1f };
      for (var index = 1; index < LilMap.MaxTableCount; index++) editor.AddBoundaryType(spec with { Key = $"b{index}" });

      // Act/Assert: One more is rejected; an existing entry still resolves.
      Assert.Throws<InvalidOperationException>(() => editor.AddBoundaryType(spec));
      Assert.Equal(LilMap.MaxTableCount, editor.Map.BoundaryTypes.Count);
      Assert.Equal(LilMap.MaxTableCount - 1, editor.AddBoundaryType(spec with { Key = $"b{LilMap.MaxTableCount - 1}" }));
    }

    [Fact]
    public void AddFinish_PastTableMaximum_Throws()
    {
      // Arrange: A finish table filled to the maximum through the editor.
      var editor = new LevelMapEditor(new LilMap(), 0);
      for (var index = 1; index < LilMap.MaxTableCount; index++) editor.AddFinish($"f{index}");
      Assert.Equal(LilMap.MaxTableCount, editor.Map.Finishes.Count);

      // Act/Assert: One more is rejected; an existing key still resolves.
      Assert.Throws<InvalidOperationException>(() => editor.AddFinish("one.too.many"));
      Assert.Equal(LilMap.MaxTableCount, editor.Map.Finishes.Count);
      Assert.Equal(LilMap.MaxTableCount - 1, editor.AddFinish($"f{LilMap.MaxTableCount - 1}"));
    }
  }
}
