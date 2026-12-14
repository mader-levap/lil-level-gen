using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Stacking;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests of stacking in <see cref="LevelMapEditor"/>: entities carried by another entity
/// (<see cref="LilEntitySpec.Support"/>), their pose, shared slots, exact overlap and the removal cascade.
/// Room and types: <see cref="TestMaps.Stacking"/>.
/// </summary>
public sealed class LevelMapEditorStackingTests
{
  #region Helpers

  /// <summary>The table in the middle of cell (1, 1, 0): top 1.1..1.9 × 1.2..1.8 at 0.75 m.</summary>
  private static readonly LilEntitySpec TableSpec = Grid(Table, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0));

  /// <summary>The dresser against the south wall in cell (1, 0, 0): top 1.0..2.0 × 0.05..0.65 at 0.9 m.</summary>
  private static readonly LilEntitySpec DresserSpec = Grid(Dresser, new Vector3(1.5f, 0.35f, 0f), new LilPoint(1, 0, 0));

  /// <summary>The bookcase backed onto the south wall in cells (1, 0, 0..1).</summary>
  private static readonly LilEntitySpec BookcaseSpec = Grid(Bookcase, new Vector3(1.5f, 0f, 0f), new LilPoint(1, 0, 0));

  /// <summary>The wall shelf on the south wall of cell (1, 0, 1), over the dresser.</summary>
  private static readonly LilEntitySpec WallShelfSpec = Grid(WallShelf, new Vector3(1.5f, 0f, 1.5f), new LilPoint(1, 0, 1), EnMount.YMinus);

  /// <summary>An item on the table at a point of its top (anchor (1, 1, 0)).</summary>
  private static LilEntitySpec OnTable(int table, ushort type, float x, float y, float z = TableTop, Quaternion? rotation = null) =>
    On(table, type, new Vector3(x, y, z), new LilPoint(1, 1, 0), rotation);

  /// <summary>Editor over the stacking room with the table added (id 1).</summary>
  private static LevelMapEditor WithTable(out int table)
  {
    var editor = CreateEditor();
    table = editor.AddEntity(TableSpec);
    return editor;
  }

  /// <summary>Asserts the issues are exactly one error with the code and subjects.</summary>
  private static void AssertSingle(IReadOnlyList<LilIssue> issues, EnIssueCode code, params LilIssueSubject[] subjects)
  {
    var issue = Assert.Single(issues);
    Assert.True(issue.IsError, $"{code} should be an error.");
    Assert.True(issue.Code == code, $"Expected {code}, got {issue.Code}: {issue.Message}");
    Assert.True(subjects.SequenceEqual(issue.Subjects), $"Subjects differ: {string.Join(", ", issue.Subjects)}.");
  }

  #endregion

  /// <summary>Stacks that are allowed.</summary>
  public sealed class AllowedTests
  {
    [Fact]
    public void AddEntity_LampOnNightstand_IsCarried()
    {
      // Arrange: A nightstand on the grid.
      var editor = CreateEditor();
      var nightstand = editor.AddEntity(Grid(Nightstand, new Vector3(0.5f, 2.5f, 0f), new LilPoint(0, 2, 0)));

      // Act: Put the lamp on its top.
      var lamp = editor.AddEntity(On(nightstand, Lamp, new Vector3(0.5f, 2.5f, NightstandTop), new LilPoint(0, 2, 0)));

      // Assert: The lamp is stored with its support, and the map validates clean.
      Assert.True(editor.Map.Entities[lamp - 1].Support == nightstand, "The lamp keeps its support.");
      IssueAssert.Clean(Generator.Map.Validator.MapValidatorFixtures.Validate(editor.Map));
    }

    [Fact]
    public void AddEntity_TwoItemsTouching_AreAllowed()
    {
      // Arrange: Keys on the table (x 1.45..1.55).
      var editor = WithTable(out var table);
      editor.AddEntity(OnTable(table, Keys, 1.5f, 1.5f));

      // Act: Other keys touching them (x 1.55..1.65).
      var issues = editor.FindEntityConflicts(OnTable(table, Keys, 1.6f, 1.5f));

      // Assert: Touching is allowed.
      Assert.True(issues.Count == 0, $"Touching items should be allowed: {string.Join(" ", issues.Select(issue => issue.Message))}");
    }

    [Fact]
    public void AddEntity_LampOnNightstandFixedToCeiling_IsAllowed()
    {
      // Arrange: A nightstand upside down on the ceiling over cell (2, 2, 1): its top faces down, at 1.5 m.
      var editor = CreateEditor();
      var nightstand = editor.AddEntity(Grid(Nightstand, new Vector3(2.5f, 2.5f, 2f), new LilPoint(2, 2, 1), EnMount.Ceiling, UpsideDown));

      // Act: Hang the lamp under it, turned like the nightstand.
      var issues = editor.FindEntityConflicts(On(nightstand, Lamp, new Vector3(2.5f, 2.5f, 1.5f), new LilPoint(2, 2, 1), UpsideDown));

      // Assert: The pose is tested in the support's frame, so it is allowed.
      Assert.True(issues.Count == 0, $"The lamp should rest on the turned nightstand: {string.Join(" ", issues.Select(issue => issue.Message))}");
    }

    [Fact]
    public void AddEntity_BookLyingOrStandingInCompartment_IsAllowed()
    {
      // Arrange: The bookcase.
      var editor = CreateEditor();
      var bookcase = editor.AddEntity(BookcaseSpec);

      // Act: A book lying in the compartment, and one standing on its bottom edge.
      var lying = editor.FindEntityConflicts(On(bookcase, Book, new Vector3(1.3f, 0.15f, CompartmentBottom), new LilPoint(1, 0, 0)));
      var standing = editor.FindEntityConflicts(On(bookcase, Book, new Vector3(1.7f, 0.15f, CompartmentBottom + BookHalfHeight), new LilPoint(1, 0, 0), BookStanding));

      // Assert: Both fit.
      Assert.True(lying.Count == 0, $"A lying book fits: {string.Join(" ", lying.Select(issue => issue.Message))}");
      Assert.True(standing.Count == 0, $"A standing book fits: {string.Join(" ", standing.Select(issue => issue.Message))}");
    }

    [Fact]
    public void AddEntity_VaseOnBookcaseTop_IsAllowed()
    {
      // Arrange: The bookcase.
      var editor = CreateEditor();
      var bookcase = editor.AddEntity(BookcaseSpec);

      // Act: The vase on the open top, anchored in the bookcase's upper cell.
      var issues = editor.FindEntityConflicts(On(bookcase, Vase, new Vector3(1.5f, 0.15f, BookcaseTop), new LilPoint(1, 0, 1)));

      // Assert: The open top sets no height limit.
      Assert.True(issues.Count == 0, $"The vase fits on top: {string.Join(" ", issues.Select(issue => issue.Message))}");
    }

    [Fact]
    public void AddEntity_SameSpecs_GiveSameMap()
    {
      // Act: Build the same stack twice.
      static LilMap Build()
      {
        var editor = WithTable(out var table);
        editor.AddEntity(OnTable(table, Lamp, 1.3f, 1.5f));
        editor.AddEntity(OnTable(table, Keys, 1.7f, 1.5f));
        return editor.Map;
      }
      var first = Build();
      var second = Build();

      // Assert: Equal entities.
      Assert.True(first.Entities.SequenceEqual(second.Entities), "The same specs give the same entities.");
    }
  }

  /// <summary>Stacks that are refused, each with its code.</summary>
  public sealed class RefusedTests
  {
    [Fact]
    public void FindEntityConflicts_TwoItemsOverlapping_ReportsStackOverlap()
    {
      // Arrange: Keys on the table.
      var editor = WithTable(out var table);
      var keys = editor.AddEntity(OnTable(table, Keys, 1.5f, 1.5f));

      // Act: Other keys overlapping them.
      var spec = OnTable(table, Keys, 1.52f, 1.5f);
      var issues = editor.FindEntityConflicts(spec);

      // Assert: One stack overlap naming the first keys; AddEntity throws.
      AssertSingle(issues, EnIssueCode.MapEntityStackOverlap, LilIssueSubject.Entity(keys));
      Assert.Throws<InvalidOperationException>(() => editor.AddEntity(spec));
    }

    [Theory]
    [InlineData(1.5f, 1.5f, 0.8f)]  // floating above the top
    [InlineData(1.95f, 1.5f, 0.75f)] // half off the top
    public void FindEntityConflicts_ItemFloatingOrOffTheSurface_ReportsNotOnSurface(float x, float y, float z)
    {
      // Arrange: The table.
      var editor = WithTable(out var table);

      // Act: Keys at the position.
      var issues = editor.FindEntityConflicts(OnTable(table, Keys, x, y, z));

      // Assert: Not on the surface; the table is the subject.
      AssertSingle(issues, EnIssueCode.MapEntityNotOnSurface, LilIssueSubject.Entity(table));
    }

    [Fact]
    public void FindEntityConflicts_VaseInCompartment_ReportsNotOnSurface()
    {
      // Arrange: The bookcase.
      var editor = CreateEditor();
      var bookcase = editor.AddEntity(BookcaseSpec);

      // Act: The 0.45 m vase in the 0.4 m compartment.
      var issues = editor.FindEntityConflicts(On(bookcase, Vase, new Vector3(1.5f, 0.15f, CompartmentBottom), new LilPoint(1, 0, 0)));

      // Assert: Too tall for the compartment.
      AssertSingle(issues, EnIssueCode.MapEntityNotOnSurface, LilIssueSubject.Entity(bookcase));
    }

    [Fact]
    public void FindEntityConflicts_VaseOnItsSideOrBookUpsideDown_ReportsNotOnSurface()
    {
      // Arrange: The table.
      var editor = WithTable(out var table);
      var onSide = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2);

      // Act: A vase on its side (its bottom faces +Y) and a book upside down (Top isn't a rest face).
      var vase = editor.FindEntityConflicts(OnTable(table, Vase, 1.5f, 1.5f, TableTop + 0.075f, onSide));
      var book = editor.FindEntityConflicts(OnTable(table, Book, 1.5f, 1.5f, TableTop + 0.05f, UpsideDown));

      // Assert: Both refused for their pose.
      AssertSingle(vase, EnIssueCode.MapEntityNotOnSurface, LilIssueSubject.Entity(table));
      AssertSingle(book, EnIssueCode.MapEntityNotOnSurface, LilIssueSubject.Entity(table));
    }

    [Fact]
    public void FindEntityConflicts_TypeWithoutRestFaces_ReportsSupportInvalid()
    {
      // Arrange: The table.
      var editor = WithTable(out var table);

      // Act: The statue (rest faces None) on it.
      var issues = editor.FindEntityConflicts(OnTable(table, Statue, 1.5f, 1.5f));

      // Assert: Never carried.
      AssertSingle(issues, EnIssueCode.MapEntitySupportInvalid, LilIssueSubject.Entity(table));
    }

    [Fact]
    public void FindEntityConflicts_SupportThatIsCarried_ReportsSupportInvalid()
    {
      // Arrange: A crate on the table (top at 1.35 m).
      var editor = WithTable(out var table);
      var crate = editor.AddEntity(OnTable(table, Crate, 1.5f, 1.5f));

      // Act: Keys on the crate.
      var issues = editor.FindEntityConflicts(On(crate, Keys, new Vector3(1.5f, 1.5f, TableTop + 0.6f), new LilPoint(1, 1, 1)));

      // Assert: Stacks are one level deep.
      AssertSingle(issues, EnIssueCode.MapEntitySupportInvalid, LilIssueSubject.Entity(crate));
    }

    [Fact]
    public void FindEntityConflicts_ReserveAtEitherEnd_ReportsSupportInvalid()
    {
      // Arrange: The table, and a reservation shaped like a table in cell (2, 2, 0).
      var editor = WithTable(out var table);
      var reserve = editor.AddEntity(Grid(Table, new Vector3(2.5f, 2.5f, 0f), new LilPoint(2, 2, 0)) with { Kind = EnEntityKind.Reserve });

      // Act: Keys on the reservation, and reserved keys on the table.
      var onReserve = editor.FindEntityConflicts(On(reserve, Keys, new Vector3(2.5f, 2.5f, TableTop), new LilPoint(2, 2, 0)));
      var reserveOnTable = editor.FindEntityConflicts(OnTable(table, Keys, 1.5f, 1.5f) with { Kind = EnEntityKind.Reserve });

      // Assert: A reservation neither carries nor is carried.
      AssertSingle(onReserve, EnIssueCode.MapEntitySupportInvalid, LilIssueSubject.Entity(reserve));
      AssertSingle(reserveOnTable, EnIssueCode.MapEntitySupportInvalid, LilIssueSubject.Entity(table));
    }

    [Fact]
    public void FindEntityConflicts_AnchorOutsideSupport_ReportsOnlySupportInvalid()
    {
      // Arrange: The table.
      var editor = WithTable(out var table);

      // Act: Keys on its top, but anchored in the next cell.
      var issues = editor.FindEntityConflicts(On(table, Keys, new Vector3(2f, 1.5f, TableTop), new LilPoint(2, 1, 0)));

      // Assert: One issue; the later checks are skipped.
      AssertSingle(issues, EnIssueCode.MapEntitySupportInvalid, LilIssueSubject.Entity(table));
    }

    [Theory]
    [InlineData(99)]
    [InlineData(-1)]
    public void AddEntity_MissingSupport_ThrowsArgumentException(int support)
    {
      // Arrange: The table.
      var editor = WithTable(out _);

      // Act/Assert: The support must be a live entity.
      Assert.Throws<ArgumentException>("spec", () => editor.FindEntityConflicts(OnTable(support, Keys, 1.5f, 1.5f)));
      Assert.Throws<ArgumentException>("spec", () => editor.AddEntity(OnTable(support, Keys, 1.5f, 1.5f)));
    }

    [Fact]
    public void AddEntity_RemovedSupport_ThrowsArgumentException()
    {
      // Arrange: The table, removed.
      var editor = WithTable(out var table);
      editor.RemoveEntity(table);

      // Act/Assert: A removed support is refused as input.
      Assert.Throws<ArgumentException>("spec", () => editor.AddEntity(OnTable(table, Keys, 1.5f, 1.5f)));
    }
  }

  /// <summary>Slots of carried entities: claimed outside the root's footprint, shared on one root.</summary>
  public sealed class SlotTests
  {
    [Fact]
    public void AddEntity_TallTv_ClaimsCellAboveItsStand()
    {
      // Arrange: The dresser and a TV on it rising to 1.5 m, into cell (1, 0, 1).
      var editor = CreateEditor();
      var dresser = editor.AddEntity(DresserSpec);
      var tv = editor.AddEntity(On(dresser, Tv, new Vector3(1.5f, 0.35f, DresserTop), new LilPoint(1, 0, 0)));

      // Act: A wall shelf in that cell.
      var issues = editor.FindEntityConflicts(WallShelfSpec);

      // Assert: It overlaps the TV in the cell above the dresser.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(tv), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 1)));
    }

    [Fact]
    public void AddEntity_TwoFramesOnDresser_ShareTheCellAbove()
    {
      // Arrange: The dresser and two tall photo frames on it, both rising into cell (1, 0, 1).
      var editor = CreateEditor();
      var dresser = editor.AddEntity(DresserSpec);
      var left = editor.AddEntity(On(dresser, Frame, new Vector3(1.3f, 0.35f, DresserTop), new LilPoint(1, 0, 0)));
      var right = editor.AddEntity(On(dresser, Frame, new Vector3(1.7f, 0.35f, DresserTop), new LilPoint(1, 0, 0)));

      // Act: The wall shelf in that cell, before and after removing the left frame.
      var both = editor.FindEntityConflicts(WallShelfSpec);
      editor.RemoveEntity(left);
      var one = editor.FindEntityConflicts(WallShelfSpec);

      // Assert: One overlap per frame; after the removal the right frame still holds the cell.
      Assert.True(both.Select(issue => issue.Code).SequenceEqual([EnIssueCode.MapEntityOverlap, EnIssueCode.MapEntityOverlap]), "One overlap per frame.");
      Assert.True(both[0].Subjects[0] == LilIssueSubject.Entity(left) && both[1].Subjects[0] == LilIssueSubject.Entity(right), "Frames in ascending id order.");
      AssertSingle(one, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(right), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 1)));
    }

    [Fact]
    public void Construction_RebuildsSharedSlotsAndSupportIndex()
    {
      // Arrange: The two frames on the dresser, then a new editor over the map.
      var editor = CreateEditor();
      var dresser = editor.AddEntity(DresserSpec);
      editor.AddEntity(On(dresser, Frame, new Vector3(1.3f, 0.35f, DresserTop), new LilPoint(1, 0, 0)));
      editor.AddEntity(On(dresser, Frame, new Vector3(1.7f, 0.35f, DresserTop), new LilPoint(1, 0, 0)));
      var reloaded = new LevelMapEditor(editor.Map, WorldSeed);

      // Act: The wall shelf, and removing the dresser.
      var issues = reloaded.FindEntityConflicts(WallShelfSpec);
      var removed = reloaded.RemoveEntity(dresser);

      // Assert: Both frames still hold the cell, and the cascade still works.
      Assert.True(issues.Count == 2, "Both frames hold the shared cell after construction.");
      Assert.True(removed.SequenceEqual([LilMapObjectRef.Entity(1), LilMapObjectRef.Entity(2), LilMapObjectRef.Entity(3)]), "The frames go with the dresser.");
    }
  }

  /// <summary>Removal cascades from a support to what it carries.</summary>
  public sealed class RemovalTests
  {
    [Fact]
    public void RemoveEntity_Table_RemovesTheKeysOnIt()
    {
      // Arrange: Keys on the table.
      var editor = WithTable(out var table);
      var keys = editor.AddEntity(OnTable(table, Keys, 1.5f, 1.5f));

      // Act: Remove the table.
      var removed = editor.RemoveEntity(table);

      // Assert: Both are removed and returned; their slots are free again.
      Assert.True(removed.SequenceEqual([LilMapObjectRef.Entity(table), LilMapObjectRef.Entity(keys)]), "Table and keys are returned.");
      Assert.True(editor.Map.Entities[keys - 1].Removed, "The keys are removed.");
      Assert.True(editor.FindEntityConflicts(TableSpec).Count == 0, "The table's cell is free again.");
    }

    [Fact]
    public void RemoveEntity_Keys_KeepsTheTable()
    {
      // Arrange: Keys on the table.
      var editor = WithTable(out var table);
      var keys = editor.AddEntity(OnTable(table, Keys, 1.5f, 1.5f));

      // Act: Remove the keys.
      var removed = editor.RemoveEntity(keys);

      // Assert: The cascade is one way; the spot is free for new keys.
      Assert.True(removed.SequenceEqual([LilMapObjectRef.Entity(keys)]), "Only the keys are removed.");
      Assert.False(editor.Map.Entities[table - 1].Removed, "The table stays.");
      Assert.True(editor.FindEntityConflicts(OnTable(table, Keys, 1.5f, 1.5f)).Count == 0, "The spot is free again.");
    }
  }
}
