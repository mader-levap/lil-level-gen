using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

/// <summary>
/// Sides of holes in a wall or slab that start at a post: where two panels crossing the holed plane meet at a corner of
/// the hole, each in line with one side of it, the post between them stands in the hole. Filling a side as deep as the
/// panel in line with it takes the post in, so the hole stays a rectangle (see <see cref="NotchFillers"/>). Pure and
/// deterministic; engine-neutral, so any realizer may use it.
/// </summary>
/// <remarks>
/// <para>
/// Only panels count (<see cref="NotchFillers.PanelHalf"/>): a face never set, cleared or cut by a hole is missing. A side
/// is a straight row of edges with a panel of the holed plane on the same one side of each, and no panel crossing the
/// plane there. At both ends it turns inward: past its end the plane has panels on both sides. So the outline of a wall or
/// slab has no such side, except at the back of a recess.
/// </para>
/// <para>
/// A side counts when it has at most <see cref="GapFaces.MaxLength"/> edges along X or Y, or
/// <see cref="GapFaces.MaxHeight"/> along Z, and starts at a post at one end or both; with two posts it takes the
/// thinner panel (<see cref="ThinnestPanel"/>). One of the two sides at a post is enough to take it in, so a hole too
/// long for one of them stays a rectangle too.
/// </para>
/// </remarks>
internal static class HoleSides
{
  /// <summary>The panel in line with the side of a hole, at the post where that side starts.</summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="start">Minimum end of an edge of the side.</param>
  /// <param name="axis">Direction of the edge.</param>
  /// <param name="normal">Normal of the holed plane.</param>
  /// <param name="panel">The panel's face (for its finishes), perpendicular to the holed plane; default when false.</param>
  /// <param name="half">Half its thickness, meters; 0 when false.</param>
  /// <returns>Whether the edge is of such a side.</returns>
  public static bool TryGetPanel(LilMap map, ref SpaceAccessor faces, LilPoint start, EnDimension axis, EnDimension normal, out PanelFace panel, out float half)
  {
    (panel, half) = (default, 0);
    if (!PanelOutline.TryGetFree(map, ref faces, start, axis, normal, EnCrossingSides.Both, out var first)) return false;
    var max = axis == EnDimension.Z ? GapFaces.MaxHeight : GapFaces.MaxLength;
    var best = default(ThinnestPanel);
    var blocks = 1;
    foreach (var direction in GapFaces.Directions)
    {
      var edge = first;
      var heading = direction;
      while (true)
      {
        var step = PanelOutline.Next(map, ref faces, ref edge, ref heading, EnCrossingSides.Both, out var ahead, out var panelAhead, out var halfAhead);
        if (step == EnOutlineStep.Edge)
        {
          if (++blocks > max) return false;
          continue;
        }
        if (step == EnOutlineStep.InLineInside)
        {
          if (IsPostAt(map, ref faces, edge, direction)) best.Offer(ahead, panelAhead, halfAhead);
        }
        else if (step is not (EnOutlineStep.InnerCorner or EnOutlineStep.SideInner))
        {
          return false;
        }
        break;
      }
    }
    (panel, half) = (best.Face, best.Half);
    return half > 0;
  }

  /// <summary>
  /// Whether the hole's other side at the end of an edge toward a sign has no crossing panel, but one in line with it
  /// beyond the corner.
  /// </summary>
  private static bool IsPostAt(LilMap map, ref SpaceAccessor faces, OutlineEdge edge, int direction)
  {
    var vertex = GapFaces.EndOf(edge.Start, edge.Axis, direction);
    return GapFaces.Crossing(map, ref faces, GapFaces.EdgeFrom(vertex, edge.Across, edge.PanelSide), edge.Normal, edge.Axis, out _) > 0
      && GapFaces.Crossing(map, ref faces, GapFaces.EdgeFrom(vertex, edge.Across, -edge.PanelSide), edge.Normal, edge.Axis, out _) == 0;
  }
}
