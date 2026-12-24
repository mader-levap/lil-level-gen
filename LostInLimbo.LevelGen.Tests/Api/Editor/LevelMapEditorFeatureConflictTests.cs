using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests of <see cref="LevelMapEditor.FindFeatureConflicts"/>: each reason <see cref="LevelMapEditor.AddFeature"/> refuses
/// a valid spec, as an issue with the validator's code, in a fixed order, without changing the map; and
/// <see cref="LevelMapEditor.AddFeature"/> agreeing with it. On <see cref="TestMaps.Stairs"/> (a 2-cell storey).
/// </summary>
public sealed class LevelMapEditorFeatureConflictTests
{
  /// <summary>Height of the storey, cells.</summary>
  private const int Storey = 2;

  /// <summary>Height of a staircase's box, cells: the storey and the layer it arrives in.</summary>
  private const int Height = Storey + 1;

  /// <summary>The space of the test map.</summary>
  private const int Space = TestMaps.Stairs.Space;

  /// <summary>Add a movement-blocking, mountable wall type of a thickness and write it on a face rectangle.</summary>
  private static void AddWall(LevelMapEditor editor, float thickness, LilFaceRect rect)
  {
    var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = $"wall.{thickness}", Kind = EnBoundaryKind.Wall, Thickness = thickness,
      Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable,
    });
    editor.FillFaces(Space, rect, new LilFace(wall, 0, 0, 0));
  }

  /// <summary>A wall on the full height of plane X = <paramref name="plane"/>, rows 0..3.</summary>
  private static void WallOnX(LevelMapEditor editor, float thickness, int plane) =>
    AddWall(editor, thickness, new LilFaceRect(EnDimension.X, plane, 0, 0, 4, Height));

  /// <summary>A Straight staircase heading N in a column (box 1 × 4 × <see cref="Height"/> from y 0), with an inner width centered on X.</summary>
  private static LilFeatureSpec StairsNorth(int column, float innerWidth = 1f)
  {
    var margin = (1f - innerWidth) / 2;
    return TestMaps.Stairs.Spec(EnFeatureShape.Straight, new LilBox(new LilPoint(column, 0, 0), new LilPoint(1, 4, Height)), EnDir.N) with
    {
      InnerMin = new Vector3(margin, 0f, 0f), InnerMax = new Vector3(1f - margin, 4f, Height),
    };
  }

  /// <summary>A ladder in cell column (1, 1), the box's height, hung on its +X faces (plane X = 2).</summary>
  private static readonly LilFeatureSpec Ladder = new()
  {
    SpaceId = Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(1, 1, 0), new LilPoint(1, 1, Height)), Mount = EnMount.XPlus,
  };

  /// <summary>Add a 0.5 × 0.5 m crate standing in cell (1, <paramref name="row"/>, 0), at x 1.05..1.55.</summary>
  private static int AddCrate(LevelMapEditor editor, int row)
  {
    var type = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "crate.small", BoxMin = new Vector3(-0.25f, -0.25f, 0f), BoxMax = new Vector3(0.25f, 0.25f, 0.8f), Occupancy = EnOccupancy.Body,
    });
    return editor.AddEntity(new LilEntitySpec
    {
      Kind = EnEntityKind.Prop, Type = type, SpaceId = Space, Position = new Vector3(1.3f, row + 0.5f, 0f), Anchor = new LilPoint(1, row, 0),
      Mount = EnMount.Floor, Rotation = Quaternion.Identity,
    });
  }

  /// <summary>Add a reservation filling cell (1, <paramref name="row"/>, 0).</summary>
  private static int AddCellReservation(LevelMapEditor editor, int row)
  {
    var type = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "reserve.cell", BoxMin = new Vector3(-0.5f, -0.5f, 0f), BoxMax = new Vector3(0.5f, 0.5f, 1f), Occupancy = EnOccupancy.Body,
    });
    return editor.AddEntity(new LilEntitySpec
    {
      Kind = EnEntityKind.Reserve, Type = type, SpaceId = Space, Position = new Vector3(1.5f, row + 0.5f, 0f), Anchor = new LilPoint(1, row, 0),
      Rotation = Quaternion.Identity,
    });
  }

  /// <summary>
  /// A roof hole in the slab on plane Z = <see cref="Storey"/> over column (0, <paramref name="row"/>): inside a
  /// staircase's box in column 0.
  /// </summary>
  private static int AddHoleInsideTheBox(LevelMapEditor editor, int row) => editor.AddOpening(new LilOpeningSpec
  {
    SpaceId = Space, Rect = new LilFaceRect(EnDimension.Z, Storey, 0, row, 1, 1), Kind = EnOpeningKind.Hole, PassableFrom = EnOpeningPass.Both,
  });

  /// <summary>
  /// Add a climb passage from the hall to a new area without cells, linked to a ladder in column (7, 7), and set its state.
  /// </summary>
  private static int AddClimbPassage(LevelMapEditor editor, bool realized)
  {
    var area = editor.AddArea(new LilAreaSpec { SpaceId = Space });
    var passage = editor.AddPassage(new LilPassageSpec { AreaA = TestMaps.Stairs.Hall, AreaB = area, Kind = EnPassageKind.Climb });
    editor.AddFeature(new LilFeatureSpec
    {
      SpaceId = Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(7, 7, 0), new LilPoint(1, 1, 1)), PassageId = passage,
    });
    if (realized) editor.MarkPassageRealized(passage);
    return passage;
  }

  /// <summary>A case: an editor, the spec to try, and the issues expected (code and subjects, in order).</summary>
  /// <param name="Editor">The map with everything placed except the spec.</param>
  /// <param name="Spec">The feature to try.</param>
  /// <param name="Expected">Codes and subjects, in order; empty when the spec fits.</param>
  public sealed record Case(LevelMapEditor Editor, LilFeatureSpec Spec, IReadOnlyList<(EnIssueCode Code, LilIssueSubject[] Subjects)> Expected);

  /// <summary>Build a named case.</summary>
  private static Case Build(string name)
  {
    var editor = TestMaps.Stairs.CreateEditor(Storey);
    switch (name)
    {
      case "fits":
        return new Case(editor, StairsNorth(0), []);
      case "stairs on a realized climb":
      {
        var passage = AddClimbPassage(editor, realized: true);
        return new Case(editor, StairsNorth(0) with { PassageId = passage }, [(EnIssueCode.MapPassageRealizationMismatch, [LilIssueSubject.Passage(passage)])]);
      }
      case "stairs on a planned climb":
        return new Case(editor, StairsNorth(0) with { PassageId = AddClimbPassage(editor, realized: false) }, []);
      case "solid cell":
      {
        var cell = new LilPoint(0, 1, 1);
        editor.SetCell(Space, cell, LilCell.Solid());
        return new Case(editor, StairsNorth(0), [(EnIssueCode.MapFeatureBoxNotFilled, [LilIssueSubject.Cell(Space, cell)])]);
      }
      case "opening inside":
      {
        var hole = AddHoleInsideTheBox(editor, 1);
        var face = LilIssueSubject.Face(Space, new LilFaceRef(new LilPoint(0, 1, Storey), EnDimension.Z));
        return new Case(editor, StairsNorth(0), [(EnIssueCode.MapFeatureInnerFaceNotEmpty, [LilIssueSubject.Opening(hole), face])]);
      }
      case "ladder unsupported":
        return new Case(editor, Ladder, [(EnIssueCode.MapFeatureMountUnsupported, [LilIssueSubject.Cell(Space, new LilPoint(1, 1, 0))])]);
      case "too narrow":
      {
        WallOnX(editor, 0.1f, 0);
        WallOnX(editor, 0.1f, 1);
        var face = LilIssueSubject.Face(Space, new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.X));
        return new Case(editor, StairsNorth(0, 0.95f), [(EnIssueCode.MapFeatureTooNarrow, [face])]);
      }
      case "into a feature":
      {
        WallOnX(editor, 0.5f, 0);
        var other = editor.AddFeature(StairsNorth(1));
        return new Case(editor, StairsNorth(0), [(EnIssueCode.MapFeatureHitsFeature, [LilIssueSubject.Feature(other)])]);
      }
      case "into an entity":
      {
        WallOnX(editor, 0.5f, 0);
        var crate = AddCrate(editor, 1);
        return new Case(editor, StairsNorth(0), [(EnIssueCode.MapEntityHitsFeature, [LilIssueSubject.Entity(crate)])]);
      }
      case "into a reservation":
      {
        WallOnX(editor, 0.5f, 0);
        var reservation = AddCellReservation(editor, 1);
        return new Case(editor, StairsNorth(0), [(EnIssueCode.MapEntityHitsFeature, [LilIssueSubject.Entity(reservation)])]);
      }
      default:
        throw new ArgumentException($"Unknown case {name}.", nameof(name));
    }
  }

  /// <summary>Every case name.</summary>
  public static readonly TheoryData<string> Cases =
    ["fits", "solid cell", "opening inside", "ladder unsupported", "too narrow", "into a feature", "into an entity", "into a reservation",
      "stairs on a realized climb", "stairs on a planned climb"];

  /// <summary>The issues as text, for assertion messages.</summary>
  private static string Describe(IEnumerable<LilIssue> issues) =>
    string.Join("; ", issues.Select(issue => $"{issue.Code} [{string.Join(", ", issue.Subjects)}]: {issue.Message}"));

  /// <summary>Assert issues match the expected codes and subjects, in order.</summary>
  private static void AssertIssues(IReadOnlyList<(EnIssueCode Code, LilIssueSubject[] Subjects)> expected, IReadOnlyList<LilIssue> issues)
  {
    Assert.True(issues.Count == expected.Count
      && issues.Zip(expected).All(pair => pair.First.Code == pair.Second.Code && pair.First.Subjects.SequenceEqual(pair.Second.Subjects)),
      $"Expected {string.Join("; ", expected.Select(item => $"{item.Code} [{string.Join(", ", item.Subjects)}]"))}, got {Describe(issues)}.");
  }

  #region Codes

  /// <summary>Each reason on its own.</summary>
  public sealed class CodeTests
  {
    [Theory]
    [MemberData(nameof(Cases), MemberType = typeof(LevelMapEditorFeatureConflictTests))]
    public void FindFeatureConflicts_EachReason_IsOneIssueWithItsSubjects(string name)
    {
      // Arrange: The case's map and spec.
      var (editor, spec, expected) = Build(name);

      // Act: Ask about the spec.
      var issues = editor.FindFeatureConflicts(spec);

      // Assert: The expected codes and subjects; all errors.
      AssertIssues(expected, issues);
      Assert.True(issues.All(issue => issue.Severity == EnIssueSeverity.Error), Describe(issues));
    }
  }

  #endregion

  #region Order

  /// <summary>Several reasons at once.</summary>
  public sealed class OrderTests
  {
    [Fact]
    public void StateReasons_ThenTheFit_InOrder()
    {
      // Arrange: A solid cell and a roof hole in the box, and 0.1 m walls on both sides with a 0.95 m inner width.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var cell = new LilPoint(0, 1, 1);
      editor.SetCell(Space, cell, LilCell.Solid());
      var hole = AddHoleInsideTheBox(editor, 2);
      WallOnX(editor, 0.1f, 0);
      WallOnX(editor, 0.1f, 1);

      // Act: Ask about the stairs.
      var issues = editor.FindFeatureConflicts(StairsNorth(0, 0.95f));

      // Assert: Not filled, an opening inside, too narrow: in that order.
      AssertIssues(
      [
        (EnIssueCode.MapFeatureBoxNotFilled, [LilIssueSubject.Cell(Space, cell)]),
        (EnIssueCode.MapFeatureInnerFaceNotEmpty,
          [LilIssueSubject.Opening(hole), LilIssueSubject.Face(Space, new LilFaceRef(new LilPoint(0, 2, Storey), EnDimension.Z))]),
        (EnIssueCode.MapFeatureTooNarrow, [LilIssueSubject.Face(Space, new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.X))]),
      ], issues);
    }

    [Fact]
    public void ThePassageReason_ComesFirst()
    {
      // Arrange: A realized climb passage that stairs don't fit, and a solid cell in the stairs' box.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var passage = AddClimbPassage(editor, realized: true);
      var cell = new LilPoint(0, 1, 1);
      editor.SetCell(Space, cell, LilCell.Solid());

      // Act: Ask about stairs for that passage.
      var issues = editor.FindFeatureConflicts(StairsNorth(0) with { PassageId = passage });

      // Assert: The passage, then the cell.
      AssertIssues(
      [
        (EnIssueCode.MapPassageRealizationMismatch, [LilIssueSubject.Passage(passage)]),
        (EnIssueCode.MapFeatureBoxNotFilled, [LilIssueSubject.Cell(Space, cell)]),
      ], issues);
    }

    [Fact]
    public void FeatureHits_ComeBeforeEntityHits()
    {
      // Arrange: A 0.5 m wall on plane X = 0; a crate in cell (1, 2, 0) (entity 1), then a ladder on a wall on plane
      // X = 2 in column (1, 1) (feature 1). Stairs in column x = 0 are drawn 0.25 m into both.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      WallOnX(editor, 0.5f, 0);
      WallOnX(editor, 0.15f, 2);
      var crate = AddCrate(editor, 2);
      var ladder = editor.AddFeature(Ladder);

      // Act: Ask about the stairs.
      var issues = editor.FindFeatureConflicts(StairsNorth(0));

      // Assert: The feature first, then the entity.
      AssertIssues(
      [
        (EnIssueCode.MapFeatureHitsFeature, [LilIssueSubject.Feature(ladder)]),
        (EnIssueCode.MapEntityHitsFeature, [LilIssueSubject.Entity(crate)]),
      ], issues);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EntityAndReservationHits_InIdOrder_WhicheverCameFirst(bool reservationFirst)
    {
      // Arrange: A 0.5 m wall on plane X = 0; a crate in cell (1, 2, 0) and a reservation filling cell (1, 1, 0).
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      WallOnX(editor, 0.5f, 0);
      int crate, reservation;
      if (reservationFirst) (reservation, crate) = (AddCellReservation(editor, 1), AddCrate(editor, 2));
      else (crate, reservation) = (AddCrate(editor, 2), AddCellReservation(editor, 1));

      // Act: Ask about stairs in column x = 0, drawn 0.25 m into both.
      var issues = editor.FindFeatureConflicts(StairsNorth(0));

      // Assert: One hit each, ascending id.
      var ids = new[] { crate, reservation }.Order().ToArray();
      AssertIssues(
      [
        (EnIssueCode.MapEntityHitsFeature, [LilIssueSubject.Entity(ids[0])]),
        (EnIssueCode.MapEntityHitsFeature, [LilIssueSubject.Entity(ids[1])]),
      ], issues);
    }
  }

  #endregion

  #region Contract

  /// <summary>What the query promises besides the codes.</summary>
  public sealed class ContractTests
  {
    [Theory]
    [MemberData(nameof(Cases), MemberType = typeof(LevelMapEditorFeatureConflictTests))]
    public void FindFeatureConflicts_LeavesTheMapUnchanged_AndGivesTheSameIssuesTwice(string name)
    {
      // Arrange: The case's map and spec, and a copy of the map.
      var (editor, spec, _) = Build(name);
      var before = WorldCopy.Copy(new LilWorld { Map = editor.Map })!.Map;

      // Act: Ask twice.
      var first = editor.FindFeatureConflicts(spec);
      var second = editor.FindFeatureConflicts(spec);

      // Assert: Nothing written; identical answers.
      DeepAssert.Equal(before, editor.Map);
      Assert.True(first.Select(issue => (issue.Code, issue.Message)).SequenceEqual(second.Select(issue => (issue.Code, issue.Message))),
        $"First {Describe(first)}; second {Describe(second)}.");
    }

    [Fact]
    public void FindFeatureConflicts_WithNullSpec_ThrowsArgumentNullException()
    {
      // Arrange: The stairs storey.
      var editor = TestMaps.Stairs.CreateEditor(Storey);

      // Act/Assert: A missing spec is rejected.
      Assert.Throws<ArgumentNullException>(() => editor.FindFeatureConflicts(null!));
    }

    [Fact]
    public void FindFeatureConflicts_WithUnknownSpace_ThrowsArgumentException()
    {
      // Arrange: The stairs storey.
      var editor = TestMaps.Stairs.CreateEditor(Storey);

      // Act/Assert: Space 9 doesn't exist.
      Assert.Throws<ArgumentException>(() => editor.FindFeatureConflicts(StairsNorth(0) with { SpaceId = 9 }));
    }

    [Fact]
    public void FindFeatureConflicts_WithAShapeThatDoesntSuitTheBox_ThrowsArgumentException()
    {
      // Arrange: A northward box heading east.
      var editor = TestMaps.Stairs.CreateEditor(Storey);

      // Act/Assert: The direction doesn't run along the box.
      Assert.Throws<ArgumentException>(() => editor.FindFeatureConflicts(StairsNorth(0) with { Direction = EnDir.E }));
    }
  }

  #endregion

  #region Agreement

  /// <summary><see cref="LevelMapEditor.AddFeature"/> refuses exactly what the query reports.</summary>
  public sealed class AgreementTests
  {
    [Theory]
    [MemberData(nameof(Cases), MemberType = typeof(LevelMapEditorFeatureConflictTests))]
    public void AddFeature_ThrowsExactlyWhenTheQueryReports_WithEveryMessage(string name)
    {
      // Arrange: The case's map and spec, and what the query says about it.
      var (editor, spec, _) = Build(name);
      var issues = editor.FindFeatureConflicts(spec);
      var features = editor.Map.Features.Count;

      // Act: Try to add it.
      var error = Record.Exception(() => editor.AddFeature(spec));

      // Assert: Refused with every message when the query reports something, nothing added; else added.
      if (issues.Count == 0)
        Assert.True(error is null && editor.Map.Features.Count == features + 1, $"Error {error?.Message}; {editor.Map.Features.Count} features.");
      else
      {
        Assert.True(error is InvalidOperationException, $"Error: {error}");
        Assert.True(issues.All(issue => error!.Message.Contains(issue.Message, StringComparison.Ordinal)),
          $"Message {error!.Message}; issues {Describe(issues)}.");
        Assert.True(editor.Map.Features.Count == features, "Nothing is added.");
      }
    }
  }

  #endregion
}
