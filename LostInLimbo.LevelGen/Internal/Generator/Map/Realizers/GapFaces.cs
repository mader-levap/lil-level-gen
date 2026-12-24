using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

/// <summary>A face with its address.</summary>
/// <param name="At">Address of the face.</param>
/// <param name="Face">The face.</param>
internal readonly record struct PanelFace(LilFaceRef At, LilFace Face);

/// <summary>
/// Steps along grid edges and the panels beside them, and how far a gap may go, shared by the searches for gaps
/// (<see cref="MissingBlocks"/>, <see cref="GapRuns"/>, <see cref="HoleSides"/>). A face is named by its cell and
/// normal, a unit edge by its minimum end and axis.
/// </summary>
internal static class GapFaces
{
  /// <summary>
  /// Most blocks of a gap: in total for missing blocks of one panel, along its edge for what is followed there. Also how
  /// far, in cells along X and Y, a search reads faces beyond the cells around its edge.
  /// </summary>
  public const int MaxLength = 4;

  /// <summary>
  /// Most layers of a gap that is followed up or down. Also how far, in cells along Z, a search reads faces beyond the cells
  /// around its edge; it must stay below the layers of a chunk, since fillers are redone in the chunks next to a change.
  /// </summary>
  public const int MaxHeight = 3;

  /// <summary>Both directions along an axis, minus first.</summary>
  public static readonly int[] Directions = [-1, 1];

  /// <summary>Minimum end of the unit edge leaving a vertex along an axis toward a sign.</summary>
  public static LilPoint EdgeFrom(LilPoint vertex, EnDimension axis, int direction) => direction > 0 ? vertex : vertex.Move(axis, -1);

  /// <summary>The end of a unit edge toward a sign.</summary>
  public static LilPoint EndOf(LilPoint start, EnDimension axis, int direction) => direction > 0 ? start.Move(axis, 1) : start;

  /// <summary>Cell of the face beside an edge, on a plane through it, toward a sign of that plane's axis across the edge.</summary>
  public static LilPoint Beside(LilPoint start, EnDimension across, int side) => side > 0 ? start : start.Move(across, -1);

  /// <summary>Half the thickness of the panel on a face, meters, with the face; 0 when missing.</summary>
  public static float Half(LilMap map, ref SpaceAccessor faces, LilPoint cell, EnDimension normal, out PanelFace face)
  {
    var at = new LilFaceRef(cell, normal);
    face = new PanelFace(at, faces.GetFace(at));
    return NotchFillers.PanelHalf(map, face.Face);
  }

  /// <summary>Whether a face has a panel.</summary>
  public static bool IsPanel(LilMap map, ref SpaceAccessor faces, LilPoint cell, EnDimension normal) => Half(map, ref faces, cell, normal, out _) > 0;

  /// <summary>
  /// Whether a wall missing beside a horizontal edge, on one side of it, is closed within <see cref="MaxHeight"/> layers
  /// away from the edge: by a block of that wall further on (a lintel above, a sill below), or by a slab meeting the
  /// wall's plane at the far side of a layer (a ceiling above, a floor below). A gap in a wall is closed so; the edge of a
  /// lower part's roof below a taller part, open to the sky, is not.
  /// </summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="start">Minimum end of the edge.</param>
  /// <param name="axis">Direction of the edge, X or Y.</param>
  /// <param name="side">Side on which the wall is missing: below (−1) or above (1).</param>
  /// <returns>Whether something closes it; reads cells up to <see cref="MaxHeight"/> layers beyond the edge's own.</returns>
  public static bool IsClosedBeyond(LilMap map, ref SpaceAccessor faces, LilPoint start, EnDimension axis, int side)
  {
    var normal = PanelOutline.Third(axis, EnDimension.Z);
    for (var layer = 0; layer < MaxHeight; layer++)
    {
      // The wall's block on that layer: the gap itself on the first one.
      var block = start.Move(EnDimension.Z, side > 0 ? layer : -1 - layer);
      if (layer > 0 && IsPanel(map, ref faces, block, normal)) return true;
      // The cells whose slabs lie on the layer's far side, on both sides of the wall's plane.
      var far = side > 0 ? block.Move(EnDimension.Z, 1) : block;
      if (IsPanel(map, ref faces, far, EnDimension.Z) || IsPanel(map, ref faces, far.Move(normal, -1), EnDimension.Z)) return true;
    }
    return false;
  }

  /// <summary>
  /// The panel that crosses a plane at an edge lying in it: the thicker of the two on the plane's sides, the one on the
  /// minus side when equal.
  /// </summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="start">Minimum end of the edge.</param>
  /// <param name="normal">Normal of the crossed plane.</param>
  /// <param name="across">Normal of the crossing panel: the third axis, besides the edge's and <paramref name="normal"/>.</param>
  /// <param name="panel">The face of that panel.</param>
  /// <returns>Half its thickness, meters; 0 when there is none.</returns>
  public static float Crossing(LilMap map, ref SpaceAccessor faces, LilPoint start, EnDimension normal, EnDimension across, out PanelFace panel)
  {
    var minus = Half(map, ref faces, start.Move(normal, -1), across, out var minusFace);
    var plus = Half(map, ref faces, start, across, out var plusFace);
    panel = plus > minus ? plusFace : minusFace;
    return plus > minus ? plus : minus;
  }
}
