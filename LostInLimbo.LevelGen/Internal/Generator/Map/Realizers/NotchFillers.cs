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
/// deep as its wall; except holes, which draw nothing, so their faces count as missing) is a panel: a slab of that
/// thickness centred on its plane, covering exactly its 1×1 face. Four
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
/// Missing blocks: a horizontal edge with no Z-plane face, whose wall parts above and below differ in thickness (as at a
/// free wall top or foot), takes Hc from the slab that a missing position beside it stands in for
/// (<see cref="MissingBlocks"/>; with two, the thicker). The stand-in covers nothing, so the wall is filled over its full
/// thickness as high as it is beside the slab. Other edges need no search: equal wall parts leave nothing uncovered, and
/// a slab beside the edge borders the gap itself, so the gap never stands in for a thicker one.
/// </para>
/// <para>
/// Vertex: its core octants are [0, Hx] × [0, Hy] × [0, Hz] (signed), H from the faces around the vertex; none when any
/// H is 0; Hz includes the stand-ins of the vertex's horizontal edges. A point of an octant is covered by a face in the
/// octant's quadrant of that face's plane, or by the (cut) filler of an edge leaving the vertex into the octant. The
/// rest is split on every thickness and filler bound, and the uncovered parts are merged greedily (X, then Y, then Z)
/// into boxes.
/// </para>
/// <para>
/// Dependencies: an edge filler reads the faces around both end vertices (2×2×2 cells each), a vertex filler those
/// around its vertex; <see cref="NotchFiller.Cells"/> holds them, grown by <see cref="MissingBlocks.Reach"/> along X and
/// Y when missing blocks were searched. Whether they are is decided by the faces of the smaller box alone, so a change
/// outside a filler's box never affects it. Panels thinner than 1 m are assumed.
/// </para>
/// <para>
/// Finishes: when a Z-plane face (floor or roof) lies around the edge or vertex, every side takes the finish of that
/// slab on the side where the filler lies (the bottom of a floor, the top of a roof), so walls never look taller; with
/// only a stand-in there, that slab's finish likewise. Else the sides perpendicular to an axis continue the outer
/// surface of the faces on that axis's plane: the face next to the filler's quadrant (or, absent, the opposite one),
/// its finish on the filler's side. An axis with no face takes the first non-zero finish of the other axes, in X, Y, Z
/// order.
/// </para>
/// <para>
/// Performance: faces are read through a <see cref="SpaceAccessor"/>; a vertex reads its twelve faces once (stopping
/// at the first plane without a face) and derives the six edges leaving it from them; all working data are value types.
/// </para>
/// </remarks>
internal static class NotchFillers
{
  /// <summary>The three axes, in order.</summary>
  internal static readonly EnDimension[] Axes = [EnDimension.X, EnDimension.Y, EnDimension.Z];

  /// <summary>Signs of the two sides of a grid line or plane, minus first.</summary>
  private static readonly int[] Signs = [-1, 1];

  /// <summary>Thinner extents than this (metres) are no notch.</summary>
  private const float Epsilon = MapTolerances.PositionEpsilon;

  /// <summary>Most breakpoints along one axis of a vertex octant: 0, the core extent, 4 face halves, 2 per edge filler (3).</summary>
  private const int MaxBreakpoints = 12;

  /// <summary>The result of an edge or vertex without fillers (shared, never modified).</summary>
  private static readonly IReadOnlyList<NotchFiller> None = Array.Empty<NotchFiller>();

  #region Public

  /// <summary>
  /// Cells owning every face an edge's fillers are computed from: the edge's own and those around both end vertices
  /// (2×2×2 cells each). Every filler of the edge carries this box as <see cref="NotchFiller.Cells"/>.
  /// </summary>
  /// <param name="start">Minimum end of the edge, a grid vertex.</param>
  /// <param name="axis">Direction of the edge.</param>
  /// <returns>The box: 2×2×2 cells around <paramref name="start"/>, grown by 1 along <paramref name="axis"/>.</returns>
  public static LilBox EdgeCells(LilPoint start, EnDimension axis) =>
    new(new LilPoint(start.X - 1, start.Y - 1, start.Z - 1), new LilPoint(2, 2, 2).Move(axis, 1));

  /// <summary>Cells owning every face a vertex's fillers are computed from: the 2×2×2 cells around it.</summary>
  /// <param name="vertex">The grid vertex.</param>
  /// <returns>The box; every filler of the vertex carries it as <see cref="NotchFiller.Cells"/>.</returns>
  public static LilBox VertexCells(LilPoint vertex) =>
    new(new LilPoint(vertex.X - 1, vertex.Y - 1, vertex.Z - 1), new LilPoint(2, 2, 2));

  /// <summary>
  /// Cells owning every face an edge's fillers may be computed from: <see cref="EdgeCells"/> grown by
  /// <see cref="MissingBlocks.Reach"/> along X and Y, for the search of a gap beside the edge or beside an edge at its
  /// ends. Fillers whose computation searched carry this box as <see cref="NotchFiller.Cells"/>.
  /// </summary>
  /// <param name="start">Minimum end of the edge, a grid vertex.</param>
  /// <param name="axis">Direction of the edge.</param>
  /// <returns>The box; a change outside it never affects the edge's fillers.</returns>
  public static LilBox EdgeSearchCells(LilPoint start, EnDimension axis) => Grown(EdgeCells(start, axis));

  /// <summary><see cref="VertexCells"/> grown like <see cref="EdgeSearchCells"/>.</summary>
  /// <param name="vertex">The grid vertex.</param>
  /// <returns>The box; a change outside it never affects the vertex's fillers.</returns>
  public static LilBox VertexSearchCells(LilPoint vertex) => Grown(VertexCells(vertex));

  /// <summary>Fillers of a grid edge, in quadrant order (sb −/+, then sc −/+; b, c the other axes ascending).</summary>
  /// <param name="map">The map (boundary types).</param>
  /// <param name="space">The space.</param>
  /// <param name="start">Minimum end of the edge, a grid vertex.</param>
  /// <param name="axis">Direction of the edge.</param>
  /// <returns>0 to 4 fillers.</returns>
  public static IReadOnlyList<NotchFiller> ForEdge(LilMap map, LilSpace space, LilPoint start, EnDimension axis)
  {
    var faces = space.CreateAccessor();
    return ForEdge(map, ref faces, start, axis);
  }

  /// <summary>Fillers of a grid edge; see <see cref="ForEdge(LilMap, LilSpace, LilPoint, EnDimension)"/>.</summary>
  /// <param name="map">The map (boundary types).</param>
  /// <param name="faces">Reader of the space; reuse one across calls on the same space.</param>
  /// <param name="start">Minimum end of the edge, a grid vertex.</param>
  /// <param name="axis">Direction of the edge.</param>
  /// <returns>0 to 4 fillers.</returns>
  public static IReadOnlyList<NotchFiller> ForEdge(LilMap map, ref SpaceAccessor faces, LilPoint start, EnDimension axis)
  {
    // The plane ⊥B first: without a face there (most edges) the plane ⊥C need not be read.
    var (b0, c0) = Others(axis);
    var planeBMinus = Arm.At(map, ref faces, start.Move(c0, -1), b0);
    var planeBPlus = Arm.At(map, ref faces, start, b0);
    if (MathF.Max(planeBMinus.Half, planeBPlus.Half) < Epsilon) return None;
    var edge = new EdgeArms(b0, c0, planeBMinus, planeBPlus,
      Arm.At(map, ref faces, start.Move(b0, -1), c0), Arm.At(map, ref faces, start, c0));
    var searched = edge.NeedsStandIn;
    if (searched) edge = edge.WithStandIn(map, ref faces, start);
    if (edge.HalfC < Epsilon) return None;
    List<NotchFiller>? fillers = null;
    var (a, b, c) = (Index(axis), Index(edge.B), Index(edge.C));
    var atStart = new FaceReader(map, faces, start);
    var atEnd = new FaceReader(map, faces, start.Move(axis, 1));
    foreach (var signC in Signs)
    {
      foreach (var signB in Signs)
      {
        if (edge.Uncovered(signB, signC) is not var (lowB, lowC)) continue;
        var startCut = EdgeCut(ref atStart, axis, 1, signB, signC, in edge);
        var endCut = EdgeCut(ref atEnd, axis, -1, signB, signC, in edge);
        if (1 - startCut - endCut < Epsilon) continue;
        searched |= atStart.Searched || atEnd.Searched;
        var cells = searched ? EdgeSearchCells(start, axis) : EdgeCells(start, axis);
        Triple<float> min = default, max = default;
        (min[a], max[a]) = (start.Get(axis) + startCut, start.Get(axis) + 1 - endCut);
        (min[b], max[b]) = Span(start.Get(edge.B), signB, lowB, edge.HalfB);
        (min[c], max[c]) = Span(start.Get(edge.C), signC, lowC, edge.HalfC);
        (fillers ??= new List<NotchFiller>(4)).Add(new NotchFiller(Vector(min), Vector(max), cells, edge.Finishes(signB, signC)));
      }
    }
    return fillers ?? None;
  }

  /// <summary>Fillers of a grid vertex, by octant (X sign fastest, minus first), boxes of one octant in merge order.</summary>
  /// <param name="map">The map (boundary types).</param>
  /// <param name="space">The space.</param>
  /// <param name="vertex">The grid vertex.</param>
  /// <returns>The fillers; empty when any axis has no face around the vertex.</returns>
  public static IReadOnlyList<NotchFiller> ForVertex(LilMap map, LilSpace space, LilPoint vertex)
  {
    var faces = space.CreateAccessor();
    return ForVertex(map, ref faces, vertex);
  }

  /// <summary>Fillers of a grid vertex; see <see cref="ForVertex(LilMap, LilSpace, LilPoint)"/>.</summary>
  /// <param name="map">The map (boundary types).</param>
  /// <param name="faces">Reader of the space; reuse one across calls on the same space.</param>
  /// <param name="vertex">The grid vertex.</param>
  /// <returns>The fillers; empty when any axis has no face around the vertex.</returns>
  public static IReadOnlyList<NotchFiller> ForVertex(LilMap map, ref SpaceAccessor faces, LilPoint vertex)
  {
    if (!VertexFaces.TryRead(map, ref faces, vertex, out var around)) return None;
    List<NotchFiller>? fillers = null;
    var boxes = new List<(Triple<float> Low, Triple<float> High)>();
    var cells = around.Searched ? VertexSearchCells(vertex) : VertexCells(vertex);
    for (var octant = 0; octant < 8; octant++)
    {
      var signs = new Triple<int>((octant & 1) != 0 ? 1 : -1, (octant & 2) != 0 ? 1 : -1, (octant & 4) != 0 ? 1 : -1);
      var finishes = around.Finishes(signs);
      boxes.Clear();
      UncoveredBoxes(ref around, signs, boxes);
      foreach (var (low, high) in boxes)
      {
        Triple<float> min = default, max = default;
        for (var a = 0; a < 3; a++) (min[a], max[a]) = Span(vertex.Get(Axes[a]), signs[a], low[a], high[a]);
        (fillers ??= new List<NotchFiller>()).Add(new NotchFiller(Vector(min), Vector(max), cells, finishes));
      }
    }
    return fillers ?? None;
  }

  /// <summary>Half the thickness of a face's panel.</summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="face">The face.</param>
  /// <returns>Metres; 0 for an open face and for one cut by a hole, which draws nothing.</returns>
  internal static float PanelHalf(LilMap map, LilFace face) =>
    face.BoundaryType == 0 || face.BoundaryType >= map.BoundaryTypes.Count || OpeningTrims.IsHole(map, face.Opening)
      ? 0
      : map.BoundaryTypes[face.BoundaryType].Thickness / 2;

  #endregion

  #region Edge cuts

  /// <summary>Where <see cref="EdgeCut{TFaces}"/> gets the faces around one vertex.</summary>
  private interface IVertexFaceSource
  {
    /// <summary>The face on the plane ⊥<paramref name="axis"/> at the vertex in quadrant (signB, signC) of its other axes.</summary>
    Arm Across(EnDimension axis, int signB, int signC);

    /// <summary>The edge leaving the vertex along an axis towards a sign.</summary>
    EdgeArms Edge(EnDimension axis, int sign);
  }

  /// <summary>Faces around a vertex read on demand, each at most once per request (for edges, whose end vertices are not loaded).</summary>
  private struct FaceReader : IVertexFaceSource
  {
    /// <summary>The map (boundary types).</summary>
    private readonly LilMap _map;

    /// <summary>Reader of the space (a copy: caches separately from the caller's).</summary>
    private SpaceAccessor _faces;

    /// <summary>The vertex.</summary>
    private readonly LilPoint _vertex;

    /// <summary>Whether an edge read so far searched missing blocks.</summary>
    public bool Searched { get; private set; }

    /// <summary>Create a reader of the faces around a vertex.</summary>
    public FaceReader(LilMap map, SpaceAccessor faces, LilPoint vertex) => (_map, _faces, _vertex, Searched) = (map, faces, vertex, false);

    /// <inheritdoc/>
    public Arm Across(EnDimension axis, int signB, int signC)
    {
      var (b, c) = Others(axis);
      var cell = _vertex;
      if (signB < 0) cell = cell.Move(b, -1);
      if (signC < 0) cell = cell.Move(c, -1);
      return Arm.At(_map, ref _faces, cell, axis);
    }

    /// <inheritdoc/>
    public EdgeArms Edge(EnDimension axis, int sign)
    {
      var start = sign > 0 ? _vertex : _vertex.Move(axis, -1);
      var edge = EdgeArms.Of(_map, ref _faces, start, axis);
      if (!edge.NeedsStandIn) return edge;
      Searched = true;
      return edge.WithStandIn(_map, ref _faces, start);
    }
  }

  /// <summary>
  /// How far an edge filler in quadrant (signB, signC) is cut back from a vertex at one of its ends: past the panel
  /// lying across the edge there (the face on the plane ⊥axis in that quadrant), and past the filler of every edge of
  /// a lower axis leaving the vertex into the same octant whose cross-section overlaps this one. The vertex fills what
  /// such a cut leaves uncovered.
  /// </summary>
  /// <typeparam name="TFaces">Source of the faces around the end vertex (a struct, so calls are not virtual).</typeparam>
  /// <param name="vertex">Faces around the end vertex.</param>
  /// <param name="axis">Axis of the edge.</param>
  /// <param name="direction">Sign along the axis from the vertex into the edge.</param>
  /// <param name="signB">Quadrant sign on the edge's first other axis.</param>
  /// <param name="signC">Quadrant sign on the edge's second other axis.</param>
  /// <param name="edge">The edge's faces.</param>
  /// <returns>Distance from the vertex, metres; 0 when nothing cuts.</returns>
  private static float EdgeCut<TFaces>(ref TFaces vertex, EnDimension axis, int direction, int signB, int signC, in EdgeArms edge)
    where TFaces : struct, IVertexFaceSource
  {
    var signs = default(Triple<int>);
    (signs[Index(axis)], signs[Index(edge.B)], signs[Index(edge.C)]) = (direction, signB, signC);
    var cut = vertex.Across(axis, signB, signC).Half;
    if (edge.Uncovered(signB, signC) is not var (lowB, lowC)) return cut;
    foreach (var other in Axes)
    {
      if (Index(other) >= Index(axis)) continue;
      var crossing = vertex.Edge(other, signs[Index(other)]);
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

  #endregion

  #region Faces

  /// <summary>A face and its panel half-thickness (0 when open).</summary>
  private readonly record struct Arm(LilFace Face, float Half)
  {
    /// <summary>Whether there is a panel.</summary>
    public bool IsPresent => Half >= Epsilon / 2;

    /// <summary>The face at an address, with its half-thickness (0 for a face cut by a hole, which draws nothing).</summary>
    public static Arm At(LilMap map, ref SpaceAccessor faces, LilPoint cell, EnDimension axis)
    {
      var face = faces.GetFace(new LilFaceRef(cell, axis));
      return new Arm(face, PanelHalf(map, face));
    }

    /// <summary>Its finish on the side with a sign (minus → A).</summary>
    public ushort FinishOn(int sign) => Face.GetFinish(sign < 0 ? EnFaceSide.A : EnFaceSide.B);
  }

  /// <summary>
  /// The four faces containing a grid edge: on the plane ⊥<see cref="B"/> the arms towards −C and +C, on the plane
  /// ⊥<see cref="C"/> the arms towards −B and +B. A horizontal edge (C is Z) may also have a stand-in: the slab that the
  /// missing positions beside it stand in for, which widens the core but covers nothing.
  /// </summary>
  private readonly struct EdgeArms
  {
    /// <summary>Arm on the plane ⊥B towards −C.</summary>
    private readonly Arm _planeBMinus;

    /// <summary>Arm on the plane ⊥B towards +C.</summary>
    private readonly Arm _planeBPlus;

    /// <summary>Arm on the plane ⊥C towards −B.</summary>
    private readonly Arm _planeCMinus;

    /// <summary>Arm on the plane ⊥C towards +B.</summary>
    private readonly Arm _planeCPlus;

    /// <summary>Create the arms of an edge whose other axes are <paramref name="b"/> and <paramref name="c"/> (ascending).</summary>
    public EdgeArms(EnDimension b, EnDimension c, Arm planeBMinus, Arm planeBPlus, Arm planeCMinus, Arm planeCPlus, Arm standIn = default)
    {
      (B, C) = (b, c);
      (_planeBMinus, _planeBPlus, _planeCMinus, _planeCPlus) = (planeBMinus, planeBPlus, planeCMinus, planeCPlus);
      StandIn = standIn;
    }

    /// <summary>The slab a missing position beside the edge stands in for; not present when there is none or none was searched.</summary>
    public Arm StandIn { get; }

    /// <summary>
    /// Whether a stand-in could leave something uncovered, so that it must be searched: a horizontal edge without a
    /// Z-plane face, whose wall parts above and below differ in thickness.
    /// </summary>
    public bool NeedsStandIn => C == EnDimension.Z && !_planeCMinus.IsPresent && !_planeCPlus.IsPresent
      && MathF.Abs(_planeBMinus.Half - _planeBPlus.Half) >= Epsilon;

    /// <summary>The edge with the stand-in of its two missing positions: the thicker slab, the minus side's when equal.</summary>
    /// <param name="map">The map (boundary types, openings).</param>
    /// <param name="faces">Reader of the space.</param>
    /// <param name="start">Minimum end of the edge.</param>
    public EdgeArms WithStandIn(LilMap map, ref SpaceAccessor faces, LilPoint start)
    {
      MissingBlocks.TryGetSlab(map, ref faces, start.Move(B, -1), out var minusSlab, out var minusHalf);
      MissingBlocks.TryGetSlab(map, ref faces, start, out var plusSlab, out var plusHalf);
      return WithStandIn(plusHalf > minusHalf ? new Arm(plusSlab, plusHalf) : new Arm(minusSlab, minusHalf));
    }

    /// <summary>The edge with a given stand-in.</summary>
    public EdgeArms WithStandIn(Arm standIn) => new(B, C, _planeBMinus, _planeBPlus, _planeCMinus, _planeCPlus, standIn);

    /// <summary>First other axis.</summary>
    public EnDimension B { get; }

    /// <summary>Second other axis.</summary>
    public EnDimension C { get; }

    /// <summary>Core half-extent along B: half the thickest arm on the plane ⊥B.</summary>
    public float HalfB => MathF.Max(_planeBMinus.Half, _planeBPlus.Half);

    /// <summary>Core half-extent along C, the stand-in included.</summary>
    public float HalfC => MathF.Max(MathF.Max(_planeCMinus.Half, _planeCPlus.Half), StandIn.Half);

    /// <summary>The faces of the edge from a vertex along an axis, without a stand-in.</summary>
    public static EdgeArms Of(LilMap map, ref SpaceAccessor faces, LilPoint start, EnDimension axis)
    {
      var (b, c) = Others(axis);
      return new EdgeArms(b, c,
        Arm.At(map, ref faces, start.Move(c, -1), b), Arm.At(map, ref faces, start, b),
        Arm.At(map, ref faces, start.Move(b, -1), c), Arm.At(map, ref faces, start, c));
    }

    /// <summary>
    /// The uncovered rectangle of quadrant (signB, signC) as its lower bounds (distance from the edge) along B and C;
    /// its upper bounds are <see cref="HalfB"/> and <see cref="HalfC"/>. Null when nothing is uncovered.
    /// </summary>
    public (float LowB, float LowC)? Uncovered(int signB, int signC)
    {
      var lowB = (signC > 0 ? _planeBPlus : _planeBMinus).Half;
      var lowC = (signB > 0 ? _planeCPlus : _planeCMinus).Half;
      return HalfB - lowB >= Epsilon && HalfC - lowC >= Epsilon ? (lowB, lowC) : null;
    }

    /// <summary>Finishes of the filler in a quadrant.</summary>
    public LilPieceFinishes Finishes(int signB, int signC)
    {
      // Slab rule: a Z-plane arm, or else the stand-in, decides every side.
      if (C == EnDimension.Z && Pick(_planeCMinus, _planeCPlus, signB) is { } slabC) return LilPieceFinishes.All(slabC.FinishOn(signC));
      if (StandIn.IsPresent) return LilPieceFinishes.All(StandIn.FinishOn(signC));
      if (B == EnDimension.Z && Pick(_planeBMinus, _planeBPlus, signC) is { } slabB) return LilPieceFinishes.All(slabB.FinishOn(signB));
      var finishes = default(Triple<ushort>);
      finishes[Index(B)] = Pick(_planeBMinus, _planeBPlus, signC)?.FinishOn(signB) ?? 0;
      finishes[Index(C)] = Pick(_planeCMinus, _planeCPlus, signB)?.FinishOn(signC) ?? 0;
      return Fallback(finishes);
    }

    /// <summary>The arm towards a sign if present, else the opposite one if present.</summary>
    private static Arm? Pick(Arm minus, Arm plus, int sign)
    {
      var (toward, opposite) = sign > 0 ? (plus, minus) : (minus, plus);
      if (toward.IsPresent) return toward;
      return opposite.IsPresent ? opposite : null;
    }
  }

  /// <summary>
  /// The twelve faces around a grid vertex: per axis, the four on its plane by quadrant (bit 0: the first other axis'
  /// cell is the vertex's, not one below; bit 1: the same for the second). Holds every face of the six edges leaving the
  /// vertex and the stand-ins of the four horizontal ones, so they need no reads.
  /// </summary>
  private struct VertexFaces : IVertexFaceSource
  {
    /// <summary>Faces by axis index, then quadrant.</summary>
    private readonly Triple<Quad<Arm>> _faces;

    /// <summary>Stand-ins of the horizontal edges (<see cref="EdgeArms.StandIn"/>): along −X, +X, −Y, +Y.</summary>
    private readonly Quad<Arm> _standIns;

    /// <summary>Create from the faces, the stand-ins and the core half-extents.</summary>
    private VertexFaces(Triple<Quad<Arm>> faces, Quad<Arm> standIns, Triple<float> half, bool searched) =>
      (_faces, _standIns, Half, Searched) = (faces, standIns, half, searched);

    /// <summary>Whether missing blocks were searched for an edge.</summary>
    public bool Searched { get; }

    /// <summary>Core half-extent per axis index: half the thickest face on that axis's plane.</summary>
    public Triple<float> Half { get; }

    /// <summary>
    /// Read the faces around a vertex plane by plane (X, Y, Z), stopping at the first plane whose thickest face is
    /// thinner than <see cref="Epsilon"/>, for Z with the stand-ins of the vertex's edges: such a vertex has no fillers.
    /// </summary>
    /// <returns>Whether every plane has a face; when false, <paramref name="around"/> is incomplete.</returns>
    public static bool TryRead(LilMap map, ref SpaceAccessor faces, LilPoint vertex, out VertexFaces around)
    {
      var planes = default(Triple<Quad<Arm>>);
      var halves = default(Triple<float>);
      for (var a = 0; a < 3; a++)
      {
        var (b, c) = Others(Axes[a]);
        var quad = default(Quad<Arm>);
        var half = 0f;
        for (var quadrant = 0; quadrant < 4; quadrant++)
        {
          var cell = vertex;
          if ((quadrant & 1) == 0) cell = cell.Move(b, -1);
          if ((quadrant & 2) == 0) cell = cell.Move(c, -1);
          var arm = Arm.At(map, ref faces, cell, Axes[a]);
          quad[quadrant] = arm;
          half = MathF.Max(half, arm.Half);
        }
        planes[a] = quad;
        halves[a] = half;
        // The Z plane's stand-ins are still to come.
        if (half < Epsilon && Axes[a] != EnDimension.Z)
        {
          around = default;
          return false;
        }
      }
      around = new VertexFaces(planes, default, halves, false);
      var standIns = default(Quad<Arm>);
      var searched = false;
      for (var index = 0; index < 4; index++)
      {
        var (axis, sign) = (index < 2 ? EnDimension.X : EnDimension.Y, index % 2 == 0 ? -1 : 1);
        var edge = around.Edge(axis, sign);
        if (!edge.NeedsStandIn) continue;
        searched = true;
        standIns[index] = edge.WithStandIn(map, ref faces, sign > 0 ? vertex : vertex.Move(axis, -1)).StandIn;
        halves[2] = MathF.Max(halves[2], standIns[index].Half);
      }
      if (searched) around = new VertexFaces(planes, standIns, halves, true);
      return halves[2] >= Epsilon;
    }

    /// <summary>The face on axis index a's plane in a quadrant.</summary>
    public readonly Arm Face(int a, int quadrant) => _faces[a][quadrant];

    /// <inheritdoc/>
    public readonly Arm Across(EnDimension axis, int signB, int signC) =>
      Face(Index(axis), (signB > 0 ? 1 : 0) | (signC > 0 ? 2 : 0));

    /// <inheritdoc/>
    public readonly EdgeArms Edge(EnDimension axis, int sign)
    {
      // The edge's cells lie at the vertex (bit 1) or one below (bit 0) along its axis, per sign; its arms on the
      // plane ⊥b reach towards −c (bit 0) and +c (bit 1), those on the plane ⊥c towards −b and +b.
      var (b, c) = Others(axis);
      int o = Index(axis), ib = Index(b), ic = Index(c);
      var bitO = sign > 0 ? 1 : 0;
      return new EdgeArms(b, c,
        FaceAt(ib, o, bitO, ic, 0), FaceAt(ib, o, bitO, ic, 1),
        FaceAt(ic, o, bitO, ib, 0), FaceAt(ic, o, bitO, ib, 1),
        axis == EnDimension.Z ? default : _standIns[2 * o + bitO]);
    }

    /// <summary>The face on plane index p whose cell has the given bits along p's two other axes u and w.</summary>
    private readonly Arm FaceAt(int p, int u, int bitU, int w, int bitW)
    {
      var first = Index(Others(Axes[p]).B);
      return Face(p, first == u ? bitU | (bitW << 1) : bitW | (bitU << 1));
    }

    /// <summary>The face on axis a's plane in the quadrant of an octant.</summary>
    public readonly Arm InOctant(int a, Triple<int> signs)
    {
      var (b, c) = Others(Axes[a]);
      return Face(a, (signs[Index(b)] > 0 ? 1 : 0) | (signs[Index(c)] > 0 ? 2 : 0));
    }

    /// <summary>Finishes of the fillers of an octant.</summary>
    public readonly LilPieceFinishes Finishes(Triple<int> signs)
    {
      var z = Index(EnDimension.Z);
      if ((Best(z, signs) ?? ThickestStandIn()) is { } slab) return LilPieceFinishes.All(slab.FinishOn(signs[z]));
      var finishes = default(Triple<ushort>);
      for (var a = 0; a < 3; a++) finishes[a] = Best(a, signs)?.FinishOn(signs[a]) ?? 0;
      return Fallback(finishes);
    }

    /// <summary>The thickest stand-in of the vertex's edges, the first in their order when equal; null without one.</summary>
    private readonly Arm? ThickestStandIn()
    {
      var best = default(Arm);
      for (var index = 0; index < 4; index++)
        if (_standIns[index].Half > best.Half) best = _standIns[index];
      return best.IsPresent ? best : null;
    }

    /// <summary>
    /// The present face on axis a's plane nearest the octant: most signs in common with its quadrant, then quadrant
    /// order. Null when the plane has none.
    /// </summary>
    private readonly Arm? Best(int a, Triple<int> signs)
    {
      var (b, c) = Others(Axes[a]);
      Arm? best = null;
      var bestScore = -1;
      for (var quadrant = 0; quadrant < 4; quadrant++)
      {
        var arm = Face(a, quadrant);
        if (!arm.IsPresent) continue;
        var score = (((quadrant & 1) != 0) == (signs[Index(b)] > 0) ? 1 : 0) + (((quadrant & 2) != 0) == (signs[Index(c)] > 0) ? 1 : 0);
        if (score > bestScore) (best, bestScore) = (arm, score);
      }
      return best;
    }
  }

  #endregion

  #region Vertex boxes

  /// <summary>
  /// The filler of the edge along axis index a into an octant, as distance ranges from the vertex per axis index
  /// (along a: from its cut onwards).
  /// </summary>
  /// <returns>Whether the edge has a filler there.</returns>
  private static bool TryEdgeFiller(ref VertexFaces around, int a, Triple<int> signs, out Triple<float> low, out Triple<float> high)
  {
    low = default;
    high = default;
    var edge = around.Edge(Axes[a], signs[a]);
    int b = Index(edge.B), c = Index(edge.C);
    if (edge.Uncovered(signs[b], signs[c]) is not var (lowB, lowC)) return false;
    (low[a], high[a]) = (EdgeCut(ref around, Axes[a], signs[a], signs[b], signs[c], in edge), float.MaxValue);
    (low[b], high[b]) = (lowB, edge.HalfB);
    (low[c], high[c]) = (lowC, edge.HalfC);
    return true;
  }

  /// <summary>
  /// The uncovered parts of an octant's core as boxes of distances from the vertex (per axis index), merged greedily,
  /// appended to <paramref name="boxes"/>.
  /// </summary>
  private static void UncoveredBoxes(ref VertexFaces around, Triple<int> signs, List<(Triple<float> Low, Triple<float> High)> boxes)
  {
    Span<Triple<float>> lows = stackalloc Triple<float>[3];
    Span<Triple<float>> highs = stackalloc Triple<float>[3];
    var count = 0;
    for (var a = 0; a < 3; a++)
    {
      if (!TryEdgeFiller(ref around, a, signs, out var low, out var high)) continue;
      lows[count] = low;
      highs[count] = high;
      count++;
    }
    lows = lows[..count];
    highs = highs[..count];

    Span<float> breaksX = stackalloc float[MaxBreakpoints];
    Span<float> breaksY = stackalloc float[MaxBreakpoints];
    Span<float> breaksZ = stackalloc float[MaxBreakpoints];
    breaksX = breaksX[..Breakpoints(0, in around, lows, highs, breaksX)];
    breaksY = breaksY[..Breakpoints(1, in around, lows, highs, breaksY)];
    breaksZ = breaksZ[..Breakpoints(2, in around, lows, highs, breaksZ)];
    var size = new Triple<int>(breaksX.Length - 1, breaksY.Length - 1, breaksZ.Length - 1);
    Span<bool> open = stackalloc bool[size[0] * size[1] * size[2]];
    for (var k = 0; k < size[2]; k++)
    for (var j = 0; j < size[1]; j++)
    for (var i = 0; i < size[0]; i++)
    {
      var centre = new Triple<float>(Mid(breaksX, i), Mid(breaksY, j), Mid(breaksZ, k));
      open[OpenIndex(size, i, j, k)] = !IsCovered(centre, in around, lows, highs, signs);
    }
    Merge(open, size, breaksX, breaksY, breaksZ, boxes);
  }

  /// <summary>
  /// Sorted distinct bounds along an axis: 0, every face half-thickness and edge filler bound, up to the core extent.
  /// </summary>
  /// <returns>Number of bounds written to <paramref name="result"/>.</returns>
  private static int Breakpoints(int a, in VertexFaces around, ReadOnlySpan<Triple<float>> lows, ReadOnlySpan<Triple<float>> highs, Span<float> result)
  {
    var limit = around.Half[a];
    Span<float> values = stackalloc float[MaxBreakpoints];
    var count = 0;
    values[count++] = 0;
    values[count++] = limit;
    for (var quadrant = 0; quadrant < 4; quadrant++) values[count++] = around.Face(a, quadrant).Half;
    for (var index = 0; index < lows.Length; index++)
    {
      values[count++] = lows[index][a];
      values[count++] = highs[index][a];
    }
    // Insertion sort: equal values are interchangeable, so any correct sort gives the same sequence.
    for (var index = 1; index < count; index++)
    {
      var value = values[index];
      var at = index - 1;
      while (at >= 0 && values[at] > value)
      {
        values[at + 1] = values[at];
        at--;
      }
      values[at + 1] = value;
    }
    var written = 0;
    for (var index = 0; index < count; index++)
    {
      var clipped = MathF.Min(MathF.Max(values[index], 0), limit);
      if (written == 0 || clipped - result[written - 1] >= Epsilon / 2) result[written++] = clipped;
    }
    result[written - 1] = limit;
    return written;
  }

  /// <summary>Whether a point (distances from the vertex per axis index) of an octant lies in a panel or an edge filler.</summary>
  private static bool IsCovered(Triple<float> point, in VertexFaces around, ReadOnlySpan<Triple<float>> lows, ReadOnlySpan<Triple<float>> highs, Triple<int> signs)
  {
    for (var a = 0; a < 3; a++)
      if (point[a] <= around.InOctant(a, signs).Half) return true;
    for (var index = 0; index < lows.Length; index++)
    {
      var (low, high) = (lows[index], highs[index]);
      if (point[0] > low[0] && point[0] < high[0] && point[1] > low[1] && point[1] < high[1] && point[2] > low[2] && point[2] < high[2])
        return true;
    }
    return false;
  }

  /// <summary>Merge open grid cells into boxes: grow along X, then Y, then Z, starting from the first open cell in Z, Y, X order.</summary>
  private static void Merge(Span<bool> open, Triple<int> size, ReadOnlySpan<float> breaksX, ReadOnlySpan<float> breaksY, ReadOnlySpan<float> breaksZ,
    List<(Triple<float> Low, Triple<float> High)> boxes)
  {
    for (var k = 0; k < size[2]; k++)
    for (var j = 0; j < size[1]; j++)
    for (var i = 0; i < size[0]; i++)
    {
      if (!open[OpenIndex(size, i, j, k)]) continue;
      var i2 = i;
      while (i2 + 1 < size[0] && open[OpenIndex(size, i2 + 1, j, k)]) i2++;
      var j2 = j;
      while (j2 + 1 < size[1] && AllOpen(open, size, i, i2, j2 + 1, j2 + 1, k, k)) j2++;
      var k2 = k;
      while (k2 + 1 < size[2] && AllOpen(open, size, i, i2, j, j2, k2 + 1, k2 + 1)) k2++;
      for (var z = k; z <= k2; z++)
      for (var y = j; y <= j2; y++)
      for (var x = i; x <= i2; x++)
        open[OpenIndex(size, x, y, z)] = false;
      boxes.Add((new Triple<float>(breaksX[i], breaksY[j], breaksZ[k]), new Triple<float>(breaksX[i2 + 1], breaksY[j2 + 1], breaksZ[k2 + 1])));
    }
  }

  /// <summary>Whether every cell of an index range (inclusive) is open.</summary>
  private static bool AllOpen(Span<bool> open, Triple<int> size, int i1, int i2, int j1, int j2, int k1, int k2)
  {
    for (var z = k1; z <= k2; z++)
    for (var y = j1; y <= j2; y++)
    for (var x = i1; x <= i2; x++)
      if (!open[OpenIndex(size, x, y, z)]) return false;
    return true;
  }

  /// <summary>Index of grid cell (i, j, k) in the flat open-cell grid (X fastest).</summary>
  private static int OpenIndex(Triple<int> size, int i, int j, int k) => i + size[0] * (j + size[1] * k);

  #endregion

  #region Helpers

  /// <summary>A box grown by the reach of a gap search along X and Y.</summary>
  private static LilBox Grown(LilBox cells) =>
    new(new LilPoint(cells.Min.X - MissingBlocks.Reach, cells.Min.Y - MissingBlocks.Reach, cells.Min.Z),
      new LilPoint(cells.Size.X + 2 * MissingBlocks.Reach, cells.Size.Y + 2 * MissingBlocks.Reach, cells.Size.Z));

  /// <summary>Three values by axis index (X 0, Y 1, Z 2); a mutable value type for scratch data.</summary>
  private struct Triple<T> where T : unmanaged
  {
    /// <summary>Value for X.</summary>
    private T _x;

    /// <summary>Value for Y.</summary>
    private T _y;

    /// <summary>Value for Z.</summary>
    private T _z;

    /// <summary>Create from the three values.</summary>
    public Triple(T x, T y, T z) => (_x, _y, _z) = (x, y, z);

    /// <summary>The value of an axis index.</summary>
    public T this[int axis]
    {
      readonly get => axis switch { 0 => _x, 1 => _y, 2 => _z, _ => throw new ArgumentOutOfRangeException(nameof(axis)) };
      set
      {
        switch (axis)
        {
          case 0: _x = value; break;
          case 1: _y = value; break;
          case 2: _z = value; break;
          default: throw new ArgumentOutOfRangeException(nameof(axis));
        }
      }
    }
  }

  /// <summary>Four values by quadrant index; a mutable value type for scratch data.</summary>
  private struct Quad<T> where T : unmanaged
  {
    /// <summary>Value of quadrant 0.</summary>
    private T _q0;

    /// <summary>Value of quadrant 1.</summary>
    private T _q1;

    /// <summary>Value of quadrant 2.</summary>
    private T _q2;

    /// <summary>Value of quadrant 3.</summary>
    private T _q3;

    /// <summary>The value of a quadrant index.</summary>
    public T this[int quadrant]
    {
      readonly get => quadrant switch { 0 => _q0, 1 => _q1, 2 => _q2, 3 => _q3, _ => throw new ArgumentOutOfRangeException(nameof(quadrant)) };
      set
      {
        switch (quadrant)
        {
          case 0: _q0 = value; break;
          case 1: _q1 = value; break;
          case 2: _q2 = value; break;
          case 3: _q3 = value; break;
          default: throw new ArgumentOutOfRangeException(nameof(quadrant));
        }
      }
    }
  }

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

  /// <summary>Coordinate range of the distances [low, high] from a grid line at a coordinate, on the side with a sign.</summary>
  private static (float Min, float Max) Span(int line, int sign, float low, float high) =>
    sign > 0 ? (line + low, line + high) : (line - high, line - low);

  /// <summary>Middle of interval i of sorted bounds.</summary>
  private static float Mid(ReadOnlySpan<float> bounds, int i) => (bounds[i] + bounds[i + 1]) / 2;

  /// <summary>A vector from three components by axis index.</summary>
  private static Vector3 Vector(Triple<float> values) => new(values[0], values[1], values[2]);

  /// <summary>Give every axis without a finish the first non-zero finish of the axes, in X, Y, Z order.</summary>
  private static LilPieceFinishes Fallback(Triple<ushort> finishes)
  {
    var first = (ushort)0;
    for (var a = 0; a < 3; a++)
    {
      if (finishes[a] == 0) continue;
      first = finishes[a];
      break;
    }
    return new LilPieceFinishes(Or(finishes[0], first), Or(finishes[1], first), Or(finishes[2], first));
  }

  /// <summary>The value, or a fallback when 0.</summary>
  private static ushort Or(ushort value, ushort fallback) => value != 0 ? value : fallback;

  #endregion
}
