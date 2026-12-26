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

  /// <summary>Tolerance of coordinate comparisons, meters.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>Thicknesses of the test boundary types: the thin wall (on X), the thick wall (on Y), the slab.</summary>
  private const float WallX = 0.2f, WallY = 0.3f, Slab = 0.4f;

  /// <summary>A map with one space owning cells −8..7 on every axis, and an editor over it.</summary>
  private sealed class Scene
  {
    /// <summary>The editor.</summary>
    public LevelMapEditor Editor { get; } = new(new LilMap(), 1);

    /// <summary>The thin wall type (<see cref="WallX"/> thick).</summary>
    public ushort ThinWall { get; }

    /// <summary>The thick wall type (<see cref="WallY"/> thick).</summary>
    public ushort ThickWall { get; }

    /// <summary>The slab type (<see cref="Slab"/> thick).</summary>
    public ushort SlabType { get; }

    /// <summary>Outside finish of the X wall.</summary>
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
      var area = Editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["s.room"] });
      Editor.FillOwners(space, new LilBox(new LilPoint(-8, -8, -8), new LilPoint(16, 16, 16)), area);
      ThinWall = Type("wall.thin", EnBoundaryKind.Wall, WallX);
      ThickWall = Type("wall.thick", EnBoundaryKind.Wall, WallY);
      SlabType = Type("slab", EnBoundaryKind.Slab, Slab);
      (OutX, InX, OutY, InY, Top, Bottom) =
        (Editor.AddFinish("out.x"), Editor.AddFinish("in.x"), Editor.AddFinish("out.y"), Editor.AddFinish("in.y"), Editor.AddFinish("top"),
          Editor.AddFinish("bottom"));
    }

    /// <summary>Add a boundary type.</summary>
    private ushort Type(string key, EnBoundaryKind kind, float thickness) => Editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = key, Kind = kind, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, Thickness = thickness,
    });

    /// <summary>Fill a rect of faces with a boundary type and finishes.</summary>
    public void Fill(LilFaceRect rect, ushort type, ushort finishA = 0, ushort finishB = 0) =>
      Editor.FillFaces(1, rect, new LilFace(type, finishA, finishB, 0));

    /// <summary>The X-plane wall at x = 0 over y minY..minY + sizeY, z 0..sizeZ (thin; outside A, inside B).</summary>
    public void WallOnX(int minY = 0, int sizeY = 1, int sizeZ = 1) => Fill(new LilFaceRect(EnDimension.X, 0, minY, 0, sizeY, sizeZ), ThinWall, OutX, InX);

    /// <summary>The Y-plane wall at y = 0 over x minX..minX + sizeX, z 0..sizeZ (thick; outside A, inside B).</summary>
    public void WallOnY(int minX = 0, int sizeX = 1, int sizeZ = 1) => Fill(new LilFaceRect(EnDimension.Y, 0, minX, 0, sizeX, sizeZ), ThickWall, OutY, InY);

    /// <summary>A slab on plane Z = z over x minX..minX + sizeX, y minY..minY + sizeY (bottom A, top B).</summary>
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
      // Arrange: Walls on x = 0 (toward +Y, 0.2 thick) and y = 0 (toward +X, 0.3 thick).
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
      // Arrange: A wall on x = 0 standing on a floor that reaches only toward +X.
      var scene = new Scene();
      scene.WallOnX();
      scene.SlabAt(0);

      // Act: Fillers of the edge along Y where they meet.
      var fillers = scene.Edge(Origin, EnDimension.Y);

      // Assert: One box below the floor, outside the wall; every side takes the floor's bottom finish.
      var filler = Assert.Single(fillers);
      AssertBox(filler, new Vector3(-WallX / 2, 0, -Slab / 2), new Vector3(0, 1, 0));
      Assert.Equal(LilPieceMaterials.All(scene.Bottom), filler.Finishes);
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
      Assert.Equal(LilPieceMaterials.All(scene.Bottom), filler.Finishes);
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
      // Arrange: A wall on x = 0 (z 0..1) under a roof on plane Z = 1 that reaches toward +X.
      var scene = new Scene();
      scene.WallOnX();
      scene.SlabAt(1);

      // Act: Fillers of the edge along Y at the top of the wall.
      var fillers = scene.Edge(new LilPoint(0, 0, 1), EnDimension.Y);

      // Assert: One box above the roof plane, outside the wall, in the roof's top finish.
      var filler = Assert.Single(fillers);
      AssertBox(filler, new Vector3(-WallX / 2, 0, 1), new Vector3(0, 1, 1 + Slab / 2));
      Assert.Equal(LilPieceMaterials.All(scene.Top), filler.Finishes);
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
      Assert.Equal(LilPieceMaterials.All(scene.Top), filler.Finishes);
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
      Assert.Equal(new LilPieceMaterials(scene.OutX, scene.OutY, scene.OutX), filler.Finishes);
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
      // Arrange: A doorway in the x = 0 wall (rows 0–1) over a floor reaching only toward +X (void outside).
      var scene = new Scene();
      scene.WallOnX(sizeZ: 2);
      scene.SlabAt(0);
      scene.Editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 2), Kind = EnOpeningKind.Doorway });

      // Act: Fillers of the edge under the doorway.
      var fillers = scene.Edge(Origin, EnDimension.Y);

      // Assert: One box under the threshold, outside, in the floor's bottom finish.
      var filler = Assert.Single(fillers);
      AssertBox(filler, new Vector3(-WallX / 2, 0, -Slab / 2), new Vector3(0, 1, 0));
      Assert.Equal(LilPieceMaterials.All(scene.Bottom), filler.Finishes);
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

      // Assert: One box in the outer octant, the floor's bottom finish; the 2×2×2 cells around the vertex, and those along
      // the floor's edges where a wall under it could be missing, those on the walls' other sides, and below them, where
      // something could close it.
      var filler = Assert.Single(fillers);
      AssertBox(filler, new Vector3(-WallX / 2, -WallY / 2, -Slab / 2), Vector3.Zero);
      Assert.Equal(LilPieceMaterials.All(scene.Bottom), filler.Finishes);
      const int reach = GapFaces.MaxLength;
      const int height = GapFaces.MaxHeight;
      Assert.Equal(new LilBox(new LilPoint(-2 - reach, -2 - reach, -1 - height), new LilPoint(3 + 2 * reach, 3 + 2 * reach, 2 + 2 * height)), filler.Cells);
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

      // Act: Fillers of the vertex and its six edges in both scenes.
      var withHole = holed.Around(Origin);
      var withoutFace = missing.Around(Origin);

      // Assert: The same fillers, and some (the walls' feet over the hole).
      Assert.True(withHole.Count > 0, "The corner over the hole needs fillers.");
      Assert.Equal(withoutFace, withHole);
    }

    [Fact]
    public void ForVertex_TwoSlabsAroundACorner_TakesTheFinishOfTheNearerOne()
    {
      var (fillers, ties) = (0, 0);
      for (var walls = 0; walls < 16; walls++)
      for (var first = 0; first < 4; first++)
      for (var second = first + 1; second < 4; second++)
      {
        // Arrange: One wall on X = 0, one on Y = 0, and slabs of two finishes in two of the four quadrants around the origin.
        var scene = new Scene();
        scene.Fill(new LilFaceRect(EnDimension.X, 0, (walls & 1) - 1, (walls >> 1 & 1) - 1, 1, 1), scene.ThinWall, scene.OutX, scene.InX);
        scene.Fill(new LilFaceRect(EnDimension.Y, 0, (walls >> 2 & 1) - 1, (walls >> 3) - 1, 1, 1), scene.ThickWall, scene.OutY, scene.InY);
        foreach (var (quadrant, finish) in new[] { (first, scene.Top), (second, scene.Bottom) })
          scene.Fill(new LilFaceRect(EnDimension.Z, 0, (quadrant & 1) - 1, (quadrant >> 1) - 1, 1, 1), scene.SlabType, finish, finish);

        // Act: Fillers of the vertex.
        foreach (var filler in scene.Vertex(Origin))
        {
          // Assert: The slab with more sides in common with the filler; of two alike, the one at the lower Y, then X.
          var own = (filler.Max.X > Tolerance ? 1 : 0) | (filler.Max.Y > Tolerance ? 2 : 0);
          var (toFirst, toSecond) = (BitOperations.PopCount((uint)(own ^ first)), BitOperations.PopCount((uint)(own ^ second)));
          var expected = toFirst <= toSecond ? scene.Top : scene.Bottom;
          Assert.True(filler.Finishes == LilPieceMaterials.All(expected),
            $"Walls {walls}, slabs {first} and {second}, filler {filler.Min}–{filler.Max}: {filler.Finishes}, expected {expected}.");
          fillers++;
          if (toFirst == toSecond) ties++;
        }
      }
      Assert.True(fillers > ties && ties > 0, $"Both cases must occur: {fillers} fillers, {ties} between two slabs alike.");
    }

    [Fact]
    public void ForVertex_MiddleOfWallFloorEdge_GivesNothing()
    {
      // Arrange: A wall on x = 0 over y −1..1 on a floor reaching toward +X.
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
    private static readonly LilPoint Center = new(2, 2, 2);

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
          var cell = Center;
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
      var fillers = new List<NotchFiller>(scene.Vertex(Center));
      foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
      {
        fillers.AddRange(scene.Edge(Center, axis));
        fillers.AddRange(scene.Edge(Center.Move(axis, -1), axis));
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
        var world = new Vector3(Center.X + x, Center.Y + y, Center.Z + z);
        var inPanel = Enumerable.Range(0, 3).Any(a => MathF.Abs(point[a]) < FaceHalf(faces, a, point));
        var inFillers = fillers.Count(filler => world.X > filler.Min.X && world.X < filler.Max.X && world.Y > filler.Min.Y
          && world.Y < filler.Max.Y && world.Z > filler.Min.Z && world.Z < filler.Max.Z);

        // Assert: Never two fillers, nor a filler inside a panel.
        Assert.True(inFillers <= 1 && !(inFillers == 1 && inPanel),
          $"Seed {seed}, offset {world - new Vector3(Center.X, Center.Y, Center.Z)}: {inFillers} fillers, panel {inPanel}.");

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
      Assert.All(fillers, filler => Assert.Equal(LilPieceMaterials.All(plan.Top), filler.Finishes));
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
      Assert.All(fillers, filler => Assert.Equal(LilPieceMaterials.All(plan.Bottom), filler.Finishes));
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
      Assert.All(corner, filler => Assert.Equal(LilPieceMaterials.All(plan.Top), filler.Finishes));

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
      Assert.All(fillers, filler => Assert.Equal((HalfThin, LilPieceMaterials.All(plan.ThinTop)), (filler.Max.Z, filler.Finishes)));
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
      Assert.All(fillers, filler => Assert.Equal((HalfSlab, LilPieceMaterials.All(plan.Top)), (filler.Max.Z, filler.Finishes)));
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

      // Act: A filler along the gap; one on the far side of the platform, above it; one of two walls that meet.
      var raised = NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(3, 1, 0), EnDimension.Y)[0];
      var usual = Assert.Single(NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(0, 1, 0), EnDimension.Y));

      var walls = new HousePlan(HousePlan.Walls(-2, 2), []);
      var corner = Assert.Single(NotchFillers.ForEdge(walls.Map, walls.Space, new LilPoint(3, 3, -1), EnDimension.Z));

      // Assert: The raised one depends on every cell on both sides of the faces the search may read, the second too, where it asked whether a wall is
      // missing above and closed beyond, the third on those around its ends.
      const int reach = GapFaces.MaxLength;
      Assert.Equal(new LilBox(new LilPoint(1 - reach, -1 - reach, -1 - GapFaces.MaxHeight), new LilPoint(3 + 2 * reach, 4 + 2 * reach, 2 + 2 * GapFaces.MaxHeight)),
        raised.Cells);
      var search = NotchFillers.EdgeSearchCells(new LilPoint(3, 1, 0), EnDimension.Y);
      Assert.True(search.Contains(raised.Cells.Min) && search.Contains(new LilPoint(raised.Cells.Max.X - 1, raised.Cells.Max.Y - 1, raised.Cells.Max.Z - 1)),
        $"{search} doesn't hold {raised.Cells}.");
      Assert.Equal(new LilBox(new LilPoint(-2 - reach, -1 - reach, -1 - GapFaces.MaxHeight),
        new LilPoint(3 + 2 * reach, 4 + 2 * reach, 2 + 2 * GapFaces.MaxHeight)), usual.Cells);
      Assert.Equal(NotchFillers.EdgeCells(new LilPoint(3, 3, -1), EnDimension.Z), corner.Cells);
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
        var length = random.Next(1, GapFaces.MaxLength + 1);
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

      // Assert: Some changed fillers lay more than two cells from the slab.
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
            if (MissingBlocks.TryGetPanel(plan.Map, ref faces, side, EnDimension.Z, out _, out var half)) slab = MathF.Max(slab, half);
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

      // Assert: The sweep tried many edges beside a gap.
      Assert.True(raised > 50, $"Only {raised} edges beside a gap were tried.");
    }
  }

  /// <summary>Rims and wall ends beside missing blocks of walls (<see cref="GapRuns"/>).</summary>
  public sealed class MissingWallBlockTests
  {
    /// <summary>Half the thicknesses of <see cref="HousePlan"/>.</summary>
    private const float HalfWall = HousePlan.Wall / 2, HalfSlab = HousePlan.Slab / 2;

    /// <summary>The missing walls of a passage 2 high at a wall block.</summary>
    private static LilFaceRef[] Passage(int x, int y) => [HousePlan.X(x, y, -2), HousePlan.X(x, y, -1)];

    /// <summary>Missing walls on both sides of the house's corner at (3, 3).</summary>
    private static readonly LilFaceRef[] OpenCorner = [.. Passage(3, 2), HousePlan.Y(2, 3, -2), HousePlan.Y(2, 3, -1)];

    /// <summary>Every vertex on and around a house of up to 5×5×4 cells that isn't turned.</summary>
    private static IEnumerable<LilPoint> Vertices()
    {
      for (var z = -5; z <= 1; z++)
      for (var y = -2; y <= 7; y++)
      for (var x = -2; x <= 7; x++)
        yield return new LilPoint(x, y, z);
    }

    /// <summary>Every filler of the vertices and edges of a house.</summary>
    private static List<NotchFiller> All(HousePlan plan)
    {
      var fillers = new List<NotchFiller>();
      foreach (var vertex in Vertices())
      {
        fillers.AddRange(NotchFillers.ForVertex(plan.Map, plan.Space, vertex));
        foreach (var axis in NotchFillers.Axes) fillers.AddRange(NotchFillers.ForEdge(plan.Map, plan.Space, vertex, axis));
      }
      return fillers;
    }

    /// <summary>Unit vector along an axis.</summary>
    private static Vector3 Unit(EnDimension axis) => axis switch { EnDimension.X => Vector3.UnitX, EnDimension.Y => Vector3.UnitY, _ => Vector3.UnitZ };

    /// <summary>Half the thickness of a face's panel.</summary>
    private static float Half(HousePlan plan, LilPoint cell, EnDimension axis) =>
      NotchFillers.PanelHalf(plan.Map, plan.Space.GetFace(new LilFaceRef(cell, axis)));

    /// <summary>Boxes of a house's panels.</summary>
    private static List<(Vector3 Min, Vector3 Max)> Panels(HousePlan plan)
    {
      var panels = new List<(Vector3, Vector3)>();
      foreach (var cell in Vertices())
      foreach (var axis in NotchFillers.Axes)
      {
        var half = Half(plan, cell, axis);
        if (half == 0) continue;
        var corner = new Vector3(cell.X, cell.Y, cell.Z);
        panels.Add((corner - Unit(axis) * half, corner + Vector3.One - Unit(axis) + Unit(axis) * half));
      }
      return panels;
    }

    /// <summary>Panels and fillers together.</summary>
    private static List<(Vector3 Min, Vector3 Max)> Boxes(HousePlan plan) => [.. Panels(plan), .. All(plan).Select(filler => (filler.Min, filler.Max))];

    /// <summary>Whether a point lies in any of the boxes.</summary>
    private static bool IsSolid(List<(Vector3 Min, Vector3 Max)> boxes, Vector3 point)
    {
      foreach (var (min, max) in boxes)
        if (point.X > min.X && point.X < max.X && point.Y > min.Y && point.Y < max.Y && point.Z > min.Z && point.Z < max.Z) return true;
      return false;
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(0)]
    public void ForEdge_FreeRimAtAPassage_ReachesTheWallsOuterSide(int z)
    {
      // Arrange: A passage in the wall on x = 3.
      var plan = new HousePlan(HousePlan.House(), Passage(3, 1));

      // Act: Fillers along the threshold, or along the roof's rim.
      var fillers = NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(3, 1, z), EnDimension.Y);

      // Assert: Both halves of the slab go on to the wall's outer side. Top and bottom are the slab's; the sides in the
      // passage are the wall's, those beyond it, under the floor or on the roof, the slab's.
      Assert.True(fillers.Count == 2, $"{fillers.Count} fillers.");
      AssertBox(fillers[0], new Vector3(3, 1, z - HalfSlab), new Vector3(3 + HalfWall, 2, z));
      AssertBox(fillers[1], new Vector3(3, 1, z), new Vector3(3 + HalfWall, 2, z + HalfSlab));
      LilPieceMaterials Beside(ushort slab) => new(plan.WallFinish, plan.WallFinish, slab);
      var expected = z == 0 ? (Beside(plan.Bottom), LilPieceMaterials.All(plan.Top)) : (LilPieceMaterials.All(plan.Bottom), Beside(plan.Top));
      Assert.Equal(expected, (fillers[0].Finishes, fillers[1].Finishes));
    }

    [Fact]
    public void ForEdge_WallEndAtACornerPassage_FillsTheCorner_ContinuingBothWalls()
    {
      // Arrange: A passage at the corner (3, 3); the wall in line with it has a finish of its own outside.
      var plan = new HousePlan(HousePlan.House(), Passage(3, 2));
      var outside = plan.Editor.AddFinish("outside");
      foreach (var z in new[] { -2, -1 })
        plan.Editor.SetFace(1, HousePlan.X(3, 1, z), new LilFace(plan.WallType, plan.WallFinish, outside, 0));

      // Act: Fillers of the upper half of the wall end.
      var fillers = NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(3, 3, -1), EnDimension.Z);

      // Assert: The wall goes on to the corner's outer side, up to the roof's rim on one half and to its plane on the
      // other, as at a whole corner; its outer face continues the wall in line.
      Assert.True(fillers.Count == 2, $"{fillers.Count} fillers.");
      AssertBox(fillers[0], new Vector3(3, 3 - HalfWall, -1), new Vector3(3 + HalfWall, 3, -HalfSlab));
      AssertBox(fillers[1], new Vector3(3, 3, -1), new Vector3(3 + HalfWall, 3 + HalfWall, 0));
      Assert.All(fillers, filler => Assert.Equal(new LilPieceMaterials(outside, plan.WallFinish, outside), filler.Finishes));
    }

    /// <summary>Missing walls by name, and whether the corner at (3, 3) has no support.</summary>
    private static (LilFaceRef[] Gaps, bool NoSupport) Gap(string name) => name switch
    {
      "passage" => (Passage(3, 1), false),
      "corner passage" => (Passage(3, 2), false),
      "open corner" => (OpenCorner, true),
      "open corner, 3 blocks" => ([.. OpenCorner, .. Passage(3, 1)], true),
      _ => throw new ArgumentOutOfRangeException(nameof(name), name, "No such gap."),
    };

    [Theory]
    [InlineData("passage")]
    [InlineData("corner passage")]
    [InlineData("open corner")]
    [InlineData("open corner, 3 blocks")]
    public void Fillers_GapInAWall_LeavesTheRimsLevel_WithoutAddingAPost(string name)
    {
      // Arrange: The house with the gap, and the whole house.
      var (gaps, noSupport) = Gap(name);
      var boxes = Boxes(new HousePlan(HousePlan.House(), gaps));
      var whole = Boxes(new HousePlan(HousePlan.House(), []));
      for (var x = -0.47f; x < 3.5f; x += 0.06f)
      for (var y = -0.47f; y < 3.5f; y += 0.06f)
      {
        // Act/Assert: Within both slabs' thickness it is solid exactly where the whole house is.
        foreach (var z in new[] { -2 - HalfSlab + 0.01f, -2 + HalfSlab - 0.01f, -HalfSlab + 0.01f, HalfSlab - 0.01f })
          Assert.True(IsSolid(whole, new Vector3(x, y, z)) == IsSolid(boxes, new Vector3(x, y, z)), $"The slab's outline differs at ({x}, {y}, {z}).");

        // Assert: Between the slabs nothing stands where the whole house has nothing, and nothing stands at an open corner.
        var between = new Vector3(x, y, -0.9f);
        var isSolid = IsSolid(boxes, between);
        Assert.False(isSolid && !IsSolid(whole, between), $"Something stands at {between}.");
        if (noSupport) Assert.False(isSolid && x > 2.01f && y > 2.01f, $"A post at {between}.");

        // Assert: The corner is whole beside a passage, next to the wall that ends there.
        if (!noSupport && MathF.Max(MathF.Abs(x - 3), MathF.Abs(y - 3)) < HalfWall - 0.01f) Assert.True(isSolid, $"The corner is open at {between}.");
      }
    }

    /// <summary>A house with a corner passage of which only the threshold or only the roof has a free rim, without its gap.</summary>
    private static IEnumerable<LilFaceRef> HalfClosed(string name) => name switch
    {
      "upper storey" => HousePlan.House().Concat(HousePlan.Walls(0, 1)),
      "terrace" => HousePlan.House().Concat(Enumerable.Range(0, 3).Select(y => HousePlan.Z(3, y, -2))),
      "low wall" => HousePlan.House(),
      _ => throw new ArgumentOutOfRangeException(nameof(name), name, "No such house."),
    };

    [Theory]
    [InlineData("upper storey")]
    [InlineData("terrace")]
    [InlineData("low wall")]
    public void Fillers_CornerPassageWithOneFreeRim_LeaveTheCornerWhole(string name)
    {
      // Arrange: The house with the passage at the corner (3, 3), above a low wall only its upper block; and the whole house.
      var house = HalfClosed(name).ToList();
      var boxes = Boxes(new HousePlan(house, name == "low wall" ? [HousePlan.X(3, 2, -1)] : Passage(3, 2)));
      var whole = Boxes(new HousePlan(house, []));
      for (var z = -2.25f; z < 1.2f; z += 0.1f)
      for (var x = 3 - HalfWall + 0.03f; x < 3.5f; x += 0.06f)
      for (var y = 3 - HalfWall + 0.03f; y < 3.5f; y += 0.06f)
      {
        // Act/Assert: The corner is solid from bottom to top exactly where the whole house is.
        var point = new Vector3(x, y, z);
        Assert.True(IsSolid(whole, point) == IsSolid(boxes, point), $"{name}: the corner differs at {point}.");
      }
    }

    [Fact]
    public void Fillers_CanopyOnSingleBlocks_FillOnlyTheCornerBetweenThem()
    {
      // Arrange: A roof on two single wall blocks, at (3, 1) and (1, 3).
      LilFaceRef[] posts = [.. Passage(3, 1), HousePlan.Y(1, 3, -2), HousePlan.Y(1, 3, -1)];
      var walls = HousePlan.Walls(-2, 2).ToList();
      var boxes = Boxes(new HousePlan(walls.Concat(HousePlan.SlabOn(0)), walls.Except(posts)));

      // Act/Assert: The rim reaches out from block to block round the corner, the corner's square included.
      foreach (var (x, y) in new[] { (3.1f, 1.5f), (3.1f, 2.5f), (3.1f, 3.1f), (2.5f, 3.1f), (1.5f, 3.1f) })
        Assert.True(IsSolid(boxes, new Vector3(x, y, 0.1f)), $"The rim steps back at ({x}, {y}).");

      // Assert: Nowhere else.
      foreach (var (x, y) in new[] { (3.1f, 0.5f), (0.5f, 3.1f), (-0.1f, 1.5f), (1.5f, -0.1f), (-0.1f, -0.1f), (3.1f, -0.1f), (-0.1f, 3.1f) })
        Assert.False(IsSolid(boxes, new Vector3(x, y, 0.1f)), $"A rim at ({x}, {y}).");

      // Assert: No post under the corner.
      foreach (var offset in new[] { -0.1f, 0.1f })
        Assert.False(IsSolid(boxes, new Vector3(3 + offset, 3 + offset, -1)), "A post stands under the corner.");
    }

    [Theory]
    [InlineData(1, 1, false)]
    [InlineData(1, 1, true)]
    [InlineData(2, 3, false)]
    [InlineData(4, 4, true)]
    [InlineData(2, 5, false)]
    [InlineData(5, 1, true)]
    public void Fillers_RoofHoleWhereTwoWallsMeet_LeaveARectangle(int sizeX, int sizeY, bool isThin)
    {
      // Arrange: A hole from (2, 2) in a roof; two walls under it meet at the hole's corner, the one on x = 2 thin or not.
      LilFaceRef[] walls = [HousePlan.X(2, 0, -1), HousePlan.X(2, 1, -1), HousePlan.Y(0, 2, -1), HousePlan.Y(1, 2, -1)];
      var plan = new HousePlan(HousePlan.SlabOn(0, sizeX + 3, sizeY + 3).Concat(walls),
        HousePlan.SlabOn(0, sizeX, sizeY).Select(face => HousePlan.Z(face.Cell.X + 2, face.Cell.Y + 2, 0)));
      if (isThin) foreach (var wall in walls[..2]) plan.Set(wall, thin: true);
      var (fillers, panels, boxes) = (All(plan), Panels(plan), Boxes(plan));
      // A side longer than 4 blocks stays; the other one then hides the corner alone.
      var minX = sizeY > GapFaces.MaxLength ? 2 : 2 + (isThin ? HousePlan.ThinWall / 2 : HalfWall);
      var minY = sizeX > GapFaces.MaxLength ? 2 : 2 + HalfWall;

      // Act/Assert: Within the roof's thickness the sides at the walls' corner move in as far as the corner does, the
      // others stay.
      for (var x = 2.02f; x < 2 + sizeX; x += 0.06f)
      for (var y = 2.02f; y < 2 + sizeY; y += 0.06f)
      foreach (var z in new[] { -HalfSlab + 0.01f, HalfSlab - 0.01f })
        Assert.True((x < minX || y < minY) == IsSolid(boxes, new Vector3(x, y, z)), $"The hole's shape differs at ({x}, {y}, {z}).");

      // Assert: No filler overlaps a panel or another filler.
      for (var i = 0; i < fillers.Count; i++)
      {
        foreach (var panel in panels) AssertApart(fillers[i], panel.Min, panel.Max, "Roof hole");
        for (var j = 0; j < i; j++) AssertApart(fillers[i], fillers[j].Min, fillers[j].Max, "Roof hole");
      }
    }

    [Theory]
    [InlineData(1, 1, false)]
    [InlineData(1, 1, true)]
    [InlineData(2, 2, false)]
    [InlineData(4, 3, true)]
    [InlineData(5, 2, false)]
    [InlineData(1, 4, false)]
    public void Fillers_WallHoleWhereAFloorAndAWallMeet_LeaveARectangle(int sizeY, int sizeZ, bool isThin)
    {
      // Arrange: The hole; a side that is too long stays, the other one then hides the joint alone.
      var plan = HousePlan.WallHole(sizeY, sizeZ, isThin);
      var (fillers, panels, boxes) = (All(plan), Panels(plan), Boxes(plan));
      var minY = sizeZ > GapFaces.MaxHeight ? 2 : 2 + (isThin ? HousePlan.ThinWall / 2 : HalfWall);
      var minZ = sizeY > GapFaces.MaxLength ? -4 : -4 + HalfSlab;

      // Act/Assert: Within the wall's thickness the two sides at the joint move in as far as it does, the others stay.
      for (var y = 2.02f; y < 2 + sizeY; y += 0.06f)
      for (var z = -3.98f; z < -4 + sizeZ; z += 0.06f)
      foreach (var x in new[] { 3 - HalfWall + 0.01f, 3 + HalfWall - 0.01f })
        Assert.True((y < minY || z < minZ) == IsSolid(boxes, new Vector3(x, y, z)), $"The hole's shape differs at ({x}, {y}, {z}).");

      // Assert: No filler overlaps a panel or another filler.
      for (var i = 0; i < fillers.Count; i++)
      {
        foreach (var panel in panels) AssertApart(fillers[i], panel.Min, panel.Max, "Wall hole");
        for (var j = 0; j < i; j++) AssertApart(fillers[i], fillers[j].Min, fillers[j].Max, "Wall hole");
      }
    }

    [Fact]
    public void ForEdge_WallHoleWithAThinnerFloorBehindIt_TakesTheHolesSideBeforeTheMissingFloor()
    {
      // Arrange: A hole whose side starts at a thick floor, where the floor is missing behind it with thin floor around.
      var plan = HousePlan.WallHole(1, 1);
      foreach (var slab in new[] { HousePlan.Z(1, 2, -4), HousePlan.Z(2, 3, -4) }) plan.Set(slab, thin: true);
      var faces = plan.Space.CreateAccessor();
      Assert.True(HoleSides.TryGetPanel(plan.Map, ref faces, new LilPoint(3, 2, -4), EnDimension.Y, EnDimension.X, out _, out var half) && half == HalfSlab,
        $"Hole's side: {half}.");

      // Act: Fillers of the hole's lower edge at the joint.
      var fillers = NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(3, 2, -4), EnDimension.Y);

      // Assert: As thick as the floor in line with the side, so the hole stays a rectangle.
      Assert.True(fillers.Count > 0, "Nothing is filled.");
      Assert.All(fillers, filler => Assert.Equal(-4 + HalfSlab, filler.Max.Z, 4));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    public void Fillers_GapUnderFourSlabs_OneThicker_LeaveItsCornerWhole(int quarterX, int quarterY)
    {
      // Arrange: Two walls cross at (2, 2) under a roof of which one quarter is thicker; the upper blocks round the crossing
      // are missing, and in a second house they are there.
      var walls = (from i in Enumerable.Range(0, 4) from z in Enumerable.Range(-2, 2)
        from face in new[] { HousePlan.X(2, i, z), HousePlan.Y(i, 2, z) } select face).ToList();
      LilFaceRef[] gaps = [HousePlan.X(2, 1, -1), HousePlan.X(2, 2, -1), HousePlan.Y(1, 2, -1), HousePlan.Y(2, 2, -1)];
      List<(Vector3 Min, Vector3 Max)> Build(LilFaceRef[] missing)
      {
        var plan = new HousePlan(walls.Concat(HousePlan.SlabOn(0, 4, 4)), missing);
        foreach (var slab in HousePlan.SlabOn(0, 4, 4).Where(slab => slab.Cell.X / 2 != quarterX || slab.Cell.Y / 2 != quarterY)) plan.Set(slab, thin: true);
        return Boxes(plan);
      }
      var (boxes, whole) = (Build(gaps), Build([]));
      // Toward the thick quarter from the crossing.
      var (signX, signY) = (2 * quarterX - 1, 2 * quarterY - 1);

      // Act/Assert: Within the thick quarter's thickness both are the same, below the thin ones up to the walls' other side.
      for (var x = 1.03f; x < 3; x += 0.06f)
      for (var y = 1.03f; y < 3; y += 0.06f)
      foreach (var z in new[] { -HalfSlab + 0.01f, HalfSlab - 0.01f })
        if (z > 0 || (x - 2) * signX > -HousePlan.Wall / 2 && (y - 2) * signY > -HousePlan.Wall / 2)
          Assert.True(IsSolid(whole, new Vector3(x, y, z)) == IsSolid(boxes, new Vector3(x, y, z)), $"The roof differs at ({x}, {y}, {z}).");
      Assert.True(IsSolid(boxes, new Vector3(2 - 0.1f * signX, 2 - 0.1f * signY, HalfSlab - 0.01f)), "The thick quarter's corner is missing.");
    }

    [Fact]
    public void Cells_FaceChangeOutsideThem_NeverAffectsAFillerOfAWallHole()
    {
      // Arrange: The largest wall hole whose sides are both filled; its fillers.
      var plan = HousePlan.WallHole(4, 3);
      var before = All(plan);
      var (farAcross, farAbove) = (0, 0);
      for (var z = -5; z <= 0; z++)
      for (var y = 0; y <= 7; y++)
      foreach (var face in new[] { HousePlan.X(3, y, z), HousePlan.Y(2, y, z), HousePlan.Z(2, y, z) })
      {
        // Act: Add or remove one face, then undo it.
        var wasSet = plan.IsSet(face);
        if (wasSet) plan.Clear(face);
        else plan.Set(face);
        var after = All(plan);
        if (wasSet) plan.Set(face);
        else plan.Clear(face);

        // Assert: Every filler that is gone, new or different has the changed cell in its box, so a realizer redoes it.
        foreach (var filler in before.Except(after).Concat(after.Except(before)))
        {
          Assert.True(filler.Cells.Contains(face.Cell), $"{filler} changed with {face}.");
          if (MathF.Abs(filler.Min.Y - face.Cell.Y) > 3) farAcross++;
          if (MathF.Abs(filler.Min.Z - face.Cell.Z) > 2) farAbove++;
        }
      }

      // Assert: Some changed fillers lay far from the face, across and above.
      Assert.True(farAcross > 0 && farAbove > 0, $"Only {farAcross} and {farAbove} fillers changed at a distance across and above.");
    }

    [Fact]
    public void Cells_FaceChangeOutsideThem_NeverAffectsAFillerOfARoofHole()
    {
      // Arrange: The largest hole whose sides are filled, at two walls' corner; its fillers.
      LilFaceRef[] walls = [HousePlan.X(2, 0, -1), HousePlan.X(2, 1, -1), HousePlan.Y(0, 2, -1), HousePlan.Y(1, 2, -1)];
      var plan = new HousePlan(HousePlan.SlabOn(0, 7, 7).Concat(walls),
        HousePlan.SlabOn(0, 4, 4).Select(face => HousePlan.Z(face.Cell.X + 2, face.Cell.Y + 2, 0)));
      var before = All(plan);
      var far = 0;
      for (var y = 0; y <= 7; y++)
      for (var x = 0; x <= 7; x++)
      foreach (var face in new[] { HousePlan.Z(x, y, 0), HousePlan.X(x, y, -1), HousePlan.Y(x, y, -1) })
      {
        // Act: Add or remove one face, then undo it.
        var wasSet = plan.IsSet(face);
        if (wasSet) plan.Clear(face);
        else plan.Set(face);
        var after = All(plan);
        if (wasSet) plan.Set(face);
        else plan.Clear(face);

        // Assert: Every filler that is gone, new or different has the changed cell in its box, so a realizer redoes it.
        foreach (var filler in before.Except(after).Concat(after.Except(before)))
        {
          Assert.True(filler.Cells.Contains(face.Cell), $"{filler} changed with {face}.");
          if (MathF.Abs(filler.Min.X - face.Cell.X) > 3 || MathF.Abs(filler.Min.Y - face.Cell.Y) > 3) far++;
        }
      }

      // Assert: Some changed fillers lay more than three cells from the face.
      Assert.True(far > 5, $"Only {far} fillers changed at a distance.");
    }

    [Fact]
    public void Cells_ReachAlongZ_ForFillersThatFollowedAWallEnd_OrAskedForAWallBesideTheirSlab()
    {
      // Arrange: A passage at the corner.
      var plan = new HousePlan(HousePlan.House(), Passage(3, 2));

      // Act: A filler of the rim and one of the wall's end.
      var rim = NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(3, 2, 0), EnDimension.Y)[0];
      var end = NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(3, 3, -1), EnDimension.Z)[0];

      // Assert: Both depend on cells farther along X and Y, and above and below: the rim's wall missing below may be closed
      // there, the wall's end followed there.
      var (rimCells, endCells) = (NotchFillers.EdgeCells(new LilPoint(3, 2, 0), EnDimension.Y), NotchFillers.EdgeCells(new LilPoint(3, 3, -1), EnDimension.Z));
      Assert.Equal((rimCells.Min.Z - GapFaces.MaxHeight, rimCells.Size.Z + 2 * GapFaces.MaxHeight), (rim.Cells.Min.Z, rim.Cells.Size.Z));
      Assert.True(rim.Cells.Min.X <= rimCells.Min.X - GapFaces.MaxLength, $"{rim.Cells}");
      Assert.Equal((endCells.Min.Z - GapFaces.MaxHeight, endCells.Size.Z + 2 * GapFaces.MaxHeight), (end.Cells.Min.Z, end.Cells.Size.Z));
    }

    [Fact]
    public void Cells_FaceChangeOutsideThem_NeverAffectsAFiller()
    {
      var (farAcross, farAbove) = (0, 0);
      for (var seed = 0; seed < 200; seed++)
      {
        // Arrange: A random house with gaps, every other one with a passage at the corner (5, 5); its fillers.
        var random = new Random(seed);
        var isCornerPassage = seed % 2 == 0;
        var height = isCornerPassage ? 3 : random.Next(1, 5);
        var plan = HousePlan.Random(random, height, thinSlabs: true);
        for (var z = -height; isCornerPassage && z < 0; z++)
        {
          plan.Clear(HousePlan.X(5, 4, z));
          plan.Set(HousePlan.X(5, 3, z));
          plan.Set(HousePlan.Y(4, 5, z));
        }
        var before = All(plan);

        // Act: Add or remove one face, or make a wall thin; by a corner passage, one of the faces round its top or foot.
        var changed = HousePlan.RandomFace(random, height);
        if (isCornerPassage)
        {
          var isTop = random.Next(2) == 0;
          changed = random.Next(2) == 0 ? HousePlan.Z(4, 4, isTop ? 0 : -height) : HousePlan.X(5, 3, isTop ? -1 : -height);
        }
        if (!plan.IsSet(changed)) plan.Set(changed);
        else if (random.Next(3) == 0) plan.Set(changed, thin: true);
        else plan.Clear(changed);
        var after = All(plan);

        // Assert: Every filler that is gone, new or different has the changed cell in its box, so a realizer redoes it.
        foreach (var filler in before.Except(after).Concat(after.Except(before)))
        {
          Assert.True(filler.Cells.Contains(changed.Cell), $"Seed {seed}: {filler} changed with {changed}.");
          if (MathF.Abs(filler.Min.X - changed.Cell.X) > 2 || MathF.Abs(filler.Min.Y - changed.Cell.Y) > 2) farAcross++;
          if (MathF.Abs(filler.Min.Z - changed.Cell.Z) > 2) farAbove++;
        }
      }

      // Assert: Many changed fillers lay more than two cells from the face, across and above.
      Assert.True(farAcross > 20 && farAbove > 20, $"Only {farAcross} and {farAbove} fillers changed at a distance across and above.");
    }

    /// <summary>Assert that a filler shares no volume with a box.</summary>
    private static void AssertApart(NotchFiller filler, Vector3 min, Vector3 max, string what)
    {
      var shared = Vector3.Min(filler.Max, max) - Vector3.Max(filler.Min, min);
      Assert.False(shared.X > Tolerance && shared.Y > Tolerance && shared.Z > Tolerance, $"{what}: {filler} overlaps {min}..{max}.");
    }

    [Fact]
    public void Fillers_RandomHouses_CoverEveryCore_AndOverlapNothing()
    {
      var (rims, ends, steps) = (0, 0, 0);
      for (var seed = 0; seed < 60; seed++)
      {
        // Arrange: A random house with gaps; its fillers and panels.
        var random = new Random(seed);
        var plan = HousePlan.Random(random, random.Next(1, 5), thinSlabs: seed % 2 == 0);
        var fillers = All(plan);
        var panels = Panels(plan);

        // Assert: No filler overlaps a panel or another filler.
        for (var i = 0; i < fillers.Count; i++)
        {
          foreach (var panel in panels) AssertApart(fillers[i], panel.Min, panel.Max, $"Seed {seed}");
          for (var j = 0; j < i; j++) AssertApart(fillers[i], fillers[j].Min, fillers[j].Max, $"Seed {seed}");
        }

        // Act/Assert: The core of every edge is solid, its extents taken from the panels on its planes, or from what a
        // gap beside it stands in for.
        var boxes = Boxes(plan);
        var faces = plan.Space.CreateAccessor();
        foreach (var start in Vertices())
        foreach (var axis in NotchFillers.Axes)
        {
          var (b, c) = axis switch
          {
            EnDimension.X => (EnDimension.Y, EnDimension.Z), EnDimension.Y => (EnDimension.X, EnDimension.Z), _ => (EnDimension.X, EnDimension.Y),
          };
          var halfB = MathF.Max(Half(plan, start, b), Half(plan, start.Move(c, -1), b));
          var halfC = MathF.Max(Half(plan, start, c), Half(plan, start.Move(b, -1), c));
          if (axis != EnDimension.Z && halfB == 0 && GapRuns.TryGetRimWall(plan.Map, ref faces, start, axis, out _, out halfB)) rims++;
          if (axis == EnDimension.Z && (halfB == 0 || halfC == 0) && GapRuns.TryGetEndWall(plan.Map, ref faces, start, out _, out var end))
          {
            ends++;
            if (halfB == 0) halfB = end;
            else halfC = end;
          }
          if ((halfB == 0) != (halfC == 0))
          {
            // A step, or an end that the two above leave: a gap in the plane without a panel.
            var (present, missing) = halfB == 0 ? (c, b) : (b, c);
            var (minusHalf, plusHalf) = (Half(plan, start.Move(missing, -1), present), Half(plan, start, present));
            if (MathF.Abs(minusHalf - plusHalf) > Tolerance && (present != EnDimension.Z || minusHalf > 0 && plusHalf > 0))
            {
              MissingBlocks.TryGetPanel(plan.Map, ref faces, start.Move(present, -1), missing, out _, out var one);
              MissingBlocks.TryGetPanel(plan.Map, ref faces, start, missing, out _, out var other);
              if (one + other == 0 && minusHalf * plusHalf == 0)
                GapRuns.TryGetPanel(plan.Map, ref faces, start, axis, present, EnCrossingSides.Both, out _, out one);
              if (halfB == 0) halfB = MathF.Max(one, other);
              else halfC = MathF.Max(one, other);
              if (one + other > 0) steps++;
            }
          }
          if (halfB == 0 || halfC == 0) continue;
          foreach (var along in new[] { 0.02f, 0.13f, 0.5f, 0.87f, 0.98f })
          foreach (var offsetB in new[] { -0.97f, -0.3f, 0.45f, 0.97f })
          foreach (var offsetC in new[] { -0.97f, -0.3f, 0.45f, 0.97f })
          {
            var point = new Vector3(start.X, start.Y, start.Z) + Unit(axis) * along + Unit(b) * offsetB * halfB + Unit(c) * offsetC * halfC;
            Assert.True(IsSolid(boxes, point), $"Seed {seed}: a gap at {point} (edge along {axis} at {start}).");
          }
        }
      }

      // Assert: The sweep tried many rims, wall ends and steps at a gap.
      Assert.True(rims > 50 && ends > 10 && steps > 50, $"Only {rims} rims, {ends} wall ends and {steps} others at a gap were tried.");
    }
  }

  /// <summary>Finishes of fillers beside slabs: the wall's where one is missing, else the slab's.</summary>
  public sealed class FinishTests
  {
    /// <summary>
    /// A short name of a filler's finishes: the slab's bottom or top on every side, a wall's on the sides of those, or the
    /// wall's all round; else the finishes themselves.
    /// </summary>
    private static string Name(HousePlan plan, LilPieceMaterials finishes)
    {
      if (finishes == LilPieceMaterials.All(plan.Bottom)) return "bottom";
      if (finishes == LilPieceMaterials.All(plan.Top)) return "top";
      if (finishes == new LilPieceMaterials(plan.WallFinish, plan.WallFinish, plan.Bottom)) return "wall, bottom";
      if (finishes == new LilPieceMaterials(plan.WallFinish, plan.WallFinish, plan.Top)) return "wall, top";
      return finishes == LilPieceMaterials.All(plan.WallFinish) ? "wall" : $"{finishes}";
    }

    /// <summary>A parapet on the roof along x = 3 and y = 4, open round their corner, 1 block along each side.</summary>
    private static IEnumerable<LilFaceRef> CornerParapet() =>
      Enumerable.Range(0, 3).Select(y => HousePlan.X(3, y, 0)).Concat(Enumerable.Range(0, 2).Select(x => HousePlan.Y(x, 4, 0)));

    /// <summary>
    /// A house by name, with its gaps: 4 cells along Y and 4 high unless the name asks for more length, some with another
    /// storey or a parapet on it.
    /// </summary>
    private static HousePlan Plan(string name)
    {
      var house = HousePlan.House(sizeY: 4, height: 4).ToList();
      var storeys = house.Concat(HousePlan.Walls(0, 2, sizeY: 4)).Concat(HousePlan.SlabOn(2, 3, 4)).ToList();
      LilFaceRef[] Row(int z, int from, int count) => [.. Enumerable.Range(from, count).Select(y => HousePlan.X(3, y, z))];
      return name switch
      {
        "whole" => new(house, []),
        "under the roof" => new(house, Row(-1, 1, 2)),
        "on the floor" => new(house, Row(-4, 1, 2)),
        "at the house's corner" => new(house, Row(-1, 3, 1)),
        "open corner" => new(house, [HousePlan.X(3, 3, -1), HousePlan.Y(2, 4, -1)]),
        "whole side" => new(house, Row(-1, 0, 4)),
        "under an upper floor" => new(storeys, Row(-1, 1, 2)),
        "on an upper floor" => new(storeys, Row(0, 1, 2)),
        "on an upper floor with a hole in it" => new(storeys, [.. Row(0, 1, 2), HousePlan.Z(2, 2, 0)]),
        "roof gone beside the wall" => new(house, [HousePlan.Z(2, 1, 0), HousePlan.Z(2, 2, 0)]),
        "parapet with a long gap" => new(HousePlan.House(sizeY: 8).Concat([HousePlan.X(3, 0, 0), HousePlan.X(3, 7, 0)]), []),
        "parapet with a short gap" => new(house.Concat([HousePlan.X(3, 0, 0), HousePlan.X(3, 3, 0)]), []),
        "parapet with a short gap under a canopy" => new(house.Concat([HousePlan.X(3, 0, 0), HousePlan.X(3, 3, 0)]).Concat(HousePlan.SlabOn(1, 4, 4)), []),
        "parapet open round the corner" => new(house.Concat(CornerParapet()), []),
        "parapet open round the corner under a canopy" => new(house.Concat(CornerParapet()).Concat(HousePlan.SlabOn(1, 4, 5)), []),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "No such plan."),
      };
    }

    [Theory]
    // At the edge of the slab on z, along the facade on x = 3 at y: the fillers' finishes under it and on it; empty for none.
    [InlineData("whole", 0, 1, "", "top")]
    [InlineData("whole", -4, 1, "bottom", "")]
    [InlineData("under the roof", 0, 1, "wall, bottom", "top")]
    [InlineData("under the roof", 0, 2, "wall, bottom", "top")]
    [InlineData("under the roof", 0, 0, "", "top")]
    [InlineData("on the floor", -4, 1, "bottom", "wall, top")]
    [InlineData("at the house's corner", 0, 3, "wall, bottom", "top")]
    [InlineData("open corner", 0, 3, "wall, bottom", "top")]
    [InlineData("whole side", 0, 1, "", "")]
    [InlineData("under an upper floor", 0, 1, "wall, bottom", "")]
    [InlineData("on an upper floor", 0, 2, "", "wall, top")]
    [InlineData("on an upper floor with a hole in it", 0, 1, "", "wall, top")]
    [InlineData("on an upper floor with a hole in it", 0, 2, "", "wall, top")]
    [InlineData("roof gone beside the wall", 0, 1, "", "top")]
    [InlineData("parapet with a long gap", 0, 3, "", "top")]
    [InlineData("parapet with a short gap", 0, 1, "", "top")]
    [InlineData("parapet with a short gap under a canopy", 0, 1, "", "wall, top")]
    public void ForEdge_SlabsEdgeInAFacade_TakesTheWallsFinishWhereItIsMissing(string name, int z, int y, string under, string on)
    {
      // Arrange: The named house.
      var plan = Plan(name);

      // Act: The fillers on the facade's outer half.
      var fillers = NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(3, y, z), EnDimension.Y).Where(filler => filler.Max.X > 3).ToList();

      // Assert: One finish under the slab's plane and one on it.
      foreach (var (expected, isUnder) in new[] { (under, true), (on, false) })
      {
        var names = string.Join("; ", fillers.Where(filler => filler.Min.Z < z == isUnder).Select(filler => Name(plan, filler.Finishes)).Distinct());
        Assert.True(expected == names, $"{name}, {(isUnder ? "under" : "on")} {z}: '{names}', expected '{expected}'.");
      }
    }

    [Theory]
    // Plans by name; whether the corner's fillers above the roof go on from the parapet's walls.
    [InlineData("parapet open round the corner", false)]
    [InlineData("parapet open round the corner under a canopy", true)]
    public void ForVertex_ParapetOpenRoundTheCorner_TakesTheWallsFinish_OnlyWhereClosedAbove(string name, bool isClosed)
    {
      // Arrange: The named house.
      var plan = Plan(name);

      // Act: The octant outside the house's corner, above the roof's plane.
      var fillers = NotchFillers.ForVertex(plan.Map, plan.Space, new LilPoint(3, 4, 0)).Where(filler => filler.Min is { X: >= 3, Y: >= 4, Z: >= 0 }).ToList();

      // Assert: A gap in the parapet where the canopy closes it, else the roof's edge, roof-colored all round.
      var expected = isClosed ? new LilPieceMaterials(plan.WallFinish, plan.WallFinish, plan.Top) : LilPieceMaterials.All(plan.Top);
      Assert.NotEmpty(fillers);
      Assert.All(fillers, filler => Assert.True(filler.Finishes == expected, $"{name}: {Name(plan, filler.Finishes)}."));
    }

    [Fact]
    public void ForVertex_OpenCorner_ContinuesEachWallBelowTheRoofOnly()
    {
      // Arrange: An open corner under the roof; the walls that lead to it have finishes of their own.
      var plan = Plan("open corner");
      var (onX, onY) = (plan.Editor.AddFinish("on x"), plan.Editor.AddFinish("on y"));
      plan.Editor.SetFace(1, HousePlan.X(3, 2, -1), new LilFace(plan.WallType, plan.WallFinish, onX, 0));
      plan.Editor.SetFace(1, HousePlan.Y(1, 4, -1), new LilFace(plan.WallType, plan.WallFinish, onY, 0));

      // Act: The fillers outside the house's corner, on both sides of the roof's plane.
      var fillers = NotchFillers.ForVertex(plan.Map, plan.Space, new LilPoint(3, 4, 0)).Where(filler => filler.Min is { X: >= 3, Y: >= 4 }).ToList();

      // Assert: The corner square under the roof's plane goes on from both walls, the one above it from the roof.
      Assert.Equal(new LilPieceMaterials(onX, onY, plan.Bottom), Assert.Single(fillers, filler => filler.Max.Z <= 0).Finishes);
      Assert.Equal(LilPieceMaterials.All(plan.Top), Assert.Single(fillers, filler => filler.Min.Z >= 0).Finishes);
    }

    [Fact]
    public void ForEdge_RoofHoleWhereTwoWallsMeet_StaysTheRoofs()
    {
      // Arrange: A roof hole whose sides are filled for the post of two walls under it.
      var plan = new HousePlan(HousePlan.SlabOn(0, 4, 4).Concat([HousePlan.X(2, 0, -1), HousePlan.X(2, 1, -1), HousePlan.Y(0, 2, -1), HousePlan.Y(1, 2, -1)]),
        [HousePlan.Z(2, 2, 0)]);

      // Act: Fillers of the hole's side on x = 2.
      var fillers = NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(2, 2, 0), EnDimension.Y);

      // Assert: No wall is missing there, so nothing but roof shows in the hole.
      Assert.Equal(["bottom", "top"], fillers.Select(filler => Name(plan, filler.Finishes)));
    }
  }

  /// <summary>
  /// The same hole on every plane: a panel on x = 0 is holed beside the edge x = y = 0, where a panel on y = 0 ends.
  /// </summary>
  public sealed class HoleByPlaneTests
  {
    /// <summary>Size of the panels, in cells.</summary>
    private const int Size = 7;

    /// <summary>Thicknesses of the panels, meters.</summary>
    private const float Thick = 0.4f, Thin = 0.2f;

    /// <summary>Faces of a panel on a plane, from 0 along its other axes or from a minimum along the first.</summary>
    private static IEnumerable<LilFaceRef> Panel(EnDimension normal, int plane, int first = 0) =>
      from i in Enumerable.Range(first, Size) from j in Enumerable.Range(0, Size)
      select normal switch { EnDimension.X => HousePlan.X(plane, i, j), EnDimension.Y => HousePlan.Y(i, plane, j), _ => HousePlan.Z(i, j, plane) };

    /// <summary>Panels of a scene by name, each with its thickness.</summary>
    private static IEnumerable<(LilFaceRef Face, float Thickness)> Scene(string name)
    {
      var corner = Panel(EnDimension.X, 0).Concat(Panel(EnDimension.Y, 0));
      return name switch
      {
        "corner" => corner.Select(face => (face, Thick)),
        "box" => corner.Concat(Panel(EnDimension.Z, 0)).Concat(Panel(EnDimension.Z, Size)).Concat(Panel(EnDimension.X, Size)).Concat(Panel(EnDimension.Y, Size))
          .Select(face => (face, Thick)),
        "tee" => corner.Concat(Panel(EnDimension.X, 0, -Size)).Select(face => (face, Thick)),
        "step" => corner.Select(face => (face, Thick)).Concat(Panel(EnDimension.Y, 0, -Size).Select(face => (face, Thin))),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "No such scene."),
      };
    }

    [Theory]
    // Length along the edge from z, depth away from it from y; whether it is flush for a hole in a slab, in a wall at a slab, in a wall at a wall.
    [InlineData("corner", 2, 1, 0, 1, true, true, true)]
    [InlineData("corner", 2, 3, 0, 1, true, true, true)]
    [InlineData("corner", 2, 4, 0, 1, true, true, false)]
    [InlineData("corner", 1, 5, 0, 1, false, false, false)]
    [InlineData("corner", 2, 1, 0, 4, true, true, true)]
    [InlineData("corner", 2, 1, 0, 5, true, true, true)]
    [InlineData("corner", 2, 2, 0, 2, true, true, true)]
    [InlineData("corner", 2, 3, 0, 2, true, true, true)]
    [InlineData("corner", 2, 2, 0, 3, true, true, true)]
    [InlineData("corner", 1, 4, 0, 5, true, true, false)]
    [InlineData("box", 2, 1, 0, 1, true, true, true)]
    [InlineData("box", 2, 2, 0, 1, true, true, true)]
    [InlineData("box", 2, 4, 0, 1, true, true, false)]
    [InlineData("box", 0, 3, 0, 1, true, true, true)]
    [InlineData("box", 0, 2, 0, 2, true, true, true)]
    [InlineData("tee", 2, 1, 0, 1, true, true, true)]
    [InlineData("tee", 2, 1, -1, 2, true, true, true)]
    [InlineData("tee", 2, 3, -1, 2, true, true, true)]
    [InlineData("step", 2, 1, 0, 1, true, true, true)]
    [InlineData("step", 2, 0, 0, 1, true, true, true)]
    public void ForEdge_HoleBesideAnEdge_IsFlushOnEveryPlane(string scene, int fromZ, int length, int fromY, int depth, bool inSlab, bool atSlab, bool atWall)
    {
      var faces = Scene(scene).ToList();
      var missing = (from y in Enumerable.Range(fromY, depth) from z in Enumerable.Range(fromZ, length) select HousePlan.X(0, y, z)).ToHashSet();
      for (var variant = 0; variant < 2 * TurnedMap.Orientations; variant++)
      {
        // Arrange: The scene in an orientation, the hole open or cut.
        var map = new TurnedMap(variant / 2);
        foreach (var (face, thickness) in faces) map.Build([face], missing, variant % 2 != 0, thickness);
        var expected = map.Axis(EnDimension.X) == EnDimension.Z ? inSlab : map.Axis(EnDimension.Y) == EnDimension.Z ? atSlab : atWall;

        for (var z = fromZ; z < fromZ + Math.Max(length, 1); z++)
        {
          // Act: The edge's fillers and panels.
          var fillers = NotchFillers.ForEdge(map.Map, map.Space, map.Edge(new LilPoint(0, 0, z), EnDimension.Z), map.Axis(EnDimension.Z));
          bool IsSolid(float x, float y)
          {
            var point = map.Point(new Vector3(x, y, z + 0.5f));
            if (fillers.Any(box =>
              point.X > box.Min.X && point.X < box.Max.X && point.Y > box.Min.Y && point.Y < box.Max.Y && point.Z > box.Min.Z && point.Z < box.Max.Z))
              return true;
            float PanelAt(LilFaceRef face) => NotchFillers.PanelHalf(map.Map, map.Space.GetFace(map.Face(face)));
            return MathF.Abs(x) < PanelAt(HousePlan.X(0, y > 0 ? 0 : -1, z)) || MathF.Abs(y) < PanelAt(HousePlan.Y(x > 0 ? 0 : -1, 0, z));
          }

          // Assert: The whole cross-section where the two panels would meet is solid, or not all of it.
          float[] offsets = [-0.19f, -0.11f, -0.05f, 0.05f, 0.11f, 0.19f];
          var isFlush = offsets.All(x => offsets.All(y => IsSolid(x, y)));
          Assert.True(expected == isFlush, $"{scene}, variant {variant}, z {z}: {(isFlush ? "flush" : "a notch")}.");
        }
      }
    }

    /// <summary>A house of 4×4×5 cells on every plane: walls 0.5 m, floor and roof 0.4 m, in an orientation.</summary>
    private static TurnedMap House(int orientation, IReadOnlySet<LilFaceRef> missing)
    {
      var map = new TurnedMap(orientation);
      map.Build(HousePlan.Walls(-5, 5, 4, 4), missing, false, HousePlan.Wall);
      map.Build(HousePlan.SlabOn(-5, 4, 4).Concat(HousePlan.SlabOn(0, 4, 4)), missing, false, HousePlan.Slab);
      return map;
    }

    /// <summary>Whether a point of the scene lies in a panel or a filler.</summary>
    private static Func<Vector3, bool> Solid(TurnedMap map)
    {
      var boxes = new List<(Vector3 Min, Vector3 Max)>();
      for (var z = -6; z <= 6; z++)
      for (var y = -6; y <= 6; y++)
      for (var x = -6; x <= 6; x++)
      {
        var at = new LilPoint(x, y, z);
        boxes.AddRange(NotchFillers.ForVertex(map.Map, map.Space, at).Select(filler => (filler.Min, filler.Max)));
        foreach (var axis in NotchFillers.Axes)
        {
          boxes.AddRange(NotchFillers.ForEdge(map.Map, map.Space, at, axis).Select(filler => (filler.Min, filler.Max)));
          var half = NotchFillers.PanelHalf(map.Map, map.Space.GetFace(new LilFaceRef(at, axis)));
          var unit = axis switch { EnDimension.X => Vector3.UnitX, EnDimension.Y => Vector3.UnitY, _ => Vector3.UnitZ };
          if (half > 0) boxes.Add((new Vector3(x, y, z) - unit * half, new Vector3(x + 1, y + 1, z + 1) - unit + unit * half));
        }
      }
      return point =>
      {
        var placed = map.Point(point);
        return boxes.Any(box =>
          placed.X > box.Min.X && placed.X < box.Max.X && placed.Y > box.Min.Y && placed.Y < box.Max.Y && placed.Z > box.Min.Z && placed.Z < box.Max.Z);
      };
    }

    [Fact]
    public void Fillers_StripsMissingOnBothSidesOfACorner_LeaveThePanelAcrossThemWhole_OnEveryPlane()
    {
      // Arrange: Both walls missing beside the house's corner (4, 4), 1 wide from the floor to the roof.
      var missing = Enumerable.Range(-5, 5).SelectMany(z => new[] { HousePlan.X(4, 3, z), HousePlan.Y(3, 4, z) }).ToHashSet();
      var offsets = new[] { -0.95f, -0.4f, 0.4f, 0.95f };
      for (var orientation = 0; orientation < TurnedMap.Orientations; orientation++)
      {
        // Act: Panels and fillers of the house.
        var isSolid = Solid(House(orientation, missing));

        // Assert: The roof and the floor reach as far as over the walls, each side to its own wall's outer face; the corner
        // between them stays open.
        foreach (var z in new[] { 0, -5 })
        foreach (var along in new[] { 3.05f, 3.5f, 3.95f, 4.2f })
        foreach (var across in offsets)
        foreach (var up in offsets)
        {
          var (a, h) = (4 + across * HousePlan.Wall / 2, z + up * HousePlan.Slab / 2);
          Assert.True(isSolid(new Vector3(a, along, h)) && isSolid(new Vector3(along, a, h)), $"Orientation {orientation}: a notch at {along}, {a}, {h}.");
        }
        Assert.False(isSolid(new Vector3(4, 4, -2.5f)), $"Orientation {orientation}: a post stands in the open corner.");
      }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Fillers_HoleBesideAWall_LeavesItsEndWhole_OnEveryPlane(int depth)
    {
      // Arrange: A hole 3 long beside the wall on y = 4, a block away from floor and roof, 2 or 4 deep.
      var missing = (from y in Enumerable.Range(4 - depth, depth) from z in Enumerable.Range(-4, 3) select HousePlan.X(4, y, z)).ToHashSet();
      var offsets = new[] { -0.95f, -0.4f, 0.4f, 0.95f };
      for (var orientation = 0; orientation < TurnedMap.Orientations; orientation++)
      {
        // Act: Panels and fillers of the house.
        var isSolid = Solid(House(orientation, missing));

        // Assert: The wall's end is as whole as beside the wall that is missing.
        foreach (var z in new[] { -3.95f, -3.1f, -2.5f, -1.9f, -1.05f })
        foreach (var x in offsets)
        foreach (var y in offsets)
        {
          var point = new Vector3(4 + x * HousePlan.Wall / 2, 4 + y * HousePlan.Wall / 2, z);
          Assert.True(isSolid(point), $"Orientation {orientation}: a notch at {point}.");
        }
      }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ForEdge_TwoPanelsInLine_NothingMissingBeside_AddNothing(bool isUneven)
    {
      for (var orientation = 0; orientation < TurnedMap.Orientations; orientation++)
      {
        // Arrange: A panel on y = 0 going on past x = 0, as thick or thinner, and no other panel.
        var map = new TurnedMap(orientation);
        map.Build(Panel(EnDimension.Y, 0), new HashSet<LilFaceRef>(), false, Thick);
        map.Build(Panel(EnDimension.Y, 0, -Size), new HashSet<LilFaceRef>(), false, isUneven ? Thin : Thick);

        // Act/Assert: No filler where no panel is missing.
        var fillers = NotchFillers.ForEdge(map.Map, map.Space, map.Edge(new LilPoint(0, 0, 3), EnDimension.Z), map.Axis(EnDimension.Z));
        Assert.True(fillers.Count == 0, $"Orientation {orientation}: {fillers.Count} fillers.");
      }
    }
  }

  /// <summary>
  /// A wall corner rising from a slab's level beside the slab's free edge, as where an annex's roof meets the corner of a
  /// taller part: the corner's filler runs down to the slab's plane and the slab's edge filler stops at it.
  /// </summary>
  public sealed class WallCornerBesideSlabTests
  {
    /// <summary>
    /// The scene around the origin: the taller part at y &lt; 0 with its outer wall on x = 0 (z −1..1) and its wall on
    /// y = 0 above the roof (x −1..0, z 0..1); the annex at y 0..1 with its wall on x = 0 below the roof (z −1..0) and
    /// its roof on z = 0 (x −1..0).
    /// </summary>
    private static IEnumerable<(LilFaceRef Face, float Thickness)> Annex(float wall, float slab) =>
    [
      (HousePlan.X(0, -1, -1), wall), (HousePlan.X(0, -1, 0), wall), (HousePlan.X(0, 0, -1), wall),
      (HousePlan.Y(-1, 0, 0), wall), (HousePlan.Z(-1, 0, 0), slab),
    ];

    [Fact]
    public void Fillers_WallCornerRisingBesideARoofsEdge_KeepsTheWallCornerWhole()
    {
      // Arrange: The annex with the test types: X walls 0.2, Y walls 0.3, the roof 0.4 thick.
      var scene = new Scene();
      scene.Fill(new LilFaceRect(EnDimension.X, 0, -1, -1, 1, 2), scene.ThinWall, scene.OutX, scene.InX);
      scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, -1, 1, 1), scene.ThinWall, scene.OutX, scene.InX);
      scene.Fill(new LilFaceRect(EnDimension.Y, 0, -1, 0, 1, 1), scene.ThickWall, scene.OutY, scene.InY);
      scene.SlabAt(0, minX: -1, minY: 0);

      // Act: Fillers of the wall corner above the roof, and of the roof's edge beside it.
      var corner = Assert.Single(scene.Edge(Origin, EnDimension.Z));
      var edge = Assert.Single(scene.Edge(Origin, EnDimension.Y));

      // Assert: The corner reaches down to the roof's plane, in its walls' finishes.
      Assert.True(MathF.Abs(corner.Min.Z) < Tolerance, $"The corner starts at z {corner.Min.Z}.");
      Assert.True(corner.Finishes.M0 == scene.InX && corner.Finishes.M1 == scene.InY, $"The corner's finishes are {corner.Finishes}.");
      // Assert: The roof's edge starts past the corner, in the roof's top finish.
      AssertBox(edge, new Vector3(0, WallY / 2, 0), new Vector3(WallX / 2, edge.Max.Y, Slab / 2));
      Assert.True(edge.Finishes.M2 == scene.Top, $"The roof's edge has finishes {edge.Finishes}.");
    }

    [Fact]
    public void Fillers_WallCornerBesideASlabsEdge_OwnsTheirOverlap_AboveAndBelow_EitherWayRound()
    {
      for (var orientation = 0; orientation < TurnedMap.Orientations; orientation++)
      {
        // Arrange: The annex in every orientation that keeps Z upright; mirrored on Z, the corner goes down past a floor.
        var map = new TurnedMap(orientation);
        if (map.Axis(EnDimension.Z) != EnDimension.Z) continue;
        foreach (var (face, thickness) in Annex(HousePlan.Wall, HousePlan.Slab)) map.Set(face, thickness);

        // Act: Fillers of the wall corner and of the slab's edge.
        var corner = NotchFillers.ForEdge(map.Map, map.Space, map.Edge(Origin, EnDimension.Z), map.Axis(EnDimension.Z));
        var edge = NotchFillers.ForEdge(map.Map, map.Space, map.Edge(Origin, EnDimension.Y), map.Axis(EnDimension.Y));
        bool In(IReadOnlyList<NotchFiller> fillers, Vector3 point)
        {
          var placed = map.Point(point);
          return fillers.Any(box =>
            placed.X > box.Min.X && placed.X < box.Max.X && placed.Y > box.Min.Y && placed.Y < box.Max.Y && placed.Z > box.Min.Z && placed.Z < box.Max.Z);
        }

        // Assert: Where both would lie, the corner does; past it, the slab's edge.
        var shared = new Vector3(0.1f, 0.1f, 0.1f);
        Assert.True(In(corner, shared) && !In(edge, shared), $"Orientation {orientation}: the corner doesn't own the overlap.");
        Assert.True(In(edge, new Vector3(0.1f, 0.5f, 0.1f)), $"Orientation {orientation}: the slab's edge is missing.");
      }
    }
  }

  /// <summary>
  /// A lower part of a house (an annex) against taller parts, against the same corner of a house where walls are missing
  /// under a roof: the annex's roof edge is no gap in a wall, since nothing closes it above.
  /// </summary>
  public sealed class AnnexTests
  {
    /// <summary>
    /// The floor, outer walls and roofs of a house of cells (0.., 0..) whose columns end at different heights, with a floor
    /// on Z = 0 inside the higher ones.
    /// </summary>
    /// <param name="sizeX">Size along X.</param>
    /// <param name="sizeY">Size along Y.</param>
    /// <param name="above">Height of the higher columns above Z = 0; the lower ones end at Z = 0, all start at Z = −2.</param>
    /// <param name="isLower">Whether the column (x, y) is lower.</param>
    private static IEnumerable<LilFaceRef> House(int sizeX, int sizeY, int above, Func<int, int, bool> isLower)
    {
      const int below = 2;
      int? Top(int x, int y) => x >= 0 && y >= 0 && x < sizeX && y < sizeY ? isLower(x, y) ? 0 : above : null;
      bool IsInside(int x, int y, int z) => Top(x, y) is { } top && z >= -below && z < top;
      for (var x = 0; x <= sizeX; x++)
      for (var y = 0; y <= sizeY; y++)
      {
        if (Top(x, y) is { } top)
        {
          yield return HousePlan.Z(x, y, -below);
          yield return HousePlan.Z(x, y, top);
          if (top > 0) yield return HousePlan.Z(x, y, 0);
        }
        for (var z = -below; z < above; z++)
        {
          if (IsInside(x, y, z) != IsInside(x - 1, y, z)) yield return HousePlan.X(x, y, z);
          if (IsInside(x, y, z) != IsInside(x, y - 1, z)) yield return HousePlan.Y(x, y, z);
        }
      }
    }

    /// <summary>The corner x ≥ 3, y ≥ 3 of a 5 × 5 house: 2 × 2, its free roof edge 4 blocks.</summary>
    private static bool Corner(int x, int y) => x >= 3 && y >= 3;

    /// <summary>The walls of that corner that a house open there under its roof is missing, on the given layers.</summary>
    private static IEnumerable<LilFaceRef> OpenCorner(int layers) =>
      from z in Enumerable.Range(0, layers) from i in new[] { 3, 4 } from face in new[] { HousePlan.X(5, i, z), HousePlan.Y(i, 5, z) } select face;

    /// <summary>Finishes of the fillers on the outer side of the facade x = 5 above the roof's plane at y, as names.</summary>
    private static string FinishesAbove(HousePlan plan, int y)
    {
      var fillers = NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(5, y, 0), EnDimension.Y).Where(filler => filler.Min.X >= 5 && filler.Min.Z >= 0);
      return string.Join("; ", fillers.Select(filler => Name(plan, filler.Finishes)).Distinct());
    }

    /// <summary>A short name of a filler's finishes: all the roof's top, or the wall's sides on the roof's top; else the finishes themselves.</summary>
    private static string Name(HousePlan plan, LilPieceMaterials finishes) =>
      finishes == LilPieceMaterials.All(plan.Top) ? "top"
      : finishes == new LilPieceMaterials(plan.WallFinish, plan.WallFinish, plan.Top) ? "wall, top" : $"{finishes}";

    [Theory]
    // Annexes by name, the y of an edge along their free roof edge on x = 5.
    [InlineData("corner, 4 blocks", 3)]
    [InlineData("corner, 4 blocks", 4)]
    [InlineData("corner, 5 blocks", 2)]
    [InlineData("between, 4 blocks", 2)]
    [InlineData("between, 4 blocks", 4)]
    [InlineData("taller part 3 above", 3)]
    public void ForEdge_AnnexsRoofEdge_TakesTheRoofsFinish(string name, int y)
    {
      // Arrange: The named house with its annex.
      var plan = new HousePlan(name switch
      {
        "corner, 4 blocks" => House(5, 5, 2, Corner),
        "corner, 5 blocks" => House(5, 5, 2, (x, y) => x >= 3 && y >= 2),
        "between, 4 blocks" => House(5, 7, 2, (x, y) => x == 4 && y is >= 1 and < 5),
        "taller part 3 above" => House(5, 5, 3, Corner),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "No such annex."),
      }, []);

      // Act: Finishes of the fillers on the annex's roof edge.
      var names = FinishesAbove(plan, y);

      // Assert: A roof band: nothing closes the annex above, so no wall is missing there.
      Assert.True(names == "top", $"{name}, y {y}: '{names}'.");
    }

    [Theory]
    // Layers of the house above Z = 0 and of the walls missing there; whether the roof closes them within reach.
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void ForEdge_CornerOpenUnderARoof_TakesTheWallsFinish_WhereTheRoofIsWithinReach(int layers, bool isClosed)
    {
      // Arrange: The same corner as the annex, but the walls missing under the roof.
      var plan = new HousePlan(House(5, 5, layers, (_, _) => false), OpenCorner(layers));

      // Act: Finishes of the fillers on the floor's edge under the missing walls.
      var names = FinishesAbove(plan, 3);

      // Assert: A gap in the wall where the roof closes it; farther up than a gap may reach, the floor's band.
      Assert.True(names == (isClosed ? "wall, top" : "top"), $"{layers} layers: '{names}'.");
    }

    [Theory]
    // Layers of the house above Z = 0 and of the walls missing there; whether the roof closes them within reach.
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void ForVertex_CornerOpenUnderARoof_TakesTheWallsFinish_WhereTheRoofIsWithinReach(int layers, bool isClosed)
    {
      // Arrange: The same corner as the annex, but the walls missing under the roof.
      var plan = new HousePlan(House(5, 5, layers, (_, _) => false), OpenCorner(layers));

      // Act: The octant outside the corner, above the floor's plane.
      var fillers = NotchFillers.ForVertex(plan.Map, plan.Space, new LilPoint(5, 5, 0)).Where(filler => filler.Min is { X: >= 5, Y: >= 5, Z: >= 0 }).ToList();

      // Assert: The walls go on in a gap the roof closes; farther up than a gap may reach, the floor's color all round.
      var expected = isClosed ? new LilPieceMaterials(plan.WallFinish, plan.WallFinish, plan.Top) : LilPieceMaterials.All(plan.Top);
      Assert.NotEmpty(fillers);
      Assert.All(fillers, filler => Assert.True(filler.Finishes == expected, $"{layers} layers: {Name(plan, filler.Finishes)}."));
    }

    [Fact]
    public void ForEdge_CornerOpenUnderAWallAbove_TakesTheWallsFinish()
    {
      // Arrange: The corner open on layer 0 only, the walls going on above it up to the roof, 4 layers up.
      var plan = new HousePlan(House(5, 5, 4, (_, _) => false), OpenCorner(1));

      // Act: Finishes of the fillers on the floor's edge under the missing walls.
      var names = FinishesAbove(plan, 3);

      // Assert: The wall above closes the gap.
      Assert.True(names == "wall, top", $"'{names}'.");
    }

    [Fact]
    public void ForVertex_AnnexsOuterCorner_TakesTheRoofsFinish()
    {
      // Arrange: The house with its 2 × 2 annex at the corner.
      var plan = new HousePlan(House(5, 5, 2, Corner), []);

      // Act: The octant outside the corner, above the roof's plane.
      var fillers = NotchFillers.ForVertex(plan.Map, plan.Space, new LilPoint(5, 5, 0)).Where(filler => filler.Min is { X: >= 5, Y: >= 5, Z: >= 0 }).ToList();

      // Assert: Roof-colored all round.
      Assert.NotEmpty(fillers);
      Assert.All(fillers, filler => Assert.True(filler.Finishes == LilPieceMaterials.All(plan.Top), $"Finishes {filler.Finishes}."));
    }

    [Fact]
    public void Cells_RoofEdgeAskedWhetherAWallIsMissing_ReachAsHighAsAGap()
    {
      // Arrange: The house with its 2 × 2 annex at the corner.
      var plan = new HousePlan(House(5, 5, 2, Corner), []);

      // Act: The filler on the outer half of the annex's roof edge, above the roof's plane.
      var filler = NotchFillers.ForEdge(plan.Map, plan.Space, new LilPoint(5, 3, 0), EnDimension.Y).Single(filler => filler.Min is { X: >= 5, Z: >= 0 });

      // Assert: A slab closing it 3 layers up, or a wall 3 layers down, would change its finish.
      Assert.True(filler.Cells.Contains(new LilPoint(4, 3, GapFaces.MaxHeight)) && filler.Cells.Contains(new LilPoint(5, 3, -GapFaces.MaxHeight)),
        $"Cells {filler.Cells}.");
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
