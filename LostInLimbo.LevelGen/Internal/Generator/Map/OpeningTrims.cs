using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// How far an opening's drawn panel is cut back at each edge of its rect, meters, measured inward from the rect's grid
/// lines (U and V as in <see cref="FaceAddressing"/>).
/// </summary>
/// <param name="MinU">Cut at the minimum-U edge.</param>
/// <param name="MaxU">Cut at the maximum-U edge.</param>
/// <param name="MinV">Cut at the minimum-V edge.</param>
/// <param name="MaxV">Cut at the maximum-V edge.</param>
internal readonly record struct OpeningTrim(float MinU, float MaxU, float MinV, float MaxV);

/// <summary>
/// Opening trims: the parts of an opening's rect that perpendicular boundaries cover, so a realizer draws the opening
/// only where no other panel is. Pure and deterministic; engine-neutral, so any realizer may use it.
/// </summary>
/// <remarks>
/// <para>
/// Model (as in <see cref="Realizers.NotchFillers"/>): every face with a boundary type of thickness above 0 (opening faces
/// included, except holes without an asset, which draw nothing) is a panel, a slab of that thickness centered on its plane. A panel on a
/// plane perpendicular to the opening's, along one of the opening's edges, reaches half its thickness into the opening's
/// rect.
/// </para>
/// <para>
/// Each edge is trimmed by half the thickest face on the plane through that edge (perpendicular to the edge's in-plane
/// axis), over the rect's rows along the edge, in the cell layers on both sides of the opening's plane. One face
/// anywhere along the edge trims the whole edge, since the opening is drawn as one box. Boundaries are under 1 m thick,
/// so each trim is under 0.5 m and the trimmed rect is never empty.
/// </para>
/// </remarks>
internal static class OpeningTrims
{
  /// <summary>The trims of an opening's rect in a space.</summary>
  /// <param name="map">The map (boundary types).</param>
  /// <param name="space">The space of the opening.</param>
  /// <param name="rect">The opening's rect; valid.</param>
  /// <returns>The trims of its four edges.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> or <paramref name="space"/> is null.</exception>
  public static OpeningTrim Of(LilMap map, LilSpace space, LilFaceRect rect)
  {
    if (space is null) throw new ArgumentNullException(nameof(space));
    var faces = space.CreateAccessor();
    return Of(map, ref faces, rect);
  }

  /// <summary>The trims of an opening's rect; see <see cref="Of(LilMap, LilSpace, LilFaceRect)"/>.</summary>
  /// <param name="map">The map (boundary types).</param>
  /// <param name="faces">Reader of the opening's space; reuse one across calls on the same space.</param>
  /// <param name="rect">The opening's rect; valid.</param>
  /// <returns>The trims of its four edges.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public static OpeningTrim Of(LilMap map, ref SpaceAccessor faces, LilFaceRect rect)
  {
    if (map is null) throw new ArgumentNullException(nameof(map));
    var (u, v) = (rect.Axis.GetU(), rect.Axis.GetV());
    return new OpeningTrim(
      EdgeTrim(map, ref faces, rect, u, rect.MinU),
      EdgeTrim(map, ref faces, rect, u, rect.MaxU),
      EdgeTrim(map, ref faces, rect, v, rect.MinV),
      EdgeTrim(map, ref faces, rect, v, rect.MaxV));
  }

  /// <summary>
  /// Cells owning every face <see cref="Of(LilMap, LilSpace, LilFaceRect)"/> reads: U from MinU to MaxU and V from MinV
  /// to MaxV (both inclusive), in the layers on both sides of the plane. Holds the rect's own cells on side B too.
  /// </summary>
  /// <param name="rect">The opening's rect.</param>
  /// <returns>The box of cells.</returns>
  public static LilBox DependencyCells(LilFaceRect rect) =>
    new(FaceAddressing.ToPoint(rect.Axis, rect.Plane - 1, rect.MinU, rect.MinV),
      FaceAddressing.ToPoint(rect.Axis, 2, rect.SizeU + 1, rect.SizeV + 1));

  /// <summary>
  /// Half the thickest face on the plane perpendicular to an in-plane axis at a coordinate, over the rect's rows along
  /// the other in-plane axis, in the layers on both sides of the rect's plane; 0 without any.
  /// </summary>
  /// <param name="map">The map (boundary types).</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="rect">The opening's rect.</param>
  /// <param name="edgeAxis">The in-plane axis crossing the edge (U or V of the rect).</param>
  /// <param name="coordinate">Coordinate of the edge along <paramref name="edgeAxis"/>.</param>
  private static float EdgeTrim(LilMap map, ref SpaceAccessor faces, LilFaceRect rect, EnDimension edgeAxis, int coordinate)
  {
    var alongU = edgeAxis != rect.Axis.GetU(); // the edge runs along U when it crosses V
    var (min, size) = alongU ? (rect.MinU, rect.SizeU) : (rect.MinV, rect.SizeV);
    var half = 0f;
    for (var layer = rect.Plane - 1; layer <= rect.Plane; layer++)
    for (var row = min; row < min + size; row++)
    {
      var cell = alongU
        ? FaceAddressing.ToPoint(rect.Axis, layer, row, coordinate)
        : FaceAddressing.ToPoint(rect.Axis, layer, coordinate, row);
      var face = faces.GetFace(new LilFaceRef(cell, edgeAxis));
      var type = face.BoundaryType;
      if (type == 0 || type >= map.BoundaryTypes.Count || IsHole(map, face.Opening)) continue;
      half = MathF.Max(half, map.BoundaryTypes[type].Thickness / 2);
    }
    return half;
  }

  /// <summary>Whether an opening id names a plain hole (<see cref="IsHole(LilOpening)"/>).</summary>
  /// <param name="map">The map (openings).</param>
  /// <param name="openingId">A face's opening id; 0 for none.</param>
  /// <returns><see langword="true"/> for a plain hole; false for no opening or an id out of range.</returns>
  internal static bool IsHole(LilMap map, int openingId) =>
    openingId > 0 && openingId <= map.Openings.Count && IsHole(map.Openings[openingId - 1]);

  /// <summary>
  /// Whether an opening is a plain hole: one without an asset. It draws nothing, whatever the theme's defaults, so it covers
  /// nothing; a hole with an asset has a frame and wall around it like any other opening.
  /// </summary>
  /// <param name="opening">The opening.</param>
  /// <returns><see langword="true"/> for a plain hole.</returns>
  internal static bool IsHole(LilOpening opening) => opening is { Kind: EnOpeningKind.Hole, Asset: 0 };
}
