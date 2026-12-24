using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>Tests of <see cref="OpeningFillers"/>: boxes closing the strips a trimmed opening piece leaves uncovered.</summary>
public sealed class OpeningFillersTests
{
  #region Helpers

  /// <summary>Tolerance of position comparisons, meters.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Thicknesses of the test boundary types, meters.</summary>
  private const float Thin = 0.15f, Thick = 0.5f, FloorSlab = 0.4f, CeilingSlab = 0.6f;

  /// <summary>Half the opening's own wall, meters: the depth of a strip on each side.</summary>
  private const float Depth = Thin / 2;

  /// <summary>
  /// A map with one space owning cells −8..7 on every axis, boundary types of each test thickness, two finishes, and
  /// a thin wall on plane Y = 0 (x −3..5, z 0..4) whose side A is <see cref="Out"/> and side B <see cref="In"/>.
  /// </summary>
  private sealed class Scene
  {
    /// <summary>The editor.</summary>
    public LevelMapEditor Editor { get; } = new(new LilMap(), 1);

    /// <summary>Wall type <see cref="Thin"/> thick.</summary>
    public ushort ThinWall { get; }

    /// <summary>Wall type <see cref="Thick"/> thick.</summary>
    public ushort ThickWall { get; }

    /// <summary>Slab type <see cref="FloorSlab"/> thick.</summary>
    public ushort Floor { get; }

    /// <summary>Slab type <see cref="CeilingSlab"/> thick.</summary>
    public ushort Ceiling { get; }

    /// <summary>Finish of the wall's side A (y below 0).</summary>
    public ushort Out { get; }

    /// <summary>Finish of the wall's side B (y above 0).</summary>
    public ushort In { get; }

    /// <summary>Create the scene.</summary>
    /// <param name="withWall">Whether to add the thin wall on plane Y = 0.</param>
    public Scene(bool withWall = true)
    {
      var space = Editor.AddSpace();
      var area = Editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["s.room"] });
      Editor.FillOwners(space, new LilBox(new LilPoint(-8, -8, -8), new LilPoint(16, 16, 16)), area);
      ThinWall = Type("wall.thin", EnBoundaryKind.Wall, Thin);
      ThickWall = Type("wall.thick", EnBoundaryKind.Wall, Thick);
      Floor = Type("slab.floor", EnBoundaryKind.Slab, FloorSlab);
      Ceiling = Type("slab.ceiling", EnBoundaryKind.Slab, CeilingSlab);
      Out = Editor.AddFinish("out");
      In = Editor.AddFinish("in");
      if (withWall) Fill(new LilFaceRect(EnDimension.Y, 0, -3, 0, 8, 4), ThinWall, Out, In);
    }

    /// <summary>Add a boundary type.</summary>
    private ushort Type(string key, EnBoundaryKind kind, float thickness) => Editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = key, Kind = kind, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, Thickness = thickness,
    });

    /// <summary>Fill a rect of faces with a boundary type and finishes.</summary>
    public void Fill(LilFaceRect rect, ushort type, ushort finishA = 0, ushort finishB = 0) =>
      Editor.FillFaces(1, rect, new LilFace(type, finishA, finishB, 0));

    /// <summary>Add an opening.</summary>
    public int Add(LilFaceRect rect, EnOpeningKind kind = EnOpeningKind.Window) =>
      Editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = rect, Kind = kind });

    /// <summary>An opening by id.</summary>
    public LilOpening Opening(int id) => Editor.Map.Openings[id - 1];

    /// <summary>The trims of an opening.</summary>
    public OpeningTrim Trims(int id) => OpeningTrims.Of(Editor.Map, Editor.Map.Spaces[0], Opening(id).Rect);

    /// <summary>The strip fillers of an opening with a trim (its own trims by default).</summary>
    public IReadOnlyList<NotchFiller> Fillers(int id, OpeningTrim? trim = null) =>
      OpeningFillers.For(Editor.Map, Editor.Map.Spaces[0], Opening(id), trim ?? Trims(id));

    /// <summary>The box an opening's piece fills: its rect less its trims, as deep as its own wall.</summary>
    public (Vector3 Min, Vector3 Max) PieceBox(int id, float depth)
    {
      var rect = Opening(id).Rect;
      var trim = Trims(id);
      return (World(rect.Axis, rect.Plane - depth, rect.MinU + trim.MinU, rect.MinV + trim.MinV),
        World(rect.Axis, rect.Plane + depth, rect.MaxU - trim.MaxU, rect.MaxV - trim.MaxV));
    }
  }

  /// <summary>The window of most tests: on plane Y = 0, x 0..1, z 1..2.</summary>
  private static readonly LilFaceRect Window = new(EnDimension.Y, 0, 0, 1, 1, 1);

  /// <summary>A point from a coordinate along a normal and in-plane U, V.</summary>
  private static Vector3 World(EnDimension normal, float n, float u, float v) => normal switch
  {
    EnDimension.X => new Vector3(n, u, v),
    EnDimension.Y => new Vector3(u, n, v),
    _ => new Vector3(u, v, n),
  };

  /// <summary>Whether two points are equal within <see cref="Tolerance"/>.</summary>
  private static bool Near(Vector3 a, Vector3 b) =>
    MathF.Abs(a.X - b.X) <= Tolerance && MathF.Abs(a.Y - b.Y) <= Tolerance && MathF.Abs(a.Z - b.Z) <= Tolerance;

  /// <summary>Assert a filler list, in order, by box and finish.</summary>
  private static void AssertBoxes(IReadOnlyList<NotchFiller> actual, params (Vector3 Min, Vector3 Max, ushort Finish)[] expected)
  {
    var text = string.Join("; ", actual.Select(f => $"{f.Min}–{f.Max} {f.Finishes}"));
    Assert.True(actual.Count == expected.Length, $"Expected {expected.Length} fillers, got {actual.Count}: {text}.");
    for (var i = 0; i < expected.Length; i++)
    {
      Assert.True(Near(actual[i].Min, expected[i].Min) && Near(actual[i].Max, expected[i].Max),
        $"Filler {i} should be {expected[i].Min}–{expected[i].Max}; got {text}.");
      Assert.True(actual[i].Finishes == LilPieceFinishes.All(expected[i].Finish), $"Filler {i} should have finish {expected[i].Finish}; got {text}.");
    }
  }

  /// <summary>Whether two boxes overlap by more than <see cref="Tolerance"/> on every axis.</summary>
  private static bool Overlap((Vector3 Min, Vector3 Max) a, (Vector3 Min, Vector3 Max) b) =>
    a.Min.X < b.Max.X - Tolerance && b.Min.X < a.Max.X - Tolerance
    && a.Min.Y < b.Max.Y - Tolerance && b.Min.Y < a.Max.Y - Tolerance
    && a.Min.Z < b.Max.Z - Tolerance && b.Min.Z < a.Max.Z - Tolerance;

  /// <summary>Assert no two boxes of a list overlap.</summary>
  private static void AssertDisjoint(IReadOnlyList<(string Name, Vector3 Min, Vector3 Max)> boxes)
  {
    for (var i = 0; i < boxes.Count; i++)
    for (var j = i + 1; j < boxes.Count; j++)
      Assert.False(Overlap((boxes[i].Min, boxes[i].Max), (boxes[j].Min, boxes[j].Max)),
        $"{boxes[i].Name} {boxes[i].Min}–{boxes[i].Max} overlaps {boxes[j].Name} {boxes[j].Min}–{boxes[j].Max}.");
  }

  #endregion

  #region Walls at U ends

  [Fact]
  public void For_UntrimmedWindow_GivesNothing()
  {
    // Arrange: The window in a plain wall, no perpendicular boundary.
    var scene = new Scene();
    var id = scene.Add(Window);

    // Act/Assert: Nothing is uncovered.
    Assert.True(scene.Fillers(id).Count == 0, "An untrimmed window has no strip fillers.");
  }

  [Fact]
  public void For_LCornerWithAThickWallInsideOnly_FillsTheOutsideStrip()
  {
    // Arrange: A 0.5 m wall on plane X = 0 in the side-B layer only (y 0..3), all rows; the window at its foot.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 4), scene.ThickWall);
    var id = scene.Add(Window);

    // Act/Assert: Outside, the strip the trim leaves (0.25 wide, half the thin wall deep, window high) gets the outer finish.
    AssertBoxes(scene.Fillers(id), (new Vector3(0, -Depth, 1), new Vector3(Thick / 2, 0, 2), scene.Out));
  }

  [Fact]
  public void For_ThickWallOnBothSides_GivesNothing()
  {
    // Arrange: The 0.5 m wall crosses the window's plane (y −3..3).
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, -3, 0, 6, 4), scene.ThickWall);
    var id = scene.Add(Window);

    // Act/Assert: Both strips lie inside the wall.
    Assert.True(scene.Fillers(id).Count == 0, "A wall through the plane covers both strips.");
  }

  [Fact]
  public void For_ThinWallOutsideAndThickInside_FillsOnlyBeyondTheThinOne()
  {
    // Arrange: On plane X = 0, a thin wall on side A (y −3..0) and a thick one on side B (y 0..3).
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, -3, 0, 3, 4), scene.ThinWall);
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 4), scene.ThickWall);
    var id = scene.Add(Window);

    // Act/Assert: Outside, U from half the thin wall to half the thick one.
    AssertBoxes(scene.Fillers(id), (new Vector3(Thin / 2, -Depth, 1), new Vector3(Thick / 2, 0, 2), scene.Out));
  }

  [Fact]
  public void For_ThickWallOverOneOfTwoRowsInside_FillsTheOtherRowInsideAndBothOutside()
  {
    // Arrange: A two-row window (z 1..3); the thick wall on side B covers row 1 only.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 1, 3, 1), scene.ThickWall);
    var id = scene.Add(new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 2));

    // Act/Assert: Side A: both rows in one box; side B: row 2 only.
    AssertBoxes(scene.Fillers(id),
      (new Vector3(0, -Depth, 1), new Vector3(Thick / 2, 0, 3), scene.Out),
      (new Vector3(0, 0, 2), new Vector3(Thick / 2, Depth, 3), scene.In));
  }

  [Fact]
  public void For_FinishChangingBetweenRows_SplitsTheStripAtTheGridLine()
  {
    // Arrange: A two-row window (z 1..3) by the thick wall inside; outside, the wall's upper row (z 2) is painted "in".
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.Y, 0, 0, 2, 1, 1), scene.ThinWall, scene.In, scene.In);
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 4), scene.ThickWall);
    var id = scene.Add(new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 2));

    // Act/Assert: One box per finish, split at z = 2.
    AssertBoxes(scene.Fillers(id),
      (new Vector3(0, -Depth, 1), new Vector3(Thick / 2, 0, 2), scene.Out),
      (new Vector3(0, -Depth, 2), new Vector3(Thick / 2, 0, 3), scene.In));
  }

  [Fact]
  public void For_OpeningOnPlaneX_MapsUToYAndTheDepthToX()
  {
    // Arrange: A thin wall on plane X = 0 (y −3..5, z 0..4; out = side A) with a window at y 0..1, z 1..2, and a thick
    // wall on plane Y = 0 in the side-B layer only (x 0..3).
    var scene = new Scene(withWall: false);
    scene.Fill(new LilFaceRect(EnDimension.X, 0, -3, 0, 8, 4), scene.ThinWall, scene.Out, scene.In);
    scene.Fill(new LilFaceRect(EnDimension.Y, 0, 0, 0, 3, 4), scene.ThickWall);
    var id = scene.Add(new LilFaceRect(EnDimension.X, 0, 0, 1, 1, 1));

    // Act/Assert: The strip runs along Y from 0 to 0.25, on the x < 0 side.
    AssertBoxes(scene.Fillers(id), (new Vector3(-Depth, 0, 1), new Vector3(0, Thick / 2, 2), scene.Out));
  }

  #endregion

  #region Slabs at V ends

  [Fact]
  public void For_FloorSlabInsideOnly_FillsTheOutsideStripUnderTheWindow()
  {
    // Arrange: A 0.4 m slab on plane Z = 1 under the window, in the side-B layer only (y 0..3).
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.Z, 1, -3, 0, 8, 3), scene.Floor);
    var id = scene.Add(Window);

    // Act/Assert: Outside, a strip the window's width, from its sill up by half the slab.
    AssertBoxes(scene.Fillers(id), (new Vector3(0, -Depth, 1), new Vector3(1, 0, 1 + FloorSlab / 2), scene.Out));
  }

  [Fact]
  public void For_CornerWallAndCeilingOnOppositeSides_FillsTheRingExactlyAndOverlapsNothing()
  {
    // Arrange: The thick wall inside (side B) at the min-U end, a 0.6 m slab outside (side A) on plane Z = 2 above.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 4), scene.ThickWall);
    scene.Fill(new LilFaceRect(EnDimension.Z, 2, -3, -3, 8, 3), scene.Ceiling);
    var id = scene.Add(Window);

    // Act: The window's strip fillers.
    var fillers = scene.Fillers(id);

    // Assert: Outside, the U strip stops under the slab; inside, the V strip starts beside the wall.
    const float top = 2 - CeilingSlab / 2;
    AssertBoxes(fillers,
      (new Vector3(0, -Depth, 1), new Vector3(Thick / 2, 0, top), scene.Out),
      (new Vector3(Thick / 2, 0, top), new Vector3(1, Depth, 2), scene.In));

    // Assert: Neither box overlaps the piece.
    var piece = scene.PieceBox(id, Depth);
    AssertDisjoint([("piece", piece.Min, piece.Max), ("filler 0", fillers[0].Min, fillers[0].Max), ("filler 1", fillers[1].Min, fillers[1].Max)]);
  }

  [Fact]
  public void For_DoorwayWithItsBottomTrimZeroed_LeavesTheThresholdAlone()
  {
    // Arrange: A doorway (x 0..1, z 0..2) over a floor slab on plane Z = 0, inside (side B) only.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.Z, 0, -3, 0, 8, 3), scene.Floor);
    var id = scene.Add(new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 2), EnOpeningKind.Doorway);
    var trim = scene.Trims(id);

    // Act: Strip fillers with the bottom trim zeroed, and with the raw trim.
    var zeroed = scene.Fillers(id, trim with { MinV = 0 });
    var raw = scene.Fillers(id, trim);

    // Assert: With the piece reaching down to the floor plane, nothing is left; the raw trim would leave a strip.
    Assert.True(zeroed.Count == 0, "A doorway whose piece reaches its rect's bottom has no strip there.");
    Assert.True(raw.Count == 1, $"The raw trim leaves the outside strip under the doorway; got {raw.Count} fillers.");
  }

  #endregion

  #region Openings meeting

  [Fact]
  public void For_TwoWindowsInACorner_LowerIdFillsTheInsideSquareAndNothingOverlaps()
  {
    // Arrange: Thin walls on plane Y = 0 (x 0..5) and plane X = 0 (y 0..5), meeting in an L at the origin; window 1 on
    // the first at x 0..1, window 2 on the second at y 0..1, both at z 1..2.
    var scene = new Scene(withWall: false);
    scene.Fill(new LilFaceRect(EnDimension.Y, 0, 0, 0, 5, 4), scene.ThinWall, scene.Out, scene.In);
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 5, 4), scene.ThinWall, scene.Out, scene.In);
    var first = scene.Add(Window);
    var second = scene.Add(new LilFaceRect(EnDimension.X, 0, 0, 1, 1, 1));

    // Act: The strip fillers of both windows.
    var fillersFirst = scene.Fillers(first);
    var fillersSecond = scene.Fillers(second);

    // Assert: Window 1 fills its outer strip and the inside square; window 2 only its outer strip.
    AssertBoxes(fillersFirst,
      (new Vector3(0, -Depth, 1), new Vector3(Depth, 0, 2), scene.Out),
      (new Vector3(0, 0, 1), new Vector3(Depth, Depth, 2), scene.In));
    AssertBoxes(fillersSecond, (new Vector3(-Depth, 0, 1), new Vector3(0, Depth, 2), scene.Out));

    // Assert: Pieces, strip fillers and the corner edge's notch fillers never overlap.
    var boxes = new List<(string, Vector3, Vector3)>();
    foreach (var id in new[] { first, second })
    {
      var piece = scene.PieceBox(id, Depth);
      boxes.Add(($"piece {id}", piece.Min, piece.Max));
    }
    boxes.AddRange(fillersFirst.Select((f, i) => ($"strip 1.{i}", f.Min, f.Max)));
    boxes.AddRange(fillersSecond.Select((f, i) => ($"strip 2.{i}", f.Min, f.Max)));
    var notches = NotchFillers.ForEdge(scene.Editor.Map, scene.Editor.Map.Spaces[0], new LilPoint(0, 0, 1), EnDimension.Z);
    boxes.AddRange(notches.Select((f, i) => ($"notch {i}", f.Min, f.Max)));
    AssertDisjoint(boxes);
  }

  [Fact]
  public void For_PerpendicularHole_NeitherTrimsNorFills()
  {
    // Arrange: The thick wall inside at the min-U end, with a hole cut through it beside the window.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 4), scene.ThickWall);
    scene.Add(new LilFaceRect(EnDimension.X, 0, 0, 1, 1, 1), EnOpeningKind.Hole);
    var id = scene.Add(Window);

    // Act/Assert: A hole draws nothing, so it neither cuts the window nor covers a strip.
    var trim = scene.Trims(id);
    Assert.True(trim == default, $"A hole doesn't trim; got {trim}.");
    Assert.True(scene.Fillers(id, new OpeningTrim(Thick / 2, 0, 0, 0)).Count == 2,
      "With a forced trim, both strips are open, since the hole covers neither.");
  }

  [Fact]
  public void For_Hole_GivesNothing()
  {
    // Arrange: A hole where the window would be, the thick wall inside at its min-U end.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 4), scene.ThickWall);
    var id = scene.Add(Window, EnOpeningKind.Hole);

    // Act/Assert: A hole has no piece, so no strips.
    Assert.True(scene.Fillers(id, new OpeningTrim(Thick / 2, 0, 0, 0)).Count == 0, "A hole has no strip fillers.");
  }

  #endregion

  #region Contract

  [Fact]
  public void For_SameMapTwice_GivesEqualLists()
  {
    // Arrange: The corner-and-ceiling scene.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 4), scene.ThickWall);
    scene.Fill(new LilFaceRect(EnDimension.Z, 2, -3, -3, 8, 3), scene.Ceiling);
    var id = scene.Add(Window);

    // Act/Assert: Deterministic.
    Assert.True(scene.Fillers(id).SequenceEqual(scene.Fillers(id)), "Two calls should give equal lists.");
  }

  [Fact]
  public void For_Fillers_DependOnTheTrimsCells()
  {
    // Arrange: The L corner.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 4), scene.ThickWall);
    var id = scene.Add(Window);

    // Act/Assert: Every box carries the cells the trims read.
    var cells = OpeningTrims.DependencyCells(Window);
    Assert.All(scene.Fillers(id), filler => Assert.True(filler.Cells == cells, $"Cells {filler.Cells}, expected {cells}."));
  }

  #endregion
}
