using System;
using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

/// <summary>
/// One box that closes a notch: part of the space next to a grid edge or vertex that the panels around it leave empty.
/// </summary>
/// <param name="Min">Minimum corner, meters, in the space's frame.</param>
/// <param name="Max">Maximum corner, meters, in the space's frame; above <see cref="Min"/> on every axis.</param>
/// <param name="Cells">
/// Cells owning every face the filler was computed from: a change to any of those faces stamps one of these cells.
/// </param>
/// <param name="Finishes">Finish of the box's sides per axis (see <see cref="NotchFillers"/> for the rule).</param>
internal readonly record struct NotchFiller(Vector3 Min, Vector3 Max, LilBox Cells, LilPieceMaterials Finishes);

/// <summary>The finish of a side of a face, with defaults resolved.</summary>
/// <param name="at">Address of the face.</param>
/// <param name="face">The face; it has a boundary.</param>
/// <param name="side">The side.</param>
/// <returns>Index in the map's finishes; 0 for none.</returns>
internal delegate ushort SideFinish(LilFaceRef at, LilFace face, EnFaceSide side);

/// <summary>
/// Notch fillers: where panels meet at a grid edge or vertex, the boxes that close the gaps between them. Pure and
/// deterministic; engine-neutral, so any realizer may use it.
/// </summary>
/// <remarks>
/// <para>
/// Model: every face with a boundary type of thickness above 0 (opening faces included: an opening's frame is at least as
/// deep as its wall; except holes, which draw nothing, so their faces count as missing) is a panel: a slab of that
/// thickness centered on its plane, covering exactly its 1×1 face. Four faces contain a grid edge, two on each plane
/// through it; around a vertex lie twelve.
/// </para>
/// <para>
/// Edge (a unit segment along axis a; b, c the other axes): its core is [−Hb, Hb] × [−Hc, Hc], H being half the
/// thickest face on the plane perpendicular to that axis. In quadrant (sb, sc) the arm on the plane ⊥b toward sc
/// covers |b| ≤ its half-thickness, the arm on the plane ⊥c toward sb covers |c| ≤ its half-thickness, so the uncovered
/// part of the core quadrant is one rectangle. It runs along the edge, cut back at each end past the panel lying across
/// the edge there and past the filler of any lower-axis edge (X before Y before Z) leaving that vertex into the same
/// octant with an overlapping cross-section, so fillers never overlap panels or each other, and horizontal (slab)
/// fillers own the corner. Except that a vertical corner of walls comes before any horizontal edge: where such a corner
/// rises from a slab's level beside the slab's edge (as where an annex's roof meets the corner of a taller part), it runs
/// down to the slab's plane and the slab's filler stops at it, so no slab color shows in the wall. A straight wall, a T
/// or a cross gives nothing; an L corner gives its outer quadrant.
/// </para>
/// <para>
/// Gaps: an edge without a face on one of its planes may take that plane's H from the panel a gap beside it stands in
/// for. The stand-in covers nothing, so what ends at the edge is filled out as far as it reaches beside the gap, and an
/// edge without any face stays empty.
/// </para>
/// <para>
/// Which gaps are searched depends on the edge; the first that gives a panel decides. Other edges need none, since nothing
/// at them would be left uncovered.
/// <list type="bullet">
/// <item>One slab (a free rim): a gap followed along it (<see cref="GapRuns"/>), else the side of a hole in it
/// (<see cref="HoleSides"/>).</item>
/// <item>One wall (its free end, top or foot): a gap from slab to slab at its end (<see cref="GapRuns"/>), else the side of
/// a hole in it, else missing blocks of a panel across it (<see cref="MissingBlocks"/>), else a gap followed along it.</item>
/// <item>Two slabs or two walls in line that differ in thickness (a step): missing blocks of the panel across them.</item>
/// </list>
/// Of the panels that two missing positions beside an edge stand in for, the thicker counts.
/// </para>
/// <para>
/// Vertex: its core octants are [0, Hx] × [0, Hy] × [0, Hz] (signed), H from the faces around the vertex and the stand-ins
/// of its edges; none when any H is 0. A point of an octant is covered by a face in the octant's quadrant of that face's
/// plane, or by the (cut) filler of an edge leaving the vertex into the octant. The rest is split on every thickness and
/// filler bound, and the uncovered parts are merged greedily (X, then Y, then Z) into boxes.
/// </para>
/// <para>
/// Dependencies: an edge filler reads the faces around both end vertices (2×2×2 cells each), a vertex filler those
/// around its vertex; <see cref="NotchFiller.Cells"/> holds them, grown by the search's reach along X and Y when a gap was
/// searched, and along Z too when that search may follow a wall up or down, or ask whether a missing wall is closed
/// above or below. Whether one is searched is decided by the faces of the smaller box alone, so a change outside a
/// filler's box never affects it. Panels thinner than 1 m are assumed.
/// </para>
/// <para>
/// Finishes: when a Z-plane face (floor or roof) lies around the edge or vertex, every side takes the finish of that
/// slab on the side where the filler lies (the bottom of a floor, the top of a roof), so walls never look taller; with
/// only a slab's stand-in there, that slab's finish likewise. But where the filler lies in the place of a missing wall
/// block (<see cref="GapRuns"/>), only its top and bottom do, going on from the floor or ceiling, and the other sides go
/// on from that wall, so no strip of slab shows in it. Such a block must be closed within a gap's height beyond the slab
/// (by that wall or another slab), so the roof edge of a lower part below a taller one keeps the roof's finish. Without a
/// slab the sides perpendicular to an axis continue the outer surface of the faces on that axis's plane: the face next to
/// the filler's quadrant (or, absent, the opposite one), its finish on the filler's side, or likewise the wall that a gap
/// there stands in for. An axis with neither takes the first non-zero finish of the other axes, in X, Y, Z order.
/// </para>
/// <para>
/// Performance: faces are read through a <see cref="SpaceAccessor"/>; a vertex reads its twelve faces once (fewer when
/// the first planes already rule fillers out) and derives the six edges leaving it from them; all working data are value
/// types.
/// </para>
/// </remarks>
internal static class NotchFillers
{
  /// <summary>The three axes, in order.</summary>
  internal static readonly EnDimension[] Axes = [EnDimension.X, EnDimension.Y, EnDimension.Z];

  /// <summary>Signs of the two sides of a grid line or plane, minus first.</summary>
  private static readonly int[] Signs = [-1, 1];

  /// <summary>The same, plus first.</summary>
  private static readonly int[] SignsPlusFirst = [1, -1];

  /// <summary>Thinner extents than this (meters) are no notch.</summary>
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
  /// Cells owning every face an edge's fillers may be computed from: <see cref="EdgeCells"/> grown by the reach of a gap
  /// search along every axis, for the edge or an edge at its ends. Fillers whose computation searched carry the part of
  /// this box the search may read as <see cref="NotchFiller.Cells"/>.
  /// </summary>
  /// <param name="start">Minimum end of the edge, a grid vertex.</param>
  /// <param name="axis">Direction of the edge.</param>
  /// <returns>The box; a change outside it never affects the edge's fillers.</returns>
  public static LilBox EdgeSearchCells(LilPoint start, EnDimension axis) =>
    Grown(EdgeCells(start, axis), EnSearch.Upright);

  /// <summary><see cref="VertexCells"/> grown like <see cref="EdgeSearchCells"/>.</summary>
  /// <param name="vertex">The grid vertex.</param>
  /// <returns>The box; a change outside it never affects the vertex's fillers.</returns>
  public static LilBox VertexSearchCells(LilPoint vertex) => Grown(VertexCells(vertex), EnSearch.Upright);

  /// <summary>Fillers of a grid edge, in quadrant order (sb −/+, then sc −/+; b, c the other axes ascending).</summary>
  /// <param name="map">The map (boundary types).</param>
  /// <param name="space">The space.</param>
  /// <param name="start">Minimum end of the edge, a grid vertex.</param>
  /// <param name="axis">Direction of the edge.</param>
  /// <param name="finishOf">Resolves the finish of a face side; null to take it as the face has it.</param>
  /// <returns>0 to 4 fillers.</returns>
  public static IReadOnlyList<NotchFiller> ForEdge(LilMap map, LilSpace space, LilPoint start, EnDimension axis, SideFinish? finishOf = null)
  {
    var faces = space.CreateAccessor();
    return ForEdge(map, ref faces, start, axis, finishOf);
  }

  /// <summary>Fillers of a grid edge; see <see cref="ForEdge(LilMap, LilSpace, LilPoint, EnDimension, SideFinish)"/>.</summary>
  /// <param name="map">The map (boundary types).</param>
  /// <param name="faces">Reader of the space; reuse one across calls on the same space.</param>
  /// <param name="start">Minimum end of the edge, a grid vertex.</param>
  /// <param name="axis">Direction of the edge.</param>
  /// <param name="finishOf">Resolves the finish of a face side; null to take it as the face has it.</param>
  /// <returns>0 to 4 fillers.</returns>
  public static IReadOnlyList<NotchFiller> ForEdge(LilMap map, ref SpaceAccessor faces, LilPoint start, EnDimension axis, SideFinish? finishOf = null)
  {
    // Most edges have no face on the plane ⊥B, and two equally thick or none on the plane ⊥C: nothing, not even beside a gap.
    var (b0, c0) = Others(axis);
    var planeBMinus = Arm.At(map, ref faces, start.Move(c0, -1), b0);
    var planeBPlus = Arm.At(map, ref faces, start, b0);
    var planeCMinus = Arm.At(map, ref faces, start.Move(b0, -1), c0);
    var planeCPlus = Arm.At(map, ref faces, start, c0);
    if (!planeBMinus.IsPresent && !planeBPlus.IsPresent && MathF.Abs(planeCMinus.Half - planeCPlus.Half) < Epsilon) return None;
    var edge = new EdgeArms(b0, c0, planeBMinus, planeBPlus, planeCMinus, planeCPlus);
    var search = edge.NeededSearch;
    if (search != EnSearch.None) edge = edge.WithStandIn(map, ref faces, start);
    if (edge.HalfB < Epsilon || edge.HalfC < Epsilon) return None;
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
        var finishSearch = edge.TryGetMissingWall(map, ref faces, start, signC, out var wall);
        var cells = Grown(EdgeCells(start, axis), Wider(Wider(search, finishSearch), Wider(atStart.Search, atEnd.Search)));
        Triple<float> min = default, max = default;
        (min[a], max[a]) = (start.Get(axis) + startCut, start.Get(axis) + 1 - endCut);
        (min[b], max[b]) = Span(start.Get(edge.B), signB, lowB, edge.HalfB);
        (min[c], max[c]) = Span(start.Get(edge.C), signC, lowC, edge.HalfC);
        (fillers ??= new List<NotchFiller>(4)).Add(new NotchFiller(Vector(min), Vector(max), cells, edge.Finishes(signB, signC, wall, finishOf)));
      }
    }
    return fillers ?? None;
  }

  /// <summary>Fillers of a grid vertex, by octant (X sign fastest, minus first), boxes of one octant in merge order.</summary>
  /// <param name="map">The map (boundary types).</param>
  /// <param name="space">The space.</param>
  /// <param name="vertex">The grid vertex.</param>
  /// <param name="finishOf">Resolves the finish of a face side; null to take it as the face has it.</param>
  /// <returns>The fillers; empty when any axis has neither a panel nor a stand-in around the vertex.</returns>
  public static IReadOnlyList<NotchFiller> ForVertex(LilMap map, LilSpace space, LilPoint vertex, SideFinish? finishOf = null)
  {
    var faces = space.CreateAccessor();
    return ForVertex(map, ref faces, vertex, finishOf);
  }

  /// <summary>Fillers of a grid vertex; see <see cref="ForVertex(LilMap, LilSpace, LilPoint, SideFinish)"/>.</summary>
  /// <param name="map">The map (boundary types).</param>
  /// <param name="faces">Reader of the space; reuse one across calls on the same space.</param>
  /// <param name="vertex">The grid vertex.</param>
  /// <param name="finishOf">Resolves the finish of a face side; null to take it as the face has it.</param>
  /// <returns>The fillers; empty when any axis has neither a panel nor a stand-in around the vertex.</returns>
  public static IReadOnlyList<NotchFiller> ForVertex(LilMap map, ref SpaceAccessor faces, LilPoint vertex, SideFinish? finishOf = null)
  {
    if (!VertexFaces.TryRead(map, ref faces, vertex, out var around)) return None;
    List<NotchFiller>? fillers = null;
    var boxes = new List<(Triple<float> Low, Triple<float> High)>();
    for (var octant = 0; octant < 8; octant++)
    {
      var signs = new Triple<int>((octant & 1) != 0 ? 1 : -1, (octant & 2) != 0 ? 1 : -1, (octant & 4) != 0 ? 1 : -1);
      boxes.Clear();
      UncoveredBoxes(ref around, signs, boxes);
      if (boxes.Count == 0) continue;
      var finishes = around.Finishes(map, ref faces, vertex, signs, finishOf, out var finishSearch);
      var cells = Grown(VertexCells(vertex), Wider(around.Search, finishSearch));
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
  /// <returns>Meters; 0 for an open face and for one cut by a hole, which draws nothing.</returns>
  internal static float PanelHalf(LilMap map, LilFace face) => OpeningTrims.IsHole(map, face.Opening) ? 0 : TypeHalf(map, face.BoundaryType);

  /// <summary>Half the thickness of a boundary type, meters; 0 for none or an unknown one.</summary>
  internal static float TypeHalf(LilMap map, ushort type) => type == 0 || type >= map.BoundaryTypes.Count ? 0 : map.BoundaryTypes[type].Thickness / 2;

  #endregion

  #region Edge cuts

  /// <summary>Where <see cref="EdgeCut{TFaces}"/> gets the faces around one vertex.</summary>
  private interface IVertexFaceSource
  {
    /// <summary>The face on the plane ⊥<paramref name="axis"/> at the vertex in quadrant (signB, signC) of its other axes.</summary>
    Arm Across(EnDimension axis, int signB, int signC);

    /// <summary>The edge leaving the vertex along an axis toward a sign.</summary>
    EdgeArms Edge(EnDimension axis, int sign);

    /// <summary>The faces of that edge, without searching for a stand-in (so the search's reach isn't needed).</summary>
    EdgeArms Arms(EnDimension axis, int sign);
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

    /// <summary>The widest search for a gap that an edge read so far needed.</summary>
    public EnSearch Search { get; private set; }

    /// <summary>Create a reader of the faces around a vertex.</summary>
    public FaceReader(LilMap map, SpaceAccessor faces, LilPoint vertex) => (_map, _faces, _vertex, Search) = (map, faces, vertex, EnSearch.None);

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
      var search = edge.NeededSearch;
      if (search == EnSearch.None) return edge;
      Search = Wider(Search, search);
      return edge.WithStandIn(_map, ref _faces, start);
    }

    /// <inheritdoc/>
    public EdgeArms Arms(EnDimension axis, int sign) => EdgeArms.Of(_map, ref _faces, sign > 0 ? _vertex : _vertex.Move(axis, -1), axis);
  }

  /// <summary>
  /// How far an edge filler in quadrant (signB, signC) is cut back from a vertex at one of its ends: past the panel
  /// lying across the edge there (the face on the plane ⊥axis in that quadrant), and past the filler of every edge of
  /// a lower axis leaving the vertex into the same octant whose cross-section overlaps this one; a vertical corner of
  /// walls comes before horizontal edges, though (<see cref="IsCornerFirst"/>). The vertex fills what such a cut leaves
  /// uncovered.
  /// </summary>
  /// <typeparam name="TFaces">Source of the faces around the end vertex (a struct, so calls are not virtual).</typeparam>
  /// <param name="vertex">Faces around the end vertex.</param>
  /// <param name="axis">Axis of the edge.</param>
  /// <param name="direction">Sign along the axis from the vertex into the edge.</param>
  /// <param name="signB">Quadrant sign on the edge's first other axis.</param>
  /// <param name="signC">Quadrant sign on the edge's second other axis.</param>
  /// <param name="edge">The edge's faces.</param>
  /// <returns>Distance from the vertex, meters; 0 when nothing cuts.</returns>
  private static float EdgeCut<TFaces>(ref TFaces vertex, EnDimension axis, int direction, int signB, int signC, in EdgeArms edge)
    where TFaces : struct, IVertexFaceSource
  {
    var signs = default(Triple<int>);
    (signs[Index(axis)], signs[Index(edge.B)], signs[Index(edge.C)]) = (direction, signB, signC);
    var cut = vertex.Across(axis, signB, signC).Half;
    if (edge.Uncovered(signB, signC) is not var (lowB, lowC)) return cut;
    foreach (var other in Axes)
    {
      if (other == axis) continue;
      // Of the higher axes only Z can come first: a corner of walls, before a horizontal edge.
      var isLower = Index(other) < Index(axis);
      if (!isLower && other != EnDimension.Z) continue;
      // A corner of walls has faces on both planes, so it never stands in for a gap: its faces tell enough.
      var crossing = isLower ? vertex.Edge(other, signs[Index(other)]) : vertex.Arms(other, signs[Index(other)]);
      var isCornerFirst = axis == EnDimension.Z ? IsCornerFirst(in edge) : other == EnDimension.Z && IsCornerFirst(in crossing);
      if (isLower == isCornerFirst) continue;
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

  /// <summary>
  /// Whether, of a horizontal edge's and a vertical edge's fillers leaving a vertex into one octant, the vertical one
  /// comes first: when it is a corner of walls, which then rises beside the horizontal one (a slab's edge, or a gap's
  /// that stands in for one). Otherwise the lower axis comes first, so slab fillers own the corner.
  /// </summary>
  private static bool IsCornerFirst(in EdgeArms vertical) => vertical.IsWallCorner;

  #endregion

  #region Faces

  /// <summary>A face and its panel half-thickness (0 when open).</summary>
  private readonly record struct Arm(PanelFace Panel, float Half)
  {
    /// <summary>Whether there is a panel.</summary>
    public bool IsPresent => Half >= Epsilon / 2;

    /// <summary>The face at an address, with its half-thickness (0 for a face cut by a hole, which draws nothing).</summary>
    public static Arm At(LilMap map, ref SpaceAccessor faces, LilPoint cell, EnDimension axis)
    {
      var at = new LilFaceRef(cell, axis);
      var face = faces.GetFace(at);
      return new Arm(new PanelFace(at, face), PanelHalf(map, face));
    }

    /// <summary>Its finish on the side with a sign (minus → A), as a lookup gives it; without one, as the face has it.</summary>
    public ushort FinishOn(int sign, SideFinish? finishes)
    {
      var side = sign < 0 ? EnFaceSide.A : EnFaceSide.B;
      return finishes is null || Panel.Face.BoundaryType == 0 ? Panel.Face.GetFinish(side) : finishes(Panel.At, Panel.Face, side);
    }
  }

  /// <summary>
  /// The four faces containing a grid edge: on the plane ⊥<see cref="B"/> the arms toward −C and +C, on the plane
  /// ⊥<see cref="C"/> the arms toward −B and +B. An edge with arms on one plane only may also have a stand-in on the
  /// other: the slab or wall that a gap beside it stands in for, which widens the core but covers nothing.
  /// </summary>
  private readonly struct EdgeArms
  {
    /// <summary>Arm on the plane ⊥B toward −C.</summary>
    private readonly Arm _planeBMinus;

    /// <summary>Arm on the plane ⊥B toward +C.</summary>
    private readonly Arm _planeBPlus;

    /// <summary>Arm on the plane ⊥C toward −B.</summary>
    private readonly Arm _planeCMinus;

    /// <summary>Arm on the plane ⊥C toward +B.</summary>
    private readonly Arm _planeCPlus;

    /// <summary>Create the arms of an edge whose other axes are <paramref name="b"/> and <paramref name="c"/> (ascending).</summary>
    public EdgeArms(EnDimension b, EnDimension c, Arm planeBMinus, Arm planeBPlus, Arm planeCMinus, Arm planeCPlus, Arm standIn = default)
    {
      (B, C) = (b, c);
      (_planeBMinus, _planeBPlus, _planeCMinus, _planeCPlus) = (planeBMinus, planeBPlus, planeCMinus, planeCPlus);
      StandIn = standIn;
    }

    /// <summary>
    /// What a gap beside the edge stands in for, a panel on the plane without arms; not present when there is none or none
    /// was searched.
    /// </summary>
    public Arm StandIn { get; }

    /// <summary>Whether the stand-in is on the plane ⊥B; else on the plane ⊥C.</summary>
    private bool StandsInOnB => !_planeBMinus.IsPresent && !_planeBPlus.IsPresent;

    /// <summary>Whether the arms on the plane that has some differ in thickness, as when there is only one.</summary>
    private bool IsUneven => StandsInOnB
      ? MathF.Abs(_planeCMinus.Half - _planeCPlus.Half) >= Epsilon
      : MathF.Abs(_planeBMinus.Half - _planeBPlus.Half) >= Epsilon;

    /// <summary>Whether that plane has an arm on one side only.</summary>
    private bool IsSingle => StandsInOnB
      ? _planeCMinus.IsPresent != _planeCPlus.IsPresent
      : _planeBMinus.IsPresent != _planeBPlus.IsPresent;

    /// <summary>Whether the edge has a slab on one side only, and no wall.</summary>
    private bool IsRim => C == EnDimension.Z && StandsInOnB && IsSingle;

    /// <summary>Whether this is a vertical edge with a wall on both of its planes: a corner of walls.</summary>
    public bool IsWallCorner => C == EnDimension.Y
      && (_planeBMinus.IsPresent || _planeBPlus.IsPresent) && (_planeCMinus.IsPresent || _planeCPlus.IsPresent);

    /// <summary>
    /// The search a stand-in takes: none when both planes have arms, or when those on one plane are equally thick, so that
    /// it couldn't leave anything uncovered.
    /// </summary>
    public EnSearch NeededSearch
    {
      get
      {
        if (!StandsInOnB && (_planeCMinus.IsPresent || _planeCPlus.IsPresent) || !IsUneven) return EnSearch.None;
        // Only a slab's outline stays in its layer.
        return IsRim ? EnSearch.Level : EnSearch.Upright;
      }
    }

    /// <summary>
    /// The wall of which a block is missing at a horizontal edge with a slab, or with one standing in, below (−1) or above
    /// (1) it; not present when there is none.
    /// </summary>
    /// <returns>The search it took.</returns>
    public EnSearch TryGetMissingWall(LilMap map, ref SpaceAccessor faces, LilPoint start, int side, out Arm wall)
    {
      wall = default;
      if (C != EnDimension.Z || (side > 0 ? _planeBPlus : _planeBMinus).IsPresent || _planeCMinus.IsPresent && _planeCPlus.IsPresent) return EnSearch.None;
      var isSlab = _planeCMinus.IsPresent || _planeCPlus.IsPresent;
      if (!isSlab && !StandIn.IsPresent) return EnSearch.None;
      var axis = PanelOutline.Third(B, C);
      var sides = side > 0 ? EnCrossingSides.Plus : EnCrossingSides.Minus;
      if (isSlab && GapRuns.TryGetPanel(map, ref faces, start, axis, EnDimension.Z, sides, out var face, out _)
        || !StandsInOnB && GapRuns.TryGetWallBeside(map, ref faces, start, axis, side, out face)) wall = new Arm(face, PanelHalf(map, face.Face));
      // Whether the missing wall is closed is asked up to a gap's height away.
      return EnSearch.Upright;
    }

    /// <summary>The edge with its stand-in, when <see cref="NeededSearch"/> asks for one.</summary>
    /// <param name="map">The map (boundary types, openings).</param>
    /// <param name="faces">Reader of the space.</param>
    /// <param name="start">Minimum end of the edge.</param>
    public EdgeArms WithStandIn(LilMap map, ref SpaceAccessor faces, LilPoint start)
    {
      var axis = PanelOutline.Third(B, C);
      // Normals of the plane with arms and of the one without.
      var (present, missing) = StandsInOnB ? (C, B) : (B, C);
      PanelFace panel;
      float half;
      if (IsRim)
      {
        GapRuns.TryGetRimWall(map, ref faces, start, axis, out panel, out half);
        return WithStandIn(new Arm(panel, half));
      }
      if (IsSingle
        && (axis == EnDimension.Z && GapRuns.TryGetEndWall(map, ref faces, start, out panel, out half)
          || HoleSides.TryGetPanel(map, ref faces, start, axis, present, out panel, out half)))
        return WithStandIn(new Arm(panel, half));

      var isMinusGap = MissingBlocks.TryGetPanel(map, ref faces, start.Move(present, -1), missing, out var minusPanel, out var minusHalf);
      var isPlusGap = MissingBlocks.TryGetPanel(map, ref faces, start, missing, out var plusPanel, out var plusHalf);
      if (isMinusGap || isPlusGap) return WithStandIn(plusHalf > minusHalf ? new Arm(plusPanel, plusHalf) : new Arm(minusPanel, minusHalf));
      if (IsSingle) GapRuns.TryGetPanel(map, ref faces, start, axis, present, EnCrossingSides.Both, out panel, out half);
      else (panel, half) = (default, 0);
      return WithStandIn(new Arm(panel, half));
    }

    /// <summary>The edge with a given stand-in.</summary>
    public EdgeArms WithStandIn(Arm standIn) => new(B, C, _planeBMinus, _planeBPlus, _planeCMinus, _planeCPlus, standIn);

    /// <summary>First other axis.</summary>
    public EnDimension B { get; }

    /// <summary>Second other axis.</summary>
    public EnDimension C { get; }

    /// <summary>Core half-extent along B: half the thickest arm on the plane ⊥B, or the stand-in there.</summary>
    public float HalfB => StandsInOnB ? StandIn.Half : MathF.Max(_planeBMinus.Half, _planeBPlus.Half);

    /// <summary>Core half-extent along C, likewise.</summary>
    public float HalfC => MathF.Max(MathF.Max(_planeCMinus.Half, _planeCPlus.Half), StandsInOnB ? 0 : StandIn.Half);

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
    public LilPieceMaterials Finishes(int signB, int signC, Arm wall, SideFinish? finishOf)
    {
      // Slab rule: a Z-plane arm (always on the plane ⊥C), or else the slab a gap stands in for.
      if (C == EnDimension.Z)
      {
        var beside = wall.FinishOn(signB, finishOf);
        return BesideSlab((Pick(_planeCMinus, _planeCPlus, signB) ?? StandIn).FinishOn(signC, finishOf), beside, beside);
      }
      var finishes = default(Triple<ushort>);
      finishes[Index(B)] = (Pick(_planeBMinus, _planeBPlus, signC) ?? StandIn).FinishOn(signB, finishOf);
      finishes[Index(C)] = (Pick(_planeCMinus, _planeCPlus, signB) ?? StandIn).FinishOn(signC, finishOf);
      return Fallback(finishes);
    }

    /// <summary>The arm toward a sign if present, else the opposite one if present.</summary>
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
  /// vertex and their stand-ins, so they need no reads.
  /// </summary>
  private struct VertexFaces : IVertexFaceSource
  {
    /// <summary>Faces by axis index, then quadrant.</summary>
    private readonly Triple<Quad<Arm>> _faces;

    /// <summary>Stand-ins (<see cref="EdgeArms.StandIn"/>) of the edges leaving the vertex toward minus, by axis index.</summary>
    private readonly Triple<Arm> _standInsMinus;

    /// <summary>Stand-ins of the edges leaving it toward plus.</summary>
    private readonly Triple<Arm> _standInsPlus;

    /// <summary>Create from the faces, the stand-ins, the core half-extents and the widest search made.</summary>
    private VertexFaces(Triple<Quad<Arm>> faces, Triple<Arm> standInsMinus, Triple<Arm> standInsPlus, Triple<float> half, EnSearch search) =>
      (_faces, _standInsMinus, _standInsPlus, Half, Search) = (faces, standInsMinus, standInsPlus, half, search);

    /// <summary>The widest search for a gap that an edge needed.</summary>
    public EnSearch Search { get; }

    /// <summary>Core half-extent per axis index: half the thickest face or stand-in on that axis's plane.</summary>
    public Triple<float> Half { get; }

    /// <summary>
    /// Read the faces around a vertex and the stand-ins of its edges. Stops early at most vertices without fillers: those
    /// without a wall on some plane and either equally thick slabs all around, which cover it whole, or neither a slab nor
    /// another wall.
    /// </summary>
    /// <returns>Whether every plane has a face or a stand-in; when false, <paramref name="around"/> is incomplete.</returns>
    public static bool TryRead(LilMap map, ref SpaceAccessor faces, LilPoint vertex, out VertexFaces around)
    {
      around = default;
      var planes = default(Triple<Quad<Arm>>);
      var halves = default(Triple<float>);
      planes[0] = ReadPlane(map, ref faces, vertex, EnDimension.X, out var countX, out var halfX);
      var (countY, halfY) = (0, 0f);
      if (countX > 0) planes[1] = ReadPlane(map, ref faces, vertex, EnDimension.Y, out countY, out halfY);
      planes[2] = ReadPlane(map, ref faces, vertex, EnDimension.Z, out var countZ, out var halfZ);
      if (countX == 0 || countY == 0)
      {
        if (countZ == 4 && IsEven(planes[2])) return false;
        if (countX == 0) planes[1] = ReadPlane(map, ref faces, vertex, EnDimension.Y, out countY, out halfY);
        if (countX == 0 && countY == 0 && countZ == 0) return false;
      }
      (halves[0], halves[1], halves[2]) = (halfX, halfY, halfZ);

      around = new VertexFaces(planes, default, default, halves, EnSearch.None);
      var (minus, plus) = (default(Triple<Arm>), default(Triple<Arm>));
      var search = EnSearch.None;
      foreach (var axis in Axes)
      {
        foreach (var sign in Signs)
        {
          var edge = around.Edge(axis, sign);
          var needed = edge.NeededSearch;
          if (needed == EnSearch.None) continue;
          search = Wider(search, needed);
          edge = edge.WithStandIn(map, ref faces, sign > 0 ? vertex : vertex.Move(axis, -1));
          if (sign > 0) plus[Index(axis)] = edge.StandIn;
          else minus[Index(axis)] = edge.StandIn;
          halves[Index(edge.B)] = MathF.Max(halves[Index(edge.B)], edge.HalfB);
          halves[Index(edge.C)] = MathF.Max(halves[Index(edge.C)], edge.HalfC);
        }
      }
      if (search != EnSearch.None) around = new VertexFaces(planes, minus, plus, halves, search);
      return halves[0] >= Epsilon && halves[1] >= Epsilon && halves[2] >= Epsilon;
    }

    /// <summary>Whether four panels are equally thick.</summary>
    private static bool IsEven(Quad<Arm> panels) =>
      MathF.Abs(panels[1].Half - panels[0].Half) < Epsilon && MathF.Abs(panels[2].Half - panels[0].Half) < Epsilon
      && MathF.Abs(panels[3].Half - panels[0].Half) < Epsilon;

    /// <summary>The four faces on an axis's plane at a vertex, how many are panels, and half the thickest.</summary>
    private static Quad<Arm> ReadPlane(LilMap map, ref SpaceAccessor faces, LilPoint vertex, EnDimension axis, out int count, out float half)
    {
      var (b, c) = Others(axis);
      var quad = default(Quad<Arm>);
      (count, half) = (0, 0);
      for (var quadrant = 0; quadrant < 4; quadrant++)
      {
        var cell = vertex;
        if ((quadrant & 1) == 0) cell = cell.Move(b, -1);
        if ((quadrant & 2) == 0) cell = cell.Move(c, -1);
        var arm = Arm.At(map, ref faces, cell, axis);
        quad[quadrant] = arm;
        if (arm.IsPresent) count++;
        half = MathF.Max(half, arm.Half);
      }
      return quad;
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
      // plane ⊥b reach toward −c (bit 0) and +c (bit 1), those on the plane ⊥c toward −b and +b.
      var (b, c) = Others(axis);
      int o = Index(axis), ib = Index(b), ic = Index(c);
      var bitO = sign > 0 ? 1 : 0;
      return new EdgeArms(b, c,
        FaceAt(ib, o, bitO, ic, 0), FaceAt(ib, o, bitO, ic, 1),
        FaceAt(ic, o, bitO, ib, 0), FaceAt(ic, o, bitO, ib, 1),
        sign > 0 ? _standInsPlus[o] : _standInsMinus[o]);
    }

    /// <inheritdoc/>
    public readonly EdgeArms Arms(EnDimension axis, int sign) => Edge(axis, sign);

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

    /// <summary>Finishes of the fillers of an octant, and the search they took.</summary>
    public readonly LilPieceMaterials Finishes(LilMap map, ref SpaceAccessor faces, LilPoint vertex, Triple<int> signs, SideFinish? finishOf, out EnSearch search)
    {
      search = EnSearch.None;
      var finishes = default(Triple<ushort>);
      for (var a = 0; a < 3; a++) finishes[a] = Best(a, signs)?.FinishOn(signs[a], finishOf) ?? 0;
      var z = Index(EnDimension.Z);
      if ((Best(z, signs) ?? ThickestSlabStandIn()) is not { } slab) return Fallback(finishes);

      // The missing walls on this side of the slab, by their normals; a wall that is there goes on beside them.
      var isMissing = false;
      for (var a = 0; a < z; a++)
      {
        var along = z - 1 - a;
        foreach (var sign in signs[along] > 0 ? SignsPlusFirst : Signs)
        {
          search = Wider(search, Edge(Axes[along], sign)
            .TryGetMissingWall(map, ref faces, GapFaces.EdgeFrom(vertex, Axes[along], sign), signs[z], out var wall));
          if (!wall.IsPresent) continue;
          (finishes[a], isMissing) = (wall.FinishOn(signs[a], finishOf), true);
          break;
        }
      }
      return BesideSlab(slab.FinishOn(signs[z], finishOf), isMissing ? finishes[0] : (ushort)0, isMissing ? finishes[1] : (ushort)0);
    }

    /// <summary>
    /// The thickest slab that a gap at the vertex's horizontal edges stands in for, the first along −X, +X, −Y, +Y when
    /// equal; null without one. Only for a vertex without a slab: elsewhere those edges may stand in for a wall.
    /// </summary>
    private readonly Arm? ThickestSlabStandIn()
    {
      var best = default(Arm);
      for (var axis = 0; axis < 2; axis++)
      {
        if (_standInsMinus[axis].Half > best.Half) best = _standInsMinus[axis];
        if (_standInsPlus[axis].Half > best.Half) best = _standInsPlus[axis];
      }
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
  /// (along a: from its cut onward).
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
      var center = new Triple<float>(Mid(breaksX, i), Mid(breaksY, j), Mid(breaksZ, k));
      open[OpenIndex(size, i, j, k)] = !IsCovered(center, in around, lows, highs, signs);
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
  private static bool IsCovered(
    Triple<float> point, in VertexFaces around, ReadOnlySpan<Triple<float>> lows, ReadOnlySpan<Triple<float>> highs, Triple<int> signs)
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

  /// <summary>
  /// Finishes of a filler beside a slab: the slab's on every side, or on top and bottom only where walls are missing.
  /// </summary>
  /// <param name="slab">The slab's finish on the filler's side.</param>
  /// <param name="wallX">Finish of the missing wall on the sides perpendicular to X; 0 for none.</param>
  /// <param name="wallY">The same for Y.</param>
  private static LilPieceMaterials BesideSlab(ushort slab, ushort wallX, ushort wallY) =>
    wallX == 0 && wallY == 0 ? LilPieceMaterials.All(slab) : new LilPieceMaterials(wallX != 0 ? wallX : wallY, wallY != 0 ? wallY : wallX, slab);

  /// <summary>How far the search for a gap reaches, narrowest first.</summary>
  private enum EnSearch : byte
  {
    /// <summary>No search.</summary>
    None,

    /// <summary>Along X and Y only: a slab's free rim (a gap followed along it, or the side of a hole in it).</summary>
    Level,

    /// <summary>
    /// Along Z too: every other search (a wall's end, missing blocks, the side of a hole in a wall), and whether a missing
    /// wall is closed above or below.
    /// </summary>
    Upright,
  }

  /// <summary>The wider of two searches.</summary>
  private static EnSearch Wider(EnSearch left, EnSearch right) => left > right ? left : right;

  /// <summary>
  /// A box grown by the reach of a search, along X and Y one more toward minus: a face found at the end of that reach has a
  /// cell beyond it, whose owner may decide its finish. (Along Z a found slab lies a layer inside the reach.)
  /// </summary>
  private static LilBox Grown(LilBox cells, EnSearch search)
  {
    if (search == EnSearch.None) return cells;
    var reachZ = search == EnSearch.Upright ? GapFaces.MaxHeight : 0;
    return new LilBox(new LilPoint(cells.Min.X - GapFaces.MaxLength - 1, cells.Min.Y - GapFaces.MaxLength - 1, cells.Min.Z - reachZ),
      new LilPoint(cells.Size.X + 2 * GapFaces.MaxLength + 1, cells.Size.Y + 2 * GapFaces.MaxLength + 1, cells.Size.Z + 2 * reachZ));
  }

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
  private static LilPieceMaterials Fallback(Triple<ushort> finishes)
  {
    var first = (ushort)0;
    for (var a = 0; a < 3; a++)
    {
      if (finishes[a] == 0) continue;
      first = finishes[a];
      break;
    }
    return new LilPieceMaterials(Or(finishes[0], first), Or(finishes[1], first), Or(finishes[2], first));
  }

  /// <summary>The value, or a fallback when 0.</summary>
  private static ushort Or(ushort value, ushort fallback) => value != 0 ? value : fallback;

  #endregion
}
