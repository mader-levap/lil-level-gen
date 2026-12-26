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

  /// <summary>The dresser flush with the south wall in cell (1, 0, 0): top 1.0..2.0 × 0..0.6 at 0.9 m.</summary>
  private static readonly LilEntitySpec DresserSpec = Grid(Dresser, new Vector3(1.5f, 0.3f, 0f), new LilPoint(1, 0, 0));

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
      var standing = editor.FindEntityConflicts(On(bookcase, Book, new Vector3(1.7f, 0.15f, CompartmentBottom + BookHalfHeight), new LilPoint(1, 0, 0),
        BookStanding));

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

      // Act: Keys beside its top, anchored in the next cell.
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
    /// <summary>
    /// A TV floating in cell (1, 0, 1) at y 0.4..0.5 and z 1.2..1.8, across the tops of frames on the dresser (drawn at
    /// y 0.43..0.47 and z 1.0..1.3).
    /// </summary>
    private static readonly LilEntitySpec FloatingTv = Grid(Tv, new Vector3(1.5f, 0.45f, 1.2f), new LilPoint(1, 0, 1));

    [Fact]
    public void AddEntity_TallTv_ClaimsCellAboveItsStand()
    {
      // Arrange: The dresser and a TV on it rising to 1.5 m, into cell (1, 0, 1).
      var editor = CreateEditor();
      var dresser = editor.AddEntity(DresserSpec);
      var tv = editor.AddEntity(On(dresser, Tv, new Vector3(1.5f, 0.35f, DresserTop), new LilPoint(1, 0, 0)));

      // Act: Keys floating in that cell, inside the TV as drawn (y 0.4..0.5, z 1.0..1.6).
      var issues = editor.FindEntityConflicts(Grid(Keys, new Vector3(1.5f, 0.45f, 1.2f), new LilPoint(1, 0, 1)));

      // Assert: They overlap the TV in the cell above the dresser, which the TV holds.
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

      // Act: A TV floating in that cell across both frames' tops, before and after removing the left frame.
      var both = editor.FindEntityConflicts(FloatingTv);
      editor.RemoveEntity(left);
      var one = editor.FindEntityConflicts(FloatingTv);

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

      // Act: The floating TV across both frames, and removing the dresser.
      var issues = reloaded.FindEntityConflicts(FloatingTv);
      var removed = reloaded.RemoveEntity(dresser);

      // Assert: Both frames still hold the cell, and the cascade still works.
      Assert.True(issues.Count == 2, "Both frames are found in the shared cell after construction.");
      Assert.True(removed.SequenceEqual([LilMapObjectRef.Entity(1), LilMapObjectRef.Entity(2), LilMapObjectRef.Entity(3)]), "The frames go with the dresser.");
    }
  }

  /// <summary>Stacks of any depth: chains, which way is up, compartments below, overlap and removal along a chain.</summary>
  public sealed class ChainTests
  {
    /// <summary>The cover height of a book lying on another lying on the table, by level (1 = on the table).</summary>
    private static float OnPile(int level) => TableTop + level * BookThickness;

    /// <summary>A crate on its side (resting on −X, up its local +X).</summary>
    private static readonly Quaternion OnItsSide = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2);

    /// <summary>The codes of issues, in order.</summary>
    private static EnIssueCode[] Codes(IReadOnlyList<LilIssue> issues) => issues.Select(issue => issue.Code).ToArray();

    [Fact]
    public void VaseOnABookOnTheTable_AndAPileOfThree_AreAllowed()
    {
      // Arrange: The table, a lying book on it with a vase on its cover, and a second book.
      var editor = WithTable(out var table);
      var book = editor.AddEntity(OnTable(table, PileBook, 1.3f, 1.5f));
      var vase = editor.AddEntity(On(book, Vase, new Vector3(1.3f, 1.5f, OnPile(1)), new LilPoint(1, 1, 0)));
      var bottom = editor.AddEntity(OnTable(table, PileBook, 1.7f, 1.5f));

      // Act: Two books piled on the second.
      var middleSpec = On(bottom, PileBook, new Vector3(1.7f, 1.5f, OnPile(1)), new LilPoint(1, 1, 0));
      var middleIssues = editor.FindEntityConflicts(middleSpec);
      var middle = editor.AddEntity(middleSpec);
      var topIssues = editor.FindEntityConflicts(On(middle, PileBook, new Vector3(1.7f, 1.5f, OnPile(2)), new LilPoint(1, 1, 0)));

      // Assert: Every level is allowed; the vase stands two levels up.
      Assert.True(vase > book && middleIssues.Count == 0, $"Vase {vase}; middle book: {string.Join("; ", middleIssues.Select(issue => issue.Message))}");
      Assert.Empty(topIssues);
    }

    [Fact]
    public void RemoveEntity_AlongAPile_RemovesWhatIsAbove()
    {
      // Arrange: A pile of three books on the table.
      var editor = WithTable(out var table);
      var bottom = editor.AddEntity(OnTable(table, PileBook, 1.5f, 1.5f));
      var middle = editor.AddEntity(On(bottom, PileBook, new Vector3(1.5f, 1.5f, OnPile(1)), new LilPoint(1, 1, 0)));
      var top = editor.AddEntity(On(middle, PileBook, new Vector3(1.5f, 1.5f, OnPile(2)), new LilPoint(1, 1, 0)));

      // Act: Remove the middle book, then the table.
      var middleRemoved = editor.RemoveEntity(middle);
      var tableRemoved = editor.RemoveEntity(table);

      // Assert: The middle book takes the top one; the table takes the rest.
      Assert.True(middleRemoved.SequenceEqual([LilMapObjectRef.Entity(middle), LilMapObjectRef.Entity(top)]), "Middle and top books.");
      Assert.True(tableRemoved.SequenceEqual([LilMapObjectRef.Entity(table), LilMapObjectRef.Entity(bottom)]), "Table and bottom book.");
    }

    [Fact]
    public void RemoveEntity_UnderAPile_RemovesTheWholePile()
    {
      // Arrange: A pile of three books on the table.
      var editor = WithTable(out var table);
      var bottom = editor.AddEntity(OnTable(table, PileBook, 1.5f, 1.5f));
      var middle = editor.AddEntity(On(bottom, PileBook, new Vector3(1.5f, 1.5f, OnPile(1)), new LilPoint(1, 1, 0)));
      var top = editor.AddEntity(On(middle, PileBook, new Vector3(1.5f, 1.5f, OnPile(2)), new LilPoint(1, 1, 0)));

      // Act: Remove the table.
      var removed = editor.RemoveEntity(table);

      // Assert: However many levels are above it, all go.
      Assert.Equal(new[] { table, bottom, middle, top }.Select(LilMapObjectRef.Entity), removed);
      Assert.True(editor.Map.Entities.All(entity => entity.Removed), "Nothing should be left.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ItemWithoutABody_MayOverlapAnotherOnTheTable_InEitherOrder(bool bodyFirst)
    {
      // Arrange: A marker that rests on surfaces but has no body, and a vase at the same spot.
      var editor = WithTable(out var table);
      var marker = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "stack.marker", BoxMin = new Vector3(-0.1f, -0.1f, 0f), BoxMax = new Vector3(0.1f, 0.1f, 0.2f), Occupancy = EnOccupancy.None,
        RestFaces = EnRestFaces.Bottom,
      });
      editor.AddEntity(OnTable(table, bodyFirst ? Vase : marker, 1.5f, 1.5f));

      // Act: The other one on top of it.
      var issues = editor.FindEntityConflicts(OnTable(table, bodyFirst ? marker : Vase, 1.5f, 1.5f));

      // Assert: Only two bodies can be in each other's way.
      Assert.Empty(issues);
    }

    [Fact]
    public void VaseOnAStandingBook_IsRefused()
    {
      // Arrange: A book standing on its edge on the table (0.25 m high).
      var editor = WithTable(out var table);
      var book = editor.AddEntity(OnTable(table, PileBook, 1.5f, 1.5f, TableTop + BookHalfHeight, BookStanding));

      // Act: A vase on its top edge.
      var issues = editor.FindEntityConflicts(On(book, Vase, new Vector3(1.5f, 1.5f, TableTop + 2 * BookHalfHeight), new LilPoint(1, 1, 0)));

      // Assert: A standing book offers no surface (its cover belongs to Bottom).
      AssertSingle(issues, EnIssueCode.MapEntityNotOnSurface, LilIssueSubject.Entity(book));
    }

    [Fact]
    public void CrateOnItsSide_CarriesByItsSide_OnTheFloorAndOnTheTable()
    {
      // Arrange: A crate on its side mounted on the floor in cell (0, 1, 0) (0.6 m cube), and one carried by the table.
      var editor = WithTable(out var table);
      var floorCrate = editor.AddEntity(Grid(SideCrate, new Vector3(SideCrateSize + 0.1f, 1.5f, 0f), new LilPoint(0, 1, 0), EnMount.Floor, OnItsSide));
      var tableCrate = editor.AddEntity(OnTable(table, SideCrate, 1.8f, 1.5f, rotation: OnItsSide));

      // Act: A book on the side of each, now facing up.
      var onFloorCrate = editor.FindEntityConflicts(On(floorCrate, PileBook, new Vector3(0.4f, 1.5f, SideCrateSize), new LilPoint(0, 1, 0)));
      var onTableCrate = editor.FindEntityConflicts(On(tableCrate, PileBook, new Vector3(1.5f, 1.5f, TableTop + SideCrateSize), new LilPoint(1, 1, 1)));

      // Assert: Both are allowed; the crates' tops (now upright walls) carry nothing.
      Assert.Empty(onFloorCrate);
      Assert.Empty(onTableCrate);
      Assert.Equal(0f, editor.FindSurfaceHeadroom(floorCrate, 0));
      Assert.Equal(0f, editor.FindSurfaceHeadroom(tableCrate, 0));
    }

    [Fact]
    public void StandingBookOnALyingBook_PivotInTheCellAbove_IsAllowed()
    {
      // Arrange: A lying book on the dresser (top 0.9 m, cover 0.95 m; its footprint is cell z = 0 only).
      var editor = CreateEditor();
      var dresser = editor.AddEntity(DresserSpec);
      var book = editor.AddEntity(On(dresser, PileBook, new Vector3(1.5f, 0.3f, DresserTop), new LilPoint(1, 0, 0)));

      // Act: A book standing on it: its pivot at 1.075 m lies in cell z = 1, its anchor in the lower book's cell z = 0.
      var spec = On(book, PileBook, new Vector3(1.5f, 0.3f, DresserTop + BookThickness + BookHalfHeight), new LilPoint(1, 0, 0), BookStanding);
      var issues = editor.FindEntityConflicts(spec);

      // Assert: Allowed: the pivot lies in its own footprint.
      Assert.True(issues.Count == 0, string.Join("; ", issues.Select(issue => issue.Message)));
    }

    [Fact]
    public void UprightCrate_OffersOnlyTheSurfacesOfItsBottom()
    {
      // Arrange: The side crate standing upright on the floor over x 1.5..2.1. Turned onto its side, its side surface
      // would lie at this height over x 0.9..1.5 of its rest frame.
      var editor = CreateEditor();
      var crate = editor.AddEntity(Grid(SideCrate, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor));

      // Act: Keys on its top, and keys where the side surface would be.
      var onTop = editor.FindEntityConflicts(On(crate, Keys, new Vector3(1.8f, 1.5f, SideCrateSize), new LilPoint(1, 1, 0)));
      var onSide = editor.FindEntityConflicts(On(crate, Keys, new Vector3(1.2f, 1.5f, SideCrateSize), new LilPoint(1, 1, 0)));

      // Assert: Only the top holds them.
      Assert.Empty(onTop);
      AssertSingle(onSide, EnIssueCode.MapEntityNotOnSurface, LilIssueSubject.Entity(crate));
    }

    [Theory]
    [InlineData(EnRestFaces.XMinus)]
    [InlineData(EnRestFaces.XPlus)]
    [InlineData(EnRestFaces.YMinus)]
    [InlineData(EnRestFaces.YPlus)]
    public void CrateOnItsSide_OffersTheOpenSurfaceOfThatSide(EnRestFaces side)
    {
      // Arrange: A 0.6 m cube with its pivot in the middle of the given side, whose only surface is the open side opposite.
      const float Half = 0.3f;
      var editor = CreateEditor();
      var up = side switch { EnRestFaces.XMinus => Vector3.UnitX, EnRestFaces.XPlus => -Vector3.UnitX, EnRestFaces.YMinus => Vector3.UnitY, _ => -Vector3.UnitY };
      var across = Half * (Vector3.One - Vector3.Abs(up));
      var cube = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.cube", BoxMin = Half * up - new Vector3(Half), BoxMax = Half * up + new Vector3(Half), Occupancy = EnOccupancy.Body, RestFaces = side,
        Surfaces = [new LilEntitySurface(2 * Half * up - across, 2 * Half * up + across, side)],
      });
      var rotation = Quaternion.CreateFromAxisAngle(Vector3.Cross(up, Vector3.UnitZ), MathF.PI / 2);
      var crate = editor.AddEntity(Grid(cube, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor, rotation));

      // Act: Room above the surface, and keys on it.
      var headroom = editor.FindSurfaceHeadroom(crate, 0);
      var issues = editor.FindEntityConflicts(On(crate, Keys, new Vector3(1.5f, 1.5f, 2 * Half), new LilPoint(1, 1, 0)));

      // Assert: Nothing closes it but the ceiling: its slab ends at 1.9 m, and the floor slab lifts the 0.6 m cube by 0.1 m.
      Assert.Equal(1.2f, headroom, 3);
      Assert.True(issues.Count == 0, string.Join("; ", issues.Select(issue => issue.Message)));
    }

    [Theory]
    [InlineData(EnMount.YMinus)]
    [InlineData(EnMount.XMinus)]
    public void CrateFixedToAWallByItsBottom_HasTheRoomAcrossTheRoom(EnMount mount)
    {
      // Arrange: A 0.2 m thick wall on the west side like the one in the south, and the 0.6 m crate with its bottom against one of them.
      var editor = CreateEditor();
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, 0, 0, 0, 4, 2), new LilFace(1, 0, 0, 0));
      var spec = mount == EnMount.YMinus
        ? Grid(SideCrate, new Vector3(1.2f, 0f, 1.2f), new LilPoint(1, 0, 1), mount, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2))
        : Grid(SideCrate, new Vector3(0f, 1.2f, 1.2f), new LilPoint(0, 1, 1), mount, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2));

      // Act: Room over its top, which faces into the room.
      var headroom = editor.FindSurfaceHeadroom(editor.AddEntity(spec), 0);

      // Assert: From 0.1 m of wall and 0.6 m of crate to the far end of the 4 m room.
      Assert.Equal(4f - 0.1f - SideCrateSize, headroom, 3);
    }

    [Theory]
    [InlineData(CoordinateLimits.MaxCell, EnMount.Floor)]
    [InlineData(CoordinateLimits.MinCell, EnMount.Ceiling)]
    public void FindSurfaceHeadroom_AtTheCoordinateLimits_EndsThere(int cellZ, EnMount mount)
    {
      // Arrange: One owned cell at the very top or bottom of the world, with a 0.2 m thick slab on its inner side only
      // and a nightstand standing on it, or hanging from it.
      var editor = CreateEditor();
      var cell = new LilPoint(1, 1, cellZ);
      var slab = mount == EnMount.Floor ? cellZ : cellZ + 1;
      editor.FillOwners(Space, new LilBox(cell, new LilPoint(1, 1, 1)), 1);
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Z, slab, 1, 1, 1, 1), new LilFace(1, 0, 0, 0));
      var nightstand = editor.AddEntity(Grid(Nightstand, new Vector3(1.5f, 1.5f, slab), cell, mount, mount == EnMount.Floor ? null : UpsideDown));

      // Act: Room over its top, with no boundary before the limit.
      var headroom = editor.FindSurfaceHeadroom(nightstand, 0);

      // Assert: The rest of the cell, up or down to the limit.
      Assert.Equal(1f - 0.1f - NightstandTop, headroom, 2);
    }

    [Fact]
    public void CarriedEntity_PivotOutsideItsOwnFootprint_Throws()
    {
      // Arrange: A type drawn 2 m away from its pivot, and a table to put it on.
      var editor = CreateEditor();
      var table = editor.AddEntity(Grid(Table, new Vector3(2.5f, 1.5f, 0f), new LilPoint(2, 1, 0)));
      var far = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.far", BoxMin = new Vector3(1.9f, -0.1f, 0f), BoxMax = new Vector3(2.1f, 0.1f, 0.2f), Occupancy = EnOccupancy.Body, RestFaces = EnRestFaces.Bottom,
      });

      // Act/Assert: It would lie on the table, but its position is in a cell it doesn't fill.
      var error = EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(On(table, far, new Vector3(0.5f, 1.5f, TableTop), new LilPoint(2, 1, 0))));
      Assert.Contains("own footprint", error.Message);
    }

    [Theory]
    [InlineData("higher")]
    [InlineData("self")]
    [InlineData("position")]
    [InlineData("rotation")]
    [InlineData("box")]
    [InlineData("own position")]
    public void FindSurfaceHeadroom_OnALoadedChainThatCannotBeComputed_Throws(string fault)
    {
      // Arrange: A crate on a table, broken behind the editor's back: its support, its root, or itself.
      var map = CreateChain(fault == "own position" ? null : fault);
      if (fault == "own position") map.Entities[ChainMiddleId - 1].Position = new Vector3(float.NaN);
      var editor = new LevelMapEditor(map, WorldSeed);

      // Act/Assert: Refused as a bad entity id, instead of a measure of nothing.
      Assert.Throws<ArgumentException>("supportId", () => editor.FindSurfaceHeadroom(ChainMiddleId, 0));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void FindSurfaceHeadroom_SurfaceTheTypeLacks_Throws(int surface)
    {
      // Arrange: A nightstand, which has one surface.
      var editor = CreateEditor();
      var nightstand = editor.AddEntity(Grid(Nightstand, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0)));

      // Act/Assert: Refused as a bad index.
      Assert.Throws<ArgumentOutOfRangeException>("surfaceIndex", () => editor.FindSurfaceHeadroom(nightstand, surface));
    }

    [Fact]
    public void TopOfAHighPile_IsInTheWayOfAShelfFarAboveItsRoot()
    {
      // Arrange: A tall room without a storey slab over the pile: a table with four crates on it, 3.15 m high.
      var editor = CreateEditor();
      editor.FillOwners(Space, new LilBox(new LilPoint(0, 0, 2), new LilPoint(4, 4, 4)), Room);
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Z, 2, 0, 0, 4, 4), default);
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Y, 0, 0, 2, 4, 4), editor.Map.Spaces[Space - 1].GetFace(new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.Y)));
      var support = editor.AddEntity(Grid(Table, new Vector3(1.5f, 0.5f, 0f), new LilPoint(1, 0, 0)));
      for (var index = 0; index < 4; index++)
      {
        // Anchored in the cell its support stands in.
        var anchor = new LilPoint(1, 0, (int)editor.Map.Entities[support - 1].Position.Z);
        support = editor.AddEntity(On(support, Crate, new Vector3(1.5f, 0.5f, TableTop + index * 0.6f), anchor));
      }

      // Act: Hang a shelf on the wall in the topmost crate, and beside the pile.
      var shelf = Grid(WallShelf, new Vector3(1.5f, 0f, 3.05f), new LilPoint(1, 0, 3), EnMount.YMinus);
      var into = editor.FindEntityConflicts(shelf);
      var beside = editor.FindEntityConflicts(shelf with { Position = new Vector3(3.5f, 0f, 3.05f), Anchor = new LilPoint(3, 0, 3) });

      // Assert: The crate is found though its root stands three cells below.
      var issue = Assert.Single(into);
      Assert.True(issue.Code == EnIssueCode.MapEntityOverlap && issue.Subjects.Contains(LilIssueSubject.Entity(support)), issue.Message);
      Assert.Empty(beside);
    }

    [Fact]
    public void TiltedRootOnTheFloor_CarriesNothing()
    {
      // Arrange: A crate mounted on the floor, tipped 0.3 rad about Y onto one bottom edge.
      var editor = CreateEditor();
      var crate = editor.AddEntity(Grid(SideCrate, new Vector3(1.2f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor,
        Quaternion.CreateFromAxisAngle(Vector3.UnitY, -0.3f)));

      // Act: Keys anywhere on it.
      var issues = editor.FindEntityConflicts(On(crate, Keys, new Vector3(1.4f, 1.5f, 0.8f), new LilPoint(1, 1, 0)));

      // Assert: It rests on no face, so it carries nothing; its headroom is 0.
      Assert.Contains(EnIssueCode.MapEntityNotOnSurface, Codes(issues));
      Assert.Contains(issues, issue => issue.Message.Contains("rests on no face", StringComparison.Ordinal));
      Assert.Equal(0f, editor.FindSurfaceHeadroom(crate, 0));
    }

    [Fact]
    public void PileInACompartment_RisingPastTheBoard_IsRefused()
    {
      // Arrange: A book lying in the bookcase's compartment (0.4 m high).
      var editor = CreateEditor();
      var bookcase = editor.AddEntity(BookcaseSpec);
      var book = editor.AddEntity(On(bookcase, PileBook, new Vector3(1.5f, 0.15f, CompartmentBottom), new LilPoint(1, 0, 0)));

      // Act: A 0.45 m vase on it (top at 0.55 m), and a book on it.
      var vase = editor.FindEntityConflicts(On(book, Vase, new Vector3(1.5f, 0.15f, CompartmentBottom + BookThickness), new LilPoint(1, 0, 0)));
      var second = editor.FindEntityConflicts(On(book, PileBook, new Vector3(1.5f, 0.15f, CompartmentBottom + BookThickness), new LilPoint(1, 0, 0)));

      // Assert: The vase passes through the board above; the book fits.
      AssertSingle(vase, EnIssueCode.MapEntityNotOnSurface, LilIssueSubject.Entity(book));
      Assert.Contains("compartment", vase[0].Message, StringComparison.Ordinal);
      Assert.Empty(second);
    }

    [Fact]
    public void ItemInACarriedCompartment_DoesNotOverlapItsSupport_AndIsCappedByIt()
    {
      // Arrange: An open box on the table, and a book lying in its compartment.
      var editor = WithTable(out var table);
      var box = editor.AddEntity(OnTable(table, OpenBox, 1.5f, 1.5f));
      var bookSpec = On(box, PileBook, new Vector3(1.5f, 1.5f, TableTop + OpenBoxFloor), new LilPoint(1, 1, 0));
      var bookIssues = editor.FindEntityConflicts(bookSpec);
      var book = editor.AddEntity(bookSpec);

      // Act: A vase on the book (top 0.52 m above the table's, past the box's 0.28 m rim).
      var vase = editor.FindEntityConflicts(On(book, Vase, new Vector3(1.5f, 1.5f, TableTop + OpenBoxFloor + BookThickness), new LilPoint(1, 1, 0)));

      // Assert: The book lies inside the box without overlapping it; the vase is capped by the box's compartment.
      Assert.Empty(bookIssues);
      AssertSingle(vase, EnIssueCode.MapEntityNotOnSurface, LilIssueSubject.Entity(book));
    }

    [Fact]
    public void FrameOnTheTable_AndVaseOnABook_ShareTheCellAbove_AnItemThereConflictsWithBoth()
    {
      // Arrange: A 0.3 m frame on the table and a vase on a book on it, both rising into cell (1, 1, 1).
      var editor = WithTable(out var table);
      var frame = editor.AddEntity(OnTable(table, Frame, 1.7f, 1.5f));
      var book = editor.AddEntity(OnTable(table, PileBook, 1.3f, 1.5f));
      var vase = editor.AddEntity(On(book, Vase, new Vector3(1.3f, 1.5f, OnPile(1)), new LilPoint(1, 1, 0)));

      // Act: A TV floating in that cell (z 1.05..1.65), across the frame's and the vase's tops.
      var issues = editor.FindEntityConflicts(Grid(Tv, new Vector3(1.5f, 1.5f, 1.05f), new LilPoint(1, 1, 1)));

      // Assert: One overlap with each.
      Assert.Equal([EnIssueCode.MapEntityOverlap, EnIssueCode.MapEntityOverlap], Codes(issues));
      Assert.True(issues[0].Subjects[0] == LilIssueSubject.Entity(frame) && issues[1].Subjects[0] == LilIssueSubject.Entity(vase),
        $"Holders {issues[0].Subjects[0]}, {issues[1].Subjects[0]}.");
    }

    [Fact]
    public void ItemOverlappingAPile_ReportsEachLevel()
    {
      // Arrange: Two books piled on the table (x 1.175..1.425).
      var editor = WithTable(out var table);
      var bottom = editor.AddEntity(OnTable(table, PileBook, 1.3f, 1.5f));
      var top = editor.AddEntity(On(bottom, PileBook, new Vector3(1.3f, 1.5f, OnPile(1)), new LilPoint(1, 1, 0)));

      // Act: A frame on the table reaching into both (x 1.35..1.55).
      var issues = editor.FindEntityConflicts(OnTable(table, Frame, 1.45f, 1.5f));

      // Assert: One stack overlap per book, ascending.
      Assert.Equal([EnIssueCode.MapEntityStackOverlap, EnIssueCode.MapEntityStackOverlap], Codes(issues));
      Assert.True(issues[0].Subjects.Single() == LilIssueSubject.Entity(bottom) && issues[1].Subjects.Single() == LilIssueSubject.Entity(top),
        "The bottom book, then the top one.");
    }
  }

  /// <summary>Headroom on carried supports and per resting face.</summary>
  public sealed class ChainHeadroomTests
  {
    /// <summary>Tolerance of headroom comparisons, meters.</summary>
    private const float Tolerance = 1e-4f;

    [Fact]
    public void LyingBookOnTheTable_HasTheTablesHeadroomLessItsThickness()
    {
      // Arrange: A book lying on the table.
      var editor = WithTable(out var table);
      var book = editor.AddEntity(OnTable(table, PileBook, 1.5f, 1.5f));

      // Act: Measure over the table and over the book.
      var tableRoom = editor.FindSurfaceHeadroom(table, 0);
      var bookRoom = editor.FindSurfaceHeadroom(book, 0);

      // Assert: 0.05 m less.
      Assert.True(MathF.Abs(tableRoom - BookThickness - bookRoom) <= Tolerance, $"Table {tableRoom}, book {bookRoom}.");
    }

    [Fact]
    public void BookInACompartment_HasTheRoomLeftUnderTheBoard()
    {
      // Arrange: A book lying in the bookcase's compartment.
      var editor = CreateEditor();
      var bookcase = editor.AddEntity(BookcaseSpec);
      var book = editor.AddEntity(On(bookcase, PileBook, new Vector3(1.5f, 0.15f, CompartmentBottom), new LilPoint(1, 0, 0)));

      // Act: Measure over the book.
      var headroom = editor.FindSurfaceHeadroom(book, 0);

      // Assert: 0.4 − 0.05 m.
      Assert.True(MathF.Abs(headroom - (CompartmentTop - CompartmentBottom - BookThickness)) <= Tolerance, $"Headroom {headroom}.");
    }

    [Fact]
    public void StandingBook_HasNoRoomOnItsCover()
    {
      // Arrange: A book standing on its edge on the table.
      var editor = WithTable(out var table);
      var book = editor.AddEntity(OnTable(table, PileBook, 1.5f, 1.5f, TableTop + BookHalfHeight, BookStanding));

      // Act/Assert: Its cover isn't offered.
      Assert.Equal(0f, editor.FindSurfaceHeadroom(book, 0));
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

  /// <summary>Overhang and yaw: an item may reach past an open surface while enough of its face in contact lies on it.</summary>
  public sealed class OverhangTests
  {
    /// <summary>The cover height of a book lying on a book on the table.</summary>
    private const float OnBook = TableTop + BookThickness;

    /// <summary>A turn about up by degrees.</summary>
    private static Quaternion Yaw(float degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, degrees * MathF.PI / 180f);

    [Fact]
    public void BookOnABook_Shifted4cm_IsAllowed_7cm_IsRefused()
    {
      // Arrange: A lying book on the table (cover 0.25 m long along X).
      var editor = WithTable(out var table);
      var bottom = editor.AddEntity(OnTable(table, PileBook, 1.5f, 1.5f));

      // Act: A book on it shifted along its length: 84% on the cover, then 72%.
      var shifted4 = editor.FindEntityConflicts(On(bottom, PileBook, new Vector3(1.54f, 1.5f, OnBook), new LilPoint(1, 1, 0)));
      var shifted7 = editor.FindEntityConflicts(On(bottom, PileBook, new Vector3(1.57f, 1.5f, OnBook), new LilPoint(1, 1, 0)));

      // Assert: Below the limit it is fine; past it the book lies on no surface.
      Assert.True(shifted4.Count == 0, $"4 cm: {string.Join("; ", shifted4.Select(issue => issue.Message))}");
      AssertSingle(shifted7, EnIssueCode.MapEntityNotOnSurface, LilIssueSubject.Entity(bottom));
    }

    [Fact]
    public void BookOnABook_Turned10Degrees_IsAllowed_Turned90_IsRefused()
    {
      // Arrange: A lying book on the table.
      var editor = WithTable(out var table);
      var bottom = editor.AddEntity(OnTable(table, PileBook, 1.5f, 1.5f));

      // Act: A book on it in place, turned 10° (92% on the cover), then 90° (72%).
      var turned10 = editor.FindEntityConflicts(On(bottom, PileBook, new Vector3(1.5f, 1.5f, OnBook), new LilPoint(1, 1, 0), Yaw(10f)));
      var turned90 = editor.FindEntityConflicts(On(bottom, PileBook, new Vector3(1.5f, 1.5f, OnBook), new LilPoint(1, 1, 0), Yaw(90f)));

      // Assert: A slight twist rests; a crossed book hangs out too far.
      Assert.True(turned10.Count == 0, $"10°: {string.Join("; ", turned10.Select(issue => issue.Message))}");
      AssertSingle(turned90, EnIssueCode.MapEntityNotOnSurface, LilIssueSubject.Entity(bottom));
    }

    [Fact]
    public void VaseOverTheTableEdge_15Percent_IsAllowed_25Percent_IsRefused()
    {
      // Arrange: The table (top up to x = 1.9).
      var editor = WithTable(out var table);

      // Act: A vase (0.15 m wide) reaching past the edge by 15%, then by 25%.
      var out15 = editor.FindEntityConflicts(OnTable(table, Vase, 1.9f - 0.075f + 0.0225f, 1.5f));
      var out25 = editor.FindEntityConflicts(OnTable(table, Vase, 1.9f - 0.075f + 0.0375f, 1.5f));

      // Assert: Only the second is too far out.
      Assert.True(out15.Count == 0, $"15%: {string.Join("; ", out15.Select(issue => issue.Message))}");
      AssertSingle(out25, EnIssueCode.MapEntityNotOnSurface, LilIssueSubject.Entity(table));
    }

    [Fact]
    public void BookPokingOutOfACompartment_IsRefused()
    {
      // Arrange: An open box on the table; its compartment reaches 0.18 m from its center.
      var editor = WithTable(out var table);
      var box = editor.AddEntity(OnTable(table, OpenBox, 1.5f, 1.5f));

      // Act: A book in it, 1.5 cm through the wall (94% of its face on the compartment's floor).
      var issues = editor.FindEntityConflicts(On(box, PileBook, new Vector3(1.57f, 1.5f, TableTop + OpenBoxFloor), new LilPoint(1, 1, 0)));

      // Assert: A compartment's walls allow no overhang.
      AssertSingle(issues, EnIssueCode.MapEntityNotOnSurface, LilIssueSubject.Entity(box));
    }
  }

  /// <summary>Loaded maps with a broken chain or a carried entity that can't be computed: the editor works around them.</summary>
  public sealed class BrokenChainTests
  {
    /// <summary>Every fault below the middle of a chain.</summary>
    public static TheoryData<string> Faults() => [.. ChainFaults];

    [Theory]
    [MemberData(nameof(Faults))]
    public void AddEntity_OnABrokenChain_IsRefusedWithAnIssue(string fault)
    {
      // Arrange: A loaded map whose crate stands on a faulty chain.
      var editor = new LevelMapEditor(CreateChain(fault), WorldSeed);
      var keys = On(ChainMiddleId, Keys, new Vector3(1.7f, 1.5f, ChainTop), new LilPoint(1, 1, 1));

      // Act: Ask about keys on the crate, beside the lamp.
      var issues = editor.FindEntityConflicts(keys);

      // Assert: The crate can't carry them; adding is refused and changes nothing.
      AssertSingle(issues, EnIssueCode.MapEntitySupportInvalid, LilIssueSubject.Entity(ChainMiddleId));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddEntity(keys));
    }

    [Fact]
    public void AddEntity_OnASoundChain_IsAllowed()
    {
      // Arrange: The same chain without a fault, loaded.
      var editor = new LevelMapEditor(CreateChain(), WorldSeed);

      // Act: Ask about the same keys.
      var issues = editor.FindEntityConflicts(On(ChainMiddleId, Keys, new Vector3(1.7f, 1.5f, ChainTop), new LilPoint(1, 1, 1)));

      // Assert: Allowed.
      Assert.True(issues.Count == 0, $"Issues: {string.Join("; ", issues.Select(issue => issue.Message))}");
    }

    [Fact]
    public void AddEntity_OnASupportAtNaN_IsRefusedWithAnIssue()
    {
      // Arrange: The crate at NaN on a sound table.
      var map = CreateChain();
      map.Entities[ChainMiddleId - 1].Position = new Vector3(float.NaN);
      var editor = new LevelMapEditor(map, WorldSeed);

      // Act: Ask about keys on the crate.
      var issues = editor.FindEntityConflicts(On(ChainMiddleId, Keys, new Vector3(1.7f, 1.5f, ChainTop), new LilPoint(1, 1, 1)));

      // Assert: A support whose footprint is unknown carries nothing.
      AssertSingle(issues, EnIssueCode.MapEntitySupportInvalid, LilIssueSubject.Entity(ChainMiddleId));
    }

    [Theory]
    [InlineData("entity")]
    [InlineData("reservation")]
    [InlineData("carried")]
    [InlineData("feature")]
    public void Add_NearASoundTableCarryingAnItemAtNaN_IsAllowed(string added)
    {
      // Arrange: A loaded map with keys at NaN on the table in cell (1, 1, 0).
      var map = WithTable(out var table).Map;
      new LevelMapEditor(map, WorldSeed).AddEntity(OnTable(table, Keys, 1.3f, 1.5f));
      map.Entities[1].Position = new Vector3(float.NaN);
      var editor = new LevelMapEditor(map, WorldSeed);
      var beside = Grid(Nightstand, new Vector3(2.5f, 1.5f, 0f), new LilPoint(2, 1, 0));

      // Act: Ask about something next to the table, or on it.
      var issues = added switch
      {
        "entity" => editor.FindEntityConflicts(beside),
        "reservation" => editor.FindEntityConflicts(beside with { Kind = EnEntityKind.Reserve }),
        "carried" => editor.FindEntityConflicts(OnTable(table, Lamp, 1.6f, 1.5f)),
        _ => editor.FindFeatureConflicts(new LilFeatureSpec { SpaceId = Space, Kind = EnFeatureKind.Ladder, Box = TestMaps.Box(2, 1, 0, 2, 1, 1) }),
      };

      // Assert: The keys claim nothing, so they are in nobody's way.
      Assert.True(issues.Count == 0, $"{added}: {string.Join("; ", issues.Select(issue => issue.Message))}");
    }

    [Fact]
    public void AddEntity_NearARootCarryingIntoAnotherSpace_IgnoresTheCarried()
    {
      // Arrange: The table stands in space 2, its crate and lamp in space 1, in the same cells.
      var editor = new LevelMapEditor(CreateChain("space"), WorldSeed);

      // Act: Ask about keys in space 2, where the crate would be.
      var issues = editor.FindEntityConflicts(Grid(Keys, new Vector3(1.5f, 1.5f, TableTop + 0.4f), new LilPoint(1, 1, 1)) with { SpaceId = 2 });

      // Assert: Things in another space are in nobody's way.
      Assert.True(issues.Count == 0, $"Issues: {string.Join("; ", issues.Select(issue => issue.Message))}");
    }
  }
}
