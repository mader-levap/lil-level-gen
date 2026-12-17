using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>Tests of <see cref="NotchFillers"/>: filler boxes at grid edges and vertices, and their finishes.</summary>
public sealed class NotchFillersTests
{
  #region Helpers

  /// <summary>Tolerance of coordinate comparisons, metres.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>Thicknesses of the test boundary types: the thin wall (on X), the thick wall (on Y), the slab.</summary>
  private const float WallX = 0.2f, WallY = 0.3f, Slab = 0.4f;

  /// <summary>A map with one space owning cells −8..7 on every axis, and an editor over it.</summary>
  private sealed class Scene
  {
    /// <summary>The editor.</summary>
    public LevelMapEditor Editor { get; } = new(new LilMap(), 1);

    /// <summary>Boundary types: walls of thickness <see cref="WallX"/> and <see cref="WallY"/>, a slab of <see cref="Slab"/>.</summary>
    public ushort ThinWall { get; }

    /// <summary>The thick wall type.</summary>
    public ushort ThickWall { get; }

    /// <summary>The slab type.</summary>
    public ushort SlabType { get; }

    /// <summary>Finishes: outside and inside of each wall, slab top and bottom.</summary>
    public ushort OutX { get; }

    /// <summary>Inside finish of the X wall.</summary>
    public ushort InX { get; }

    /// <summary>Outside finish of the Y wall.</summary>
    public ushort OutY { get; }

    /// <summary>Inside finish of the Y wall.</summary>
    public ushort InY { get; }

    /// <summary>Top finish of slabs.</summary>
    public ushort Top { get; }

    /// <summary>Bottom finish of slabs.</summary>
    public ushort Bottom { get; }

    /// <summary>The space.</summary>
    public LilSpace Space => Editor.Map.Spaces[0];

    /// <summary>Create the scene.</summary>
    public Scene()
    {
      var space = Editor.AddSpace();
      var area = Editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["room"] });
      Editor.FillOwners(space, new LilBox(new LilPoint(-8, -8, -8), new LilPoint(16, 16, 16)), area);
      ThinWall = Type("wall.thin", EnBoundaryKind.Wall, WallX);
      ThickWall = Type("wall.thick", EnBoundaryKind.Wall, WallY);
      SlabType = Type("slab", EnBoundaryKind.Slab, Slab);
      (OutX, InX, OutY, InY, Top, Bottom) =
        (Editor.AddFinish("out.x"), Editor.AddFinish("in.x"), Editor.AddFinish("out.y"), Editor.AddFinish("in.y"), Editor.AddFinish("top"), Editor.AddFinish("bottom"));
    }

    /// <summary>Add a boundary type.</summary>
    private ushort Type(string key, EnBoundaryKind kind, float thickness) => Editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = key, Kind = kind, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, Thickness = thickness,
    });

    /// <summary>Fill a rect of faces with a boundary type and finishes.</summary>
    public void Fill(LilFaceRect rect, ushort type, ushort finishA = 0, ushort finishB = 0) =>
      Editor.FillFaces(1, rect, new LilFace(type, finishA, finishB, 0));

    /// <summary>The X-plane wall at x = 0, y 0..ys, z 0..zs (thin; outside A, inside B).</summary>
    public void WallOnX(int minY = 0, int sizeY = 1, int sizeZ = 1) => Fill(new LilFaceRect(EnDimension.X, 0, minY, 0, sizeY, sizeZ), ThinWall, OutX, InX);

    /// <summary>The Y-plane wall at y = 0, x 0..xs, z 0..zs (thick; outside A, inside B).</summary>
    public void WallOnY(int minX = 0, int sizeX = 1, int sizeZ = 1) => Fill(new LilFaceRect(EnDimension.Y, 0, minX, 0, sizeX, sizeZ), ThickWall, OutY, InY);

    /// <summary>A slab on plane Z = z over x, y 0..sizes (bottom A, top B).</summary>
    public void SlabAt(int z, int minX = 0, int sizeX = 1, int minY = 0, int sizeY = 1) =>
      Fill(new LilFaceRect(EnDimension.Z, z, minX, minY, sizeX, sizeY), SlabType, Bottom, Top);

    /// <summary>Cut a 1×1 hole into a face.</summary>
    public void Hole(LilFaceRef face) =>
      Editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = LilFaceRect.FromFace(face), Kind = EnOpeningKind.Hole });

    /// <summary>Clear a face.</summary>
    public void Clear(LilFaceRef face) => Editor.FillFaces(1, LilFaceRect.FromFace(face), default);

    /// <summary>Fillers of the vertex and of the six edges leaving it, in that order.</summary>
    public List<NotchFiller> Around(LilPoint vertex)
    {
      var fillers = new List<NotchFiller>(Vertex(vertex));
      foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
      {
        fillers.AddRange(Edge(vertex, axis));
        fillers.AddRange(Edge(vertex.Move(axis, -1), axis));
      }
      return fillers;
    }

    /// <summary>Fillers of an edge.</summary>
    public IReadOnlyList<NotchFiller> Edge(LilPoint start, EnDimension axis) => NotchFillers.ForEdge(Editor.Map, Space, start, axis);

    /// <summary>Fillers of a vertex.</summary>
    public IReadOnlyList<NotchFiller> Vertex(LilPoint vertex) => NotchFillers.ForVertex(Editor.Map, Space, vertex);
  }

  /// <summary>Assert a filler's box.</summary>
  private static void AssertBox(NotchFiller filler, Vector3 min, Vector3 max)
  {
    Assert.True(Vector3.Distance(filler.Min, min) < Tolerance && Vector3.Distance(filler.Max, max) < Tolerance,
      $"Box {filler.Min}–{filler.Max}, expected {min}–{max}.");
  }

  /// <summary>The origin vertex.</summary>
  private static readonly LilPoint Origin = new(0, 0, 0);

  #endregion

  /// <summary>Edge fillers.</summary>
  public sealed class EdgeTests
  {
    [Fact]
    public void ForEdge_LCornerOfWalls_FillsTheOuterQuadrant()
    {
      // Arrange: Walls on x = 0 (towards +Y, 0.2 thick) and y = 0 (towards +X, 0.3 thick).
      var scene = new Scene();
      scene.WallOnX();
      scene.WallOnY();

      // Act: Fillers of the vertical corner edge.
      var fillers = scene.Edge(Origin, EnDimension.Z);

      // Assert: One box in the outer quadrant, as thick as each wall's half, over the whole edge; cells around both ends.
      var filler = Assert.Single(fillers);
      AssertBox(filler, new Vector3(-WallX / 2, -WallY / 2, 0), new Vector3(0, 0, 1));
      Assert.Equal(new LilBox(new LilPoint(-1, -1, -1), new LilPoint(2, 2, 3)), filler.Cells);
    }

    [Theory]
    [InlineData("straight")]
    [InlineData("T")]
    [InlineData("cross")]
    [InlineData("step")]
    [InlineData("free end")]
    public void ForEdge_NoGap_GivesNothing(string shape)
    {
      // Arrange: A wall on x = 0 through the edge (or ending at it), with a branch for T and cross.
      var scene = new Scene();
      if (shape == "step")
      {
        scene.Fill(new LilFaceRect(EnDimension.X, 0, -1, 0, 1, 1), scene.ThickWall);
        scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 1), scene.ThinWall);
      }
      else scene.WallOnX(shape == "free end" ? 0 : -1, shape == "free end" ? 1 : 2);
      if (shape is "T" or "cross") scene.WallOnY();
      if (shape == "cross") scene.WallOnY(-1);

      // Act: Fillers of the edge.
      var fillers = scene.Edge(Origin, EnDimension.Z);

      // Assert: None.
      Assert.True(fillers.Count == 0, $"{shape}: {fillers.Count} fillers.");
    }

    [Fact]
    public void ForEdge_WallOnFloor_FillsUnderTheWallInFloorBottomFinish()
    {
      // Arrange: A wall on x = 0 standing on a floor that reaches only towards +X.
      var scene = new Scene();
      scene.WallOnX();
      scene.SlabAt(0);

      // Act: Fillers of the edge along Y where they meet.
      var fillers = scene.Edge(Origin, EnDimension.Y);

      // Assert: One box below the floor, outside the wall; every side takes the floor's bottom finish.
      var filler = Assert.Single(fillers);
      AssertBox(filler, new Vector3(-WallX / 2, 0, -Slab / 2), new Vector3(0, 1, 0));
      Assert.Equal(LilPieceFinishes.All(scene.Bottom), filler.Finishes);
    }

    [Fact]
    public void ForEdge_WallBesideAHoleInTheFloor_FillsUnderTheWallOnTheHolesSide()
    {
      // Arrange: A wall on x = 0 standing on a floor on both sides; the floor face on +X is cut by a hole.
      var scene = new Scene();
      scene.WallOnX();
      scene.SlabAt(0, minX: -1, sizeX: 2);
      scene.Hole(new LilFaceRef(Origin, EnDimension.Z));

      // Act: Fillers of the edge along Y where they meet.
      var fillers = scene.Edge(Origin, EnDimension.Y);

      // Assert: The hole draws nothing, so the wall's foot on the hole's side is filled down through the floor.
      var filler = Assert.Single(fillers);
      AssertBox(filler, new Vector3(0, 0, -Slab / 2), new Vector3(WallX / 2, 1, 0));
      Assert.Equal(LilPieceFinishes.All(scene.Bottom), filler.Finishes);
    }

    [Fact]
    public void ForEdge_HoleBesideAWall_CountsAsNoFace()
    {
      // Arrange: The wall on a two-sided floor, once with a hole in the +X floor face, once without that face.
      var holed = new Scene();
      var missing = new Scene();
      foreach (var scene in new[] { holed, missing })
      {
        scene.WallOnX();
        scene.SlabAt(0, minX: -1, sizeX: 2);
      }
      holed.Hole(new LilFaceRef(Origin, EnDimension.Z));
      missing.Clear(new LilFaceRef(Origin, EnDimension.Z));

      // Act/Assert: The same fillers.
      Assert.Equal(missing.Edge(Origin, EnDimension.Y), holed.Edge(Origin, EnDimension.Y));
    }

    [Fact]
    public void ForEdge_WallUnderRoof_FillsAboveInRoofTopFinish()
    {
      // Arrange: A wall on x = 0 (z 0..1) under a roof on plane Z = 1 that reaches towards +X.
      var scene = new Scene();
      scene.WallOnX();
      scene.SlabAt(1);

      // Act: Fillers of the edge along Y at the top of the wall.
      var fillers = scene.Edge(new LilPoint(0, 0, 1), EnDimension.Y);

      // Assert: One box above the roof plane, outside the wall, in the roof's top finish.
      var filler = Assert.Single(fillers);
      AssertBox(filler, new Vector3(-WallX / 2, 0, 1), new Vector3(0, 1, 1 + Slab / 2));
      Assert.Equal(LilPieceFinishes.All(scene.Top), filler.Finishes);
    }

    [Fact]
    public void ForEdge_WallUnderAHoleInTheRoof_FillsAboveTheWallOnTheHolesSide()
    {
      // Arrange: A wall on x = 0 (z 0..1) under a roof on plane Z = 1 on both sides; the roof face on +X is cut by a hole.
      var scene = new Scene();
      scene.WallOnX();
      scene.SlabAt(1, minX: -1, sizeX: 2);
      var top = new LilPoint(0, 0, 1);
      scene.Hole(new LilFaceRef(top, EnDimension.Z));

      // Act: Fillers of the edge along Y at the top of the wall.
      var fillers = scene.Edge(top, EnDimension.Y);

      // Assert: The hole draws nothing, so the wall's top on the hole's side is filled up through the roof, in its top finish.
      var filler = Assert.Single(fillers);
      AssertBox(filler, new Vector3(0, 0, 1), new Vector3(WallX / 2, 1, 1 + Slab / 2));
      Assert.Equal(LilPieceFinishes.All(scene.Top), filler.Finishes);
    }

    [Fact]
    public void ForEdge_WallCorner_EachSideContinuesItsWall()
    {
      // Arrange: The L corner of two walls with different outside finishes.
      var scene = new Scene();
      scene.WallOnX();
      scene.WallOnY();

      // Act: The filler of the corner edge.
      var filler = Assert.Single(scene.Edge(Origin, EnDimension.Z));

      // Assert: Sides ⊥X continue wall X's outside, sides ⊥Y wall Y's; Z (no face) falls back to X's.
      Assert.Equal(new LilPieceFinishes(scene.OutX, scene.OutY, scene.OutX), filler.Finishes);
    }

    [Fact]
    public void ForEdge_WindowAtCorner_CountsAsItsWall()
    {
      // Arrange: The L corner, the X wall's face cut by a window.
      var scene = new Scene();
      scene.WallOnX();
      scene.WallOnY();
      scene.Editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 1), Kind = EnOpeningKind.Window });

      // Act: Fillers of the corner edge.
      var fillers = scene.Edge(Origin, EnDimension.Z);

      // Assert: The same box as without the window.
      AssertBox(Assert.Single(fillers), new Vector3(-WallX / 2, -WallY / 2, 0), new Vector3(0, 0, 1));
    }

    [Fact]
    public void ForEdge_DoorOverFloorIntoVoid_FillsUnderTheThreshold()
    {
      // Arrange: A doorway in the x = 0 wall (rows 0–1) over a floor reaching only towards +X (void outside).
      var scene = new Scene();
      scene.WallOnX(sizeZ: 2);
      scene.SlabAt(0);
      scene.Editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 2), Kind = EnOpeningKind.Doorway });

      // Act: Fillers of the edge under the doorway.
      var fillers = scene.Edge(Origin, EnDimension.Y);

      // Assert: One box under the threshold, outside, in the floor's bottom finish.
      var filler = Assert.Single(fillers);
      AssertBox(filler, new Vector3(-WallX / 2, 0, -Slab / 2), new Vector3(0, 1, 0));
      Assert.Equal(LilPieceFinishes.All(scene.Bottom), filler.Finishes);
    }
  }

  /// <summary>Vertex fillers.</summary>
  public sealed class VertexTests
  {
    [Fact]
    public void ForVertex_RoomCorner_FillsTheOuterOctantInFloorBottomFinish()
    {
      // Arrange: Two walls and a floor meeting at the origin.
      var scene = new Scene();
      scene.WallOnX();
      scene.WallOnY();
      scene.SlabAt(0);

      // Act: Fillers of the corner vertex.
      var fillers = scene.Vertex(Origin);

      // Assert: One box in the outer octant, the floor's bottom finish; the 2×2×2 cells around the vertex.
      var filler = Assert.Single(fillers);
      AssertBox(filler, new Vector3(-WallX / 2, -WallY / 2, -Slab / 2), Vector3.Zero);
      Assert.Equal(LilPieceFinishes.All(scene.Bottom), filler.Finishes);
      Assert.Equal(new LilBox(new LilPoint(-1, -1, -1), new LilPoint(2, 2, 2)), filler.Cells);
    }

    [Fact]
    public void ForVertex_RoomCornerOverAHole_FillsLikeAMissingFloorFace()
    {
      // Arrange: Two walls on a 2×2 floor around the origin, once with a hole in the floor's +X+Y face, once without it.
      var holed = new Scene();
      var missing = new Scene();
      foreach (var scene in new[] { holed, missing })
      {
        scene.WallOnX();
        scene.WallOnY();
        scene.SlabAt(0, minX: -1, sizeX: 2, minY: -1, sizeY: 2);
      }
      holed.Hole(new LilFaceRef(Origin, EnDimension.Z));
      missing.Clear(new LilFaceRef(Origin, EnDimension.Z));

      // Act
      var withHole = holed.Around(Origin);
      var withoutFace = missing.Around(Origin);

      // Assert: The same fillers, and some (the walls' feet over the hole).
      Assert.True(withHole.Count > 0, "The corner over the hole needs fillers.");
      Assert.Equal(withoutFace, withHole);
    }

    [Fact]
    public void ForVertex_MiddleOfWallFloorEdge_GivesNothing()
    {
      // Arrange: A wall on x = 0 over y −1..1 on a floor reaching towards +X.
      var scene = new Scene();
      scene.WallOnX(-1, 2);
      scene.SlabAt(0, 0, 1, -1, 2);

      // Act: Fillers of the vertex between the two segments.
      var fillers = scene.Vertex(Origin);

      // Assert: None (the edge fillers on both sides meet).
      Assert.Empty(fillers);
    }

    [Fact]
    public void ForVertex_WallCornerWithoutSlab_GivesNothing()
    {
      // Arrange: Walls only.
      var scene = new Scene();
      scene.WallOnX();
      scene.WallOnY();

      // Act/Assert: No Z-plane face, so no core: the edge filler covers the corner.
      Assert.Empty(scene.Vertex(Origin));
    }
  }

  /// <summary>Panels and fillers together: no gap and no overlap, on random configurations around a vertex.</summary>
  public sealed class CoverageTests
  {
    /// <summary>Vertex of the configurations.</summary>
    private static readonly LilPoint Centre = new(2, 2, 2);

    /// <summary>
    /// Thickness of each of the twelve faces (by axis, then quadrant: bit 0 the first other axis' sign, bit 1 the
    /// second's). A face may be a thick wall cut by a hole, which counts as thickness 0 (it draws nothing).
    /// </summary>
    private static float[,] RandomFaces(Scene scene, int seed)
    {
      var random = new Random(seed);
      var types = new ushort[] { 0, scene.ThinWall, scene.ThickWall, scene.SlabType, scene.ThickWall };
      var thickness = new[] { 0f, WallX, WallY, Slab, 0f };
      var result = new float[3, 4];
      for (var a = 0; a < 3; a++)
      {
        for (var quadrant = 0; quadrant < 4; quadrant++)
        {
          var pick = random.Next(types.Length);
          result[a, quadrant] = thickness[pick];
          if (pick == 0) continue;
          var (b, c) = Others(a);
          var cell = Centre;
          if ((quadrant & 1) == 0) cell = cell.Move((EnDimension)b, -1);
          if ((quadrant & 2) == 0) cell = cell.Move((EnDimension)c, -1);
          var face = new LilFaceRef(cell, (EnDimension)a);
          scene.Fill(LilFaceRect.FromFace(face), types[pick]);
          if (pick == types.Length - 1) scene.Hole(face);
        }
      }
      return result;
    }

    /// <summary>The other two axis indices, ascending.</summary>
    private static (int B, int C) Others(int a) => a switch { 0 => (1, 2), 1 => (0, 2), _ => (0, 1) };

    /// <summary>Half the thickness of the face on axis a's plane in the quadrant of a point (offsets from the vertex).</summary>
    private static float FaceHalf(float[,] faces, int a, float[] point)
    {
      var (b, c) = Others(a);
      return faces[a, (point[b] > 0 ? 1 : 0) | (point[c] > 0 ? 2 : 0)] / 2;
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void PanelsAndFillers_CoverEveryCore_WithoutFillerOverlap(int seed)
    {
      // Arrange: Random faces of three thicknesses (or none) around the vertex; every filler of the vertex and its six edges.
      var scene = new Scene();
      var faces = RandomFaces(scene, seed);
      var fillers = new List<NotchFiller>(scene.Vertex(Centre));
      foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
      {
        fillers.AddRange(scene.Edge(Centre, axis));
        fillers.AddRange(scene.Edge(Centre.Move(axis, -1), axis));
      }
      var half = new float[3];
      for (var a = 0; a < 3; a++)
        for (var quadrant = 0; quadrant < 4; quadrant++) half[a] = MathF.Max(half[a], faces[a, quadrant] / 2);

      // Act/Assert: Sample offsets from the vertex (off every bound: steps of 0.0137 m).
      const float step = 0.0137f;
      for (var x = -0.25f; x < 0.25f; x += step)
      for (var y = -0.25f; y < 0.25f; y += step)
      for (var z = -0.25f; z < 0.25f; z += step)
      {
        float[] point = [x, y, z];
        var world = new Vector3(Centre.X + x, Centre.Y + y, Centre.Z + z);
        var inPanel = Enumerable.Range(0, 3).Any(a => MathF.Abs(point[a]) < FaceHalf(faces, a, point));
        var inFillers = fillers.Count(filler => world.X > filler.Min.X && world.X < filler.Max.X && world.Y > filler.Min.Y
          && world.Y < filler.Max.Y && world.Z > filler.Min.Z && world.Z < filler.Max.Z);

        // Assert: Never two fillers, nor a filler inside a panel.
        Assert.True(inFillers <= 1 && !(inFillers == 1 && inPanel), $"Seed {seed}, offset {world - new Vector3(Centre.X, Centre.Y, Centre.Z)}: {inFillers} fillers, panel {inPanel}.");

        // Assert: Points of the vertex core, or of the core of an edge through the vertex, are covered.
        var inVertexCore = MathF.Abs(x) < half[0] && MathF.Abs(y) < half[1] && MathF.Abs(z) < half[2];
        var inEdgeCore = Enumerable.Range(0, 3).Any(a => InEdgeCore(faces, a, point));
        if (inVertexCore || inEdgeCore)
          Assert.True(inPanel || inFillers == 1, $"Seed {seed}, offset ({x}, {y}, {z}): a gap.");
      }
    }

    /// <summary>
    /// Whether a point lies in the core of the edge along axis a on the point's side: within half the thickest face of
    /// each plane containing that edge (the faces whose quadrant has the point's sign on a).
    /// </summary>
    private static bool InEdgeCore(float[,] faces, int a, float[] point)
    {
      var (b, c) = Others(a);
      float HalfOn(int plane, int other)
      {
        // Faces on the plane ⊥plane containing the edge: on a's side of the point, either sign of the other axis.
        var (first, _) = Others(plane);
        var max = 0f;
        for (var quadrant = 0; quadrant < 4; quadrant++)
        {
          var aBit = first == a ? quadrant & 1 : (quadrant & 2) >> 1;
          if ((aBit == 1) == (point[a] > 0)) max = MathF.Max(max, faces[plane, quadrant] / 2);
        }
        return max;
      }
      var halfB = HalfOn(b, c);
      var halfC = HalfOn(c, b);
      return halfB > 0 && halfC > 0 && MathF.Abs(point[b]) < halfB && MathF.Abs(point[c]) < halfC;
    }

    /// <summary>Seeds of the random configurations.</summary>
    public static TheoryData<int> Seeds() => [.. Enumerable.Range(0, 40)];
  }

  /// <summary>Walls along missing blocks of a platform (<see cref="MissingBlocks"/>).</summary>
  public sealed class MissingBlockTests
  {
    /// <summary>Half the thicknesses of <see cref="PlatformPlan"/>.</summary>
    private const float HalfWall = PlatformPlan.Wall / 2, HalfSlab = PlatformPlan.Slab / 2, HalfThin = PlatformPlan.ThinSlab / 2;

    /// <summary>A 3×3 platform on walls; the blocks at (2, 1) and (2, 2) as given.</summary>
    private static string[] Platform(char side, char corner) =>
      ["+-+-+-+", "|# # #|", "+ + + +", $"|# # {side}|", "+ + + +", $"|# # {corner}|", "+-+-+-+"];

    /// <summary>Every filler of the vertices and edges around the platform.</summary>
    private static List<NotchFiller> All(PlatformPlan plan)
    {
      var fillers = new List<NotchFiller>();
      foreach (var at in plan.Positions)
      for (var z = -2; z <= 2; z++)
      {
        var vertex = new LilPoint(at.X, at.Y, z);
        fillers.AddRange(NotchFillers.ForVertex(plan.Map, plan.Space, vertex));
        foreach (var axis in NotchFillers.Axes) fillers.AddRange(NotchFillers.ForEdge(plan.Map, plan.Space, vertex, axis));
      }
      return fillers;
    }

    /// <summary>Half the thickness of a face's panel.</summary>
    private static float Half(PlatformPlan plan, LilPoint cell, EnDimension axis) =>
      NotchFillers.PanelHalf(plan.Map, plan.Space.GetFace(new LilFaceRef(cell, axis)));

    /// <summary>Boxes of the plan's panels (holes draw nothing).</summary>
    private static List<(Vector3 Min, Vector3 Max)> Panels(PlatformPlan plan)
    {
      var panels = new List<(Vector3, Vector3)>();
      foreach (var at in plan.Positions)
      for (var z = -2; z <= 2; z++)
      foreach (var axis in NotchFillers.Axes)
      {
        var cell = new LilPoint(at.X, at.Y, z);
        var half = Half(plan, cell, axis);
        if (half == 0) continue;
        var normal = axis switch { EnDimension.X => Vector3.UnitX, EnDimension.Y => Vector3.UnitY, _ => Vector3.UnitZ };
        var corner = new Vector3(cell.X, cell.Y, cell.Z);
        panels.Add((corner - normal * half, corner + Vector3.One - normal + normal * half));
      }
      return panels;
    }

    /// <summary>Panels and fillers together.</summary>
    private static List<(Vector3 Min, Vector3 Max)> Boxes(PlatformPlan plan) =>
      [.. Panels(plan), .. All(plan).Select(filler => (filler.Min, filler.Max))];

    /// <summary>Whether a point lies in any of the boxes.</summary>
    private static bool IsSolid(List<(Vector3 Min, Vector3 Max)> boxes, Vector3 point)
    {
      foreach (var (min, max) in boxes)
        if (point.X > min.X && point.X < max.X && point.Y > min.Y && point.Y < max.Y && point.Z > min.Z && point.Z < max.Z) return true;
      return false;
    }

    /// <summary>Whether two boxes share more than a hair of space.</summary>
    private static bool Overlap(Vector3 minA, Vector3 maxA, Vector3 minB, Vector3 maxB)
    {
      var shared = Vector3.Min(maxA, maxB) - Vector3.Max(minA, minB);
      return shared.X > Tolerance && shared.Y > Tolerance && shared.Z > Tolerance;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ForEdge_WallUnderAMissingSideBlock_IsRaisedOverItsFullThickness(bool hole)
    {
      // Arrange: The side block at x 2, y 1 missing (or cut by a hole); the wall on x = 3 under it.
      var plan = new PlatformPlan(Platform('x', '#'), holes: hole);

      // Act: Fillers of the wall's top edge there.
      var fillers = NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(3, 1, 0), EnDimension.Y);

      // Assert: Both halves of the wall go up to the slab's top, in its top finish.
      Assert.True(fillers.Count == 2, $"{fillers.Count} fillers.");
      AssertBox(fillers[0], new Vector3(3 - HalfWall, 1, 0), new Vector3(3, 2, HalfSlab));
      AssertBox(fillers[1], new Vector3(3, 1, 0), new Vector3(3 + HalfWall, 2, HalfSlab));
      Assert.All(fillers, filler => Assert.Equal(LilPieceFinishes.All(plan.Top), filler.Finishes));
    }

    [Fact]
    public void ForEdge_WallStandingOnAMissingSideBlock_IsLoweredOverItsFullThickness()
    {
      // Arrange: The same with walls standing on the platform.
      var plan = new PlatformPlan(Platform('x', '#'), standing: true);

      // Act: Fillers of the wall's bottom edge there.
      var fillers = NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(3, 1, 0), EnDimension.Y);

      // Assert: Both halves go down to the slab's bottom, in its bottom finish.
      Assert.True(fillers.Count == 2, $"{fillers.Count} fillers.");
      AssertBox(fillers[0], new Vector3(3 - HalfWall, 1, -HalfSlab), new Vector3(3, 2, 0));
      AssertBox(fillers[1], new Vector3(3, 1, -HalfSlab), new Vector3(3 + HalfWall, 2, 0));
      Assert.All(fillers, filler => Assert.Equal(LilPieceFinishes.All(plan.Bottom), filler.Finishes));
    }

    [Theory]
    [InlineData('#', '#')]
    [InlineData('#', 'x')]
    [InlineData('x', '#')]
    [InlineData('x', 'x')]
    public void Fillers_PlatformWithMissingBlocks_LeaveTheRimLevel(char side, char corner)
    {
      // Arrange: The platform, whole or with a corner, a side or both blocks missing; all its fillers and panels.
      var boxes = Boxes(new PlatformPlan(Platform(side, corner)));

      for (var x = -HalfWall + 0.03f; x < 3 + HalfWall; x += 0.06f)
      for (var y = -HalfWall + 0.03f; y < 3 + HalfWall; y += 0.06f)
      {
        // Act/Assert: Just under the slab's top, every point over the walls is solid, the outer corner squares included.
        var isOverWall = MathF.Min(MathF.Min(x, 3 - x), MathF.Min(y, 3 - y)) < HalfWall - 0.01f;
        if (isOverWall) Assert.True(IsSolid(boxes, new Vector3(x, y, HalfSlab - 0.01f)), $"The rim is low at ({x}, {y}).");

        // Act/Assert: Nothing stands above it.
        Assert.False(IsSolid(boxes, new Vector3(x, y, HalfSlab + 0.01f)), $"Something stands above the rim at ({x}, {y}).");
      }
    }

    [Fact]
    public void ForVertex_YardWallLeavingTheGapsCorner_FillsTheCornerSquareOnly()
    {
      // Arrange: A missing corner block; a wall leads on from the corner at (3, 3).
      var plan = new PlatformPlan(["+-+-+-+", "|# # #|", "+ + + +", "|# # #|", "+ + + +", "|# # x|", "+-+-+-+-+-+"]);

      // Act/Assert: The yard wall's top stays as it is.
      Assert.Empty(NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(3, 3, 0), EnDimension.X));

      // Assert: The corner's square is filled in the slab's top finish, though no slab touches the corner.
      var corner = NotchFillers.ForVertex(plan.Map, plan.Space, new LilPoint(3, 3, 0));
      Assert.NotEmpty(corner);
      Assert.All(corner, filler => Assert.Equal(LilPieceFinishes.All(plan.Top), filler.Finishes));

      // Assert: It is solid up to the rim.
      var boxes = Boxes(plan);
      foreach (var (x, y) in new[] { (2.9f, 2.9f), (3.1f, 2.9f), (2.9f, 3.1f), (3.1f, 3.1f) })
        Assert.True(IsSolid(boxes, new Vector3(x, y, HalfSlab / 2)), $"A gap at ({x}, {y}).");
    }

    [Fact]
    public void ForEdge_GapByAThinSlab_IsFilledToTheThinnestSlab()
    {
      // Arrange: The side block missing; the slab inside of it is thin.
      var plan = new PlatformPlan(["+-+-+-+", "|# # #|", "+ + + +", "|# t x|", "+ + + +", "|# # #|", "+-+-+-+"]);

      // Act: Fillers of the wall's top edge there.
      var fillers = NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(3, 1, 0), EnDimension.Y);

      // Assert: As high as the thin slab, in its finish.
      Assert.True(fillers.Count == 2, $"{fillers.Count} fillers.");
      Assert.All(fillers, filler => Assert.Equal((HalfThin, LilPieceFinishes.All(plan.ThinTop)), (filler.Max.Z, filler.Finishes)));
    }

    [Theory]
    [InlineData("|# x|x t|", "|# # t t|")]
    [InlineData("|t x|x #|", "|t t # #|")]
    public void ForEdge_WallBetweenTwoGaps_IsFilledToTheThickerSlab(string middle, string outer)
    {
      // Arrange: Two single gaps side by side with a wall between: one in a thick slab, one in a thin slab.
      var plan = new PlatformPlan(["+-+-+-+-+", outer, "+ + + + +", middle, "+ + + + +", outer, "+-+-+-+-+"]);

      // Act: Fillers of the top edge of the wall between them.
      var fillers = NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(2, 1, 0), EnDimension.Y);

      // Assert: As between a thick and a thin slab: up to the thick one.
      Assert.True(fillers.Count == 2, $"{fillers.Count} fillers.");
      Assert.All(fillers, filler => Assert.Equal((HalfSlab, LilPieceFinishes.All(plan.Top)), (filler.Max.Z, filler.Finishes)));
    }

    [Fact]
    public void ForEdge_ThinWallStandingOnAThickOne_FillsTheStepBesideTheThinOne()
    {
      // Arrange: The side block missing; on the thick wall under it stands a 0.2 m one.
      var plan = new PlatformPlan(Platform('x', '#'));
      var thin = plan.Type("wall.thin", EnBoundaryKind.Wall, 0.2f);
      plan.AddWall(plan.At(2, 1), plan.At(3, 1), standing: true, thin);

      // Act: Fillers of the edge where they meet.
      var fillers = NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(3, 1, 0), EnDimension.Y);

      // Assert: The thick wall's top is raised on both sides of the thin one.
      Assert.True(fillers.Count == 2, $"{fillers.Count} fillers.");
      AssertBox(fillers[0], new Vector3(3 - HalfWall, 1, 0), new Vector3(3 - 0.1f, 2, HalfSlab));
      AssertBox(fillers[1], new Vector3(3 + 0.1f, 1, 0), new Vector3(3 + HalfWall, 2, HalfSlab));
    }

    [Fact]
    public void ForEdge_NoGapOrNoFreeWallTop_GivesNothing()
    {
      // Arrange: A wall leaving a whole platform; a wall passing through the plane at a missing side block.
      var leaving = new PlatformPlan(["+-+-+", "|# #|", "+-+-+-+-+"]);
      var passing = new PlatformPlan(Platform('x', '#'));
      passing.AddWall(passing.At(2, 1), passing.At(3, 1), standing: true);

      // Act/Assert: No filler on the leaving wall's top, nor where the wall goes on.
      Assert.Empty(NotchFillers.ForEdge(leaving.Map, leaving.Space, new LilPoint(2, 1, 0), EnDimension.X));
      Assert.Empty(NotchFillers.ForEdge(passing.Map, passing.Space, new LilPoint(3, 1, 0), EnDimension.Y));
    }

    [Fact]
    public void Cells_OnlyFillersThatLookedForAGap_ReachFarther()
    {
      // Arrange: The side block missing.
      var plan = new PlatformPlan(Platform('x', '#'));

      // Act: A filler along the gap; one on the far side of the platform.
      var raised = NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(3, 1, 0), EnDimension.Y)[0];
      var usual = Assert.Single(NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(0, 1, 0), EnDimension.Y));

      // Assert: The raised one depends on every cell the search may read, the other on those around its ends.
      const int reach = MissingBlocks.Reach;
      Assert.Equal(new LilBox(new LilPoint(2 - reach, -reach, -1), new LilPoint(2 + 2 * reach, 3 + 2 * reach, 2)), raised.Cells);
      Assert.Equal(NotchFillers.EdgeSearchCells(new LilPoint(3, 1, 0), EnDimension.Y), raised.Cells);
      Assert.Equal(NotchFillers.EdgeCells(new LilPoint(0, 1, 0), EnDimension.Y), usual.Cells);
    }

    /// <summary>A random platform on random walls, with walls of two thicknesses standing on some borders too.</summary>
    private static PlatformPlan RandomWithStandingWalls(Random random, int size, int wallsInTen = 5)
    {
      var plan = PlatformPlan.Random(random, size, wallsInTen: wallsInTen);
      var thin = plan.Type("wall.thin", EnBoundaryKind.Wall, 0.2f);
      for (var y = 1; y < size; y++)
      for (var x = 1; x < size; x++)
      {
        if (random.Next(4) == 0) plan.AddWall(plan.At(x - 1, y), plan.At(x, y), standing: true, random.Next(2) == 0 ? thin : null);
        if (random.Next(4) == 0) plan.AddWall(plan.At(x, y - 1), plan.At(x, y), standing: true, random.Next(2) == 0 ? thin : null);
      }
      return plan;
    }

    [Fact]
    public void Cells_SlabChangeOutsideThem_NeverAffectsAFiller()
    {
      var far = 0;
      for (var seed = 0; seed < 150; seed++)
      {
        // Arrange: A 7×7 platform of slabs of two thicknesses, on walls round its outline and a few inside, with a gap of
        // 1 to 4 blocks along its max-X side (a long gap inside seldom has a wall without a slab beside it); its fillers.
        const int size = 7;
        var random = new Random(seed);
        var plan = RandomWithStandingWalls(random, size, wallsInTen: 1);
        for (var y = 0; y < size; y++)
        {
          for (var x = 0; x < size; x++) plan.SetSlab(plan.At(x, y), random.Next(3) == 0 ? plan.ThinType : plan.SlabType);
          plan.AddWall(plan.At(size - 1, y), plan.At(size, y), standing: false);
          plan.AddWall(plan.At(y, size - 1), plan.At(y, size), standing: false);
        }
        var length = random.Next(1, MissingBlocks.MaxPocketBlocks + 1);
        var first = random.Next(size - length + 1);
        for (var y = first; y < first + length; y++) plan.SetSlab(plan.At(size - 1, y), 0);
        var before = All(plan);

        // Act: Flip one slab of the two outer columns.
        var changed = plan.At(random.Next(size - 2, size), random.Next(size));
        var open = plan.Space.GetFace(new LilFaceRef(changed, EnDimension.Z)).BoundaryType == 0;
        plan.SetSlab(changed, open ? plan.SlabType : (ushort)0);
        var after = All(plan);

        // Assert: Every filler that is gone, new or different has the changed cell in its box, so a realizer redoes it.
        foreach (var filler in before.Except(after).Concat(after.Except(before)))
        {
          Assert.True(filler.Cells.Contains(changed), $"Seed {seed}: {filler} changed with the slab at {changed}.");
          if (MathF.Abs(filler.Min.X - changed.X) > 2 || MathF.Abs(filler.Min.Y - changed.Y) > 2) far++;
        }
      }
      Assert.True(far > 20, $"Only {far} fillers changed at a distance.");
    }

    [Fact]
    public void Fillers_RandomPlatforms_CoverEveryCore_AndOverlapNothing()
    {
      var raised = 0;
      for (var seed = 0; seed < 30; seed++)
      {
        // Arrange: A random 5×5 platform on random walls, some standing on it too; its fillers and panels.
        var plan = RandomWithStandingWalls(new Random(seed), 5);
        var fillers = All(plan);
        var panels = Panels(plan);

        // Assert: No filler overlaps a panel or another filler.
        for (var i = 0; i < fillers.Count; i++)
        {
          var filler = fillers[i];
          foreach (var panel in panels)
            Assert.False(Overlap(filler.Min, filler.Max, panel.Min, panel.Max), $"Seed {seed}: {filler} overlaps a panel.");
          for (var j = 0; j < i; j++)
            Assert.False(Overlap(filler.Min, filler.Max, fillers[j].Min, fillers[j].Max), $"Seed {seed}: {filler} overlaps {fillers[j]}.");
        }

        // Act/Assert: The core of every edge on the platform's plane is solid, its height taken from the slabs beside it
        // and from the slabs its missing sides stand in for.
        var boxes = Boxes(plan);
        var faces = plan.Space.CreateAccessor();
        foreach (var position in plan.Positions)
        foreach (var axis in new[] { EnDimension.X, EnDimension.Y })
        {
          var across = axis == EnDimension.X ? EnDimension.Y : EnDimension.X;
          var before = position.Move(across, -1);
          var wall = MathF.Max(Half(plan, position, across), Half(plan, position.Move(EnDimension.Z, -1), across));
          var slab = MathF.Max(Half(plan, position, EnDimension.Z), Half(plan, before, EnDimension.Z));
          var isSlabBeside = slab > 0;
          foreach (var side in new[] { before, position })
            if (MissingBlocks.TryGetSlab(plan.Map, ref faces, side, out _, out var half)) slab = MathF.Max(slab, half);
          if (wall == 0 || slab == 0) continue;
          if (!isSlabBeside) raised++;
          foreach (var along in new[] { 0.02f, 0.13f, 0.5f, 0.87f, 0.98f })
          foreach (var b in new[] { -0.97f, -0.3f, 0.03f, 0.45f, 0.97f })
          foreach (var c in new[] { -0.97f, -0.3f, 0.03f, 0.45f, 0.97f })
          {
            var point = new Vector3(position.X, position.Y, c * slab)
              + (axis == EnDimension.X ? new Vector3(along, b * wall, 0) : new Vector3(b * wall, along, 0));
            Assert.True(IsSolid(boxes, point), $"Seed {seed}: a gap at {point} (edge along {axis} at {position}).");
          }
        }
      }
      Assert.True(raised > 50, $"Only {raised} edges beside a gap were tried.");
    }
  }

  /// <summary>Determinism.</summary>
  public sealed class DeterminismTests
  {
    [Fact]
    public void ForVertex_SameMap_SameFillers()
    {
      // Arrange: Two identical room corners.
      var first = new Scene();
      var second = new Scene();
      foreach (var scene in new[] { first, second })
      {
        scene.WallOnX();
        scene.WallOnY();
        scene.SlabAt(0);
      }

      // Act/Assert: Identical fillers.
      Assert.Equal(first.Vertex(Origin), second.Vertex(Origin));
      Assert.Equal(first.Edge(Origin, EnDimension.Z), second.Edge(Origin, EnDimension.Z));
    }
  }
}
