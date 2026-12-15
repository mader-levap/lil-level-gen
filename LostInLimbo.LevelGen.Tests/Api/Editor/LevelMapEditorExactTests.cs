using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Exact;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests of exact placement in <see cref="LevelMapEditor"/>: entities whose types both have
/// <see cref="EnOccupancy.Exact"/> share slots and are tested box against box, and a mounted entity rests on enough of
/// its mount (<see cref="EnIssueCode.MapEntityMountContactLow"/>). Room and types: <see cref="TestMaps.Exact"/>.
/// </summary>
public sealed class LevelMapEditorExactTests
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

  /// <summary>Exact entities share slots and are tested box against box; every other pair keeps the slot rule.</summary>
  public sealed class SharingTests
  {
    [Fact]
    public void TwoExactPictures_SideBySideOnOneFace_AreAllowed()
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
    public void TwoExactPictures_Overlapping_AreRefused()
    {
      // Arrange: A picture on the south face of (0, 0, 1).
      var editor = CreateEditor();
      var first = editor.AddEntity(OnSouthWall(Picture, 0.47f, 1.5f, 0));

      // Act: A second one 0.13 m to the right, overlapping it by 0.17 m.
      var issues = editor.FindEntityConflicts(OnSouthWall(Picture, 0.6f, 1.5f, 0));

      // Assert: One overlap with the first, at the shared cell.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(first), LilIssueSubject.Cell(Space, new LilPoint(0, 0, 1)));
    }

    [Fact]
    public void ExactAndPlainPictures_OnOneFace_AreRefused_EitherWay()
    {
      // Arrange: An exact picture in one room, a plain one in another.
      var exactFirst = CreateEditor();
      var exact = exactFirst.AddEntity(OnSouthWall(Picture, 0.47f, 1.5f, 0));
      var plainFirst = CreateEditor();
      var plain = plainFirst.AddEntity(OnSouthWall(PlainPicture, 0.47f, 1.5f, 0));

      // Act: The other kind beside each, apart from it.
      var plainAfter = exactFirst.FindEntityConflicts(OnSouthWall(PlainPicture, 0.8f, 1.5f, 0));
      var exactAfter = plainFirst.FindEntityConflicts(OnSouthWall(Picture, 0.8f, 1.5f, 0));

      // Assert: Only two exact entities share a slot.
      AssertSingle(plainAfter, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(exact), LilIssueSubject.Cell(Space, new LilPoint(0, 0, 1)));
      AssertSingle(exactAfter, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(plain), LilIssueSubject.Cell(Space, new LilPoint(0, 0, 1)));
    }

    [Fact]
    public void TwoExactCarpets_SideBySide_AreAllowed_Overlapping_AreRefused()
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
    public void ExactPictures_BehindAnExactWardrobe_NearTheWall_AreRefused()
    {
      // Arrange: A wardrobe 0.08 m from the south wall in column x = 1 (within the contact distance, clear of the wall).
      var editor = CreateEditor();
      var wardrobe = editor.AddEntity(Grid(Wardrobe, new Vector3(1.5f, 0.08f, 0f), new LilPoint(1, 0, 0), EnMount.Floor));

      // Act: A picture and a flat picture on the wall behind it.
      var picture = editor.FindEntityConflicts(OnSouthWall(Picture, 1.5f, 1.5f, 1));
      var flat = editor.FindEntityConflicts(OnSouthWall(FlatPicture, 1.5f, 1.5f, 1));

      // Assert: The wardrobe's box reaches the wall, so nothing hangs behind it.
      AssertSingle(picture, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(wardrobe), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 1)));
      AssertSingle(flat, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(wardrobe), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 1)));
    }

    [Fact]
    public void ExactPicture_AboveALowExactBookcase_IsAllowed()
    {
      // Arrange: A 1.2 m bookcase flush with the south wall in column x = 1; it claims the wall in rows 0 and 1.
      var editor = CreateEditor();
      editor.AddEntity(Grid(LowBookcase, new Vector3(1.5f, 0f, 0f), new LilPoint(1, 0, 0), EnMount.Floor));

      // Act: A picture above it (0.2 m clear), in row 1.
      var issues = editor.FindEntityConflicts(OnSouthWall(Picture, 1.5f, 1.6f, 1));

      // Assert: They share the wall face of (1, 0, 1), but their boxes are apart.
      AssertFree(issues, "Picture above the bookcase");
    }

    [Fact]
    public void Reservation_KeepsAnExactEntityOut()
    {
      // Arrange: A reservation filling cell (2, 1, 0), its floor surface included.
      var editor = CreateEditor();
      var reserve = editor.AddEntity(Grid(CellReserve, new Vector3(2.5f, 1.5f, 0f), new LilPoint(2, 1, 0)) with { Kind = EnEntityKind.Reserve });

      // Act: An exact carpet in that cell.
      var issues = editor.FindEntityConflicts(OnFloor(Carpet, 2.5f, 1.5f));

      // Assert: Reservations still conflict with every other entity.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(reserve), LilIssueSubject.Cell(Space, new LilPoint(2, 1, 0)));
    }

    [Fact]
    public void RemovingOneExactPicture_KeepsTheOtherHoldingTheFace()
    {
      // Arrange: Two pictures side by side; the first is removed.
      var editor = CreateEditor();
      var first = editor.AddEntity(OnSouthWall(Picture, 0.47f, 1.5f, 0));
      var second = editor.AddEntity(OnSouthWall(Picture, 0.8f, 1.5f, 0));
      editor.RemoveEntity(first);

      // Act: A plain picture where the first hung.
      var issues = editor.FindEntityConflicts(OnSouthWall(PlainPicture, 0.47f, 1.5f, 0));

      // Assert: The second picture still holds the face.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(second), LilIssueSubject.Cell(Space, new LilPoint(0, 0, 1)));
    }

    [Fact]
    public void AddEntityType_ExactAlone_ThrowsArgumentException()
    {
      // Arrange: A type claiming nothing but exact sharing.
      var editor = CreateEditor();
      var spec = new LilEntityTypeSpec { Key = "exact.alone", BoxMin = Vector3.Zero, BoxMax = Vector3.One, Occupancy = EnOccupancy.Exact };

      // Act/Assert: Exact needs a surface or a body to share.
      var error = EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntityType(spec));
      Assert.True(error.ParamName == "spec", $"Param {error.ParamName}.");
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
