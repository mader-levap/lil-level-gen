using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Placeholder;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests of features as drawn (<see cref="LevelMapEditor.AddFeature"/>, <see cref="LevelMapEditor.FindEntityConflicts"/>
/// and the validator): stairs fitted between the walls beside them, against other features and against entities, on
/// <see cref="TestMaps.Stairs"/> (a 2-cell storey; the hall owns the storey above too, so stairs may spill sideways).
/// </summary>
public sealed class LevelMapEditorFeatureFitTests
{
  /// <summary>Height of the storey, cells.</summary>
  private const int Storey = 2;

  /// <summary>Height of a staircase's box, cells: the storey and the layer it arrives in.</summary>
  private const int Height = Storey + 1;

  /// <summary>Add a movement-blocking, mountable wall type of a thickness and write it on a face rectangle.</summary>
  private static ushort AddWall(LevelMapEditor editor, float thickness, LilFaceRect rect)
  {
    var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = $"wall.{thickness}", Kind = EnBoundaryKind.Wall, Thickness = thickness,
      Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable,
    });
    editor.FillFaces(TestMaps.Stairs.Space, rect, new LilFace(wall, 0, 0, 0));
    return wall;
  }

  /// <summary>A Straight staircase heading N in a column (box 1 × 4 × <see cref="Height"/> from y 0), with an inner width centered on X.</summary>
  private static LilFeatureSpec StairsNorth(int column, float innerWidth = 1f)
  {
    var margin = (1f - innerWidth) / 2;
    return TestMaps.Stairs.Spec(EnFeatureShape.Straight, new LilBox(new LilPoint(column, 0, 0), new LilPoint(1, 4, Height)), EnDir.N) with
    {
      InnerMin = new Vector3(margin, 0f, 0f), InnerMax = new Vector3(1f - margin, 4f, Height),
    };
  }

  /// <summary>Validate a map with every check on.</summary>
  private static LilResult Validate(LilMap map) => new MapValidator(map, CnfValidMapOpt.Default with { Enabled = true }).Validate();

  /// <summary>The issues as text, for assertion messages.</summary>
  private static string Describe(IEnumerable<LilIssue> issues) => string.Join("; ", issues.Select(issue => $"{issue.Code}: {issue.Message}"));

  /// <summary>Stairs between the walls beside them.</summary>
  public sealed class TooNarrowTests
  {
    [Theory]
    [InlineData(EnDir.N, 0.8f, true)]
    [InlineData(EnDir.N, 0.95f, false)]
    [InlineData(EnDir.E, 0.8f, true)]
    [InlineData(EnDir.E, 0.95f, false)]
    public void StairsInA1MeterCorridor_FitByTheirInnerWidth(EnDir direction, float innerWidth, bool accepted)
    {
      // Arrange: 0.1 m walls on both sides of a 1 m corridor (0.9 m between their surfaces): heading N in column x = 0,
      // heading E in row y = 0.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var north = direction == EnDir.N;
      var axis = north ? EnDimension.X : EnDimension.Y;
      var wall = AddWall(editor, 0.1f, new LilFaceRect(axis, 0, 0, 0, 4, Height));
      editor.FillFaces(TestMaps.Stairs.Space, new LilFaceRect(axis, 1, 0, 0, 4, Height), new LilFace(wall, 0, 0, 0));
      var margin = (1f - innerWidth) / 2;
      var spec = north
        ? StairsNorth(0, innerWidth)
        : TestMaps.Stairs.Spec(EnFeatureShape.Straight, new LilBox(new LilPoint(0, 0, 0), new LilPoint(4, 1, Height)), EnDir.E) with
        {
          InnerMin = new Vector3(0f, margin, 0f), InnerMax = new Vector3(4f, 1f - margin, Height),
        };

      // Act: Try to add the stairs.
      var error = Record.Exception(() => editor.AddFeature(spec));

      // Assert: 0.8 m fits between the surfaces; 0.95 m is refused and nothing is added.
      if (accepted) Assert.True(error is null, $"Refused: {error?.Message}");
      else
      {
        Assert.True(error is InvalidOperationException && error.Message.Contains("doesn't fit", StringComparison.Ordinal), $"Error: {error}");
        Assert.True(editor.Map.Features.Count == 0, "Nothing is added.");
      }
    }

    [Fact]
    public void WallThickenedLater_IsReportedByTheValidatorOnly_EvenWithoutItsUpperFloor_AndTheRealizerStillDrawsIt()
    {
      // Arrange: Stairs 0.8 m wide inside between 0.1 m walls; then the wall type is made 0.3 m thick (surfaces 0.15 m
      // in: 0.7 m between them).
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var wall = AddWall(editor, 0.1f, new LilFaceRect(EnDimension.X, 0, 0, 0, 4, Height));
      editor.FillFaces(TestMaps.Stairs.Space, new LilFaceRect(EnDimension.X, 1, 0, 0, 4, Height), new LilFace(wall, 0, 0, 0));
      var stairs = editor.AddFeature(StairsNorth(0, 0.8f));
      editor.Map.BoundaryTypes[wall].Thickness = 0.3f;

      // Act: Realize; then remove the upper floor (so the rise is broken too) and validate.
      var realize = Record.Exception(() => MapRealizerPlaceholder.Realize(editor));
      var pieces = editor.Map.Pieces.Count(piece => piece.Source.Kind == EnPieceSource.Feature && piece.Source.Id == stairs);
      editor.FillFaces(TestMaps.Stairs.Space, new LilFaceRect(EnDimension.Z, Storey, 0, 0, 1, 4), default);
      var result = Validate(editor.Map);

      // Assert: Still drawn; too narrow now, named by the minimum side's wall.
      Assert.True(realize is null && pieces == 1, $"Realize threw {realize}; {pieces} stairs piece(s).");
      var face = LilIssueSubject.Face(TestMaps.Stairs.Space, new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.X));
      IssueAssert.Contains(result, EnIssueCode.MapFeatureTooNarrow, LilIssueSubject.Feature(stairs), face);
    }
  }

  /// <summary>Feature against feature.</summary>
  public sealed class FeatureTests
  {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TwoFlightsSideBySide_ByAThickWall_AreRefused_EitherOrder(bool westFirst)
    {
      // Arrange: A 0.5 m wall on plane X = 0; flights in columns x = 0 and x = 1. The western one is drawn 0.25 m off
      // the wall, into the eastern one's column.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 0, 0, 4, Height));
      var (first, second) = westFirst ? (StairsNorth(0), StairsNorth(1)) : (StairsNorth(1), StairsNorth(0));
      editor.AddFeature(first);

      // Act: Try to add the second flight.
      var error = Record.Exception(() => editor.AddFeature(second));

      // Assert: Refused, naming the first feature.
      Assert.True(error is InvalidOperationException && error.Message.Contains("feature 1", StringComparison.Ordinal), $"Error: {error}");
    }

    [Fact]
    public void TwoFlightsSideBySide_WithoutAWall_OnlyTouch_AndAreAllowed()
    {
      // Arrange: Flights in columns x = 0 and x = 1, no walls.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      editor.AddFeature(StairsNorth(0));

      // Act: Try to add the second flight.
      var error = Record.Exception(() => editor.AddFeature(StairsNorth(1)));

      // Assert: Touching is allowed.
      Assert.True(error is null, $"Refused: {error?.Message}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StairsBesideALadder_ByAThickWall_AreRefused_EitherOrder(bool stairsFirst)
    {
      // Arrange: A 0.5 m wall on plane X = 0 and a mountable wall on plane X = 2; stairs in column x = 0 (drawn into
      // column x = 1) and a ladder on the X = 2 wall in column (1, 1) (drawn as its box).
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 0, 0, 4, Height));
      AddWall(editor, 0.15f, new LilFaceRect(EnDimension.X, 2, 0, 0, 4, Height));
      var ladder = new LilFeatureSpec
      {
        SpaceId = TestMaps.Stairs.Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(1, 1, 0), new LilPoint(1, 1, Height)),
        Mount = EnMount.XPlus,
      };
      if (stairsFirst) editor.AddFeature(StairsNorth(0));
      else editor.AddFeature(ladder);

      // Act: Try to add the other one.
      var error = Record.Exception(() => editor.AddFeature(stairsFirst ? ladder : StairsNorth(0)));

      // Assert: Refused, naming the first feature.
      Assert.True(error is InvalidOperationException && error.Message.Contains("feature 1", StringComparison.Ordinal), $"Error: {error}");
    }

    [Fact]
    public void AddingAFeature_DoesNotMoveAnother()
    {
      // Arrange: Stairs in column x = 0 drawn 0.25 m off a 0.5 m wall.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 0, 0, 4, Height));
      var stairs = editor.AddFeature(StairsNorth(0));
      var before = DrawnFit.OfFeature(editor.Map, editor.Map.Features[stairs - 1]).Shift;

      // Act: Another flight two columns away.
      editor.AddFeature(StairsNorth(2));
      var after = DrawnFit.OfFeature(editor.Map, editor.Map.Features[stairs - 1]).Shift;

      // Assert: Same shift.
      Assert.True(before == after && MathF.Abs(before.X - 0.25f) < 1e-5f, $"Shift {before} → {after}.");
    }

    [Fact]
    public void WallAddedLater_Validator_ReportsThePairOnce()
    {
      // Arrange: Two flights side by side (allowed: they touch), then a 0.5 m wall on plane X = 0, which pushes the
      // western one into the eastern one.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var west = editor.AddFeature(StairsNorth(0));
      var east = editor.AddFeature(StairsNorth(1));
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 0, 0, 4, Height));

      // Act: Validate the map.
      var result = Validate(editor.Map);

      // Assert: One issue, at the later id.
      var hits = result.Issues.Where(issue => issue.Code == EnIssueCode.MapFeatureHitsFeature).ToList();
      Assert.True(hits.Count == 1, $"Issues: {Describe(result.Issues)}");
      Assert.True(hits[0].Subjects.SequenceEqual([LilIssueSubject.Feature(east), LilIssueSubject.Feature(west)]),
        $"Subjects: {string.Join(", ", hits[0].Subjects)}.");
    }
  }

  /// <summary>Entity against feature.</summary>
  public sealed class EntityTests
  {
    /// <summary>Add a 1 × 0.6 × 0.8 m body type (a crate).</summary>
    private static ushort AddCrate(LevelMapEditor editor) => editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "crate", BoxMin = new Vector3(-0.5f, -0.3f, 0f), BoxMax = new Vector3(0.5f, 0.3f, 0.8f), Occupancy = EnOccupancy.Body,
    });

    /// <summary>A crate on the floor of a cell, centered on X at a Y.</summary>
    private static LilEntitySpec Crate(ushort type, int column, float y) => new()
    {
      Kind = EnEntityKind.Prop, Type = type, SpaceId = TestMaps.Stairs.Space, Position = new Vector3(column + 0.5f, y, 0f),
      Anchor = new LilPoint(column, (int)MathF.Floor(y), 0), Mount = EnMount.Floor, Rotation = Quaternion.Identity,
    };

    [Fact]
    public void CratePushedOffAThickWall_IntoTheStairsColumn_HitsFeature()
    {
      // Arrange: Stairs in column x = 0 (no wall beside them); a 0.5 m wall on plane X = 2, off which a 1 m crate in
      // column x = 1 is drawn 0.25 m into the stairs' column.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 2, 0, 0, 4, Height));
      var stairs = editor.AddFeature(StairsNorth(0));
      var crate = AddCrate(editor);

      // Act: Ask about the crate.
      var issues = editor.FindEntityConflicts(Crate(crate, 1, 1.5f));

      // Assert: Its own spill hits the stairs.
      var issue = Assert.Single(issues);
      Assert.True(issue.Code == EnIssueCode.MapEntityHitsFeature && issue.Subjects[^1] == LilIssueSubject.Feature(stairs), Describe(issues));
    }

    [Fact]
    public void StairsNarrowedByAThickWall_LeaveTheRowBesideThemFree()
    {
      // Arrange: A 0.5 m wall on plane X = 0, stairs in column x = 0 from its surface to their cells' edge (0.75 m wide).
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 0, 0, 4, Height));
      var spec = TestMaps.Stairs.Spec(EnFeatureShape.Straight, new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 4, Height)), EnDir.N);
      editor.AddFeature(spec with { OuterMin = new Vector3(0.25f, 0f, 0f), OuterMax = new Vector3(1f, 4f, Height) });

      // Act: A 1 m crate, a reservation filling its cell, a second flight and a path, each beside them.
      var crate = editor.FindEntityConflicts(Crate(AddCrate(editor), 1, 0.5f));
      var reservation = editor.FindEntityConflicts(Reservation(AddCellReserve(editor)));
      var flight = editor.FindFeatureConflicts(StairsNorth(1));
      var path = editor.IsDrawnInto(TestMaps.Stairs.Space, new LilBox(new LilPoint(1, 0, 0), new LilPoint(1, 4, 1)), new Vector3(1f, 0f, 0f),
        new Vector3(2f, 4f, 1f));

      // Assert: All are free; full-width stairs would be drawn into each.
      Assert.True(crate.Count == 0, $"Crate: {Describe(crate)}");
      Assert.True(reservation.Count == 0, $"Reservation: {Describe(reservation)}");
      Assert.True(flight.Count == 0, $"Second flight: {Describe(flight)}");
      Assert.True(!path, "The row beside the stairs is drawn into.");
    }

    [Fact]
    public void SizedLadder_LeavesTheRestOfItsCellFree_ForThingsDrawnIntoIt()
    {
      // Arrange: A 0.45 × 0.15 m ladder on the west wall of column x = 0, and a 0.5 m wall on plane X = 2, off which a
      // crate in column x = 1 is drawn 0.25 m into the ladder's cell.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      AddWall(editor, 0.15f, new LilFaceRect(EnDimension.X, 0, 0, 0, 4, Height));
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 2, 0, 0, 4, Height));
      var ladder = new LilFeatureSpec
      {
        SpaceId = TestMaps.Stairs.Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(0, 1, 0), new LilPoint(1, 1, Storey)),
        Mount = EnMount.XMinus,
      };
      var crate = Crate(AddCrate(editor), 1, 1.5f);

      // Act: Against the sized ladder, then against one filling its cell.
      var sized = editor.AddFeature(ladder with { OuterMin = new Vector3(0f, 0.275f, 0f), OuterMax = new Vector3(0.15f, 0.725f, Storey) });
      var besideSized = editor.FindEntityConflicts(crate);
      editor.RemoveFeature(sized);
      editor.AddFeature(ladder);
      var besideWhole = editor.FindEntityConflicts(crate);

      // Assert: The sized ladder leaves the crate room; the whole one doesn't.
      Assert.True(besideSized.Count == 0, Describe(besideSized));
      Assert.True(besideWhole.Count == 1 && besideWhole[0].Code == EnIssueCode.MapEntityHitsFeature, Describe(besideWhole));
    }

    [Fact]
    public void CrateInTheStairsColumn_IsAllowed()
    {
      // Arrange: Stairs in column x = 0.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      editor.AddFeature(StairsNorth(0));
      var crate = AddCrate(editor);

      // Act: A crate standing in a stairs cell.
      var issues = editor.FindEntityConflicts(Crate(crate, 0, 1.5f));

      // Assert: An entity may stand in a feature cell.
      Assert.True(issues.Count == 0, Describe(issues));
    }

    [Fact]
    public void CarriedItemOverhangingIntoTheStairs_HitsFeature()
    {
      // Arrange: Stairs in column x = 0; a table in column x = 1 touching them, with keys overhanging its west edge
      // into the stairs' column.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var stairs = editor.AddFeature(StairsNorth(0));
      var table = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "table", BoxMin = new Vector3(-0.4f, -0.4f, 0f), BoxMax = new Vector3(0.4f, 0.4f, 0.75f), Occupancy = EnOccupancy.Body,
        Surfaces = [new LilEntitySurface(new Vector3(-0.4f, -0.4f, 0.75f), new Vector3(0.4f, 0.4f, 0.75f))],
      });
      var keys = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "keys", BoxMin = new Vector3(-0.1f, -0.05f, 0f), BoxMax = new Vector3(0.1f, 0.05f, 0.02f), Occupancy = EnOccupancy.Body,
        RestFaces = EnRestFaces.Bottom,
      });
      var tableId = editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = table, SpaceId = TestMaps.Stairs.Space, Position = new Vector3(1.4f, 1.5f, 0f), Anchor = new LilPoint(1, 1, 0),
        Mount = EnMount.Floor, Rotation = Quaternion.Identity,
      });

      // Act: Keys at x 0.97..1.17 (85% on the table).
      var issues = editor.FindEntityConflicts(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = keys, SpaceId = TestMaps.Stairs.Space, Position = new Vector3(1.07f, 1.5f, 0.75f), Anchor = new LilPoint(1, 1, 0),
        Rotation = Quaternion.Identity, Support = tableId,
      });

      // Assert: Carried entities are held to the rule too.
      var issue = Assert.Single(issues);
      Assert.True(issue.Code == EnIssueCode.MapEntityHitsFeature && issue.Subjects[^1] == LilIssueSubject.Feature(stairs), Describe(issues));
    }

    /// <summary>A reservation filling a cell of column x = 1 (row y = 1) up to 1 m: the stairs' neighbor.</summary>
    private static LilEntitySpec Reservation(ushort type) => new()
    {
      Kind = EnEntityKind.Reserve, Type = type, SpaceId = TestMaps.Stairs.Space, Position = new Vector3(1.5f, 1.5f, 0f),
      Anchor = new LilPoint(1, 1, 0), Rotation = Quaternion.Identity,
    };

    /// <summary>Add the cell-filling reservation type.</summary>
    private static ushort AddCellReserve(LevelMapEditor editor) => editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "reserve.cell", BoxMin = new Vector3(-0.5f, -0.5f, 0f), BoxMax = new Vector3(0.5f, 0.5f, 1f), Occupancy = EnOccupancy.Body,
    });

    [Fact]
    public void StairsShiftedOffAThickWall_IntoAReservedCell_TheReservationIsRefused()
    {
      // Arrange: A 0.5 m wall on plane X = 0 shifts stairs in column x = 0 by 0.25 m into column x = 1, where a
      // reservation would fill cell (1, 1, 0).
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 0, 0, 4, Height));
      var type = AddCellReserve(editor);
      var stairs = editor.AddFeature(StairsNorth(0));

      // Act: Ask about the reservation.
      var issues = editor.FindEntityConflicts(Reservation(type));

      // Assert: The stairs' spill reaches into its box: one hit, against the stairs.
      var issue = Assert.Single(issues);
      Assert.True(issue.Code == EnIssueCode.MapEntityHitsFeature && issue.Subjects[^1] == LilIssueSubject.Feature(stairs), Describe(issues));
    }

    [Fact]
    public void StairsShiftedOffAThickWall_IntoAReservation_AreRefused()
    {
      // Arrange: The 0.5 m wall, then the reservation in cell (1, 1, 0).
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 0, 0, 4, Height));
      var type = AddCellReserve(editor);
      var reservation = editor.AddEntity(Reservation(type));

      // Act: Try to add the stairs.
      var added = Record.Exception(() => editor.AddFeature(StairsNorth(0)));

      // Assert: AddFeature refuses the stairs, naming the reservation.
      Assert.True(added is InvalidOperationException && added.Message.Contains($"reservation {reservation}"), $"Adding the stairs threw {added?.Message}.");
    }

    [Fact]
    public void WallAddedLater_PushingStairsIntoAReservation_Validator_ReportsTheReservation()
    {
      // Arrange: The reservation in cell (1, 1, 0) and the stairs, both allowed; then the 0.5 m wall shifts the stairs
      // into it.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var type = AddCellReserve(editor);
      var reservation = editor.AddEntity(Reservation(type));
      var stairs = editor.AddFeature(StairsNorth(0));
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 0, 0, 4, Height));

      // Act: Validate the map.
      var result = Validate(editor.Map);

      // Assert: One hit, at the reservation, against the stairs.
      var hits = result.Issues.Where(issue => issue.Code is EnIssueCode.MapEntityHitsFeature or EnIssueCode.MapFeatureHitsFeature).ToList();
      Assert.True(hits.Count == 1, $"Issues: {Describe(result.Issues)}");
      Assert.True(hits[0].Subjects.SequenceEqual([LilIssueSubject.Entity(reservation), LilIssueSubject.Feature(stairs)]),
        $"Subjects: {string.Join(", ", hits[0].Subjects)}.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StairsShiftedOffAThickWall_ReservationOverTheirOwnCells_IsAllowed_EitherOrder(bool reservationFirst)
    {
      // Arrange: The 0.5 m wall, and a reservation over the stairs' own column x = 0, rows 0..3 (as a climb clearance).
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 0, 0, 4, Height));
      var type = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "reserve.run", BoxMin = new Vector3(-0.5f, -2f, 0f), BoxMax = new Vector3(0.5f, 2f, 1f), Occupancy = EnOccupancy.Body,
      });
      var spec = new LilEntitySpec
      {
        Kind = EnEntityKind.Reserve, Type = type, SpaceId = TestMaps.Stairs.Space, Position = new Vector3(0.5f, 2f, 0f),
        Anchor = new LilPoint(0, 2, 0), Rotation = Quaternion.Identity,
      };
      if (reservationFirst) editor.AddEntity(spec);
      else editor.AddFeature(StairsNorth(0));

      // Act: Try to add the other one, then validate.
      var added = Record.Exception(() =>
      {
        if (reservationFirst) editor.AddFeature(StairsNorth(0));
        else editor.AddEntity(spec);
      });
      var result = Validate(editor.Map);

      // Assert: Inside the stairs' box nothing is a spill, so both stand; the validator agrees.
      Assert.True(added is null, $"Adding the second threw {added?.Message}.");
      var hits = result.Issues.Where(issue => issue.Code is EnIssueCode.MapEntityHitsFeature or EnIssueCode.MapEntityOverlap).ToList();
      Assert.True(hits.Count == 0, $"Issues: {Describe(hits)}");
    }

    [Fact]
    public void StairsShiftedOffAThickWall_WouldHitAPropInTheReservedCell()
    {
      // Arrange: The shifted stairs of the reservation test.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 0, 0, 4, Height));
      var type = AddCellReserve(editor);
      var stairs = editor.AddFeature(StairsNorth(0));

      // Act: A prop of the reservation's type in its place.
      var issues = editor.FindEntityConflicts(Reservation(type) with { Kind = EnEntityKind.Prop });

      // Assert: The shift is real: the prop hits the stairs too.
      var issue = Assert.Single(issues);
      Assert.True(issue.Code == EnIssueCode.MapEntityHitsFeature && issue.Subjects[^1] == LilIssueSubject.Feature(stairs), Describe(issues));
    }

    [Fact]
    public void WallAddedLater_Validator_ReportsTheEntity()
    {
      // Arrange: Stairs in column x = 0 and a 0.5 × 0.5 m crate in column x = 1 at x 1.05..1.55, both allowed; then a
      // 0.5 m wall on plane X = 0 pushes the stairs 0.25 m into the crate.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var stairs = editor.AddFeature(StairsNorth(0));
      var small = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "crate.small", BoxMin = new Vector3(-0.25f, -0.25f, 0f), BoxMax = new Vector3(0.25f, 0.25f, 0.8f), Occupancy = EnOccupancy.Body,
      });
      var crate = editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = small, SpaceId = TestMaps.Stairs.Space, Position = new Vector3(1.3f, 1.5f, 0f), Anchor = new LilPoint(1, 1, 0),
        Mount = EnMount.Floor, Rotation = Quaternion.Identity,
      });
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 0, 0, 4, Height));

      // Act: Validate the map.
      var result = Validate(editor.Map);

      // Assert: The crate is reported against the stairs, once.
      var hits = result.Issues.Where(issue => issue.Code == EnIssueCode.MapEntityHitsFeature).ToList();
      Assert.True(hits.Count == 1, $"Issues: {Describe(result.Issues)}");
      Assert.True(hits[0].Subjects.SequenceEqual([LilIssueSubject.Entity(crate), LilIssueSubject.Feature(stairs)]),
        $"Subjects: {string.Join(", ", hits[0].Subjects)}.");
    }
  }
}
