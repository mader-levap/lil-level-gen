using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Thickness;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests of boundary thickness in <see cref="LevelMapEditor"/>: bodies drawn into a movement-blocking boundary are
/// refused (<see cref="EnIssueCode.MapEntityHitsBoundary"/>), and <see cref="LevelMapEditor.FindSurfaceHeadroom"/>.
/// Storey and types: <see cref="TestMaps.Thickness"/> (0.25 m slabs, 0.15 m walls).
/// </summary>
public sealed class LevelMapEditorBoundaryThicknessTests
{
  #region Helpers

  /// <summary>Tolerance of headroom comparisons, meters.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>The table on the floor over cells (0..1, 1, 0): drawn 0.125..0.875 m high.</summary>
  private static readonly LilEntitySpec TableSpec = Grid(Table, new Vector3(1f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor);

  /// <summary>Editor over a storey of a height with the table added (id 1).</summary>
  private static LevelMapEditor WithTable(int height, out int table)
  {
    var editor = CreateEditor(height);
    table = editor.AddEntity(TableSpec);
    return editor;
  }

  /// <summary>The codes of a list of issues, in order.</summary>
  private static EnIssueCode[] Codes(IReadOnlyList<LilIssue> issues) => issues.Select(issue => issue.Code).ToArray();

  #endregion

  #region Rule

  /// <summary>The rule: refused where the drawn box reaches into a blocking boundary, allowed where it touches.</summary>
  public sealed class RuleTests
  {
    [Fact]
    public void LowStorey_TableFits_DresserAndKeysOnTheTableHitTheSlab()
    {
      // Arrange: The 1 m storey (0.75 m clear) with the 0.75 m table, which touches the ceiling slab as drawn.
      var editor = WithTable(1, out var table);

      // Act: A 0.9 m dresser beside it, and keys on the table.
      var dresser = editor.FindEntityConflicts(Grid(Dresser, new Vector3(1.5f, 0.3f, 0f), new LilPoint(1, 0, 0), EnMount.Floor));
      var keys = editor.FindEntityConflicts(On(table, Keys, new Vector3(1f, 1.5f, TableTop), new LilPoint(1, 1, 0)));

      // Assert: Both would be drawn into the ceiling slab (plane Z = 1); the table was allowed.
      Assert.Equal([EnIssueCode.MapEntityHitsBoundary], Codes(dresser));
      Assert.Equal([EnIssueCode.MapEntityHitsBoundary], Codes(keys));
      var face = keys[0].Subjects[^1].Rect;
      Assert.True(face is { Axis: EnDimension.Z, Plane: 1 }, $"Keys hit {face}, expected a face on plane Z = 1.");
    }

    [Fact]
    public void LowStorey_PileOnANightstand_HitsTheSlabAtItsDrawnHeight()
    {
      // Arrange: The 1 m storey with a nightstand (drawn top 0.625 m) and a book lying on it (cover drawn at 0.675 m).
      var editor = CreateEditor(1);
      var nightstand = editor.AddEntity(Grid(Nightstand, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor));
      var book = editor.AddEntity(On(nightstand, Book, new Vector3(1.5f, 1.5f, NightstandTop), new LilPoint(1, 1, 0)));

      // Act: A second book standing on the first: 0.55..0.8 m on the grid, drawn to 0.925 m.
      var standing = editor.FindEntityConflicts(On(book, Book, new Vector3(1.5f, 1.5f, NightstandTop + BookThickness + BookHalfHeight),
        new LilPoint(1, 1, 0)) with { Rotation = BookStanding });
      var headroom = editor.FindSurfaceHeadroom(book, 0);

      // Assert: It is drawn with its root's offset, 0.05 m into the ceiling slab; the headroom tells why.
      Assert.Equal([EnIssueCode.MapEntityHitsBoundary], Codes(standing));
      Assert.True(MathF.Abs(headroom - 0.2f) <= Tolerance, $"Headroom {headroom}.");
    }

    [Fact]
    public void Corridor_BodyAsWideAsIt_IsRefused_BodyTouchingOneWall_IsAllowed()
    {
      // Arrange: The 1 m corridor in cell column x = 3 of the 3 m storey.
      var editor = CreateEditor(3);

      // Act: A 1 m crate filling it (its offsets cancel), and a 0.7 m crate against its −X wall.
      var wide = editor.FindEntityConflicts(Grid(Crate, new Vector3(3.5f, 1.5f, 0f), new LilPoint(3, 1, 0), EnMount.Floor));
      var narrow = editor.FindEntityConflicts(Grid(NarrowCrate, new Vector3(3.35f, 1.5f, 0f), new LilPoint(3, 1, 0), EnMount.Floor));

      // Assert: The wide one hits a wall; the narrow one moves off its wall and fits.
      Assert.Equal([EnIssueCode.MapEntityHitsBoundary], Codes(wide));
      Assert.Empty(narrow);
    }

    [Fact]
    public void BodyPushedIntoTheNextColumn_HitsAWallStubThere()
    {
      // Arrange: The 3 m storey with a wall stub on plane Y = 1 over cell (1, 1, 0) only.
      var editor = CreateEditor(3);
      editor.SetFace(Space, new LilFaceRef(new LilPoint(1, 1, 0), EnDimension.Y), new LilFace(Wall, 0, 0, 0));

      // Act: A 1 m crate in cell (2, 1, 0), flush with the wall on plane X = 3 and with plane Y = 1 (no boundary there).
      var issues = editor.FindEntityConflicts(Grid(Crate, new Vector3(2.5f, 1.3f, 0f), new LilPoint(2, 1, 0), EnMount.Floor));

      // Assert: The wall pushes it 0.075 m into column x = 1, into the stub, outside its own footprint.
      Assert.Equal([EnIssueCode.MapEntityHitsBoundary], Codes(issues));
      var face = issues[0].Subjects[^1].Rect;
      Assert.True(face is { Axis: EnDimension.Y, Plane: 1, MinU: 1 }, $"The crate hit {face}, expected the stub.");
    }

    [Fact]
    public void ReserveFillingACorridor_AndPaintingClearOfTheWalls_AreAllowed()
    {
      // Arrange: The 3 m storey.
      var editor = CreateEditor(3);

      // Act: A reservation filling the corridor, and a painting on the south wall (a surface, fitted like a body).
      var reserve = editor.FindEntityConflicts(Grid(Crate, new Vector3(3.5f, 1.5f, 0f), new LilPoint(3, 1, 0)) with { Kind = EnEntityKind.Reserve });
      var painting = editor.FindEntityConflicts(Grid(Painting, new Vector3(1.5f, 0f, 0.5f), new LilPoint(1, 0, 0), EnMount.YMinus));

      // Assert: Neither is refused.
      Assert.Empty(reserve);
      Assert.Empty(painting);
    }

    [Fact]
    public void NonBlockingBoundary_IsIgnored()
    {
      // Arrange: The 3 m storey.
      var editor = CreateEditor(3);

      // Act: A crate 0.05 m from the 0.4 m railing on plane Y = 3 (it would reach 0.15 m into it if it blocked).
      var issues = editor.FindEntityConflicts(Grid(NarrowCrate, new Vector3(1.5f, 2.65f, 0f), new LilPoint(1, 2, 0), EnMount.Floor));

      // Assert: Allowed.
      Assert.Empty(issues);
    }

    [Fact]
    public void AddEntity_HittingBody_Throws()
    {
      // Arrange: The 1 m storey.
      var editor = CreateEditor(1);

      // Act/Assert: The dresser can't be added; nothing is added.
      var error = Assert.Throws<InvalidOperationException>(() =>
        editor.AddEntity(Grid(Dresser, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor)));
      Assert.Contains("doesn't fit", error.Message, StringComparison.Ordinal);
      Assert.Empty(editor.Map.Entities);
    }

    [Fact]
    public void CrossingBody_ReportsOnlyTheCrossing()
    {
      // Arrange: The 3 m storey.
      var editor = CreateEditor(3);

      // Act: A 2 m bench through the wall on plane X = 3.
      var issues = editor.FindEntityConflicts(Grid(Bench, new Vector3(3f, 1.5f, 0f), new LilPoint(2, 1, 0), EnMount.Floor));

      // Assert: The crossing only, not the volume too.
      Assert.Equal([EnIssueCode.MapEntityCrossesBoundary], Codes(issues));
    }
  }

  #endregion

  #region Headroom

  /// <summary><see cref="LevelMapEditor.FindSurfaceHeadroom"/>.</summary>
  public sealed class HeadroomTests
  {
    [Theory]
    [InlineData(1, 0f)]
    [InlineData(3, 2f)]
    public void Table_HeadroomUpToTheCeilingSlab(int height, float expected)
    {
      // Arrange: The table in a storey: drawn top at 0.875 m, ceiling underside at height − 0.125 m.
      var editor = WithTable(height, out var table);

      // Act: Measure the headroom over the table's top.
      var headroom = editor.FindSurfaceHeadroom(table, 0);

      // Assert: As much as is left between the two; none in the 1 m storey.
      Assert.True(MathF.Abs(headroom - expected) <= Tolerance, $"Storey {height}: headroom {headroom}, expected {expected}.");
    }

    [Fact]
    public void Bookcase_CompartmentGivesItsHeight_TopMeasuresToTheCeiling()
    {
      // Arrange: The bookcase flush with the south wall of the 3 m storey.
      var editor = CreateEditor(3);
      var bookcase = editor.AddEntity(Grid(Bookcase, new Vector3(1.5f, 0.15f, 0f), new LilPoint(1, 0, 0), EnMount.Floor));

      // Act: Measure over both surfaces.
      var compartment = editor.FindSurfaceHeadroom(bookcase, 0);
      var top = editor.FindSurfaceHeadroom(bookcase, 1);

      // Assert: 0.4 m; from 1.325 m (1.2 + half the slab) to 2.875 m.
      Assert.True(MathF.Abs(compartment - (CompartmentTop - CompartmentBottom)) <= Tolerance, $"Compartment {compartment}.");
      Assert.True(MathF.Abs(top - 1.55f) <= Tolerance, $"Top {top}.");
    }

    [Fact]
    public void NightstandOnTheCeiling_MeasuresDownToTheFloor()
    {
      // Arrange: A nightstand fixed upside down to the ceiling of the 3 m storey: its top drawn at 2.375 m, facing down.
      var editor = CreateEditor(3);
      var nightstand = editor.AddEntity(Grid(Nightstand, new Vector3(0.5f, 1.5f, 3f), new LilPoint(0, 1, 2), EnMount.Ceiling,
        Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI)));

      // Act: Measure from its top.
      var headroom = editor.FindSurfaceHeadroom(nightstand, 0);

      // Assert: Down to the floor slab's top at 0.125 m.
      Assert.True(MathF.Abs(headroom - 2.25f) <= Tolerance, $"Headroom {headroom}.");
    }

    [Fact]
    public void TiltedSupport_HasNoHeadroom()
    {
      // Arrange: A nightstand tilted 0.3 rad about X, floating in the 3 m storey.
      var editor = CreateEditor(3);
      var nightstand = editor.AddEntity(Grid(Nightstand, new Vector3(0.5f, 1.5f, 0.5f), new LilPoint(0, 1, 0),
        rotation: Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.3f)));

      // Act/Assert: Nothing is planned on it.
      Assert.Equal(0f, editor.FindSurfaceHeadroom(nightstand, 0));
    }

    [Fact]
    public void LowerSlabOverPartOfTheTable_GivesTheSmallestColumn()
    {
      // Arrange: The 3 m storey's table, with an extra slab on plane Z = 2 over cell (1, 1) only.
      var editor = WithTable(3, out var table);
      editor.SetFace(Space, new LilFaceRef(new LilPoint(1, 1, 2), EnDimension.Z), new LilFace(Slab, 0, 0, 0));

      // Act: Measure over the table.
      var headroom = editor.FindSurfaceHeadroom(table, 0);

      // Assert: Up to 1.875 m from 0.875 m.
      Assert.True(MathF.Abs(headroom - 1f) <= Tolerance, $"Headroom {headroom}.");
    }

    [Fact]
    public void VoidAbove_CountsAsACeilingAtItsPlane()
    {
      // Arrange: A table within cell column (0, 1) of the 3 m storey, with no ceiling slab over that column.
      var editor = CreateEditor(3);
      var table = editor.AddEntity(Grid(Table, new Vector3(0.5f, 1.5f, 0f), new LilPoint(0, 1, 0), EnMount.Floor));
      editor.SetFace(Space, new LilFaceRef(new LilPoint(0, 1, 3), EnDimension.Z), default);

      // Act: Measure over the table.
      var headroom = editor.FindSurfaceHeadroom(table, 0);

      // Assert: Up to the unowned cell above, at plane 3.
      Assert.True(MathF.Abs(headroom - 2.125f) <= Tolerance, $"Headroom {headroom}.");
    }

    [Fact]
    public void BadSupportOrSurface_Throws()
    {
      // Arrange: The 3 m storey's table, plus a removed one.
      var editor = WithTable(3, out var table);
      var removed = editor.AddEntity(Grid(Table, new Vector3(1f, 2.5f, 0f), new LilPoint(1, 2, 0), EnMount.Floor));
      editor.RemoveEntity(removed);

      // Act/Assert: An unknown and a removed support, then a surface index past and before the list.
      Assert.Throws<ArgumentException>(() => editor.FindSurfaceHeadroom(99, 0));
      Assert.Throws<ArgumentException>(() => editor.FindSurfaceHeadroom(removed, 0));
      Assert.Throws<ArgumentOutOfRangeException>(() => editor.FindSurfaceHeadroom(table, 1));
      Assert.Throws<ArgumentOutOfRangeException>(() => editor.FindSurfaceHeadroom(table, -1));
    }
  }

  #endregion
}
