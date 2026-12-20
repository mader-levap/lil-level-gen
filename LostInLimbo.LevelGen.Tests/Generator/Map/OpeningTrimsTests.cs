using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>Tests of <see cref="OpeningTrims"/>: how far perpendicular boundaries cut an opening's rect back.</summary>
public sealed class OpeningTrimsTests
{
  #region Helpers

  /// <summary>Tolerance of trim comparisons, metres.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Thicknesses of the test boundary types, metres.</summary>
  private const float Thin = 0.15f, Thick = 0.5f, FloorSlab = 0.4f, CeilingSlab = 0.6f;

  /// <summary>A map with one space owning cells −8..7 on every axis, boundary types of each test thickness, and an editor.</summary>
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

    /// <summary>Create the scene.</summary>
    public Scene()
    {
      var space = Editor.AddSpace();
      var area = Editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["s.room"] });
      Editor.FillOwners(space, new LilBox(new LilPoint(-8, -8, -8), new LilPoint(16, 16, 16)), area);
      ThinWall = Type("wall.thin", EnBoundaryKind.Wall, Thin);
      ThickWall = Type("wall.thick", EnBoundaryKind.Wall, Thick);
      Floor = Type("slab.floor", EnBoundaryKind.Slab, FloorSlab);
      Ceiling = Type("slab.ceiling", EnBoundaryKind.Slab, CeilingSlab);
    }

    /// <summary>Add a boundary type.</summary>
    private ushort Type(string key, EnBoundaryKind kind, float thickness) => Editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = key, Kind = kind, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, Thickness = thickness,
    });

    /// <summary>Fill a rect of faces with a boundary type.</summary>
    public void Fill(LilFaceRect rect, ushort type) => Editor.FillFaces(1, rect, new LilFace(type, 0, 0, 0));

    /// <summary>The trims of a rect.</summary>
    public OpeningTrim Trims(LilFaceRect rect) => OpeningTrims.Of(Editor.Map, Editor.Map.Spaces[0], rect);
  }

  /// <summary>Whether two trims are equal within <see cref="Tolerance"/>.</summary>
  private static bool Near(OpeningTrim actual, OpeningTrim expected) =>
    MathF.Abs(actual.MinU - expected.MinU) <= Tolerance && MathF.Abs(actual.MaxU - expected.MaxU) <= Tolerance
    && MathF.Abs(actual.MinV - expected.MinV) <= Tolerance && MathF.Abs(actual.MaxV - expected.MaxV) <= Tolerance;

  /// <summary>The opening rect of most tests: on plane Y = 0, x 0..1, z 0..2 (one column, two rows).</summary>
  private static readonly LilFaceRect Opening = new(EnDimension.Y, 0, 0, 0, 1, 2);

  #endregion

  #region Walls at U ends

  [Fact]
  public void Of_WithoutPerpendicularBoundaries_IsZero()
  {
    // Arrange: The opening's own wall only, on plane Y = 0, wider than the opening.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.Y, 0, -2, 0, 5, 2), scene.ThickWall);

    // Act/Assert: Faces on the opening's own plane don't trim it.
    var trims = scene.Trims(Opening);
    Assert.True(Near(trims, default), $"Trims {trims}.");
  }

  [Fact]
  public void Of_LCornerWithAThickWallOnTheInsideOnly_TrimsTheMinUEndByHalfIt()
  {
    // Arrange: A 0.5 m wall on plane X = 0, in the side-B layer only (y 0..3), rows 0–1.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 2), scene.ThickWall);

    // Act/Assert: Min U is cut by 0.25 m, nothing else.
    var trims = scene.Trims(Opening);
    Assert.True(Near(trims, new OpeningTrim(Thick / 2, 0, 0, 0)), $"Trims {trims}.");
  }

  [Fact]
  public void Of_WallAtTheMaxUEndOnSideA_TrimsTheMaxUEnd()
  {
    // Arrange: A thin wall on plane X = 1, in the side-A layer only (y −3..−1), rows 0–1.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 1, -3, 0, 3, 2), scene.ThinWall);

    // Act/Assert: Max U is cut by half the thin wall.
    var trims = scene.Trims(Opening);
    Assert.True(Near(trims, new OpeningTrim(0, Thin / 2, 0, 0)), $"Trims {trims}.");
  }

  [Fact]
  public void Of_TJunctionOfTwoThicknesses_TakesTheThicker()
  {
    // Arrange: On plane X = 0, a thin wall on side A (y = −1) and a thick one on side B (y = 0).
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, -1, 0, 1, 2), scene.ThinWall);
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 2), scene.ThickWall);

    // Act/Assert: The thicker one decides.
    var trims = scene.Trims(Opening);
    Assert.True(Near(trims, new OpeningTrim(Thick / 2, 0, 0, 0)), $"Trims {trims}.");
  }

  [Fact]
  public void Of_WallOverOneOfTwoRows_StillTrimsTheWholeEnd()
  {
    // Arrange: A thick wall on plane X = 0 at row 1 only.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 1, 1, 1), scene.ThickWall);

    // Act/Assert: The end is cut as if the wall covered it all.
    var trims = scene.Trims(Opening);
    Assert.True(Near(trims, new OpeningTrim(Thick / 2, 0, 0, 0)), $"Trims {trims}.");
  }

  [Fact]
  public void Of_WallOnlyBeyondTheRectsRows_DoesNotTrim()
  {
    // Arrange: A thick wall on plane X = 0 at row 2, above the rect.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 2, 1, 1), scene.ThickWall);

    // Act/Assert: Nothing is cut.
    var trims = scene.Trims(Opening);
    Assert.True(Near(trims, default), $"Trims {trims}.");
  }

  [Fact]
  public void Of_PerpendicularOpeningFace_CountsByItsBoundaryType()
  {
    // Arrange: A thick wall on plane X = 0 (y 0..1, rows 0–1) with a window cut into it.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 2), scene.ThickWall);
    scene.Editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 2), Kind = EnOpeningKind.Window });

    // Act/Assert: The window's frame is as deep as its wall, so it cuts the same.
    var trims = scene.Trims(Opening);
    Assert.True(Near(trims, new OpeningTrim(Thick / 2, 0, 0, 0)), $"Trims {trims}.");
  }

  [Fact]
  public void Of_PerpendicularHole_DoesNotTrim()
  {
    // Arrange: A thick wall on plane X = 0 (y 0..1, rows 0–1) with a hole cut into it.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 2), scene.ThickWall);
    scene.Editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 2), Kind = EnOpeningKind.Hole });

    // Act/Assert: A hole draws nothing there, so it cuts nothing.
    var trims = scene.Trims(Opening);
    Assert.True(Near(trims, default), $"Trims {trims}.");
  }

  #endregion

  #region Slabs at V ends

  [Fact]
  public void Of_FloorAndCeilingSlabs_TrimTheVEnds()
  {
    // Arrange: A 0.4 m floor at Z = 0 on side B (y 0..2) and a 0.6 m ceiling at Z = 2 on side A (y −1).
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.Z, 0, 0, 0, 1, 2), scene.Floor);
    scene.Fill(new LilFaceRect(EnDimension.Z, 2, 0, -1, 1, 1), scene.Ceiling);

    // Act/Assert: Min V by 0.2 m, max V by 0.3 m.
    var trims = scene.Trims(Opening);
    Assert.True(Near(trims, new OpeningTrim(0, 0, FloorSlab / 2, CeilingSlab / 2)), $"Trims {trims}.");
  }

  [Fact]
  public void Of_SlabBesideTheRectsColumns_DoesNotTrim()
  {
    // Arrange: A floor at Z = 0 only at x = 1, beside the rect's column.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.Z, 0, 1, 0, 1, 1), scene.Floor);

    // Act/Assert: Nothing is cut.
    var trims = scene.Trims(Opening);
    Assert.True(Near(trims, default), $"Trims {trims}.");
  }

  #endregion

  #region Axes and dependencies

  [Fact]
  public void Of_OpeningOnPlaneX_ReadsYPlanesForUAndZPlanesForV()
  {
    // Arrange: An opening on plane X = 3, y 2..4, z 1..2; a thick wall on plane Y = 4 (side A, x = 2) and a floor at
    // Z = 1 (side B, x = 3, y = 3).
    var scene = new Scene();
    var rect = new LilFaceRect(EnDimension.X, 3, 2, 1, 2, 1);
    scene.Fill(new LilFaceRect(EnDimension.Y, 4, 2, 1, 1, 1), scene.ThickWall);
    scene.Fill(new LilFaceRect(EnDimension.Z, 1, 3, 3, 1, 1), scene.Floor);

    // Act/Assert: Max U by the wall, min V by the floor.
    var trims = scene.Trims(rect);
    Assert.True(Near(trims, new OpeningTrim(0, Thick / 2, FloorSlab / 2, 0)), $"Trims {trims}.");
  }

  [Fact]
  public void Of_OpeningOnPlaneZ_ReadsXPlanesForUAndYPlanesForV()
  {
    // Arrange: A hatch on plane Z = 2, x 0..1, y 0..1; a thin wall on plane X = 0 below it (z = 1) and a thick wall on
    // plane Y = 1 above it (z = 2).
    var scene = new Scene();
    var rect = new LilFaceRect(EnDimension.Z, 2, 0, 0, 1, 1);
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 1, 1, 1), scene.ThinWall);
    scene.Fill(new LilFaceRect(EnDimension.Y, 1, 0, 2, 1, 1), scene.ThickWall);

    // Act/Assert: Min U by the thin wall, max V by the thick one.
    var trims = scene.Trims(rect);
    Assert.True(Near(trims, new OpeningTrim(Thin / 2, 0, 0, Thick / 2)), $"Trims {trims}.");
  }

  [Fact]
  public void DependencyCells_HoldTheRectsCellsAndTheOwnersOfEveryEdgeFace()
  {
    // Arrange: A rect on plane Y = 0, x 0..2, z 1..2.
    var rect = new LilFaceRect(EnDimension.Y, 0, 0, 1, 2, 1);

    // Act: Its dependency box.
    var box = OpeningTrims.DependencyCells(rect);

    // Assert: Cells x 0..2, y −1..0, z 1..2 (inclusive).
    Assert.True(box == new LilBox(new LilPoint(0, -1, 1), new LilPoint(3, 2, 2)), $"Box {box}.");
    Assert.True(box.Contains(rect.GetCells(EnFaceSide.B)) && box.Contains(rect.GetCells(EnFaceSide.A)), "The rect's own cells are missing.");
  }

  #endregion
}
