using System;
using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

/// <summary>
/// One box that closes a notch: part of the space next to a grid edge or vertex that the panels around it leave empty.
/// </summary>
/// <param name="Min">Minimum corner, metres, in the space's frame.</param>
/// <param name="Max">Maximum corner, metres, in the space's frame; above <see cref="Min"/> on every axis.</param>
/// <param name="Cells">
/// Cells owning every face the filler was computed from: a change to any of those faces stamps one of these cells.
/// </param>
/// <param name="Finishes">Finish of the box's sides per axis (see <see cref="NotchFillers"/> for the rule).</param>
internal readonly record struct NotchFiller(Vector3 Min, Vector3 Max, LilBox Cells, LilPieceFinishes Finishes);

/// <summary>
/// Notch fillers: where panels meet at a grid edge or vertex, the boxes that close the gaps between them. Pure and
/// deterministic; engine-neutral, so any realizer may use it.
/// </summary>
/// <remarks>
/// <para>
/// Model: every face with a boundary type of thickness above 0 (opening faces included: an opening's frame is as
/// deep as its wall) is a panel: a slab of that thickness centred on its plane, covering exactly its 1×1 face. Four
/// faces contain a grid edge, two on each plane through it; around a vertex lie twelve.
/// </para>
/// <para>
/// Edge (a unit segment along axis a; b, c the other axes): its core is [−Hb, Hb] × [−Hc, Hc], H being half the
/// thickest face on the plane perpendicular to that axis. In quadrant (sb, sc) the arm on the plane ⊥b towards sc
/// covers |b| ≤ its half-thickness, the arm on the plane ⊥c towards sb covers |c| ≤ its half-thickness, so the uncovered
/// part of the core quadrant is one rectangle. It runs along the edge, cut back at each end past the panel lying across
/// the edge there and past the filler of any lower-axis edge (X before Y before Z) leaving that vertex into the same
/// octant with an overlapping cross-section, so fillers never overlap panels or each other, and horizontal (slab)
/// fillers own the corner. A straight wall, a T or a cross gives nothing; an L corner gives its outer quadrant.
/// </para>
/// <para>
/// Vertex: its core octants are [0, Hx] × [0, Hy] × [0, Hz] (signed), H from the faces around the vertex; none when any
/// H is 0. A point of an octant is covered by a face in the octant's quadrant of that face's plane, or by the (cut)
/// filler of an edge leaving the vertex into the octant. The rest is split on every thickness and filler bound, and the
/// uncovered parts are merged greedily (X, then Y, then Z) into boxes.
/// </para>
/// <para>
/// Dependencies: an edge filler reads the faces around both end vertices (2×2×2 cells each), a vertex filler those
/// around its vertex; <see cref="NotchFiller.Cells"/> holds them. Panels thinner than 1 m are assumed.
/// </para>
/// <para>
/// Finishes: when a Z-plane face (floor or roof) lies around the edge or vertex, every side takes the finish of that
/// slab on the side where the filler lies (the bottom of a floor, the top of a roof), so walls never look taller. Else
/// the sides perpendicular to an axis continue the outer surface of the faces on that axis's plane: the face next to the
/// filler's quadrant (or, absent, the opposite one), its finish on the filler's side. An axis with no face takes the
/// first non-zero finish of the other axes, in X, Y, Z order.
/// </para>
/// </remarks>
internal static class NotchFillers
{
  /// <summary>The three axes, in order.</summary>
  private static readonly EnDimension[] Axes = [EnDimension.X, EnDimension.Y, EnDimension.Z];

  /// <summary>Signs of the two sides of a grid line or plane, minus first.</summary>
  private static readonly int[] Signs = [-1, 1];

  /// <summary>Thinner extents than this (metres) are no notch.</summary>
  private const float Epsilon = MapTolerances.PositionEpsilon;

  #region Public

  /// <summary>Fillers of a grid edge, in quadrant order (sb −/+, then sc −/+; b, c the other axes ascending).</summary>
  /// <param name="map">The map (boundary types).</param>
  /// <param name="space">The space.</param>
  /// <param name="start">Minimum end of the edge, a grid vertex.</param>
  /// <param name="axis">Direction of the edge.</param>
  /// <returns>0 to 4 fillers.</returns>
  public static IReadOnlyList<NotchFiller> ForEdge(LilMap map, LilSpace space, LilPoint start, EnDimension axis)
  {
    var edge = EdgeArms.Of(map, space, start, axis);
    var fillers = new List<NotchFiller>();
    if (edge.HalfB < Epsilon || edge.HalfC < Epsilon) return fillers;
    var (a, b, c) = (Index(axis), Index(edge.B), Index(edge.C));
    // Cells owning every face read: the edge's own and those at both end vertices (2×2×2 around each).
    var cells = new LilBox(new LilPoint(start.X - 1, start.Y - 1, start.Z - 1), new LilPoint(2, 2, 2).Move(axis, 1));
    foreach (var signC in Signs)
    {
      foreach (var signB in Signs)
      {
        if (edge.Uncovered(signB, signC) is not var (lowB, lowC)) continue;
        var startCut = EdgeCut(map, space, start, axis, 1, signB, signC, edge);
        var endCut = EdgeCut(map, space, start.Move(axis, 1), axis, -1, signB, signC, edge);
        if (1 - startCut - endCut < Epsilon) continue;
        var min = new float[3];
        var max = new float[3];
        (min[a], max[a]) = (start.Get(axis) + startCut, start.Get(axis) + 1 - endCut);
        (min[b], max[b]) = Span(start.Get(edge.B), signB, lowB, edge.HalfB);
        (min[c], max[c]) = Span(start.Get(edge.C), signC, lowC, edge.HalfC);
        fillers.Add(new NotchFiller(Vector(min), Vector(max), cells, edge.Finishes(signB, signC)));
      }
    }
    return fillers;
  }

  /// <summary>
  /// How far an edge filler in quadrant (signB, signC) is cut back from a vertex at one of its ends: past the panel
  /// lying across the edge there (the face on the plane ⊥axis in that quadrant), and past the filler of every edge of
  /// a lower axis leaving the vertex into the same octant whose cross-section overlaps this one. The vertex fills what
  /// such a cut leaves uncovered.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="space">The space.</param>
  /// <param name="vertex">The end vertex.</param>
  /// <param name="axis">Axis of the edge.</param>
  /// <param name="direction">Sign along the axis from the vertex into the edge.</param>
  /// <param name="signB">Quadrant sign on the edge's first other axis.</param>
  /// <param name="signC">Quadrant sign on the edge's second other axis.</param>
  /// <param name="edge">The edge's faces.</param>
  /// <returns>Distance from the vertex, metres; 0 when nothing cuts.</returns>
  private static float EdgeCut(LilMap map, LilSpace space, LilPoint vertex, EnDimension axis, int direction, int signB, int signC, EdgeArms edge)
  {
    var signs = new int[3];
    (signs[Index(axis)], signs[Index(edge.B)], signs[Index(edge.C)]) = (direction, signB, signC);
    var across = vertex;
    if (signB < 0) across = across.Move(edge.B, -1);
    if (signC < 0) across = across.Move(edge.C, -1);
    var cut = Arm.At(map, space, across, axis).Half;
    if (edge.Uncovered(signB, signC) is not var (lowB, lowC)) return cut;
    foreach (var other in Axes)
    {
      if (Index(other) >= Index(axis)) continue;
      var crossing = EdgeArms.Of(map, space, signs[Index(other)] > 0 ? vertex : vertex.Move(other, -1), other);
      if (crossing.Uncovered(signs[Index(crossing.B)], signs[Index(crossing.C)]) is not var (crossLowB, crossLowC)) continue;
      // The axis shared by both cross-sections (neither this edge's axis nor the crossing one's).
      var shared = crossing.B == axis ? crossing.C : crossing.B;
      var (ownLow, ownHigh) = shared == edge.B ? (lowB, edge.HalfB) : (lowC, edge.HalfC);
      var (crossLow, crossHigh) = shared == crossing.B ? (crossLowB, crossing.HalfB) : (crossLowC, crossing.HalfC);
      if (MathF.Min(ownHigh, crossHigh) - MathF.Max(ownLow, crossLow) < Epsilon) continue;
      cut = MathF.Max(cut, crossing.B == axis ? crossing.HalfB : crossing.HalfC);
    }
    return cut;
  }
  /// <summary>Fillers of a grid vertex, by octant (X sign fastest, minus first), boxes of one octant in merge order.</summary>
  /// <param name="map">The map (boundary types).</param>
  /// <param name="space">The space.</param>
  /// <param name="vertex">The grid vertex.</param>
  /// <returns>The fillers; empty when any axis has no face around the vertex.</returns>
  public static IReadOnlyList<NotchFiller> ForVertex(LilMap map, LilSpace space, LilPoint vertex)
  {
    var fillers = new List<NotchFiller>();
    var around = VertexFaces.Of(map, space, vertex);
    if (around.Half[0] < Epsilon || around.Half[1] < Epsilon || around.Half[2] < Epsilon) return fillers;
    var edges = new EdgeArms[3, 2];
    foreach (var axis in Axes)
    {
      foreach (var sign in Signs)
        edges[Index(axis), SignIndex(sign)] = EdgeArms.Of(map, space, sign > 0 ? vertex : vertex.Move(axis, -1), axis);
    }
    var context = new VertexContext(map, space, vertex, around, edges);
    var cells = new LilBox(new LilPoint(vertex.X - 1, vertex.Y - 1, vertex.Z - 1), new LilPoint(2, 2, 2));
    for (var octant = 0; octant < 8; octant++)
    {
      var signs = new[] { (octant & 1) != 0 ? 1 : -1, (octant & 2) != 0 ? 1 : -1, (octant & 4) != 0 ? 1 : -1 };
      var finishes = around.Finishes(signs);
      foreach (var (low, high) in UncoveredBoxes(context, signs))
      {
        var min = new float[3];
        var max = new float[3];
        for (var a = 0; a < 3; a++) (min[a], max[a]) = Span(vertex.Get(Axes[a]), signs[a], low[a], high[a]);
        fillers.Add(new NotchFiller(Vector(min), Vector(max), cells, finishes));
      }
    }
    return fillers;
  }

  #endregion

  #region Faces

  /// <summary>A face and its panel half-thickness (0 when open).</summary>
  private readonly record struct Arm(LilFace Face, float Half)
  {
    /// <summary>Whether there is a panel.</summary>
    public bool IsPresent => Half >= Epsilon / 2;

    /// <summary>The face at an address, with its half-thickness.</summary>
    public static Arm At(LilMap map, LilSpace space, LilPoint cell, EnDimension axis)
    {
      var face = space.GetFace(new LilFaceRef(cell, axis));
      var half = face.BoundaryType == 0 || face.BoundaryType >= map.BoundaryTypes.Count ? 0 : map.BoundaryTypes[face.BoundaryType].Thickness / 2;
      return new Arm(face, half);
    }

    /// <summary>Its finish on the side with a sign (minus → A).</summary>
    public ushort FinishOn(int sign) => Face.GetFinish(sign < 0 ? EnFaceSide.A : EnFaceSide.B);
  }

  /// <summary>
  /// The four faces containing a grid edge: on the plane ⊥<see cref="B"/> the arms towards −C and +C, on the plane
  /// ⊥<see cref="C"/> the arms towards −B and +B.
  /// </summary>
  private sealed class EdgeArms
  {
    /// <summary>First other axis.</summary>
    public EnDimension B { get; private init; }

    /// <summary>Second other axis.</summary>
    public EnDimension C { get; private init; }

    /// <summary>Arms on the plane ⊥B, by sign index of C.</summary>
    public Arm[] OnPlaneB { get; } = new Arm[2];

    /// <summary>Arms on the plane ⊥C, by sign index of B.</summary>
    public Arm[] OnPlaneC { get; } = new Arm[2];

    /// <summary>Core half-extent along B: half the thickest arm on the plane ⊥B.</summary>
    public float HalfB => MathF.Max(OnPlaneB[0].Half, OnPlaneB[1].Half);

    /// <summary>Core half-extent along C.</summary>
    public float HalfC => MathF.Max(OnPlaneC[0].Half, OnPlaneC[1].Half);

    /// <summary>Cells owning the four faces.</summary>
    public LilBox Cells { get; private init; }

    /// <summary>The faces of the edge from a vertex along an axis.</summary>
    public static EdgeArms Of(LilMap map, LilSpace space, LilPoint start, EnDimension axis)
    {
      var (b, c) = Others(axis);
      var edge = new EdgeArms
      {
        B = b, C = c,
        Cells = new LilBox(start.Move(b, -1).Move(c, -1), new LilPoint(1, 1, 1).Move(b, 1).Move(c, 1)),
      };
      foreach (var sign in Signs)
      {
        edge.OnPlaneB[SignIndex(sign)] = Arm.At(map, space, sign < 0 ? start.Move(c, -1) : start, b);
        edge.OnPlaneC[SignIndex(sign)] = Arm.At(map, space, sign < 0 ? start.Move(b, -1) : start, c);
      }
      return edge;
    }

    /// <summary>
    /// The uncovered rectangle of quadrant (signB, signC) as its lower bounds (distance from the edge) along B and C;
    /// its upper bounds are <see cref="HalfB"/> and <see cref="HalfC"/>. Null when nothing is uncovered.
    /// </summary>
    public (float LowB, float LowC)? Uncovered(int signB, int signC)
    {
      var lowB = OnPlaneB[SignIndex(signC)].Half;
      var lowC = OnPlaneC[SignIndex(signB)].Half;
      return HalfB - lowB >= Epsilon && HalfC - lowC >= Epsilon ? (lowB, lowC) : null;
    }


    /// <summary>Finishes of the filler in a quadrant.</summary>
    public LilPieceFinishes Finishes(int signB, int signC)
    {
      // Slab rule: a Z-plane arm decides every side.
      if (C == EnDimension.Z && Pick(OnPlaneC, signB) is { } slabC) return LilPieceFinishes.All(slabC.FinishOn(signC));
      if (B == EnDimension.Z && Pick(OnPlaneB, signC) is { } slabB) return LilPieceFinishes.All(slabB.FinishOn(signB));
      var finishes = new ushort[3];
      finishes[Index(B)] = Pick(OnPlaneB, signC)?.FinishOn(signB) ?? 0;
      finishes[Index(C)] = Pick(OnPlaneC, signB)?.FinishOn(signC) ?? 0;
      return Fallback(finishes);
    }

    /// <summary>The arm towards a sign if present, else the opposite one if present.</summary>
    private static Arm? Pick(Arm[] arms, int sign)
    {
      if (arms[SignIndex(sign)].IsPresent) return arms[SignIndex(sign)];
      return arms[SignIndex(-sign)].IsPresent ? arms[SignIndex(-sign)] : null;
    }
  }

  /// <summary>The twelve faces around a grid vertex: per axis, the four on its plane by quadrant.</summary>
  private sealed class VertexFaces
  {
    /// <summary>Faces by axis index, then quadrant index (bit 0: sign of the first other axis, bit 1: the second).</summary>
    public Arm[,] Faces { get; } = new Arm[3, 4];

    /// <summary>Core half-extent per axis: half the thickest face on that axis's plane.</summary>
    public float[] Half { get; } = new float[3];

    /// <summary>The faces around a vertex.</summary>
    public static VertexFaces Of(LilMap map, LilSpace space, LilPoint vertex)
    {
      var around = new VertexFaces();
      for (var a = 0; a < 3; a++)
      {
        var (b, c) = Others(Axes[a]);
        for (var quadrant = 0; quadrant < 4; quadrant++)
        {
          var cell = vertex;
          if ((quadrant & 1) == 0) cell = cell.Move(b, -1);
          if ((quadrant & 2) == 0) cell = cell.Move(c, -1);
          var arm = Arm.At(map, space, cell, Axes[a]);
          around.Faces[a, quadrant] = arm;
          around.Half[a] = MathF.Max(around.Half[a], arm.Half);
        }
      }
      return around;
    }

    /// <summary>The face on axis a's plane in the quadrant of an octant.</summary>
    public Arm InOctant(int a, int[] signs)
    {
      var (b, c) = Others(Axes[a]);
      return Faces[a, (signs[Index(b)] > 0 ? 1 : 0) | (signs[Index(c)] > 0 ? 2 : 0)];
    }

    /// <summary>Finishes of the fillers of an octant.</summary>
    public LilPieceFinishes Finishes(int[] signs)
    {
      var z = Index(EnDimension.Z);
      if (Best(z, signs) is { } slab) return LilPieceFinishes.All(slab.FinishOn(signs[z]));
      var finishes = new ushort[3];
      for (var a = 0; a < 3; a++) finishes[a] = Best(a, signs)?.FinishOn(signs[a]) ?? 0;
      return Fallback(finishes);
    }

    /// <summary>
    /// The present face on axis a's plane nearest the octant: most signs in common with its quadrant, then quadrant
    /// order. Null when the plane has none.
    /// </summary>
    private Arm? Best(int a, int[] signs)
    {
      var (b, c) = Others(Axes[a]);
      Arm? best = null;
      var bestScore = -1;
      for (var quadrant = 0; quadrant < 4; quadrant++)
      {
        var arm = Faces[a, quadrant];
        if (!arm.IsPresent) continue;
        var score = (((quadrant & 1) != 0) == (signs[Index(b)] > 0) ? 1 : 0) + (((quadrant & 2) != 0) == (signs[Index(c)] > 0) ? 1 : 0);
        if (score > bestScore) (best, bestScore) = (arm, score);
      }
      return best;
    }
  }

  #endregion

  #region Vertex boxes

  /// <summary>What the vertex boxes are computed from: the faces around the vertex and the six edges leaving it.</summary>
  private sealed record VertexContext(LilMap Map, LilSpace Space, LilPoint Vertex, VertexFaces Around, EdgeArms[,] Edges)
  {
    /// <summary>The edge leaving the vertex along an axis index towards a sign.</summary>
    public EdgeArms Edge(int a, int sign) => Edges[a, SignIndex(sign)];

    /// <summary>
    /// The filler of the edge along axis index a into an octant, as distance ranges from the vertex per axis index
    /// (along a: from its cut onwards), or null when it has none.
    /// </summary>
    public (float[] Low, float[] High)? EdgeFiller(int a, int[] signs)
    {
      var edge = Edge(a, signs[a]);
      int b = Index(edge.B), c = Index(edge.C);
      if (edge.Uncovered(signs[b], signs[c]) is not var (lowB, lowC)) return null;
      var low = new float[3];
      var high = new float[3];
      (low[a], high[a]) = (EdgeCut(Map, Space, Vertex, Axes[a], signs[a], signs[b], signs[c], edge), float.MaxValue);
      (low[b], high[b]) = (lowB, edge.HalfB);
      (low[c], high[c]) = (lowC, edge.HalfC);
      return (low, high);
    }
  }

  /// <summary>
  /// The uncovered parts of an octant's core as boxes of distances from the vertex (per axis index), merged greedily.
  /// </summary>
  private static List<(float[] Low, float[] High)> UncoveredBoxes(VertexContext context, int[] signs)
  {
    var fillers = new List<(float[] Low, float[] High)>();
    for (var a = 0; a < 3; a++)
      if (context.EdgeFiller(a, signs) is { } filler) fillers.Add(filler);
    var breaks = new List<float>[3];
    for (var a = 0; a < 3; a++) breaks[a] = Breakpoints(a, context.Around, fillers);
    var size = new[] { breaks[0].Count - 1, breaks[1].Count - 1, breaks[2].Count - 1 };
    var open = new bool[size[0], size[1], size[2]];
    for (var k = 0; k < size[2]; k++)
    for (var j = 0; j < size[1]; j++)
    for (var i = 0; i < size[0]; i++)
    {
      var centre = new[] { Mid(breaks[0], i), Mid(breaks[1], j), Mid(breaks[2], k) };
      open[i, j, k] = !IsCovered(centre, context.Around, fillers, signs);
    }
    return Merge(open, size, breaks);
  }

  /// <summary>Sorted distinct bounds along an axis: 0, every face half-thickness and edge filler bound, up to the core extent.</summary>
  private static List<float> Breakpoints(int a, VertexFaces around, List<(float[] Low, float[] High)> fillers)
  {
    var limit = around.Half[a];
    var values = new List<float> { 0, limit };
    for (var quadrant = 0; quadrant < 4; quadrant++) values.Add(around.Faces[a, quadrant].Half);
    foreach (var (low, high) in fillers)
    {
      values.Add(low[a]);
      values.Add(high[a]);
    }
    values.Sort();
    var result = new List<float>();
    foreach (var value in values)
    {
      var clipped = MathF.Min(MathF.Max(value, 0), limit);
      if (result.Count == 0 || clipped - result[result.Count - 1] >= Epsilon / 2) result.Add(clipped);
    }
    result[result.Count - 1] = limit;
    return result;
  }

  /// <summary>Whether a point (distances from the vertex per axis index) of an octant lies in a panel or an edge filler.</summary>
  private static bool IsCovered(float[] point, VertexFaces around, List<(float[] Low, float[] High)> fillers, int[] signs)
  {
    for (var a = 0; a < 3; a++)
      if (point[a] <= around.InOctant(a, signs).Half) return true;
    foreach (var (low, high) in fillers)
    {
      if (point[0] > low[0] && point[0] < high[0] && point[1] > low[1] && point[1] < high[1] && point[2] > low[2] && point[2] < high[2])
        return true;
    }
    return false;
  }
  /// <summary>Merge open grid cells into boxes: grow along X, then Y, then Z, starting from the first open cell in Z, Y, X order.</summary>
  private static List<(float[] Low, float[] High)> Merge(bool[,,] open, int[] size, List<float>[] breaks)
  {
    var boxes = new List<(float[] Low, float[] High)>();
    for (var k = 0; k < size[2]; k++)
    for (var j = 0; j < size[1]; j++)
    for (var i = 0; i < size[0]; i++)
    {
      if (!open[i, j, k]) continue;
      var i2 = i;
      while (i2 + 1 < size[0] && open[i2 + 1, j, k]) i2++;
      var j2 = j;
      while (j2 + 1 < size[1] && AllOpen(open, i, i2, j2 + 1, j2 + 1, k, k)) j2++;
      var k2 = k;
      while (k2 + 1 < size[2] && AllOpen(open, i, i2, j, j2, k2 + 1, k2 + 1)) k2++;
      for (var z = k; z <= k2; z++)
      for (var y = j; y <= j2; y++)
      for (var x = i; x <= i2; x++)
        open[x, y, z] = false;
      boxes.Add(([breaks[0][i], breaks[1][j], breaks[2][k]], [breaks[0][i2 + 1], breaks[1][j2 + 1], breaks[2][k2 + 1]]));
    }
    return boxes;
  }

  /// <summary>Whether every cell of an index range (inclusive) is open.</summary>
  private static bool AllOpen(bool[,,] open, int i1, int i2, int j1, int j2, int k1, int k2)
  {
    for (var z = k1; z <= k2; z++)
    for (var y = j1; y <= j2; y++)
    for (var x = i1; x <= i2; x++)
      if (!open[x, y, z]) return false;
    return true;
  }

  #endregion

  #region Helpers

  /// <summary>The other two axes of an axis, ascending.</summary>
  private static (EnDimension B, EnDimension C) Others(EnDimension axis) => axis switch
  {
    EnDimension.X => (EnDimension.Y, EnDimension.Z),
    EnDimension.Y => (EnDimension.X, EnDimension.Z),
    EnDimension.Z => (EnDimension.X, EnDimension.Y),
    _ => throw new ArgumentOutOfRangeException(nameof(axis), axis, "Not an axis."),
  };

  /// <summary>Index of an axis: X 0, Y 1, Z 2.</summary>
  private static int Index(EnDimension axis) => (int)axis;

  /// <summary>Index of a sign: minus 0, plus 1.</summary>
  private static int SignIndex(int sign) => sign > 0 ? 1 : 0;

  /// <summary>Coordinate range of the distances [low, high] from a grid line at a coordinate, on the side with a sign.</summary>
  private static (float Min, float Max) Span(int line, int sign, float low, float high) =>
    sign > 0 ? (line + low, line + high) : (line - high, line - low);

  /// <summary>Middle of interval i of sorted bounds.</summary>
  private static float Mid(List<float> bounds, int i) => (bounds[i] + bounds[i + 1]) / 2;

  /// <summary>A vector from three components by axis index.</summary>
  private static Vector3 Vector(float[] values) => new(values[0], values[1], values[2]);

  /// <summary>Give every axis without a finish the first non-zero finish of the axes, in X, Y, Z order.</summary>
  private static LilPieceFinishes Fallback(ushort[] finishes)
  {
    var first = (ushort)0;
    foreach (var finish in finishes)
    {
      if (finish == 0) continue;
      first = finish;
      break;
    }
    return new LilPieceFinishes(Or(finishes[0], first), Or(finishes[1], first), Or(finishes[2], first));
  }

  /// <summary>The value, or a fallback when 0.</summary>
  private static ushort Or(ushort value, ushort fallback) => value != 0 ? value : fallback;

  #endregion
}
