using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Thickness;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// What may be beside an opening, over it and under it, in the faces it cuts: only its clear area and its frame are in the way, and so is
/// the space kept clear before it. On
/// <see cref="Helpers.TestMaps.Thickness"/>, whose wall on plane X = 3 has its surface at x = 2.925. Every case is judged by the editor
/// and by the validator.
/// </summary>
public sealed class LevelMapEditorOpeningOutlineTests
{
  /// <summary>A window right under the ceiling of the 3 m storey, two cells wide: from 2.38 m up with its frame.</summary>
  private static readonly LilOpeningSpec HighWindow = new()
  {
    SpaceId = Space, Rect = new LilFaceRect(EnDimension.X, 3, 0, 2, 2, 1), Kind = EnOpeningKind.Window, Inset = new LilInset(0.4f, 0.44f, 0.4f, 0.21f),
    Frame = new LilInset(0.06f, 0.06f, 0.06f, 0.06f), FrameProtrusion = 0.02f,
  };

  /// <summary>A narrow window at the low end of cell (2, 1, 1): from y = 1.05 to 1.55 with its frame.</summary>
  private static readonly LilOpeningSpec NarrowWindow = new()
  {
    SpaceId = Space, Rect = new LilFaceRect(EnDimension.X, 3, 1, 1, 1, 1), Kind = EnOpeningKind.Window, Inset = new LilInset(0.1f, 0.1f, 0.5f, 0.1f),
    Frame = new LilInset(0.05f, 0.05f, 0.05f, 0.05f), FrameProtrusion = 0.02f,
  };

  /// <summary>Add a body type standing on its pivot, as deep as wide.</summary>
  private static ushort AddBox(LevelMapEditor editor, float width, float height) => editor.AddEntityType(new LilEntityTypeSpec
  {
    Key = "test.box", BoxMin = new Vector3(-width / 2, -width / 2, 0f), BoxMax = new Vector3(width / 2, width / 2, height), Occupancy = EnOccupancy.Body,
  });

  /// <summary>Assert what editor and validator say about a thing beside an opening.</summary>
  /// <param name="opening">The opening.</param>
  /// <param name="thing">Adds the thing's type and describes it.</param>
  /// <param name="expected">The codes, in order; none when it is allowed.</param>
  private static void AssertJudged(LilOpeningSpec opening, Func<LevelMapEditor, LilEntitySpec> thing, params EnIssueCode[] expected)
  {
    // The editor: the opening is there first.
    var editor = CreateEditor(3);
    editor.AddOpening(opening);
    var issues = editor.FindEntityConflicts(thing(editor));
    Assert.True(issues.Select(issue => issue.Code).SequenceEqual(expected), $"Editor: {string.Join("; ", issues.Select(issue => issue.Message))}");

    // The validator: the opening is cut behind the thing.
    var late = CreateEditor(3);
    var id = late.AddEntity(thing(late));
    late.AddOpening(opening);
    var found = new MapValidator(late.Map, CnfValidMapOpt.Default).Validate().Issues.Where(issue => issue.Subjects.Contains(LilIssueSubject.Entity(id))).ToList();
    Assert.True(found.Select(issue => issue.Code).SequenceEqual(expected), $"Validator: {string.Join("; ", found.Select(issue => issue.Message))}");
  }

  /// <summary>The codes of a covered opening, or none.</summary>
  private static EnIssueCode[] Blocked(bool blocks) => blocks ? [EnIssueCode.MapEntityBlocksOpening] : [];

  /// <summary>Standing furniture.</summary>
  public sealed class StandingTests
  {
    [Theory]
    [InlineData(1.95f, false)] // stands in two rows and is drawn 0.075 m into the window's
    [InlineData(2.25f, false)] // 5 mm below the frame
    [InlineData(2.27f, true)]
    public void BodyUnderAHighWindow_BlocksIt_OnlyWhenItReachesTheFrame(float height, bool blocks) =>
      // Act/Assert: A post at the wall; the floor lifts it by 0.125 m.
      AssertJudged(HighWindow, editor => Grid(AddBox(editor, 0.6f, height), new Vector3(2.7f, 1f, 0f), new LilPoint(2, 1, 0), EnMount.Floor), Blocked(blocks));

    [Fact]
    public void BodyDrawnIntoTheRowOfALowWindow_BlocksIt() =>
      // Act/Assert: The same post as above, 1.95 m high; the window reaches down to its row's edge. The post isn't moved off a frame it
      // meets only above its own cells, so it is drawn into it.
      AssertJudged(HighWindow with { Inset = new LilInset(0.4f, 0f, 0.4f, 0.21f), Frame = default },
        editor => Grid(AddBox(editor, 0.6f, 1.95f), new Vector3(2.7f, 1f, 0f), new LilPoint(2, 1, 0), EnMount.Floor),
        EnIssueCode.MapEntityHitsBoundary, EnIssueCode.MapEntityBlocksOpening);

    [Theory]
    [InlineData(1.8f, false)]
    [InlineData(1.75f, false)] // touches the frame
    [InlineData(1.74f, true)]
    [InlineData(1.3f, true)]
    public void BodyBesideANarrowWindow_BlocksIt_OnlyWhenItReachesTheFrame(float y, bool blocks) =>
      // Act/Assert: A post 0.4 m wide in the window's cell.
      AssertJudged(NarrowWindow, editor => Grid(AddBox(editor, 0.4f, 1.8f), new Vector3(2.8f, y, 0f), new LilPoint(2, 1, 0), EnMount.Floor), Blocked(blocks));

    [Theory]
    [InlineData(EnFaceSide.A, 2.8f, true)] // on the post's side
    [InlineData(EnFaceSide.B, 2.8f, false)]
    [InlineData(EnFaceSide.A, 2.6f, true)] // away from the wall, 0.075 m from the curtain
    [InlineData(EnFaceSide.A, 2.5f, false)]
    public void BodyBesideADressedWindow_BlocksIt(EnFaceSide front, float x, bool blocks) =>
      // Act/Assert: A curtain may be as wide as the faces.
      AssertJudged(NarrowWindow with { Front = front, DressingFront = "test.curtain", DressingFrontDepth = 0.05f },
        editor => Grid(AddBox(editor, 0.4f, 1.8f), new Vector3(x, 1.8f, 0f), new LilPoint(2, 1, 0), EnMount.Floor), Blocked(blocks));

    [Theory]
    [InlineData(1.8f)]
    [InlineData(1.5f, EnIssueCode.MapEntityHitsBoundary, EnIssueCode.MapEntityBlocksOpening)]
    public void ThingOnATable_HitsAFrameOnlyWhereItStands(float y, params EnIssueCode[] expected)
    {
      // Arrange: A frame standing 0.3 m out of the wall, and a table below it clear of the wall.
      var editor = CreateEditor(3);
      var table = editor.AddEntity(Grid(Table, new Vector3(2.5f, 1.65f, 0f), new LilPoint(2, 1, 0), EnMount.Floor));
      editor.AddOpening(NarrowWindow with { FrameProtrusion = 0.3f });

      // Act: Ask about a book standing on it, at x 2.7..2.8, beside the frame or in it.
      var issues = editor.FindEntityConflicts(
        On(table, Book, new Vector3(2.75f, y, TableTop + BookHalfHeight), new LilPoint(2, 1, 0)) with { Rotation = BookStanding });

      // Assert: Beside the frame there is only the wall.
      Assert.True(issues.Select(issue => issue.Code).SequenceEqual(expected), string.Join("; ", issues.Select(issue => issue.Message)));
    }
  }

  /// <summary>Things on the wall, the floor or the ceiling an opening is in.</summary>
  public sealed class HangingTests
  {
    /// <summary>A door 0.84 m wide and 2.18 m high with its frame, in a wall 3 m high.</summary>
    private static readonly LilOpeningSpec Door = new()
    {
      SpaceId = Space, Rect = new LilFaceRect(EnDimension.X, 3, 1, 0, 1, 3), Kind = EnOpeningKind.Doorway, Inset = new LilInset(0.13f, 0f, 0.13f, 0.87f),
      Frame = new LilInset(0.05f, 0f, 0.05f, 0.05f), FrameProtrusion = 0.02f, PassableFrom = EnOpeningPass.Both,
    };

    /// <summary>A hole in the floor or ceiling of cell (2, 1): x 2.2 to 2.8, y 1.2 to 1.8.</summary>
    private static LilOpeningSpec Hole(int plane) => new()
    {
      SpaceId = Space, Rect = new LilFaceRect(EnDimension.Z, plane, 2, 1, 1, 1), Kind = EnOpeningKind.Hole, Inset = new LilInset(0.2f, 0.2f, 0.2f, 0.2f),
    };

    /// <summary>Add a type.</summary>
    private static ushort Add(LevelMapEditor editor, Vector3 min, Vector3 max, EnOccupancy occupancy) =>
      editor.AddEntityType(new LilEntityTypeSpec { Key = "test.thing", BoxMin = min, BoxMax = max, Occupancy = occupancy });

    /// <summary>Something 0.4 m wide on the wall on plane X = 3, seen from its middle.</summary>
    private static LilEntitySpec OnWall(LevelMapEditor editor, float y, float z, float height, EnOccupancy occupancy) =>
      Grid(Add(editor, new Vector3(-0.18f, -0.2f, -height / 2), new Vector3(0f, 0.2f, height / 2), occupancy), new Vector3(3f, y, z),
        new LilPoint(2, (int)y, (int)z), EnMount.XPlus);

    [Theory]
    [InlineData(2.3f, false)]
    [InlineData(2.28f, false)] // stands on the frame
    [InlineData(2.27f, true)]
    [InlineData(2.05f, true)]
    public void ShelfAboveADoor_BlocksIt_OnlyWhenItReachesTheFrame(float z, bool blocks) =>
      // Act/Assert: A shelf 0.2 m high in a corridor 3 m high.
      AssertJudged(Door, editor => OnWall(editor, 1.5f, z, 0.2f, EnOccupancy.Body), Blocked(blocks));

    [Theory]
    [InlineData(1.75f, EnOccupancy.Body, false)] // touches the frame
    [InlineData(1.74f, EnOccupancy.Body, true)]
    [InlineData(1.3f, EnOccupancy.Body, true)]
    [InlineData(1.75f, EnOccupancy.Surface, false)]
    [InlineData(1.74f, EnOccupancy.Surface, true)]
    [InlineData(1.75f, EnOccupancy.Surface | EnOccupancy.Body, false)]
    [InlineData(1.74f, EnOccupancy.Surface | EnOccupancy.Body, true)]
    public void MirrorBesideANarrowWindow_BlocksIt_OnlyWhenItReachesTheFrame(float y, EnOccupancy occupancy, bool blocks) =>
      // Act/Assert: Both in cell (2, 1, 1).
      AssertJudged(NarrowWindow, editor => OnWall(editor, y, 1.5f, 0.6f, occupancy), Blocked(blocks));

    [Theory]
    [InlineData(EnFaceSide.A, true)]
    [InlineData(EnFaceSide.B, false)]
    public void MirrorBesideADressedWindow_BlocksIt_OnlyOnTheDressedSide(EnFaceSide front, bool blocks) =>
      // Act/Assert: A curtain may be as wide as the faces.
      AssertJudged(NarrowWindow with { Front = front, DressingFront = "test.curtain", DressingFrontDepth = 0.05f },
        editor => OnWall(editor, 1.78f, 1.5f, 0.6f, EnOccupancy.Surface), Blocked(blocks));

    [Theory]
    [InlineData(2f)] // a sixth of its bottom over the hole
    [InlineData(2.04f, EnIssueCode.MapEntityMountContactLow)] // a bit less than a quarter
    public void BoxAtTheEdgeOfAHole_NeedsEnoughFloorBesideIt(float x, params EnIssueCode[] expected) =>
      // Act/Assert: As wide as the hole; the rest of the hole's cell is floor.
      AssertJudged(Hole(0), editor => Grid(AddBox(editor, 0.6f, 0.5f), new Vector3(x, 1.5f, 0f), new LilPoint(2, 1, 0), EnMount.Floor), expected);

    [Theory]
    [InlineData(1.9f, false)] // touches the frame
    [InlineData(2f, true)]
    public void BoxOverARaisedFrameInTheFloor_BlocksIt(float x, bool blocks) =>
      // Act/Assert: Without the raised frame a sixth of its bottom may be over the hole.
      AssertJudged(Hole(0) with { FrameProtrusion = 0.05f },
        editor => Grid(AddBox(editor, 0.6f, 0.5f), new Vector3(x, 1.5f, 0f), new LilPoint((int)x, 1, 0), EnMount.Floor), Blocked(blocks));

    [Theory]
    [InlineData(1.9f, false)] // touches the hole
    [InlineData(1.95f, true)]
    public void RugBesideAHole_BlocksIt_OnlyWhenItReachesIt(float x, bool blocks) =>
      // Act/Assert: It lies partly in the hole's cell.
      AssertJudged(Hole(0), editor => Grid(Add(editor, new Vector3(-0.3f, -0.3f, 0f), new Vector3(0.3f, 0.3f, 0.01f), EnOccupancy.Surface),
        new Vector3(x, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor), Blocked(blocks));

    [Theory]
    [InlineData(2f, false)] // touches the hole
    [InlineData(2.02f, true)]
    public void LampBesideAHoleInTheCeiling_BlocksIt_OnlyWhenItReachesIt(float x, bool blocks) =>
      // Act/Assert: It hangs partly in the hole's cell.
      AssertJudged(Hole(3), editor => Grid(Add(editor, new Vector3(-0.2f, -0.2f, -0.3f), new Vector3(0.2f, 0.2f, 0f), EnOccupancy.Body),
        new Vector3(x, 1.5f, 3f), new LilPoint(2, 1, 2), EnMount.Ceiling), Blocked(blocks));
  }

  /// <summary>Space kept clear by its box instead of whole cells.</summary>
  public sealed class ExactReservationTests
  {
    /// <summary>A reservation of a box, by its corners.</summary>
    private static LilEntitySpec Keep(LevelMapEditor editor, Vector3 min, Vector3 max, EnOccupancy occupancy = EnOccupancy.Body | EnOccupancy.Exact) => new()
    {
      Kind = EnEntityKind.Reserve, SpaceId = Space, Position = min, Anchor = new LilPoint((int)min.X, (int)min.Y, (int)min.Z), Mount = EnMount.None,
      Type = editor.AddEntityType(new LilEntityTypeSpec { Key = "reserve.test", BoxMin = Vector3.Zero, BoxMax = max - min, Occupancy = occupancy }),
    };

    /// <summary>The space kept clear in cells (2, 1, 0..2).</summary>
    private static LilEntitySpec DoorSpace(LevelMapEditor editor) => Keep(editor, new Vector3(2.1f, 1.3f, 0.15f), new Vector3(2.85f, 1.7f, 2.18f));

    /// <summary>A cabinet 0.4 m wide on the wall on plane X = 3, over a height.</summary>
    private static LilEntitySpec Cabinet(LevelMapEditor editor, float bottom) => Grid(editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "test.cabinet", BoxMin = new Vector3(-0.3f, -0.2f, 0f), BoxMax = new Vector3(0f, 0.2f, 0.3f), Occupancy = EnOccupancy.Body,
    }), new Vector3(3f, 1.5f, bottom), new LilPoint(2, 1, (int)bottom), EnMount.XPlus);

    /// <summary>Assert what editor and validator say about a thing and a reservation, whichever comes first.</summary>
    private static void AssertTogether(Func<LevelMapEditor, LilEntitySpec> reservation, Func<LevelMapEditor, LilEntitySpec> thing, bool overlaps)
    {
      foreach (var (first, second) in new[] { (reservation, thing), (thing, reservation) })
      {
        // Act: Add one, ask about the other; then force both into a map and validate it.
        var editor = CreateEditor(3);
        editor.AddEntity(first(editor));
        var spec = second(editor);
        var codes = editor.FindEntityConflicts(spec).Select(issue => issue.Code).ToList();
        var both = CreateEditor(3);
        var firstId = both.AddEntity(first(both));
        var late = second(both);
        both.Map.Entities.Add(new LilEntity
        {
          Id = firstId + 1, Kind = late.Kind, Type = late.Type, SpaceId = Space, Position = late.Position, Rotation = late.Rotation, Anchor = late.Anchor,
          Mount = late.Mount,
        });
        var found = new MapValidator(both.Map, CnfValidMapOpt.Default).Validate().Issues.Select(issue => issue.Code)
          .Where(code => code == EnIssueCode.MapEntityOverlap).ToList();

        // Assert: Both agree.
        Assert.True(codes.SequenceEqual(overlaps ? [EnIssueCode.MapEntityOverlap] : []), $"Editor: {string.Join(", ", codes)}.");
        Assert.True(found.Count == (overlaps ? 1 : 0), $"Validator: {found.Count} overlaps.");
      }
    }

    [Theory]
    [InlineData(1.83f, false)] // touches it
    [InlineData(1.82f, true)]
    public void PostBesideTheSpace_IsFree_InTheSameCell(float y, bool overlaps) =>
      // Act/Assert: A post 0.26 m wide.
      AssertTogether(DoorSpace, editor => Grid(AddBox(editor, 0.26f, 1.8f), new Vector3(2.5f, y, 0f), new LilPoint(2, 1, 0), EnMount.Floor), overlaps);

    [Theory]
    [InlineData(2.2f, false)]
    [InlineData(2.1f, true)]
    [InlineData(1.2f, true)]
    public void CabinetAboveTheSpace_IsFree_InTheSameCell(float bottom, bool overlaps) =>
      // Act/Assert: Both in cell (2, 1, 2), or it hangs in the middle of the space.
      AssertTogether(DoorSpace, editor => Cabinet(editor, bottom), overlaps);

    [Theory]
    [InlineData(EnOccupancy.Body | EnOccupancy.Exact, false)]
    [InlineData(EnOccupancy.Body, true)]
    public void WholeCells_AreStillKept_WithoutTheFlag(EnOccupancy occupancy, bool overlaps) =>
      // Act/Assert: The same box, once by its cells.
      AssertTogether(editor => Keep(editor, new Vector3(2.15f, 1.3f, 0.15f), new Vector3(2.85f, 1.7f, 1.85f), occupancy),
        editor => Grid(AddBox(editor, 0.2f, 1.8f), new Vector3(2.5f, 1.86f, 0f), new LilPoint(2, 1, 0), EnMount.Floor), overlaps);

    [Theory]
    [InlineData(EnOccupancy.Body | EnOccupancy.Exact, true)]
    [InlineData(EnOccupancy.Body, false)] // the slot rule decides there
    public void Hit_InTheThingsOwnCells_CountsOnlyForAnExactOne(EnOccupancy occupancy, bool hits)
    {
      // Arrange: A cabinet right in the kept box.
      var editor = CreateEditor(3);
      var keep = Keep(editor, new Vector3(2.15f, 1.3f, 0.15f), new Vector3(2.85f, 1.7f, 1.85f), occupancy);
      var kept = editor.Map.Entities[editor.AddEntity(keep) - 1];
      var spec = Cabinet(editor, 1.2f);
      var cabinet = new LilEntity
      {
        Id = 2, Kind = spec.Kind, Type = spec.Type, SpaceId = Space, Position = spec.Position, Rotation = spec.Rotation, Anchor = spec.Anchor,
        Mount = spec.Mount,
      };

      // Act: Test its drawn box alone.
      var cell = ReservationRules.Hit(ReservationRules.Of(kept, editor.Map.EntityTypes[kept.Type])!.Value,
        DrawnOverlapRules.Of(editor.Map, cabinet, editor.Map.EntityTypes[cabinet.Type], cabinet)!);

      // Assert: The cell it hangs in, or nothing.
      Assert.Equal(hits ? new LilPoint(2, 1, 1) : null, cell);
    }

    [Fact]
    public void ThickRugUnderTheSpace_IsFree() =>
      // Act/Assert: Drawn from 0.125 to 0.225 m, so into the box, but it claims only the floor.
      AssertTogether(DoorSpace, editor => Grid(editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.rug", BoxMin = new Vector3(-0.3f, -0.3f, 0f), BoxMax = new Vector3(0.3f, 0.3f, 0.1f), Occupancy = EnOccupancy.Surface,
      }), new Vector3(2.5f, 1.5f, 0f), new LilPoint(2, 1, 0), EnMount.Floor), overlaps: false);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BookOnATable_HitsTheSpaceOverIt_OnlyWhenItReachesIt(bool stands)
    {
      // Arrange: A table whose top is drawn at 0.875 m, and space kept clear from 1 m up.
      var editor = CreateEditor(3);
      var table = editor.AddEntity(Grid(Table, new Vector3(2.5f, 1.5f, 0f), new LilPoint(2, 1, 0), EnMount.Floor));
      LilEntitySpec book = On(table, Book, new Vector3(2.5f, 1.5f, stands ? TableTop + BookHalfHeight : TableTop), new LilPoint(2, 1, 0));
      if (stands) book = book with { Rotation = BookStanding };
      var space = Keep(editor, new Vector3(2.15f, 1.3f, 1f), new Vector3(2.85f, 1.7f, 1.8f));

      // Act: Ask about the space with the book there, then about the book with the space there.
      var id = editor.AddEntity(book);
      var late = editor.FindEntityConflicts(space);
      editor.RemoveEntity(id);
      editor.AddEntity(space);
      var early = editor.FindEntityConflicts(book);

      // Assert: Lying it is 5 cm high, standing 25 cm.
      foreach (var issues in new[] { late, early })
        Assert.True(issues.Select(issue => issue.Code).SequenceEqual(stands ? [EnIssueCode.MapEntityOverlap] : []),
          string.Join("; ", issues.Select(issue => issue.Message)));
    }

    [Fact]
    public void RemovedSpace_KeepsNothing()
    {
      // Arrange: A cabinet in the space, which is then removed.
      var editor = CreateEditor(3);
      var id = editor.AddEntity(DoorSpace(editor));
      var cabinet = Cabinet(editor, 1.2f);
      Assert.Single(editor.FindEntityConflicts(cabinet));

      // Act: Remove it.
      editor.RemoveEntity(id);

      // Assert: The cabinet fits.
      Assert.Empty(editor.FindEntityConflicts(cabinet));
    }

    [Fact]
    public void Prop_CannotBeExact()
    {
      // Arrange: A type meant for reservations.
      var editor = CreateEditor(3);
      var spec = DoorSpace(editor) with { Kind = EnEntityKind.Prop };

      // Act/Assert: The editor refuses a prop of it, and the validator reports one.
      Assert.Throws<ArgumentException>("spec", () => editor.AddEntity(spec));
      editor.Map.Entities.Add(new LilEntity
      {
        Id = 1, Kind = spec.Kind, Type = spec.Type, SpaceId = Space, Position = spec.Position, Rotation = spec.Rotation, Anchor = spec.Anchor,
      });
      var issue = Assert.Single(new MapValidator(editor.Map, CnfValidMapOpt.Default).Validate().Issues,
        issue => issue.Code == EnIssueCode.MapEntityTypeOccupancyInvalid);
      Assert.Contains(LilIssueSubject.Entity(1), issue.Subjects);
    }
  }
}
