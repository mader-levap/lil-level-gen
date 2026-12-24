using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

/// <summary>A strip of wall beside an opening's frame, on one side of its wall.</summary>
/// <param name="Side">The side.</param>
/// <param name="Span">The strip, in the coordinates of the opening's plane, meters.</param>
/// <param name="Look">Number of its look, as the caller gave it.</param>
internal readonly record struct WallFill(EnFaceSide Side, PlaneSpan Span, int Look);

/// <summary>
/// Wall fill of an opening: the parts of its rect that neither its frame nor a perpendicular panel covers, so the wall goes on
/// up to the frame. Pure and deterministic; engine-neutral, so any realizer may use it.
/// </summary>
/// <remarks>
/// <para>
/// Rule: what the frame's outline leaves of the rect is handled on each side of the opening's plane separately. On a side, a
/// perpendicular face in that side's cell layer covers the rect within its half-thickness of its plane, over its row (at a U
/// end) or column (at a V end). A face covers when its boundary has a thickness and it carries no opening, or carries an
/// opening with a lower id that is not a plain hole. So where two openings meet, the lower id fills the square their strips
/// share, and the higher one leaves it. The uncovered rest is split on every bound and on the grid lines (looks are per
/// face), and merged greedily (U, then V) into strips of one look.
/// </para>
/// <para>
/// Below a frame without a lower edge in a wall (a door's) lies the edge of the floor, not wall: a column with a floor on a side
/// gets nothing there on that side. One without a floor is filled up to the other side's highest floor top, so a facade
/// goes on below a door to nowhere; and all the way when there is no floor on either side.
/// </para>
/// <para>
/// Nothing overlaps: the strips lie outside the outline, covering panels are cut out, and notch fillers beside an opening
/// face stay beyond its half-thickness. Reads only <see cref="OpeningTrims.DependencyCells"/> of the rect.
/// </para>
/// </remarks>
internal static class OpeningFillers
{
  /// <summary>Thinner extents than this (meters) are no strip.</summary>
  private const float Epsilon = MapTolerances.PositionEpsilon;

  /// <summary>Gives the number of a face side's look; strips of different numbers are never merged.</summary>
  /// <param name="at">Address of the face.</param>
  /// <param name="face">The face.</param>
  /// <param name="side">The side.</param>
  /// <returns>The number.</returns>
  public delegate int LookOfSide(LilFaceRef at, LilFace face, EnFaceSide side);

  /// <summary>Wall fill of an opening; see <see cref="OpeningFillers"/>.</summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="space">The opening's space.</param>
  /// <param name="opening">A live opening.</param>
  /// <param name="outline">The outline of its frame; may reach beyond the rect.</param>
  /// <param name="isFrameless">Whether the frame has no lower edge.</param>
  /// <param name="lookOf">Gives the looks.</param>
  /// <returns>Side A's strips, then side B's; empty when nothing is left open, for a plain hole and in a wall without thickness.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static IReadOnlyList<WallFill> For(LilMap map, LilSpace space, LilOpening opening, PlaneSpan outline, bool isFrameless, LookOfSide lookOf)
  {
    if (map is null) throw new ArgumentNullException(nameof(map));
    if (space is null) throw new ArgumentNullException(nameof(space));
    if (opening is null) throw new ArgumentNullException(nameof(opening));
    if (lookOf is null) throw new ArgumentNullException(nameof(lookOf));
    if (OpeningTrims.IsHole(opening)) return Array.Empty<WallFill>();
    var rect = opening.Rect;
    if (outline.MinU - rect.MinU < Epsilon && rect.MaxU - outline.MaxU < Epsilon && outline.MinV - rect.MinV < Epsilon && rect.MaxV - outline.MaxV < Epsilon)
      return Array.Empty<WallFill>();
    var faces = space.CreateAccessor();
    if (NotchFillers.TypeHalf(map, faces.GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType) < Epsilon) return Array.Empty<WallFill>();

    var covering = new List<PlaneSpan>();
    var fills = new List<WallFill>();
    foreach (var side in new[] { EnFaceSide.A, EnFaceSide.B })
    {
      covering.Clear();
      CollectCovering(map, ref faces, rect, opening.Id, side, covering);
      if (isFrameless && rect.Axis != EnDimension.Z) CollectBelow(map, ref faces, rect, side, outline, covering);
      AddOpen(ref faces, rect, side, outline, covering, lookOf, fills);
    }
    return fills;
  }

  /// <summary>
  /// The parts below a frame without a lower edge that a side leaves open: of a column with a floor all, of another what lies
  /// above the other side's highest floor top.
  /// </summary>
  private static void CollectBelow(LilMap map, ref SpaceAccessor faces, LilFaceRect rect, EnFaceSide side, PlaneSpan outline, List<PlaneSpan> covering)
  {
    float? beyond = null;
    for (var column = rect.MinU; column < rect.MaxU; column++)
      if (FloorTop(map, ref faces, rect, side.Opposite(), column) is { } top) beyond = MathF.Max(beyond ?? top, top);
    for (var column = rect.MinU; column < rect.MaxU; column++)
    {
      var from = FloorTop(map, ref faces, rect, side, column) is null ? beyond : rect.MinV;
      var (minU, maxU) = (MathF.Max(column, outline.MinU), MathF.Min(column + 1, outline.MaxU));
      if (from is { } height && minU < maxU && height < outline.MinV) covering.Add(new PlaneSpan(minU, maxU, height, outline.MinV));
    }
  }

  /// <summary>Height of the floor beside a wall's bottom row in a column: a slab's top or a solid cell's; null without a floor.</summary>
  private static float? FloorTop(LilMap map, ref SpaceAccessor faces, LilFaceRect rect, EnFaceSide side, int column)
  {
    var cell = FaceAddressing.ToPoint(rect.Axis, side == EnFaceSide.A ? rect.Plane - 1 : rect.Plane, column, rect.MinV);
    var half = NotchFillers.PanelHalf(map, faces.GetFace(new LilFaceRef(cell, EnDimension.Z)));
    if (half >= Epsilon) return rect.MinV + half;
    return faces.GetCell(cell.Move(EnDimension.Z, -1)).Fill == EnCellFill.Solid ? rect.MinV : null;
  }

  /// <summary>
  /// The parts of the rect a side's perpendicular faces cover: at each U end per V row, at each V end per U column, each
  /// within the face's half-thickness of its plane (only faces that <see cref="Covers"/>).
  /// </summary>
  private static void CollectCovering(LilMap map, ref SpaceAccessor faces, LilFaceRect rect, int openingId, EnFaceSide side, List<PlaneSpan> covering)
  {
    var layer = side == EnFaceSide.A ? rect.Plane - 1 : rect.Plane;
    var (u, v) = (rect.Axis.GetU(), rect.Axis.GetV());
    for (var row = rect.MinV; row < rect.MaxV; row++)
    {
      if (Covers(map, faces.GetFace(new LilFaceRef(FaceAddressing.ToPoint(rect.Axis, layer, rect.MinU, row), u)), openingId) is { } atMin)
        covering.Add(new PlaneSpan(rect.MinU, rect.MinU + atMin, row, row + 1));
      if (Covers(map, faces.GetFace(new LilFaceRef(FaceAddressing.ToPoint(rect.Axis, layer, rect.MaxU, row), u)), openingId) is { } atMax)
        covering.Add(new PlaneSpan(rect.MaxU - atMax, rect.MaxU, row, row + 1));
    }
    for (var column = rect.MinU; column < rect.MaxU; column++)
    {
      if (Covers(map, faces.GetFace(new LilFaceRef(FaceAddressing.ToPoint(rect.Axis, layer, column, rect.MinV), v)), openingId) is { } atMin)
        covering.Add(new PlaneSpan(column, column + 1, rect.MinV, rect.MinV + atMin));
      if (Covers(map, faces.GetFace(new LilFaceRef(FaceAddressing.ToPoint(rect.Axis, layer, column, rect.MaxV), v)), openingId) is { } atMax)
        covering.Add(new PlaneSpan(column, column + 1, rect.MaxV - atMax, rect.MaxV));
    }
  }

  /// <summary>
  /// Half the thickness of a perpendicular face when it covers: a boundary with a thickness, and no opening or an
  /// opening with a lower id than <paramref name="openingId"/> that is not a plain hole. Null otherwise.
  /// </summary>
  private static float? Covers(LilMap map, LilFace face, int openingId)
  {
    var half = NotchFillers.TypeHalf(map, face.BoundaryType);
    if (half < Epsilon) return null;
    if (face.Opening == 0) return half;
    return face.Opening < openingId && !OpeningTrims.IsHole(map, face.Opening) ? half : null;
  }

  /// <summary>
  /// Add the uncovered parts of one side as merged strips: split on every bound and grid line, cells merged greedily along
  /// U, then V, while open with the same look.
  /// </summary>
  private static void AddOpen(ref SpaceAccessor faces, LilFaceRect rect, EnFaceSide side, PlaneSpan outline, List<PlaneSpan> covering, LookOfSide lookOf,
    List<WallFill> fills)
  {
    var breaksU = Breakpoints(rect.MinU, rect.MaxU, outline.MinU, outline.MaxU, covering, alongU: true);
    var breaksV = Breakpoints(rect.MinV, rect.MaxV, outline.MinV, outline.MaxV, covering, alongU: false);
    var (sizeU, sizeV) = (breaksU.Count - 1, breaksV.Count - 1);
    var open = new bool[sizeU * sizeV];
    var looks = new int[sizeU * sizeV];
    for (var j = 0; j < sizeV; j++)
    for (var i = 0; i < sizeU; i++)
    {
      var (u, v) = ((breaksU[i] + breaksU[i + 1]) / 2, (breaksV[j] + breaksV[j + 1]) / 2);
      if (outline.Contains(u, v) || IsCovered(covering, u, v)) continue;
      open[i + sizeU * j] = true;
      var at = rect.GetFace((int)MathF.Floor(u), (int)MathF.Floor(v));
      looks[i + sizeU * j] = lookOf(at, faces.GetFace(at), side);
    }

    for (var j = 0; j < sizeV; j++)
    for (var i = 0; i < sizeU; i++)
    {
      var at = i + sizeU * j;
      if (!open[at]) continue;
      var look = looks[at];
      var i2 = i;
      while (i2 + 1 < sizeU && IsOpenWith(open, looks, i2 + 1 + sizeU * j, look)) i2++;
      var j2 = j;
      while (j2 + 1 < sizeV && RowOpenWith(open, looks, sizeU, i, i2, j2 + 1, look)) j2++;
      for (var y = j; y <= j2; y++)
      for (var x = i; x <= i2; x++)
        open[x + sizeU * y] = false;
      fills.Add(new WallFill(side, new PlaneSpan(breaksU[i], breaksU[i2 + 1], breaksV[j], breaksV[j2 + 1]), look));
    }
  }

  /// <summary>Whether a point lies inside any covering span.</summary>
  private static bool IsCovered(List<PlaneSpan> covering, float u, float v)
  {
    foreach (var span in covering)
      if (span.Contains(u, v)) return true;
    return false;
  }

  /// <summary>Whether a grid cell is open with a look.</summary>
  private static bool IsOpenWith(bool[] open, int[] looks, int at, int look) => open[at] && looks[at] == look;

  /// <summary>Whether every cell of row j from i1 to i2 (inclusive) is open with a look.</summary>
  private static bool RowOpenWith(bool[] open, int[] looks, int sizeU, int i1, int i2, int j, int look)
  {
    for (var i = i1; i <= i2; i++)
      if (!IsOpenWith(open, looks, i + sizeU * j, look)) return false;
    return true;
  }

  /// <summary>
  /// Sorted bounds along U or V: the rect's ends and grid lines, the outline's ends and every covering bound, clamped to
  /// the rect; values closer than half <see cref="Epsilon"/> count once.
  /// </summary>
  private static List<float> Breakpoints(int min, int max, float outlineMin, float outlineMax, List<PlaneSpan> covering, bool alongU)
  {
    var values = new List<float>(max - min + 3 + 2 * covering.Count);
    for (var line = min; line <= max; line++) values.Add(line);
    values.Add(outlineMin);
    values.Add(outlineMax);
    foreach (var span in covering)
    {
      values.Add(alongU ? span.MinU : span.MinV);
      values.Add(alongU ? span.MaxU : span.MaxV);
    }
    values.Sort();
    var result = new List<float>(values.Count);
    foreach (var value in values)
    {
      var clamped = MathF.Min(MathF.Max(value, min), max);
      if (result.Count == 0 || clamped - result[result.Count - 1] >= Epsilon / 2) result.Add(clamped);
    }
    result[result.Count - 1] = max;
    return result;
  }
}
