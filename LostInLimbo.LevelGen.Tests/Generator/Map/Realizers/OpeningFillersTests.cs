using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>Tests of <see cref="OpeningFillers"/>: wall fill where an opening's frame leaves its rect uncovered.</summary>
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

    /// <summary>The wall fill of an opening whose frame leaves a trim of its rect (its own trims by default), as boxes up to the plane.</summary>
    public IReadOnlyList<Strip> Fillers(int id, OpeningTrim? trim = null, bool isFrameless = false)
    {
      var rect = Opening(id).Rect;
      var by = trim ?? Trims(id);
      return FillersAround(id, new PlaneSpan(rect.MinU + by.MinU, rect.MaxU - by.MaxU, rect.MinV + by.MinV, rect.MaxV - by.MaxV), isFrameless);
    }

    /// <summary>The wall fill of an opening around an outline, as boxes up to the plane; its looks are the finishes.</summary>
    public IReadOnlyList<Strip> FillersAround(int id, PlaneSpan outline, bool isFrameless = false)
    {
      var rect = Opening(id).Rect;
      return OpeningFillers.For(Editor.Map, Editor.Map.Spaces[0], Opening(id), outline, isFrameless, (_, face, side) => face.GetFinish(side))
        .Select(fill => new Strip(World(rect.Axis, fill.Side == EnFaceSide.A ? rect.Plane - Depth : rect.Plane, fill.Span.MinU, fill.Span.MinV),
          World(rect.Axis, fill.Side == EnFaceSide.A ? rect.Plane : rect.Plane + Depth, fill.Span.MaxU, fill.Span.MaxV), fill.Look)).ToList();
    }

    /// <summary>The box an opening's piece fills: its rect less its trims, as deep as its own wall.</summary>
    public (Vector3 Min, Vector3 Max) PieceBox(int id, float depth)
    {
      var rect = Opening(id).Rect;
      var trim = Trims(id);
      return (World(rect.Axis, rect.Plane - depth, rect.MinU + trim.MinU, rect.MinV + trim.MinV),
        World(rect.Axis, rect.Plane + depth, rect.MaxU - trim.MaxU, rect.MaxV - trim.MaxV));
    }
  }

  /// <summary>A strip of wall fill as a box up to the wall's plane, with its finish.</summary>
  private readonly record struct Strip(Vector3 Min, Vector3 Max, int Finish);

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
  private static void AssertBoxes(IReadOnlyList<Strip> actual, params (Vector3 Min, Vector3 Max, ushort Finish)[] expected)
  {
    var text = string.Join("; ", actual.Select(f => $"{f.Min}–{f.Max} {f.Finish}"));
    Assert.True(actual.Count == expected.Length, $"Expected {expected.Length} fillers, got {actual.Count}: {text}.");
    for (var i = 0; i < expected.Length; i++)
    {
      Assert.True(Near(actual[i].Min, expected[i].Min) && Near(actual[i].Max, expected[i].Max),
        $"Filler {i} should be {expected[i].Min}–{expected[i].Max}; got {text}.");
      Assert.True(actual[i].Finish == expected[i].Finish, $"Filler {i} should have finish {expected[i].Finish}; got {text}.");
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
  public void For_CornerWallAndCeilingOnOppositeSides_FillsTheRingExactly()
  {
    // Arrange: The thick wall inside (side B) at the min-U end, a 0.6 m slab outside (side A) on plane Z = 2 above.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 4), scene.ThickWall);
    scene.Fill(new LilFaceRect(EnDimension.Z, 2, -3, -3, 8, 3), scene.Ceiling);
    var id = scene.Add(Window);

    // Act: The window's strip fillers.
    var fillers = scene.Fillers(id);

    // Assert: Outside, the ring goes on behind the slab, up to the rect's top; inside, the V strip starts beside the wall.
    const float top = 2 - CeilingSlab / 2;
    AssertBoxes(fillers,
      (new Vector3(0, -Depth, 1), new Vector3(Thick / 2, 0, 2), scene.Out),
      (new Vector3(Thick / 2, -Depth, top), new Vector3(1, 0, 2), scene.Out),
      (new Vector3(Thick / 2, 0, top), new Vector3(1, Depth, 2), scene.In));

    // Assert: No box overlaps the frame or another.
    var piece = scene.PieceBox(id, Depth);
    AssertDisjoint([("piece", piece.Min, piece.Max), .. fillers.Select((filler, index) => ($"filler {index}", filler.Min, filler.Max))]);
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void For_CeilingAboveTheOpening_FillsUpToTheRectsTopBehindIt(bool hasHatch)
  {
    // Arrange: A ceiling inside (side B) on the plane where the window ends, with or without an older hatch right above it.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.Z, 2, -3, 0, 8, 3), scene.Ceiling);
    if (hasHatch) scene.Add(new LilFaceRect(EnDimension.Z, 2, 0, 0, 1, 1), EnOpeningKind.Hatch);
    var id = scene.Add(Window);

    // Act: The wall fill of a frame that ends well below the ceiling.
    var fillers = scene.FillersAround(id, new PlaneSpan(0, 1, 1, 1.5f));

    // Assert: Both sides end like the wall beside the window does, so the wall is whole without the ceiling, too.
    AssertBoxes(fillers, (new Vector3(0, -Depth, 1.5f), new Vector3(1, 0, 2), scene.Out), (new Vector3(0, 0, 1.5f), new Vector3(1, Depth, 2), scene.In));
  }

  [Fact]
  public void For_HatchBesideAWall_StopsAtTheWallAtEveryEdge()
  {
    // Arrange: A floor on plane Z = 1 with a hatch at x 0..1, y 0..1, and walls standing on it along the edges y = 0 and y = 1.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.Z, 1, 0, 0, 1, 1), scene.Floor, scene.Out, scene.In);
    scene.Fill(new LilFaceRect(EnDimension.Y, 1, 0, 0, 1, 4), scene.ThinWall);
    var id = scene.Add(new LilFaceRect(EnDimension.Z, 1, 0, 0, 1, 1), EnOpeningKind.Hatch);

    // Act/Assert: The walls close the hatch's edges on both sides themselves.
    Assert.Empty(scene.FillersAround(id, new PlaneSpan(0, 1, Thin / 2, 1 - Thin / 2)));
  }

  [Fact]
  public void For_DoorwayWithoutALowerEdge_LeavesTheFloorsEdgeAlone()
  {
    // Arrange: A doorway (x 0..1, z 0..2) over a floor slab on plane Z = 0, inside (side B) only.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.Z, 0, -3, 0, 8, 3), scene.Floor);
    var id = scene.Add(new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 2), EnOpeningKind.Doorway);
    var trim = scene.Trims(id);

    // Act: Wall fill of a frame that reaches the floor plane, and of two that start on the floor, with and without a sill.
    var zeroed = scene.Fillers(id, trim with { MinV = 0 }, isFrameless: true);
    var frameless = scene.Fillers(id, trim, isFrameless: true);
    var framed = scene.Fillers(id, trim);

    // Assert: Down to the plane nothing is left. Otherwise the outside, which has no floor, is filled up to the inner floor's top.
    Assert.True(zeroed.Count == 0, "A doorway whose piece reaches its rect's bottom has no strip there.");
    AssertBoxes(frameless, (new Vector3(0, -Depth, 0), new Vector3(1, 0, FloorSlab / 2), scene.Out));
    AssertBoxes(framed, (new Vector3(0, -Depth, 0), new Vector3(1, 0, FloorSlab / 2), scene.Out));
  }

  [Fact]
  public void For_DoorStandingAboveItsFloor_FillsTheSideWithoutFloorUpToTheFloorsTopOnly()
  {
    // Arrange: A doorway 2 wide over a floor inside, thin at its second column; its frame starts 0.25 m up, above the floor's top.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.Z, 0, -3, 0, 8, 3), scene.Floor);
    var id = scene.Add(new LilFaceRect(EnDimension.Y, 0, 0, 0, 2, 2), EnOpeningKind.Doorway);
    var outline = new PlaneSpan(0, 2, 0.25f, 2);

    // Act: Wall fill without a sill, and with one.
    var frameless = scene.FillersAround(id, outline, isFrameless: true);
    var framed = scene.FillersAround(id, outline);

    // Assert: Without a sill, a gap stays under the door, where a threshold goes, and nothing is put on the floor's side.
    AssertBoxes(frameless, (new Vector3(0, -Depth, 0), new Vector3(2, 0, FloorSlab / 2), scene.Out));
    // Assert: With a sill, both sides are filled up to it.
    AssertBoxes(framed, (new Vector3(0, -Depth, 0), new Vector3(2, 0, 0.25f), scene.Out),
      (new Vector3(0, 0, FloorSlab / 2), new Vector3(2, Depth, 0.25f), scene.In));
  }

  [Fact]
  public void For_DoorWithFloorsOfTwoHeights_FillsOnlyColumnsWithoutFloor_UpToTheLowestTop()
  {
    // Arrange: A doorway 2 wide; inside a thick floor under column 0 and a thicker one under column 1; outside a floor under
    // column 1 only.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.Z, 0, 0, 0, 1, 3), scene.Floor);
    scene.Fill(new LilFaceRect(EnDimension.Z, 0, 1, 0, 1, 3), scene.Ceiling);
    scene.Fill(new LilFaceRect(EnDimension.Z, 0, 1, -3, 1, 3), scene.Floor);
    var id = scene.Add(new LilFaceRect(EnDimension.Y, 0, 0, 0, 2, 2), EnOpeningKind.Doorway);

    // Act: Wall fill of a frame without a sill, 0.35 m up.
    var fillers = scene.FillersAround(id, new PlaneSpan(0, 2, 0.35f, 2), isFrameless: true);

    // Assert: Only the outer column without a floor, up to the lowest floor's top, where the threshold starts.
    AssertBoxes(fillers, (new Vector3(0, -Depth, 0), new Vector3(1, 0, FloorSlab / 2), scene.Out));
  }

  [Fact]
  public void For_DoorBetweenTwoRoomsWithoutFloor_IsFilledBelowOnBothSides()
  {
    // Arrange: A doorway in a wall without any floor beside it.
    var scene = new Scene();
    var id = scene.Add(new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 2), EnOpeningKind.Doorway);

    // Act/Assert: The band below it is ordinary wall on both sides.
    AssertBoxes(scene.FillersAround(id, new PlaneSpan(0, 1, 0.25f, 2), isFrameless: true),
      (new Vector3(0, -Depth, 0), new Vector3(1, 0, 0.25f), scene.Out), (new Vector3(0, 0, 0), new Vector3(1, Depth, 0.25f), scene.In));
  }

  [Fact]
  public void For_SolidGroundBelow_CountsAsAFloorAtItsPlane()
  {
    // Arrange: A doorway with solid cells below it outside and a slab inside.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.Z, 0, -3, 0, 8, 3), scene.Floor);
    scene.Editor.FillCells(1, new LilBox(new LilPoint(0, -1, -1), new LilPoint(1, 1, 1)), LilCell.Solid(0));
    var id = scene.Add(new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 2), EnOpeningKind.Doorway);

    // Act/Assert: Both sides have a floor, so nothing is filled.
    Assert.Empty(scene.FillersAround(id, new PlaneSpan(0, 1, FloorSlab / 2, 2), isFrameless: true));
  }

  #endregion

  #region Around a frame

  [Fact]
  public void For_NarrowFrameInTheMiddle_FillsAroundItOnBothSides()
  {
    // Arrange: A 2×2 doorway whose frame is 1 wide and 1.9 high, in the middle on the lower edge.
    var scene = new Scene();
    var id = scene.Add(new LilFaceRect(EnDimension.Y, 0, 0, 0, 2, 2), EnOpeningKind.Doorway);

    // Act: Its wall fill.
    var fillers = scene.FillersAround(id, new PlaneSpan(0.5f, 1.5f, 0, 1.9f), isFrameless: true);

    // Assert: On each side a strip left and right of it, and the band above over the whole width.
    AssertBoxes(fillers,
      (new Vector3(0, -Depth, 0), new Vector3(0.5f, 0, 2), scene.Out), (new Vector3(1.5f, -Depth, 0), new Vector3(2, 0, 2), scene.Out),
      (new Vector3(0.5f, -Depth, 1.9f), new Vector3(1.5f, 0, 2), scene.Out),
      (new Vector3(0, 0, 0), new Vector3(0.5f, Depth, 2), scene.In), (new Vector3(1.5f, 0, 0), new Vector3(2, Depth, 2), scene.In),
      (new Vector3(0.5f, 0, 1.9f), new Vector3(1.5f, Depth, 2), scene.In));
  }

  [Theory]
  [InlineData(0.2f, 0f, 0f, 0f)]
  [InlineData(0f, 0.2f, 0f, 0f)]
  [InlineData(0f, 0f, 0.2f, 0f)]
  [InlineData(0f, 0f, 0f, 0.2f)]
  public void For_FrameLeavingOneEdgeOpen_FillsThatEdge_AlsoAtNegativeCoordinates(float minU, float maxU, float minV, float maxV)
  {
    // Arrange: A wall and a window in it at x −5..−4, z −4..−3, whose frame leaves 0.2 m open at one edge.
    var scene = new Scene(withWall: false);
    scene.Fill(new LilFaceRect(EnDimension.Y, 0, -6, -6, 4, 4), scene.ThinWall, scene.Out, scene.In);
    var id = scene.Add(new LilFaceRect(EnDimension.Y, 0, -5, -4, 1, 1));

    // Act: Its wall fill.
    var fillers = scene.FillersAround(id, new PlaneSpan(-5 + minU, -4 - maxU, -4 + minV, -3 - maxV));

    // Assert: One strip along that edge on each side of the wall.
    var (min, max) = (new Vector3(maxU > 0 ? -4 - maxU : -5, 0, maxV > 0 ? -3 - maxV : -4), new Vector3(minU > 0 ? -5 + minU : -4, 0, minV > 0 ? -4 + minV : -3));
    AssertBoxes(fillers, (min with { Y = -Depth }, max, scene.Out), (min, max with { Y = Depth }, scene.In));
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void For_FrameNarrowerThanAThickWallBesideItLeaves_FillsUpToThatWall(bool atMaxU)
  {
    // Arrange: A 0.5 m wall inside at one end of the window, and a frame 0.5 m away from that end.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, atMaxU ? 1 : 0, 0, 0, 3, 4), scene.ThickWall);
    var id = scene.Add(Window);

    // Act: Its wall fill.
    var fillers = scene.FillersAround(id, atMaxU ? new PlaneSpan(0f, 0.5f, 1f, 2f) : new PlaneSpan(0.5f, 1f, 1f, 2f));

    // Assert: Outside all that is open, inside only what the thick wall doesn't cover.
    var (outside, inside) = atMaxU ? ((0.5f, 1f), (0.5f, 0.75f)) : ((0f, 0.5f), (0.25f, 0.5f));
    AssertBoxes(fillers,
      (new Vector3(outside.Item1, -Depth, 1), new Vector3(outside.Item2, 0, 2), scene.Out),
      (new Vector3(inside.Item1, 0, 1), new Vector3(inside.Item2, Depth, 2), scene.In));
  }

  [Fact]
  public void For_FrameReachingBeyondTheRect_GivesNothing()
  {
    // Arrange: The window with an outline larger than its rect, as an asset not chosen for it may have.
    var scene = new Scene();
    var id = scene.Add(Window);

    // Act/Assert: Nothing is left open.
    Assert.Empty(scene.FillersAround(id, new PlaneSpan(-0.2f, 1.2f, 0.9f, 2.1f)));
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
  public void For_PerpendicularHoleWithAnAsset_CoversLikeAnyOpening()
  {
    // Arrange: The thick wall inside at the min-U end, with a framed hole through it beside the window.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 4), scene.ThickWall);
    scene.Editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 0, 0, 1, 1, 1), Kind = EnOpeningKind.Hole, Asset = "frame" });
    var id = scene.Add(Window);

    // Act/Assert: Its frame is drawn, so it trims the window and only the outer strip stays open.
    Assert.Equal(new OpeningTrim(Thick / 2, 0, 0, 0), scene.Trims(id));
    AssertBoxes(scene.Fillers(id), (new Vector3(0, -Depth, 1), new Vector3(Thick / 2, 0, 2), scene.Out));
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

  #endregion
}
