using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

/// <summary>Which panels crossing a plane count, by the side of the plane they lie on.</summary>
internal enum EnCrossingSides : byte
{
  /// <summary>Those on either side.</summary>
  Both,

  /// <summary>Only those on the minus side, such as walls under a slab.</summary>
  Minus,

  /// <summary>Only those on the plus side, such as walls on a slab.</summary>
  Plus,
}

/// <summary>What follows an edge of a wall's or slab's outline.</summary>
internal enum EnOutlineStep : byte
{
  /// <summary>Panels touching at a corner only: the outline can't be followed.</summary>
  NoEnd,

  /// <summary>A free edge in line.</summary>
  Edge,

  /// <summary>A free edge around a corner, away from the panel's side, as in a hole.</summary>
  InnerCorner,

  /// <summary>A free edge around a corner, toward the panel's side, as at a roof's corner.</summary>
  OuterCorner,

  /// <summary>A crossing panel in line with the edge, on the outline.</summary>
  InLine,

  /// <summary>The same, but the plane has panels on both sides of it: the outline goes on around a corner there.</summary>
  InLineInside,

  /// <summary>A crossing panel at an inner corner, in line with the outline beyond the corner or across it.</summary>
  SideInner,

  /// <summary>The same at an outer corner.</summary>
  SideOuter,
}

/// <summary>An edge of a wall's or slab's outline: a unit edge in a plane with a panel of that plane on one side only.</summary>
/// <param name="Start">Minimum end.</param>
/// <param name="Axis">Direction.</param>
/// <param name="Normal">Normal of the plane.</param>
/// <param name="PanelSide">The side, along <see cref="Across"/>, on which the panel lies (−1 or 1).</param>
internal readonly record struct OutlineEdge(LilPoint Start, EnDimension Axis, EnDimension Normal, int PanelSide)
{
  /// <summary>The axis in the plane across the edge; normal of a panel crossing the plane there.</summary>
  public EnDimension Across => PanelOutline.Third(Axis, Normal);
}

/// <summary>
/// Follows the free outline of walls and slabs, the same on every plane. An edge of the outline is free when no panel
/// crosses the plane there. Pure and deterministic. Used by the searches for gaps (<see cref="GapRuns"/>,
/// <see cref="HoleSides"/>).
/// </summary>
internal static class PanelOutline
{
  /// <summary>The axis besides two others.</summary>
  public static EnDimension Third(EnDimension first, EnDimension second) => second.GetU() == first ? second.GetV() : second.GetU();

  /// <summary>The free edge of a plane's outline at a unit edge, when there is one.</summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="start">Minimum end of the edge.</param>
  /// <param name="axis">Its direction.</param>
  /// <param name="normal">Normal of the plane.</param>
  /// <param name="sides">Which crossing panels count.</param>
  /// <param name="edge">The edge; meaningless when false.</param>
  /// <returns>Whether the plane has a panel on exactly one side of the edge and no counted panel crosses it there.</returns>
  public static bool TryGetFree(
    LilMap map, ref SpaceAccessor faces, LilPoint start, EnDimension axis, EnDimension normal, EnCrossingSides sides, out OutlineEdge edge)
  {
    var isPanelAfter = GapFaces.IsPanel(map, ref faces, start, normal);
    edge = new OutlineEdge(start, axis, normal, isPanelAfter ? 1 : -1);
    return isPanelAfter != GapFaces.IsPanel(map, ref faces, start.Move(edge.Across, -1), normal)
      && Crossing(map, ref faces, start, normal, edge.Across, sides, out _) == 0;
  }

  /// <summary>
  /// Step from a free edge along the outline. Moves <paramref name="edge"/> and <paramref name="direction"/> (sign along
  /// its axis) on when the outline goes on free, and leaves them otherwise.
  /// </summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="edge">The edge.</param>
  /// <param name="direction">Sign of the step along the edge's axis.</param>
  /// <param name="sides">Which crossing panels count.</param>
  /// <param name="ahead">Minimum end of the edge in line beyond this one.</param>
  /// <param name="panel">The crossing panel in line, at that edge; default without one.</param>
  /// <param name="half">Half its thickness, meters; 0 without one.</param>
  /// <returns>What follows.</returns>
  public static EnOutlineStep Next(LilMap map, ref SpaceAccessor faces, ref OutlineEdge edge, ref int direction, EnCrossingSides sides,
    out LilPoint ahead, out PanelFace panel, out float half)
  {
    var across = edge.Across;
    var vertex = GapFaces.EndOf(edge.Start, edge.Axis, direction);
    // The edge in line beyond the vertex, with the positions on the panel's side of it and on the open side.
    ahead = GapFaces.EdgeFrom(vertex, edge.Axis, direction);
    (panel, half) = (default, 0);
    var isPanelAhead = GapFaces.IsPanel(map, ref faces, GapFaces.Beside(ahead, across, edge.PanelSide), edge.Normal);
    var isPanelOpposite = GapFaces.IsPanel(map, ref faces, GapFaces.Beside(ahead, across, -edge.PanelSide), edge.Normal);
    if (isPanelAhead)
    {
      half = Crossing(map, ref faces, ahead, edge.Normal, across, sides, out panel);
      if (half > 0) return isPanelOpposite ? EnOutlineStep.InLineInside : EnOutlineStep.InLine;
      panel = default;
      if (!isPanelOpposite)
      {
        edge = edge with { Start = ahead };
        return EnOutlineStep.Edge;
      }
    }
    else if (isPanelOpposite)
    {
      return EnOutlineStep.NoEnd;
    }

    // An outer corner turns toward the panel's side, an inner one away from it. At an inner corner a panel may come from
    // the panel's side, in line with the edge around the corner: it ends the outline there for both.
    if (isPanelAhead && Crossing(map, ref faces, GapFaces.EdgeFrom(vertex, across, edge.PanelSide), edge.Normal, edge.Axis, sides, out _) > 0)
      return EnOutlineStep.SideInner;
    var turned = isPanelAhead ? -edge.PanelSide : edge.PanelSide;
    var start = GapFaces.EdgeFrom(vertex, across, turned);
    if (Crossing(map, ref faces, start, edge.Normal, edge.Axis, sides, out _) > 0) return isPanelAhead ? EnOutlineStep.SideInner : EnOutlineStep.SideOuter;
    edge = new OutlineEdge(start, across, edge.Normal, isPanelAhead ? direction : -direction);
    direction = turned;
    return isPanelAhead ? EnOutlineStep.InnerCorner : EnOutlineStep.OuterCorner;
  }

  /// <summary>The counted panel crossing a plane at an edge, the thicker of two (<see cref="GapFaces.Crossing"/>).</summary>
  private static float Crossing(
    LilMap map, ref SpaceAccessor faces, LilPoint start, EnDimension normal, EnDimension across, EnCrossingSides sides, out PanelFace panel) =>
    sides switch
    {
      EnCrossingSides.Minus => GapFaces.Half(map, ref faces, start.Move(normal, -1), across, out panel),
      EnCrossingSides.Plus => GapFaces.Half(map, ref faces, start, across, out panel),
      _ => GapFaces.Crossing(map, ref faces, start, normal, across, out panel),
    };
}
