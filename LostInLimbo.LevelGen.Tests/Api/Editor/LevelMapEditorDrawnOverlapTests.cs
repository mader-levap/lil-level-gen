using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Drawn;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests of drawn overlap in <see cref="LevelMapEditor"/>: entities share slots and are tested by their drawn boxes,
/// reservations conflict by slot, and a mounted entity rests on enough of its mount
/// (<see cref="EnIssueCode.MapEntityMountContactLow"/>). Room and types: <see cref="TestMaps.Drawn"/>.
/// </summary>
public sealed class LevelMapEditorDrawnOverlapTests
{
  #region Helpers

  /// <summary>The codes of a list of issues, in order.</summary>
  private static EnIssueCode[] Codes(IReadOnlyList<LilIssue> issues) => issues.Select(issue => issue.Code).ToArray();

  /// <summary>Assert exactly one issue, of a code, whose subjects end with the given ones.</summary>
  private static void AssertSingle(IReadOnlyList<LilIssue> issues, EnIssueCode code, params LilIssueSubject[] lastSubjects)
  {
    Assert.True(issues.Count == 1, $"Expected one {code}, got: {string.Join(" | ", issues.Select(issue => $"{issue.Code}: {issue.Message}"))}.");
    var issue = issues[0];
    Assert.True(issue.Code == code, $"Expected {code}, got {issue.Code}: {issue.Message}.");
    var tail = issue.Subjects.Skip(issue.Subjects.Count - lastSubjects.Length).ToArray();
    Assert.True(tail.SequenceEqual(lastSubjects), $"Subjects {string.Join(", ", issue.Subjects)}; expected them to end with {string.Join(", ", lastSubjects)}.");
  }

  /// <summary>Assert that a spec has no conflicts.</summary>
  private static void AssertFree(IReadOnlyList<LilIssue> issues, string what) =>
    Assert.True(issues.Count == 0, $"{what}: expected no conflicts, got: {string.Join(" | ", issues.Select(issue => $"{issue.Code}: {issue.Message}"))}.");

  /// <summary>The south face of a cell (the face on plane Y = 0 for row y = 0).</summary>
  private static LilIssueSubject SouthFace(int x, int z) => LilIssueSubject.Face(Space, new LilFaceRef(new LilPoint(x, 0, z), EnDimension.Y));

  #endregion

  #region Sharing

  /// <summary>Entities other than reservations share slots and overlap only when their drawn boxes do.</summary>
  public sealed class SharingTests
  {
    [Fact]
    public void TwoPictures_SideBySideOnOneFace_AreAllowed()
    {
      // Arrange: A picture on the left of the south face of (0, 0, 1).
      var editor = CreateEditor();
      editor.AddEntity(OnSouthWall(Picture, 0.47f, 1.5f, 0));

      // Act: A second one beside it, on the same face.
      var issues = editor.FindEntityConflicts(OnSouthWall(Picture, 0.8f, 1.5f, 0));

      // Assert: Their boxes don't overlap, so both may hang there.
      AssertFree(issues, "Second picture");
    }

    [Fact]
    public void TwoPictures_Overlapping_AreRefused()
    {
      // Arrange: A picture on the south face of (0, 0, 1).
      var editor = CreateEditor();
      var first = editor.AddEntity(OnSouthWall(Picture, 0.47f, 1.5f, 0));

      // Act: A second one 0.13 m to the right, overlapping it by 0.17 m.
      var issues = editor.FindEntityConflicts(OnSouthWall(Picture, 0.6f, 1.5f, 0));

      // Assert: One overlap with the first, at the cell of the overlap's centre.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(first), LilIssueSubject.Cell(Space, new LilPoint(0, 0, 1)));
    }

    [Fact]
    public void ChairAndLamp_InOneCell_AreAllowedApart_RefusedOverlapping()
    {
      // Arrange: A chair in the west half of cell (1, 1, 0).
      var editor = CreateEditor();
      var chair = editor.AddEntity(OnFloor(Chair, 1.3f, 1.5f));

      // Act: A lamp in the east half, then one against the chair.
      var apart = editor.FindEntityConflicts(OnFloor(Lamp, 1.75f, 1.5f));
      var touching = editor.FindEntityConflicts(OnFloor(Lamp, 1.5f, 1.5f));

      // Assert: Both hold the cell's volume; only the boxes decide.
      AssertFree(apart, "Lamp beside the chair");
      AssertSingle(touching, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(chair), LilIssueSubject.Cell(Space, new LilPoint(1, 1, 0)));
    }

    [Fact]
    public void LampOnACarpet_IsAllowed_EitherOrder()
    {
      // Arrange: A carpet in one room, a lamp in another, both in cell (1, 1, 0).
      var carpetFirst = CreateEditor();
      carpetFirst.AddEntity(OnFloor(Carpet, 1.5f, 1.5f));
      var lampFirst = CreateEditor();
      lampFirst.AddEntity(OnFloor(Lamp, 1.5f, 1.5f));

      // Act: The other one on top of each.
      var lamp = carpetFirst.FindEntityConflicts(OnFloor(Lamp, 1.5f, 1.5f));
      var carpet = lampFirst.FindEntityConflicts(OnFloor(Carpet, 1.5f, 1.5f));

      // Assert: A flat item under a body on the same mount plane.
      AssertFree(lamp, "Lamp on the carpet");
      AssertFree(carpet, "Carpet under the lamp");
    }

    [Fact]
    public void LampOnACarpet_LiftedByAThickerFloorBeside_IsStillAllowed()
    {
      // Arrange: A 0.6 m slab under cell (2, 1, 0); a carpet at x 1.75..2.15 over cells 1 and 2, drawn on the thicker
      // floor's surface (0.3 m up), 0.2 m above the floor the lamp stands on.
      var editor = CreateEditor();
      var thick = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab.thick", Kind = EnBoundaryKind.Slab,
        Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, Thickness = 0.6f });
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Z, 0, 2, 1, 1, 1), new LilFace(thick, 0, 0, 0));
      editor.AddEntity(Grid(Carpet, new Vector3(1.95f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor));

      // Act: A lamp in cell (1, 1, 0) under the carpet's west part.
      var issues = editor.FindEntityConflicts(OnFloor(Lamp, 1.85f, 1.5f));

      // Assert: A flat item under a body on the same mount plane never overlaps it.
      AssertFree(issues, "Lamp on the lifted carpet");
    }

    [Fact]
    public void TwoCarpets_SideBySide_AreAllowed_Overlapping_AreRefused()
    {
      // Arrange: A flat 0.4 m carpet in cell (1, 1, 0).
      var editor = CreateEditor();
      var first = editor.AddEntity(OnFloor(Carpet, 1.25f, 1.5f));

      // Act: One beside it, and one overlapping it by 0.2 m.
      var beside = editor.FindEntityConflicts(OnFloor(Carpet, 1.75f, 1.5f));
      var overlapping = editor.FindEntityConflicts(OnFloor(Carpet, 1.45f, 1.5f));

      // Assert: Flat carpets on one plane are tested in the plane, so the overlap is found though they only "touch" in 3D.
      AssertFree(beside, "Carpet beside");
      AssertSingle(overlapping, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(first), LilIssueSubject.Cell(Space, new LilPoint(1, 1, 0)));
    }

    [Fact]
    public void Pictures_BehindAWardrobe_NearTheWall_AreRefused()
    {
      // Arrange: A wardrobe 0.005 m off the south wall's surface in column x = 1 (within the contact distance).
      var editor = CreateEditor();
      var wardrobe = editor.AddEntity(Grid(Wardrobe, new Vector3(1.5f, 0.08f, 0f), new LilPoint(1, 0, 0), EnMount.Floor));

      // Act: A picture and a flat picture on the wall behind it.
      var picture = editor.FindEntityConflicts(OnSouthWall(Picture, 1.5f, 1.5f, 1));
      var flat = editor.FindEntityConflicts(OnSouthWall(FlatPicture, 1.5f, 1.5f, 1));

      // Assert: The wardrobe counts up to the wall, so nothing hangs behind it.
      AssertSingle(picture, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(wardrobe), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 1)));
      AssertSingle(flat, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(wardrobe), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 1)));
    }

    [Fact]
    public void FlatPicture_BehindAWallCabinet_IsAllowed_ADeepOneIsRefused()
    {
      // Arrange: A wall cabinet on the south face of (1, 0, 1).
      var editor = CreateEditor();
      var cabinet = editor.AddEntity(OnSouthWall(WallCabinet, 1.5f, 1.5f, 1));

      // Act: A flat picture and a 0.02 m deep one behind it.
      var flat = editor.FindEntityConflicts(OnSouthWall(FlatPicture, 1.5f, 1.5f, 1));
      var deep = editor.FindEntityConflicts(OnSouthWall(Picture, 1.5f, 1.5f, 1));

      // Assert: Flat under a body on the same mount plane; the deep one is inside the cabinet.
      AssertFree(flat, "Flat picture behind the cabinet");
      AssertSingle(deep, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(cabinet), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 1)));
    }

    [Fact]
    public void WardrobeAndBookcase_InTheThickWallCorner_AreRefused_EitherOrder()
    {
      // Arrange: A 1 m wardrobe in corner cell (0, 0, 0), drawn 0.3 m off the 0.6 m west wall into column x = 1; a
      // bookcase in cell (1, 0, 0) at x 1.1..1.9. One room each order.
      var wardrobe = Grid(Wardrobe, new Vector3(0.5f, 0f, 0f), new LilPoint(0, 0, 0), EnMount.Floor);
      var bookcase = Grid(LowBookcase, new Vector3(1.5f, 0f, 0f), new LilPoint(1, 0, 0), EnMount.Floor);
      var wardrobeFirst = CreateEditor();
      var wardrobeId = wardrobeFirst.AddEntity(wardrobe);
      var bookcaseFirst = CreateEditor();
      var bookcaseId = bookcaseFirst.AddEntity(bookcase);

      // Act: The other one.
      var bookcaseAfter = wardrobeFirst.FindEntityConflicts(bookcase);
      var wardrobeAfter = bookcaseFirst.FindEntityConflicts(wardrobe);

      // Assert: As drawn they share x 1.1..1.3, in cell (1, 0, 0).
      var cell = LilIssueSubject.Cell(Space, new LilPoint(1, 0, 0));
      AssertSingle(bookcaseAfter, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(wardrobeId), cell);
      AssertSingle(wardrobeAfter, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(bookcaseId), cell);
    }

    [Fact]
    public void Reservation_KeepsACarpetOut()
    {
      // Arrange: A reservation filling cell (2, 1, 0), its floor surface included.
      var editor = CreateEditor();
      var reserve = editor.AddEntity(Grid(CellReserve, new Vector3(2.5f, 1.5f, 0f), new LilPoint(2, 1, 0)) with { Kind = EnEntityKind.Reserve });

      // Act: A carpet in that cell.
      var issues = editor.FindEntityConflicts(OnFloor(Carpet, 2.5f, 1.5f));

      // Assert: Reservations still conflict with every other entity by slot.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(reserve), LilIssueSubject.Cell(Space, new LilPoint(2, 1, 0)));
    }

    [Fact]
    public void RemovingOnePicture_FreesItsPlace_KeepsTheOther()
    {
      // Arrange: Two pictures side by side; the first is removed.
      var editor = CreateEditor();
      var first = editor.AddEntity(OnSouthWall(Picture, 0.47f, 1.5f, 0));
      var second = editor.AddEntity(OnSouthWall(Picture, 0.8f, 1.5f, 0));
      editor.RemoveEntity(first);

      // Act: A picture where the first hung, and one over the second.
      var free = editor.FindEntityConflicts(OnSouthWall(Picture, 0.47f, 1.5f, 0));
      var over = editor.FindEntityConflicts(OnSouthWall(Picture, 0.75f, 1.5f, 0));

      // Assert: The second picture still holds its place.
      AssertFree(free, "Where the removed picture hung");
      AssertSingle(over, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(second), LilIssueSubject.Cell(Space, new LilPoint(0, 0, 1)));
    }
  }

  #endregion

  #region Lookup

  /// <summary>Overlaps past an entity's own cells are found.</summary>
  public sealed class LookupTests
  {
    [Fact]
    public void BigTable_DrawnIntoTheNextColumn_MeetsAChairThere_EitherOrder()
    {
      // Arrange: A 1.9 × 2.5 m table in columns 0..1, drawn 0.25 m off the west wall to x 0.3..2.2; a chair in column 2
      // at x 2.0..2.4. One room each order.
      var table = Grid(BigTable, new Vector3(1f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor);
      var chair = OnFloor(Chair, 2.2f, 1.5f);
      var tableFirst = CreateEditor();
      var tableId = tableFirst.AddEntity(table);
      var chairFirst = CreateEditor();
      var chairId = chairFirst.AddEntity(chair);

      // Act
      var chairAfter = tableFirst.FindEntityConflicts(chair);
      var tableAfter = chairFirst.FindEntityConflicts(table);

      // Assert: Found from either side, in column 2.
      var cell = LilIssueSubject.Cell(Space, new LilPoint(2, 1, 0));
      AssertSingle(chairAfter, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(tableId), cell);
      AssertSingle(tableAfter, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(chairId), cell);
    }

    [Fact]
    public void BookOverhangingATableEdge_MeetsALampBeside_EitherOrder()
    {
      // Arrange: A table at x 1.2..2.0 with a book overhanging its east edge (x 1.795..2.045); a lamp at x 2.0..2.3,
      // touching the table. One room each order.
      var bookFirst = CreateEditor();
      var table = bookFirst.AddEntity(OnFloor(Table, 1.6f, 1.5f));
      var bookSpec = On(table, Book, new Vector3(1.92f, 1.5f, TableTop), new LilPoint(1, 1, 0));
      var book = bookFirst.AddEntity(bookSpec);
      var lampFirst = CreateEditor();
      lampFirst.AddEntity(OnFloor(Table, 1.6f, 1.5f));
      var lamp = lampFirst.AddEntity(OnFloor(Lamp, 2.15f, 1.5f));

      // Act
      var lampAfter = bookFirst.FindEntityConflicts(OnFloor(Lamp, 2.15f, 1.5f));
      var bookAfter = lampFirst.FindEntityConflicts(bookSpec);

      // Assert: Only the book overlaps the lamp; the table only touches it.
      var cell = LilIssueSubject.Cell(Space, new LilPoint(2, 1, 0));
      AssertSingle(lampAfter, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(book), cell);
      AssertSingle(bookAfter, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(lamp), cell);
    }

    [Fact]
    public void CarriedItemInsideItsRootsCells_IsFoundThroughTheRoot()
    {
      // Arrange: A table in cell (1, 1, 0) and a book on it (z 0.85..0.9 as drawn); the book holds no slot, since all
      // its cells are the table's.
      var editor = CreateEditor();
      var table = editor.AddEntity(OnFloor(Table, 1.5f, 1.5f));
      var book = editor.AddEntity(On(table, Book, new Vector3(1.6f, 1.5f, TableTop), new LilPoint(1, 1, 0)));

      // Act: A second book floating just above the table, into the first.
      var issues = editor.FindEntityConflicts(Grid(Book, new Vector3(1.6f, 1.5f, 0.87f), new LilPoint(1, 1, 0)));

      // Assert: Found among the entities on the table, the candidate holding the cell.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(book), LilIssueSubject.Cell(Space, new LilPoint(1, 1, 0)));
    }

    [Fact]
    public void TurnedTable_IsTestedByItsTurnedBox_NotItsGridBox()
    {
      // Arrange: A 1.6 × 0.8 m table turned 30° in cell (1, 1, 0); its axis-aligned box spans x 0.61..2.39, y 0.75..2.25.
      var editor = CreateEditor();
      var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 6);
      var table = editor.AddEntity(Grid(LongTable, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor, turned));

      // Act: A chair in the empty north-west corner of that box, and one under the table's middle.
      var corner = editor.FindEntityConflicts(OnFloor(Chair, 0.8f, 2.05f));
      var middle = editor.FindEntityConflicts(OnFloor(Chair, 1.5f, 1.5f));

      // Assert: Only the second meets the table.
      AssertFree(corner, "Chair in the corner of the turned table's grid box");
      AssertSingle(middle, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(table), LilIssueSubject.Cell(Space, new LilPoint(1, 1, 0)));
    }
  }

  #endregion

  #region Contact

  /// <summary>A mounted entity rests on at least 80% of its face toward the mount.</summary>
  public sealed class ContactTests
  {
    [Fact]
    public void Picture_85PercentOnTheWall_IsAllowed_75Percent_IsRefused()
    {
      // Arrange: Column x = 3 has no south wall; a 0.3 m picture anchored in column 2, reaching over it.
      var editor = CreateEditor();

      // Act: 0.045 m over (15%), then 0.075 m over (25%).
      var mostly = editor.FindEntityConflicts(OnSouthWall(Picture, 2.895f, 0.5f, 2));
      var partly = editor.FindEntityConflicts(OnSouthWall(Picture, 2.925f, 0.5f, 2));

      // Assert: The second rests on 75%; the first face it touches without support is column 3's.
      AssertFree(mostly, "Picture 85% on the wall");
      AssertSingle(partly, EnIssueCode.MapEntityMountContactLow, SouthFace(3, 0));
    }

    [Fact]
    public void Picture_OnAFaceWithoutSupport_ReportsOnlyMountUnsupported()
    {
      // Arrange: The room.
      var editor = CreateEditor();

      // Act: A picture anchored in column 3, which has no south wall.
      var issues = editor.FindEntityConflicts(OnSouthWall(Picture, 3.5f, 0.5f, 3));

      // Assert: One cause, one issue.
      Assert.True(Codes(issues).SequenceEqual([EnIssueCode.MapEntityMountUnsupported]), $"Codes: {string.Join(", ", Codes(issues))}.");
    }

    [Fact]
    public void Picture_OverAWindow_ReportsOnlyBlocksOpening()
    {
      // Arrange: The room.
      var editor = CreateEditor();

      // Act: A picture over the window at (2, 0, 1).
      var issues = editor.FindEntityConflicts(OnSouthWall(Picture, 2.5f, 1.5f, 2));

      // Assert: Refused as before, and not again for its contact.
      Assert.True(Codes(issues).SequenceEqual([EnIssueCode.MapEntityBlocksOpening]), $"Codes: {string.Join(", ", Codes(issues))}.");
    }

    [Fact]
    public void Crate_PartlyOverAFloorHole_FollowsThe80PercentLine()
    {
      // Arrange: A hole in the floor of cell (3, 1, 0); a 1 m crate anchored in (2, 1, 0).
      var editor = CreateEditor();

      // Act: 15% of its bottom over the hole, then 25%.
      var mostly = editor.FindEntityConflicts(OnFloor(Crate, 2.65f, 1.5f));
      var partly = editor.FindEntityConflicts(OnFloor(Crate, 2.75f, 1.5f));

      // Assert: The hole's face supports nothing.
      AssertFree(mostly, "Crate 85% on the floor");
      AssertSingle(partly, EnIssueCode.MapEntityMountContactLow, LilIssueSubject.Face(Space, new LilFaceRef(new LilPoint(3, 1, 0), EnDimension.Z)));
    }
  }

  #endregion
}
