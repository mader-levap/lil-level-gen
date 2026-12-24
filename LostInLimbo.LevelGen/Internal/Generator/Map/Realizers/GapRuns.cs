using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

/// <summary>
/// Gaps followed along the outline of what ends at them: which edges of a slab, and which ends, tops and feet of walls,
/// border missing blocks of a panel across them, and which panel such a gap stands in for there, so that they can reach as
/// far out as they do beside that panel (see <see cref="NotchFillers"/>). Pure and deterministic; engine-neutral, so any
/// realizer may use it.
/// </summary>
/// <remarks>
/// <para>
/// Only panels count (<see cref="NotchFillers.PanelHalf"/>): a face never set, cleared or cut by a hole is missing.
/// </para>
/// <para>
/// Run: free edges followed along the outline of a wall or slab, around corners too (<see cref="PanelOutline"/>). It ends
/// at a crossing panel, in line with its last edge or from the side. A panel that only ends at the outline from outside
/// does not end the run, so a gap is never filled in parts; where two panels touch only at a corner, the run has no end.
/// </para>
/// <para>
/// A run borders a gap when it has at most <see cref="GapFaces.MaxLength"/> edges, spans at most
/// <see cref="GapFaces.MaxHeight"/> layers, ends at a crossing panel on both sides, and is level with enough of them: with
/// both, or with one for a slab's run without a corner. So a side without any wall left, a balcony, the edge of an opening
/// inside a roof and a wall leaving a platform border none. How far the gap reaches away from the run doesn't matter.
/// </para>
/// <para>
/// Asked about one side of a slab only (whether a wall is missing above or below it), every edge of the run must also have
/// that wall closed beyond it within <see cref="GapFaces.MaxHeight"/> layers (<see cref="GapFaces.IsClosedBeyond"/>): a
/// hole in a wall is, the roof edge of a lower part below a taller one is not. The same holds for a wall followed beside a
/// slab (<see cref="TryGetWallBeside"/>).
/// </para>
/// <para>
/// A run that turns and ends on both sides at a panel inside its own plane's panels, not on their outline, goes around a
/// hole: nothing is missing across it, so it borders no gap. A side of the hole may still be filled for the post in its
/// corner (<see cref="HoleSides"/>).
/// </para>
/// <para>
/// The gap stands in for the panel in line with the edge: the thinner one (<see cref="ThinnestPanel"/>) when the run
/// reaches one on both sides without a corner, the thinnest at any of the run's ends when it reaches none.
/// </para>
/// <para>
/// Wall end: a free vertical edge, followed up and down until something lies across it. It also borders a gap when it is at
/// most <see cref="GapFaces.MaxHeight"/> high, at one of its ends the rim across it, of the slab on the wall's own side,
/// borders one, and at the other end such a rim does too, or else a wall or a slab going on past the wall's plane closes
/// it. The gap stands in for the thinner of the rims' walls, the lower one when equal. With a free rim that borders no gap
/// at one end, or nothing across it there, the wall end stays as it is.
/// </para>
/// </remarks>
internal static class GapRuns
{
  #region Public

  /// <summary>The panel that the gap along a run stands in for at an edge of it.</summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="start">Minimum end of the edge.</param>
  /// <param name="axis">Direction of the edge.</param>
  /// <param name="normal">Normal of the wall or slab that ends at the edge.</param>
  /// <param name="sides">Which crossing panels count: those on one side tell whether one is missing on that side.</param>
  /// <param name="panel">The panel's face (for its finishes), perpendicular to that wall or slab; default when false.</param>
  /// <param name="half">Half its thickness, meters; 0 when false.</param>
  /// <returns>Whether the edge is of a run that borders a gap.</returns>
  public static bool TryGetPanel(LilMap map, ref SpaceAccessor faces, LilPoint start, EnDimension axis, EnDimension normal, EnCrossingSides sides,
    out PanelFace panel, out float half)
  {
    (panel, half) = (default, 0);
    if (!PanelOutline.TryGetFree(map, ref faces, start, axis, normal, sides, out var first)) return false;
    // Asked about one side of a slab, every edge must have its missing wall closed beyond it.
    var closedSide = normal != EnDimension.Z ? 0 : sides switch { EnCrossingSides.Plus => 1, EnCrossingSides.Minus => -1, _ => 0 };
    if (closedSide != 0 && !GapFaces.IsClosedBeyond(map, ref faces, first.Start, first.Axis, closedSide)) return false;
    var (inLine, any) = (default(ThinnestPanel), default(ThinnestPanel));
    var (blocks, ends, insideEnds, turns) = (1, 0, 0, false);
    var (minZ, maxZ) = (start.Z, start.Move(axis, 1).Z);
    foreach (var direction in GapFaces.Directions)
    {
      var edge = first;
      var heading = direction;
      var isStraight = true;
      while (true)
      {
        var step = PanelOutline.Next(map, ref faces, ref edge, ref heading, sides, out var ahead, out var end, out var endHalf);
        if (step == EnOutlineStep.NoEnd) return false;
        if (step is EnOutlineStep.SideInner or EnOutlineStep.SideOuter) break;
        if (step is EnOutlineStep.InLine or EnOutlineStep.InLineInside)
        {
          ends++;
          if (step == EnOutlineStep.InLineInside) insideEnds++;
          any.Offer(ahead, end, endHalf);
          if (isStraight) inLine.Offer(ahead, end, endHalf);
          break;
        }
        if (step != EnOutlineStep.Edge) (isStraight, turns) = (false, true);
        (minZ, maxZ) = (Math.Min(minZ, edge.Start.Z), Math.Max(maxZ, edge.Start.Move(edge.Axis, 1).Z));
        if (++blocks > GapFaces.MaxLength || maxZ - minZ > GapFaces.MaxHeight) return false;
        if (closedSide != 0 && !GapFaces.IsClosedBeyond(map, ref faces, edge.Start, edge.Axis, closedSide)) return false;
      }
    }
    if (ends < (normal == EnDimension.Z && !turns ? 1 : 2) || turns && insideEnds == 2) return false;
    var best = inLine.Half > 0 ? inLine : any;
    (panel, half) = (best.Face, best.Half);
    return true;
  }

  /// <summary>
  /// The wall of which a block is missing beside a horizontal edge, on one side of it: looked for straight on, over at most
  /// <see cref="GapFaces.MaxLength"/> blocks, along the wall that the edge has on its other side. Every missing block must
  /// be closed beyond (<see cref="GapFaces.IsClosedBeyond"/>).
  /// </summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="start">Minimum end of the edge.</param>
  /// <param name="axis">Direction of the edge, X or Y.</param>
  /// <param name="side">Side on which the block is missing: below (−1) or above (1).</param>
  /// <param name="wall">The wall face (for its finishes), the thinner of two; default when false.</param>
  /// <returns>Whether it goes on there in one direction, and in the other too or up to a wall that meets it.</returns>
  public static bool TryGetWallBeside(LilMap map, ref SpaceAccessor faces, LilPoint start, EnDimension axis, int side, out PanelFace wall)
  {
    wall = default;
    var normal = PanelOutline.Third(axis, EnDimension.Z);
    var best = default(ThinnestPanel);
    var blocks = 1;
    if (!GapFaces.IsClosedBeyond(map, ref faces, start, axis, side)) return false;
    foreach (var direction in GapFaces.Directions)
    {
      var edge = start;
      while (true)
      {
        var vertex = GapFaces.EndOf(edge, axis, direction);
        edge = GapFaces.EdgeFrom(vertex, axis, direction);
        var half = GapFaces.Half(map, ref faces, GapFaces.Beside(edge, EnDimension.Z, side), normal, out var ahead);
        if (half > 0)
        {
          best.Offer(edge, ahead, half);
          break;
        }
        if (!GapFaces.IsPanel(map, ref faces, GapFaces.Beside(edge, EnDimension.Z, -side), normal))
        {
          if (GapFaces.Crossing(map, ref faces, GapFaces.EdgeFrom(vertex, EnDimension.Z, side), normal, axis, out _) == 0) return false;
          break;
        }
        if (++blocks > GapFaces.MaxLength || !GapFaces.IsClosedBeyond(map, ref faces, edge, axis, side)) return false;
      }
    }
    wall = best.Face;
    return best.Half > 0;
  }

  /// <summary>The wall that a gap stands in for at a slab's horizontal edge.</summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="start">Minimum end of the edge.</param>
  /// <param name="axis">Direction of the edge, X or Y.</param>
  /// <param name="wall">The wall face (for its finishes); default when false.</param>
  /// <param name="half">Half its thickness, meters; 0 when false.</param>
  /// <returns>Whether the edge is a free rim bordering a gap, or of a hole's side that starts at a post.</returns>
  public static bool TryGetRimWall(LilMap map, ref SpaceAccessor faces, LilPoint start, EnDimension axis, out PanelFace wall, out float half) =>
    TryGetPanel(map, ref faces, start, axis, EnDimension.Z, EnCrossingSides.Both, out wall, out half)
    || HoleSides.TryGetPanel(map, ref faces, start, axis, EnDimension.Z, out wall, out half);

  /// <summary>The wall that a gap from slab to slab stands in for at a wall's vertical end.</summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="start">Lower end of the edge.</param>
  /// <param name="wall">The wall face (for its finishes), perpendicular to the wall that ends; default when false.</param>
  /// <param name="half">Half its thickness, meters; 0 when false.</param>
  /// <returns>Whether the edge is a free wall end bordering a gap.</returns>
  public static bool TryGetEndWall(LilMap map, ref SpaceAccessor faces, LilPoint start, out PanelFace wall, out float half)
  {
    (wall, half) = (default, 0);
    if (!PanelOutline.TryGetFree(map, ref faces, start, EnDimension.Z, EnDimension.X, EnCrossingSides.Both, out var end)
      && !PanelOutline.TryGetFree(map, ref faces, start, EnDimension.Z, EnDimension.Y, EnCrossingSides.Both, out end)) return false;
    var blocks = 1;
    var foot = FollowEnd(map, ref faces, end, -1, ref blocks, out var footWall, out var footHalf);
    if (foot == EnClosing.Open) return false;
    var top = FollowEnd(map, ref faces, end, 1, ref blocks, out var topWall, out var topHalf);
    if (top == EnClosing.Open || foot != EnClosing.Rim && top != EnClosing.Rim) return false;
    var isTop = foot != EnClosing.Rim || top == EnClosing.Rim && topHalf < footHalf;
    (wall, half) = isTop ? (topWall, topHalf) : (footWall, footHalf);
    return true;
  }

  #endregion

  #region Wall ends

  /// <summary>What lies across a wall end at its top or foot.</summary>
  private enum EnClosing : byte
  {
    /// <summary>Nothing to be level with.</summary>
    Open,

    /// <summary>A wall, or a slab going on past the wall's plane: level there already.</summary>
    Closed,

    /// <summary>A free rim that borders a gap.</summary>
    Rim,
  }

  /// <summary>
  /// Follow a wall end down (−1) or up (1) to what lies across it, with the wall a gap stands in for when that is a rim.
  /// Counts the edges passed in <paramref name="blocks"/>; too many of them leave it open.
  /// </summary>
  private static EnClosing FollowEnd(LilMap map, ref SpaceAccessor faces, OutlineEdge end, int direction, ref int blocks, out PanelFace wall, out float half)
  {
    while (true)
    {
      var vertex = GapFaces.EndOf(end.Start, EnDimension.Z, direction);
      if (TryGetRimAcross(map, ref faces, vertex, end, out wall, out half)) return EnClosing.Rim;
      if (IsClosedAt(map, ref faces, vertex, end.Normal)) return EnClosing.Closed;
      if (HasSlab(map, ref faces, vertex)) return EnClosing.Open;
      var next = GapFaces.EdgeFrom(vertex, EnDimension.Z, direction);
      if (++blocks > GapFaces.MaxHeight || !PanelOutline.TryGetFree(map, ref faces, next, EnDimension.Z, end.Normal, EnCrossingSides.Both, out var nextEnd)
        || nextEnd.PanelSide != end.PanelSide) return EnClosing.Open;
      end = nextEnd;
    }
  }

  /// <summary>Whether a horizontal edge along an axis at a vertex has a wall, or slabs on both sides.</summary>
  private static bool IsClosedAt(LilMap map, ref SpaceAccessor faces, LilPoint vertex, EnDimension axis)
  {
    var across = PanelOutline.Third(axis, EnDimension.Z);
    foreach (var direction in GapFaces.Directions)
    {
      var start = GapFaces.EdgeFrom(vertex, axis, direction);
      if (GapFaces.Crossing(map, ref faces, start, EnDimension.Z, across, out _) > 0) return true;
      if (IsSlab(map, ref faces, start) && IsSlab(map, ref faces, start.Move(across, -1))) return true;
    }
    return false;
  }

  /// <summary>The wall a gap stands in for at a rim that crosses a wall end's vertex, on the wall's side of which its slab lies.</summary>
  private static bool TryGetRimAcross(LilMap map, ref SpaceAccessor faces, LilPoint vertex, OutlineEdge end, out PanelFace wall, out float half)
  {
    (wall, half) = (default, 0);
    foreach (var direction in GapFaces.Directions)
    {
      var start = GapFaces.EdgeFrom(vertex, end.Normal, direction);
      if (IsSlab(map, ref faces, GapFaces.Beside(start, end.Across, end.PanelSide)) && TryGetRimWall(map, ref faces, start, end.Normal, out wall, out half))
        return true;
    }
    return false;
  }

  /// <summary>Whether a slab touches a vertex.</summary>
  private static bool HasSlab(LilMap map, ref SpaceAccessor faces, LilPoint vertex) =>
    IsSlab(map, ref faces, vertex) || IsSlab(map, ref faces, vertex.Move(EnDimension.X, -1))
    || IsSlab(map, ref faces, vertex.Move(EnDimension.Y, -1)) || IsSlab(map, ref faces, vertex.Move(EnDimension.X, -1).Move(EnDimension.Y, -1));

  /// <summary>Whether the face under a cell is a slab.</summary>
  private static bool IsSlab(LilMap map, ref SpaceAccessor faces, LilPoint position) => GapFaces.IsPanel(map, ref faces, position, EnDimension.Z);

  #endregion
}
