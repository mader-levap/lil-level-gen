using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Thickness;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests of the placement rules on the drawn box (<see cref="LevelMapEditor.FindEntityConflicts"/>), on
/// <see cref="Helpers.TestMaps.Thickness"/> (0.15 m walls on planes Y = 0, X = 3 and X = 4; 0.25 m slabs): the final
/// check past the footprint, spill cells, openings beside a spill, and mount contact as drawn.
/// </summary>
public sealed class LevelMapEditorDrawnFitTests
{
  /// <summary>The codes of a list of issues, in order.</summary>
  private static EnIssueCode[] Codes(IReadOnlyList<LilIssue> issues) => issues.Select(issue => issue.Code).ToArray();

  /// <summary>The issues as text, for assertion messages.</summary>
  private static string Describe(IReadOnlyList<LilIssue> issues) => string.Join("; ", issues.Select(issue => $"{issue.Code}: {issue.Message}"));

  /// <summary>Add a 0.15 m wall on a face rectangle.</summary>
  private static void AddWall(LevelMapEditor editor, LilFaceRect rect) => editor.FillFaces(Space, rect, new LilFace(Wall, 0, 0, 0));

  /// <summary>Add a 1 × 1 m rug type, 0.01 m thick, that may not clip into walls.</summary>
  private static ushort AddRug(LevelMapEditor editor) => editor.AddEntityType(new LilEntityTypeSpec
  {
    Key = "test.rug", BoxMin = new Vector3(-0.5f, -0.5f, 0f), BoxMax = new Vector3(0.5f, 0.5f, 0.01f), Occupancy = EnOccupancy.Surface,
  });

  /// <summary>The face subject of an issue (its last subject).</summary>
  private static LilFaceRect? FaceOf(LilIssue issue) => issue.Subjects[^1].Rect;

  /// <summary>Whether a face subject names one face.</summary>
  private static bool IsFace(LilFaceRect? rect, EnDimension axis, int plane, int u, int v) =>
    rect is { } face && face.Axis == axis && face.Plane == plane && face.MinU == u && face.MinV == v && face.Count == 1;

  /// <summary>The final check: walls past the footprint that only the spill meets.</summary>
  public sealed class FinalCheckTests
  {
    [Fact]
    public void SpillPastAPartitionStart_TJunction_HitsBoundary()
    {
      // Arrange: The 1 m dresser in column x = 2 across plane Y = 1 (y 0.7..1.3), against the wall on plane X = 3, so it
      // is drawn 0.075 m into column x = 1; a partition on plane Y = 1 starts in column x = 1 only.
      var editor = CreateEditor(3);
      var spec = Grid(Dresser, new Vector3(2.5f, 1f, 0f), new LilPoint(2, 1, 0), EnMount.Floor);
      var before = editor.FindEntityConflicts(spec);
      AddWall(editor, new LilFaceRect(EnDimension.Y, 1, 1, 0, 1, 3));

      // Act: Ask about the same spot, now with the partition.
      var issues = editor.FindEntityConflicts(spec);

      // Assert: Allowed without the partition; with it, refused at the partition's face in column x = 1.
      Assert.True(before.Count == 0, $"Before the partition: {Describe(before)}.");
      var issue = Assert.Single(issues);
      Assert.Equal(EnIssueCode.MapEntityHitsBoundary, issue.Code);
      Assert.True(IsFace(FaceOf(issue), EnDimension.Y, 1, 1, 0), $"Face {FaceOf(issue)}.");
    }

    [Fact]
    public void SpillBesideAWallOnlyTheSpillCellHas_HitsBoundary()
    {
      // Arrange: The dresser in column x = 2 flush with plane Y = 2 (y 1.4..2.0), drawn into column x = 1; a wall on
      // plane Y = 2 in column x = 1 only.
      var editor = CreateEditor(3);
      AddWall(editor, new LilFaceRect(EnDimension.Y, 2, 1, 0, 1, 3));

      // Act: Ask about the dresser.
      var issues = editor.FindEntityConflicts(Grid(Dresser, new Vector3(2.5f, 1.7f, 0f), new LilPoint(2, 1, 0), EnMount.Floor));

      // Assert: Its spill reaches into that wall.
      var issue = Assert.Single(issues);
      Assert.Equal(EnIssueCode.MapEntityHitsBoundary, issue.Code);
      Assert.True(IsFace(FaceOf(issue), EnDimension.Y, 2, 1, 0), $"Face {FaceOf(issue)}.");
    }

    [Theory]
    [InlineData(2.865f, true)]
    [InlineData(2.8f, false)]
    public void BookOverhangingAShiftedTablesWallSideEdge_HitsBoundaryOnlyWhenItReachesTheWall(float bookX, bool hits)
    {
      // Arrange: The table at x 2.15..2.95 is drawn 0.025 m off the wall on plane X = 3 (its surface at 2.925). A book on
      // it overhangs its wall-side edge: at x 2.74..2.99 (drawn 0.04 m into the wall) or 2.675..2.925 (touching).
      var editor = CreateEditor(3);
      var table = editor.AddEntity(Grid(Table, new Vector3(2.55f, 1.5f, 0f), new LilPoint(2, 1, 0), EnMount.Floor));

      // Act: Ask about the book.
      var issues = editor.FindEntityConflicts(On(table, Book, new Vector3(bookX, 1.5f, TableTop), new LilPoint(2, 1, 0)));

      // Assert: The carried book is checked as drawn with the table's shift.
      Assert.True(hits ? Codes(issues).SequenceEqual([EnIssueCode.MapEntityHitsBoundary]) : issues.Count == 0, Describe(issues));
    }
  }

  /// <summary>Frames that stand out of their wall, past the footprint.</summary>
  public sealed class FrameTests
  {
    [Theory]
    [InlineData(0f)]
    [InlineData(0.1f, EnIssueCode.MapEntityBlocksOpening)]
    [InlineData(0.3f, EnIssueCode.MapEntityHitsBoundary, EnIssueCode.MapEntityBlocksOpening)]
    public void BookReachingUpBesideAWindow_IsJudgedAgainstItsFrame(float protrusion, params EnIssueCode[] expected)
    {
      // Arrange: A table clear of the wall on plane X = 3 (its surface at 2.925), and a window in that wall in row 1. A book
      // stands on the table, at x 2.7..2.8 at most, and reaches from row 0 into row 1.
      var editor = CreateEditor(3);
      var table = editor.AddEntity(Grid(Table, new Vector3(2.5f, 1.5f, 0f), new LilPoint(2, 1, 0), EnMount.Floor));
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = Space, Rect = new LilFaceRect(EnDimension.X, 3, 1, 1, 1, 1), Kind = EnOpeningKind.Window, FrameProtrusion = protrusion,
      });

      // Act: Ask about the standing book.
      var issues = editor.FindEntityConflicts(
        On(table, Book, new Vector3(2.75f, 1.5f, TableTop + BookHalfHeight), new LilPoint(2, 1, 0)) with { Rotation = BookStanding });

      // Assert: Clear of the wall; within the contact distance of a 0.1 m frame; inside a 0.3 m one.
      Assert.True(Codes(issues).SequenceEqual(expected), $"Frame {protrusion}: {Describe(issues)}.");
    }
  }

  /// <summary>Spill cells: the cell rules, openings beside them, mount contact as drawn.</summary>
  public sealed class SpillTests
  {
    [Fact]
    public void SpillInFrontOfAWindowInTheNextCell_BlocksOpening()
    {
      // Arrange: The dresser in the corner of cell (2, 0, 0) is drawn 0.075 m into cell (1, 0, 0), whose south wall gets
      // a window.
      var editor = CreateEditor(3);
      var spec = Grid(Dresser, new Vector3(2.5f, 0.3f, 0f), new LilPoint(2, 0, 0), EnMount.Floor);
      var before = editor.FindEntityConflicts(spec);
      var window = editor.AddOpening(new LilOpeningSpec { SpaceId = Space, Rect = new LilFaceRect(EnDimension.Y, 0, 1, 0, 1, 1), Kind = EnOpeningKind.Window });

      // Act: Ask about the same spot, now with the window.
      var issues = editor.FindEntityConflicts(spec);

      // Assert: Allowed before; with the window, its spill stands against it.
      Assert.True(before.Count == 0, $"Before the window: {Describe(before)}.");
      var issue = Assert.Single(issues);
      Assert.Equal(EnIssueCode.MapEntityBlocksOpening, issue.Code);
      Assert.Contains(LilIssueSubject.Opening(window), issue.Subjects);
    }

    [Fact]
    public void BodyShiftedOverAMissingFloor_MountContactLow()
    {
      // Arrange: A 1.18 m body at x 1.82..3.0 against the wall on plane X = 3; the floor of cell (1, 1, 0) is missing.
      // As placed, 85% of it rests on floor; drawn 0.075 m off the wall, 78%.
      var editor = CreateEditor(3);
      var wide = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.wide", BoxMin = new Vector3(-0.59f, -0.3f, 0f), BoxMax = new Vector3(0.59f, 0.3f, 0.5f), Occupancy = EnOccupancy.Body,
      });
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Z, 0, 1, 1, 1, 1), new LilFace(0, 0, 0, 0));

      // Act: Ask about the body.
      var issues = editor.FindEntityConflicts(Grid(wide, new Vector3(2.41f, 1.5f, 0f), new LilPoint(2, 1, 0), EnMount.Floor));

      // Assert: Measured as drawn.
      var issue = Assert.Single(issues);
      Assert.Equal(EnIssueCode.MapEntityMountContactLow, issue.Code);
    }

    [Fact]
    public void SurfaceItemTooTallForItsStorey_HitsBoundary()
    {
      // Arrange: The 1 m storey (0.75 m clear); a 1 m tall floor surface (no body), lifted 0.125 m off the floor.
      var editor = CreateEditor(1);
      var post = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.post", BoxMin = new Vector3(-0.2f, -0.2f, 0f), BoxMax = new Vector3(0.2f, 0.2f, 1f), Occupancy = EnOccupancy.Surface,
      });

      // Act: Ask about the item in the middle of the storey.
      var issues = editor.FindEntityConflicts(Grid(post, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor));

      // Assert: Refused at the ceiling, as a body is.
      var issue = Assert.Single(issues);
      Assert.Equal(EnIssueCode.MapEntityHitsBoundary, issue.Code);
      Assert.True(IsFace(FaceOf(issue), EnDimension.Z, 1, 1, 1), $"Face {FaceOf(issue)}.");
    }

    [Fact]
    public void ShiftedDiagonallyIntoAnUnownedCell_FootprintInvalid()
    {
      // Arrange: A 1 × 1 m rug in corner cell (2, 0, 0), drawn 0.075 m off the walls on planes X = 3 and Y = 0, so it
      // reaches into cells (1, 0), (2, 1) and, across the corner, (1, 1).
      var editor = CreateEditor(3);
      var rug = AddRug(editor);
      var spec = Grid(rug, new Vector3(2.5f, 0.5f, 0f), new LilPoint(2, 0, 0), EnMount.Floor);
      var before = editor.FindEntityConflicts(spec);
      editor.FillOwners(Space, new LilBox(new LilPoint(1, 1, 0), new LilPoint(1, 1, 1)), 0);

      // Act: Ask about the same spot, now that cell (1, 1, 0) is unowned.
      var issues = editor.FindEntityConflicts(spec);

      // Assert: Allowed while all are owned; the fit reads only the sides, so the spill check finds the diagonal cell.
      Assert.True(before.Count == 0, $"Before: {Describe(before)}.");
      var issue = Assert.Single(issues);
      Assert.Equal(EnIssueCode.MapEntityFootprintInvalid, issue.Code);
      Assert.Contains(LilIssueSubject.Cell(Space, new LilPoint(1, 1, 0)), issue.Subjects);
    }
  }

  /// <summary>Surface items moved off a wall beside them, against what else is there.</summary>
  public sealed class SurfaceItemTests
  {
    [Fact]
    public void RugMovedIntoAReservation_IsRefused()
    {
      // Arrange: A reservation of the whole cell (1, 1, 0); the rug's cell (2, 1, 0) lies by the wall on plane X = 3.
      var editor = CreateEditor(3);
      var rug = AddRug(editor);
      var spec = Grid(rug, new Vector3(2.5f, 1.5f, 0f), new LilPoint(2, 1, 0), EnMount.Floor);
      var before = editor.FindEntityConflicts(spec);
      var cell = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.reserve", BoxMin = new Vector3(-0.5f, -0.5f, 0f), BoxMax = new Vector3(0.5f, 0.5f, 1f), Occupancy = EnOccupancy.Body,
      });
      var reserve = editor.AddEntity(Grid(cell, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0)) with { Kind = EnEntityKind.Reserve });

      // Act: Ask about the same spot, now beside the reservation.
      var issues = editor.FindEntityConflicts(spec);

      // Assert: Its spill enters the reserved box.
      Assert.True(before.Count == 0, $"Before: {Describe(before)}.");
      var issue = Assert.Single(issues);
      Assert.Equal(EnIssueCode.MapEntityOverlap, issue.Code);
      Assert.Contains(LilIssueSubject.Entity(reserve), issue.Subjects);
    }

    [Fact]
    public void RugMovedIntoAFeature_IsRefused()
    {
      // Arrange: A ladder filling cells (1, 0, 0..2); the rug in cell (2, 0, 0) is drawn 0.075 m into its column.
      var editor = CreateEditor(3);
      var rug = AddRug(editor);
      var spec = Grid(rug, new Vector3(2.5f, 0.5f, 0f), new LilPoint(2, 0, 0), EnMount.Floor);
      var before = editor.FindEntityConflicts(spec);
      var ladder = editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(1, 0, 0), new LilPoint(1, 1, 3)), Mount = EnMount.YMinus,
      });

      // Act: Ask about the same spot, now beside the ladder.
      var issues = editor.FindEntityConflicts(spec);

      // Assert: Allowed before; with the ladder, its spill hits it.
      Assert.True(before.Count == 0, $"Before: {Describe(before)}.");
      var issue = Assert.Single(issues);
      Assert.Equal(EnIssueCode.MapEntityHitsFeature, issue.Code);
      Assert.Contains(LilIssueSubject.Feature(ladder), issue.Subjects);
    }

    [Fact]
    public void CrateOnAMovedRug_IsAllowed_EitherOrder()
    {
      // Arrange: The rug by the wall on plane X = 3 is drawn 0.075 m off it; the crate stands on it.
      var rugFirst = CreateEditor(3);
      var crateFirst = CreateEditor(3);
      var rug = AddRug(rugFirst);
      AddRug(crateFirst);
      var rugSpec = Grid(rug, new Vector3(2.5f, 1.5f, 0f), new LilPoint(2, 1, 0), EnMount.Floor);
      var crateSpec = Grid(NarrowCrate, new Vector3(2.4f, 1.5f, 0f), new LilPoint(2, 1, 0), EnMount.Floor);
      rugFirst.AddEntity(rugSpec);
      crateFirst.AddEntity(crateSpec);

      // Act: Ask about the crate on the rug, and about the rug under the crate.
      var crate = rugFirst.FindEntityConflicts(crateSpec);
      var under = crateFirst.FindEntityConflicts(rugSpec);

      // Assert: Flat under a body on the same mount plane, whichever comes first.
      Assert.True(crate.Count == 0, $"Crate on the rug: {Describe(crate)}.");
      Assert.True(under.Count == 0, $"Rug under the crate: {Describe(under)}.");
    }
  }
}
