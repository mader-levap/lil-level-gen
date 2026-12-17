using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

/// <summary>
/// Missing blocks of walls: which free rims of slabs and free ends of walls border such a gap, and which wall the gap
/// stands in for there, so that they can reach as far out as they do beside the wall (see <see cref="NotchFillers"/>).
/// Pure and deterministic; engine-neutral, so any realizer may use it.
/// </summary>
/// <remarks>
/// <para>
/// Only panels count (<see cref="NotchFillers.PanelHalf"/>): a face never set, cleared or cut by a hole is missing. A rim
/// edge is a horizontal grid edge with a slab on exactly one side. It is walled when a wall stands on it or hangs under
/// it, else free.
/// </para>
/// <para>
/// Run: free rim edges followed along the slab's outline, round corners too. At a vertex it ends at a wall when the next
/// rim edge is walled, or when a wall carrying the slab is in line with either of the two rim edges there. The end is
/// straight when that wall is in line with the run's last edge. A wall that only ends at the rim from the side does not
/// end the run, so a gap is never filled in parts; where two slabs touch only at a corner, the run has no end.
/// </para>
/// <para>
/// A run borders a gap when it has at most <see cref="MaxRunBlocks"/> edges, ends at a wall on both sides, and is level
/// with enough of them: one straight end for a run without a corner, two for one that turns. So a side without any wall
/// left, a balcony and the edge of an opening inside a roof border none. The gap stands in for the thinnest wall at the
/// straight ends (<see cref="ThinnestPanel"/>).
/// </para>
/// <para>
/// A run that turns and ends on both sides at a wall inside the slab, not on its outline, goes round a hole: no wall is
/// missing there, so it borders no gap. But where two walls inside the slab meet at a hole's corner, the post between them
/// stands in the hole. Each side of the hole that starts there is filled, as deep as the wall in line with it, when it has
/// at most <see cref="MaxRunBlocks"/> edges and turns inward at its other end too. One such side is enough to take in the
/// post, so the hole stays a rectangle.
/// </para>
/// <para>
/// Wall end: a vertical grid edge with exactly one panel, followed up and down until something lies across it. It borders
/// a gap when it is at most <see cref="MaxEndBlocks"/> high, at one of its ends the rim across it, of the slab on the
/// wall's own side, borders one, and at the other end such a rim does too, or else a wall or a slab going on past the
/// wall's plane closes it. The gap stands in for the thinner of the rims' walls, the lower one when equal. With a free rim
/// that borders no gap at one end, or nothing across it there, the wall end stays as it is.
/// </para>
/// </remarks>
internal static class MissingWallBlocks
{
  /// <summary>Most edges of a run that borders a gap, and of a side of a hole that is filled.</summary>
  public const int MaxRunBlocks = 4;

  /// <summary>Most edges, one above the other, of a wall end that borders a gap.</summary>
  public const int MaxEndBlocks = 3;

  /// <summary>How far, in cells along X and Y, a search reads faces beyond the cells around its edge.</summary>
  public const int Reach = MaxRunBlocks;

  /// <summary>How far, in cells along Z, the search at a wall end reads faces beyond the cells around its edge.</summary>
  public const int EndReach = MaxEndBlocks;

  #region Public

  /// <summary>The wall that the gap at a horizontal edge stands in for.</summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="start">Minimum end of the edge.</param>
  /// <param name="axis">Direction of the edge, X or Y.</param>
  /// <param name="wall">The wall face (for its finishes); default when false.</param>
  /// <param name="half">Half its thickness, metres; 0 when false.</param>
  /// <returns>Whether the edge is a free rim bordering a gap, or of a hole's side that starts at a post.</returns>
  public static bool TryGetRimWall(LilMap map, ref SpaceAccessor faces, LilPoint start, EnDimension axis, out LilFace wall, out float half)
  {
    var best = default(ThinnestPanel);
    var isGap = TryGetFreeRim(map, ref faces, start, axis, out var rim)
      && (BordersGap(map, ref faces, rim, ref best) || StartsAtPost(map, ref faces, rim, out best));
    (wall, half) = isGap ? (best.Face, best.Half) : (default, 0);
    return isGap;
  }

  /// <summary>The wall that the gap at a vertical edge stands in for.</summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="start">Lower end of the edge.</param>
  /// <param name="wall">The wall face (for its finishes), perpendicular to the wall that ends; default when false.</param>
  /// <param name="half">Half its thickness, metres; 0 when false.</param>
  /// <returns>Whether the edge is a free wall end bordering a gap.</returns>
  public static bool TryGetEndWall(LilMap map, ref SpaceAccessor faces, LilPoint start, out LilFace wall, out float half)
  {
    (wall, half) = (default, 0);
    if (!TryGetWallEnd(map, ref faces, start, out var end)) return false;
    var blocks = 1;
    var foot = FollowEnd(map, ref faces, start, end, -1, ref blocks, out var footWall, out var footHalf);
    if (foot == EnClosing.Open) return false;
    var top = FollowEnd(map, ref faces, start, end, 1, ref blocks, out var topWall, out var topHalf);
    if (top == EnClosing.Open || foot != EnClosing.Rim && top != EnClosing.Rim) return false;
    var isTop = foot != EnClosing.Rim || top == EnClosing.Rim && topHalf < footHalf;
    (wall, half) = isTop ? (topWall, topHalf) : (footWall, footHalf);
    return true;
  }

  #endregion

  #region Runs

  /// <summary>Both directions along an axis, minus first.</summary>
  private static readonly int[] Directions = [-1, 1];

  /// <summary>A rim edge: its minimum end, its direction and the side of it, across, on which the slab lies (−1 or 1).</summary>
  private readonly record struct Rim(LilPoint Start, EnDimension Axis, int SlabSide);

  /// <summary>The rim at a horizontal edge, when it is one and free.</summary>
  private static bool TryGetFreeRim(LilMap map, ref SpaceAccessor faces, LilPoint start, EnDimension axis, out Rim rim)
  {
    var isSlabAfter = IsSlab(map, ref faces, start);
    rim = new Rim(start, axis, isSlabAfter ? 1 : -1);
    return isSlabAfter != IsSlab(map, ref faces, start.Move(Across(axis), -1)) && WallAt(map, ref faces, start, axis, out _) == 0;
  }

  /// <summary>Whether the run of a free rim edge borders a gap; offers the walls at its straight ends to <paramref name="best"/>.</summary>
  private static bool BordersGap(LilMap map, ref SpaceAccessor faces, Rim first, ref ThinnestPanel best)
  {
    var (blocks, straightEnds, insideEnds, turns) = (1, 0, 0, false);
    foreach (var direction in Directions)
    {
      var rim = first;
      var heading = direction;
      while (true)
      {
        switch (Next(map, ref faces, ref rim, ref heading, ref best))
        {
          case EnNext.NoEnd:
            return false;
          case EnNext.Wall:
            break;
          case EnNext.InsideWall:
            insideEnds++;
            goto case EnNext.StraightWall;
          case EnNext.StraightWall:
            straightEnds++;
            break;
          case EnNext.InnerCorner:
          case EnNext.OuterCorner:
            turns = true;
            goto case EnNext.Rim;
          case EnNext.Rim:
            if (++blocks > MaxRunBlocks) return false;
            continue;
        }
        break;
      }
    }
    return turns ? straightEnds == 2 && insideEnds < 2 : straightEnds >= 1;
  }

  /// <summary>
  /// Whether a free rim edge that borders no gap is of a hole's side that starts at a post, with the wall in line with it there.
  /// </summary>
  private static bool StartsAtPost(LilMap map, ref SpaceAccessor faces, Rim first, out ThinnestPanel wall)
  {
    wall = default;
    var (blocks, posts) = (1, 0);
    foreach (var direction in Directions)
    {
      var (rim, heading) = (first, direction);
      EnNext next;
      while ((next = Next(map, ref faces, ref rim, ref heading, ref wall)) == EnNext.Rim)
        if (++blocks > MaxRunBlocks) return false;
      if (next == EnNext.InsideWall && IsPostAt(map, ref faces, rim, heading)) posts++;
      else if (next != EnNext.InnerCorner) return false;
    }
    return posts > 0;
  }

  /// <summary>Whether the side round the corner at the end of a hole's side is free, with a wall in line with it inside the slab.</summary>
  private static bool IsPostAt(LilMap map, ref SpaceAccessor faces, Rim rim, int heading)
  {
    var across = Across(rim.Axis);
    var vertex = heading > 0 ? rim.Start.Move(rim.Axis, 1) : rim.Start;
    return WallAt(map, ref faces, EdgeFrom(vertex, across, rim.SlabSide), across, out _) > 0
      && WallAt(map, ref faces, EdgeFrom(vertex, across, -rim.SlabSide), across, out _) == 0;
  }

  /// <summary>What follows a rim edge along the slab's outline.</summary>
  private enum EnNext : byte
  {
    /// <summary>Slabs touching at a corner only: the outline can't be followed.</summary>
    NoEnd,

    /// <summary>The run ends at a wall that is not in line with the edge.</summary>
    Wall,

    /// <summary>The run ends at a wall in line with the edge, carrying the same slab, on its outline.</summary>
    StraightWall,

    /// <summary>The same, but the slab goes on at both sides of that wall.</summary>
    InsideWall,

    /// <summary>A free rim edge in line.</summary>
    Rim,

    /// <summary>A free rim edge round a corner, away from the slab's side, as in a hole.</summary>
    InnerCorner,

    /// <summary>A free rim edge round a corner, toward the slab's side, as at a house's corner.</summary>
    OuterCorner,
  }

  /// <summary>
  /// Step from a free rim edge along its slab's outline. Moves <paramref name="rim"/> and <paramref name="direction"/>
  /// (sign along its axis) on when the outline goes on free; offers the wall of a straight end to <paramref name="best"/>.
  /// </summary>
  private static EnNext Next(LilMap map, ref SpaceAccessor faces, ref Rim rim, ref int direction, ref ThinnestPanel best)
  {
    var across = Across(rim.Axis);
    var vertex = direction > 0 ? rim.Start.Move(rim.Axis, 1) : rim.Start;
    // The edge in line beyond the vertex, with the positions on the slab's side of it and on the open side.
    var ahead = EdgeFrom(vertex, rim.Axis, direction);
    var isSlabAhead = IsSlab(map, ref faces, Beside(ahead, across, rim.SlabSide));
    var isSlabOpposite = IsSlab(map, ref faces, Beside(ahead, across, -rim.SlabSide));
    if (isSlabAhead && WallAt(map, ref faces, ahead, rim.Axis, out var wall) is > 0 and var half)
    {
      best.Offer(ahead, wall, half);
      return isSlabOpposite ? EnNext.InsideWall : EnNext.StraightWall;
    }
    if (isSlabAhead && !isSlabOpposite)
    {
      rim = rim with { Start = ahead };
      return EnNext.Rim;
    }
    if (isSlabOpposite && !isSlabAhead) return EnNext.NoEnd;

    // An outer corner turns toward the slab's side, an inner one away from it. At an inner corner a wall may come from
    // under the slab, in line with the edge round the corner: it ends the run for both.
    if (isSlabAhead && WallAt(map, ref faces, EdgeFrom(vertex, across, rim.SlabSide), across, out _) > 0) return EnNext.Wall;
    var turned = isSlabAhead ? -rim.SlabSide : rim.SlabSide;
    var start = EdgeFrom(vertex, across, turned);
    if (WallAt(map, ref faces, start, across, out _) > 0) return EnNext.Wall;
    rim = new Rim(start, across, isSlabAhead ? direction : -direction);
    direction = turned;
    return isSlabAhead ? EnNext.InnerCorner : EnNext.OuterCorner;
  }

  #endregion

  #region Wall ends

  /// <summary>The way a wall that ends at a vertical edge runs: the axis it is perpendicular to, and the side it lies on.</summary>
  private readonly record struct WallEnd(EnDimension Normal, int Side);

  /// <summary>Whether exactly one panel touches a vertical edge, and which way it runs.</summary>
  private static bool TryGetWallEnd(LilMap map, ref SpaceAccessor faces, LilPoint start, out WallEnd end)
  {
    end = default;
    var count = 0;
    foreach (var side in Directions)
    {
      foreach (var normal in Horizontal)
      {
        if (Half(map, ref faces, EdgeFrom(start, Across(normal), side), normal, out _) == 0) continue;
        end = new WallEnd(normal, side);
        count++;
      }
    }
    return count == 1;
  }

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
  private static EnClosing FollowEnd(LilMap map, ref SpaceAccessor faces, LilPoint start, WallEnd end, int direction, ref int blocks,
    out LilFace wall, out float half)
  {
    var vertex = direction > 0 ? start.Move(EnDimension.Z, 1) : start;
    while (true)
    {
      if (TryGetRimAcross(map, ref faces, vertex, end, out wall, out half)) return EnClosing.Rim;
      if (IsClosedAt(map, ref faces, vertex, end.Normal)) return EnClosing.Closed;
      if (HasSlab(map, ref faces, vertex)) return EnClosing.Open;
      var next = direction > 0 ? vertex : vertex.Move(EnDimension.Z, -1);
      if (++blocks > MaxEndBlocks || !TryGetWallEnd(map, ref faces, next, out var nextEnd) || nextEnd != end) return EnClosing.Open;
      vertex = vertex.Move(EnDimension.Z, direction);
    }
  }

  /// <summary>Whether a horizontal edge along an axis at a vertex has a wall, or slabs on both sides.</summary>
  private static bool IsClosedAt(LilMap map, ref SpaceAccessor faces, LilPoint vertex, EnDimension axis)
  {
    foreach (var direction in Directions)
    {
      var start = EdgeFrom(vertex, axis, direction);
      if (WallAt(map, ref faces, start, axis, out _) > 0) return true;
      if (IsSlab(map, ref faces, start) && IsSlab(map, ref faces, start.Move(Across(axis), -1))) return true;
    }
    return false;
  }

  /// <summary>Both horizontal axes.</summary>
  private static readonly EnDimension[] Horizontal = [EnDimension.X, EnDimension.Y];

  /// <summary>The wall a gap stands in for at a rim that crosses a wall end's vertex, on the wall's side of which its slab lies.</summary>
  private static bool TryGetRimAcross(LilMap map, ref SpaceAccessor faces, LilPoint vertex, WallEnd end, out LilFace wall, out float half)
  {
    (wall, half) = (default, 0);
    foreach (var direction in Directions)
    {
      var start = EdgeFrom(vertex, end.Normal, direction);
      if (IsSlab(map, ref faces, Beside(start, Across(end.Normal), end.Side)) && TryGetRimWall(map, ref faces, start, end.Normal, out wall, out half)) return true;
    }
    return false;
  }

  /// <summary>Whether a slab touches a vertex.</summary>
  private static bool HasSlab(LilMap map, ref SpaceAccessor faces, LilPoint vertex) =>
    IsSlab(map, ref faces, vertex) || IsSlab(map, ref faces, vertex.Move(EnDimension.X, -1))
    || IsSlab(map, ref faces, vertex.Move(EnDimension.Y, -1)) || IsSlab(map, ref faces, vertex.Move(EnDimension.X, -1).Move(EnDimension.Y, -1));

  #endregion

  #region Faces

  /// <summary>The other horizontal axis.</summary>
  private static EnDimension Across(EnDimension axis) => axis == EnDimension.X ? EnDimension.Y : EnDimension.X;

  /// <summary>Minimum end of the unit edge leaving a vertex along an axis towards a sign.</summary>
  private static LilPoint EdgeFrom(LilPoint vertex, EnDimension axis, int direction) => direction > 0 ? vertex : vertex.Move(axis, -1);

  /// <summary>The position (cell above its face) beside a horizontal edge, towards a sign of the axis across it.</summary>
  private static LilPoint Beside(LilPoint start, EnDimension across, int side) => side > 0 ? start : start.Move(across, -1);

  /// <summary>Whether the face under a cell is a slab.</summary>
  private static bool IsSlab(LilMap map, ref SpaceAccessor faces, LilPoint position) => Half(map, ref faces, position, EnDimension.Z, out _) > 0;

  /// <summary>
  /// The wall standing on a horizontal edge or hanging under it, the thicker of the two (the one below when equal).
  /// </summary>
  /// <returns>Half its thickness; 0 when there is none.</returns>
  private static float WallAt(LilMap map, ref SpaceAccessor faces, LilPoint start, EnDimension axis, out LilFace wall)
  {
    var below = Half(map, ref faces, start.Move(EnDimension.Z, -1), Across(axis), out var wallBelow);
    var above = Half(map, ref faces, start, Across(axis), out var wallAbove);
    wall = above > below ? wallAbove : wallBelow;
    return above > below ? above : below;
  }

  /// <summary>Half the thickness of the panel on a face, with the face; 0 when missing.</summary>
  private static float Half(LilMap map, ref SpaceAccessor faces, LilPoint cell, EnDimension axis, out LilFace face)
  {
    face = faces.GetFace(new LilFaceRef(cell, axis));
    return NotchFillers.PanelHalf(map, face);
  }

  #endregion
}
