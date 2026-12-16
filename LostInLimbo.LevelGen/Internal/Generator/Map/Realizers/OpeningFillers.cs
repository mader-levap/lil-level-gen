using System;
using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

/// <summary>
/// Strip fillers of an opening: boxes closing the parts of its rect that its trimmed piece no longer covers and no
/// perpendicular panel covers either. Pure and deterministic; engine-neutral, so any realizer may use it.
/// </summary>
/// <remarks>
/// <para>
/// An opening's piece is its rect less its trims (<see cref="OpeningTrims"/>), and a trim is the thickest perpendicular
/// panel over both sides of the opening's plane. Where that panel stands on one side only, the strip on the other side is
/// empty, and <see cref="NotchFillers"/> leaves it so (it counts the opening's face as covering it).
/// </para>
/// <para>
/// Rule: the ring (rect less piece) is handled on each side of the opening's plane separately, as deep as half the
/// opening's own boundary. On a side, a perpendicular face in that side's cell layer covers the ring within its
/// half-thickness of its plane, over its row (at a U end) or column (at a V end). A face covers when its boundary has a
/// thickness and it carries no opening, or carries an opening with a lower id that is not a hole. So where two openings
/// meet, the lower id fills the square their strips share, and the higher one leaves it. The uncovered rest is split on
/// every bound and on the grid lines (finishes are per face), and merged greedily (U, then V) into boxes of one finish:
/// the opening's own face finish on that side, on every axis.
/// </para>
/// <para>
/// Nothing overlaps: the ring lies outside the piece, covering panels are cut out, the two sides are disjoint, and notch
/// fillers beside an opening face stay beyond its half-thickness. Every box carries
/// <see cref="OpeningTrims.DependencyCells"/> of the rect as its cells.
/// </para>
/// </remarks>
internal static class OpeningFillers
{
  /// <summary>Thinner extents than this (metres) are no strip.</summary>
  private const float Epsilon = MapTolerances.PositionEpsilon;

  /// <summary>The result without fillers (shared, never modified).</summary>
  private static readonly IReadOnlyList<NotchFiller> None = Array.Empty<NotchFiller>();

  /// <summary>Strip fillers of an opening; see <see cref="OpeningFillers"/>.</summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="space">The opening's space.</param>
  /// <param name="opening">A live opening.</param>
  /// <param name="trim">The trims its piece uses (a doorway's bottom at 0).</param>
  /// <returns>Side A's boxes, then side B's; empty for a hole or an untrimmed piece.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static IReadOnlyList<NotchFiller> For(LilMap map, LilSpace space, LilOpening opening, OpeningTrim trim)
  {
    if (space is null) throw new ArgumentNullException(nameof(space));
    var faces = space.CreateAccessor();
    return For(map, ref faces, opening, trim);
  }

  /// <summary>Strip fillers of an opening; see <see cref="For(LilMap, LilSpace, LilOpening, OpeningTrim)"/>.</summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="faces">Reader of the opening's space.</param>
  /// <param name="opening">A live opening.</param>
  /// <param name="trim">The trims its piece uses (a doorway's bottom at 0).</param>
  /// <returns>Side A's boxes, then side B's; empty for a hole or an untrimmed piece.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> or <paramref name="opening"/> is null.</exception>
  public static IReadOnlyList<NotchFiller> For(LilMap map, ref SpaceAccessor faces, LilOpening opening, OpeningTrim trim)
  {
    if (map is null) throw new ArgumentNullException(nameof(map));
    if (opening is null) throw new ArgumentNullException(nameof(opening));
    if (opening.Kind == EnOpeningKind.Hole) return None;
    if (trim.MinU < Epsilon && trim.MaxU < Epsilon && trim.MinV < Epsilon && trim.MaxV < Epsilon) return None;
    var rect = opening.Rect;
    var own = faces.GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType;
    if (own == 0 || own >= map.BoundaryTypes.Count) return None;
    var half = map.BoundaryTypes[own].Thickness / 2;
    if (half < Epsilon) return None;

    var piece = new Span2(rect.MinU + trim.MinU, rect.MaxU - trim.MaxU, rect.MinV + trim.MinV, rect.MaxV - trim.MaxV);
    var cells = OpeningTrims.DependencyCells(rect);
    var covering = new List<Span2>();
    List<NotchFiller>? fillers = null;
    foreach (var side in new[] { EnFaceSide.A, EnFaceSide.B })
    {
      covering.Clear();
      CollectCovering(map, ref faces, rect, opening.Id, side, covering);
      var (nMin, nMax) = side == EnFaceSide.A ? (rect.Plane - half, (float)rect.Plane) : (rect.Plane, rect.Plane + half);
      foreach (var (span, finish) in OpenSpans(ref faces, rect, side, piece, covering))
      {
        var min = ToWorld(rect.Axis, nMin, span.MinU, span.MinV);
        var max = ToWorld(rect.Axis, nMax, span.MaxU, span.MaxV);
        (fillers ??= new List<NotchFiller>()).Add(new NotchFiller(min, max, cells, LilPieceFinishes.All(finish)));
      }
    }
    return fillers ?? None;
  }

  /// <summary>A rectangle in a plane's (U, V) coordinates, metres.</summary>
  private readonly record struct Span2(float MinU, float MaxU, float MinV, float MaxV)
  {
    /// <summary>Whether a point lies strictly inside.</summary>
    public bool Contains(float u, float v) => u > MinU && u < MaxU && v > MinV && v < MaxV;
  }

  /// <summary>
  /// The parts of the rect a side's perpendicular faces cover: at each U end per V row, at each V end per U column, each
  /// within the face's half-thickness of its plane (only faces that <see cref="Covers"/>).
  /// </summary>
  private static void CollectCovering(LilMap map, ref SpaceAccessor faces, LilFaceRect rect, int openingId, EnFaceSide side, List<Span2> covering)
  {
    var layer = side == EnFaceSide.A ? rect.Plane - 1 : rect.Plane;
    var (u, v) = (rect.Axis.GetU(), rect.Axis.GetV());
    for (var row = rect.MinV; row < rect.MaxV; row++)
    {
      if (Covers(map, faces.GetFace(new LilFaceRef(FaceAddressing.ToPoint(rect.Axis, layer, rect.MinU, row), u)), openingId) is { } atMin)
        covering.Add(new Span2(rect.MinU, rect.MinU + atMin, row, row + 1));
      if (Covers(map, faces.GetFace(new LilFaceRef(FaceAddressing.ToPoint(rect.Axis, layer, rect.MaxU, row), u)), openingId) is { } atMax)
        covering.Add(new Span2(rect.MaxU - atMax, rect.MaxU, row, row + 1));
    }
    for (var column = rect.MinU; column < rect.MaxU; column++)
    {
      if (Covers(map, faces.GetFace(new LilFaceRef(FaceAddressing.ToPoint(rect.Axis, layer, column, rect.MinV), v)), openingId) is { } atMin)
        covering.Add(new Span2(column, column + 1, rect.MinV, rect.MinV + atMin));
      if (Covers(map, faces.GetFace(new LilFaceRef(FaceAddressing.ToPoint(rect.Axis, layer, column, rect.MaxV), v)), openingId) is { } atMax)
        covering.Add(new Span2(column, column + 1, rect.MaxV - atMax, rect.MaxV));
    }
  }

  /// <summary>
  /// Half the thickness of a perpendicular face when it covers: a boundary with a thickness, and no opening or an
  /// opening with a lower id than <paramref name="openingId"/> that is not a hole. Null otherwise.
  /// </summary>
  private static float? Covers(LilMap map, LilFace face, int openingId)
  {
    var type = face.BoundaryType;
    if (type == 0 || type >= map.BoundaryTypes.Count) return null;
    var half = map.BoundaryTypes[type].Thickness / 2;
    if (half < Epsilon) return null;
    if (face.Opening == 0) return half;
    return face.Opening < openingId && !OpeningTrims.IsHole(map, face.Opening) ? half : null;
  }

  /// <summary>
  /// The uncovered parts of the ring on one side as merged spans with their finish: split on every bound and grid line,
  /// cells merged greedily along U, then V, while open with the same finish.
  /// </summary>
  private static List<(Span2 Span, ushort Finish)> OpenSpans(ref SpaceAccessor faces, LilFaceRect rect, EnFaceSide side, Span2 piece,
    List<Span2> covering)
  {
    var breaksU = Breakpoints(rect.MinU, rect.MaxU, piece.MinU, piece.MaxU, covering, alongU: true);
    var breaksV = Breakpoints(rect.MinV, rect.MaxV, piece.MinV, piece.MaxV, covering, alongU: false);
    var (sizeU, sizeV) = (breaksU.Count - 1, breaksV.Count - 1);
    var open = new bool[sizeU * sizeV];
    var finishes = new ushort[sizeU * sizeV];
    for (var j = 0; j < sizeV; j++)
    for (var i = 0; i < sizeU; i++)
    {
      var (u, v) = ((breaksU[i] + breaksU[i + 1]) / 2, (breaksV[j] + breaksV[j + 1]) / 2);
      if (piece.Contains(u, v) || IsCovered(covering, u, v)) continue;
      open[i + sizeU * j] = true;
      finishes[i + sizeU * j] = faces.GetFace(rect.GetFace((int)MathF.Floor(u), (int)MathF.Floor(v))).GetFinish(side);
    }

    var spans = new List<(Span2, ushort)>();
    for (var j = 0; j < sizeV; j++)
    for (var i = 0; i < sizeU; i++)
    {
      var at = i + sizeU * j;
      if (!open[at]) continue;
      var finish = finishes[at];
      var i2 = i;
      while (i2 + 1 < sizeU && IsOpenWith(open, finishes, i2 + 1 + sizeU * j, finish)) i2++;
      var j2 = j;
      while (j2 + 1 < sizeV && RowOpenWith(open, finishes, sizeU, i, i2, j2 + 1, finish)) j2++;
      for (var y = j; y <= j2; y++)
      for (var x = i; x <= i2; x++)
        open[x + sizeU * y] = false;
      spans.Add((new Span2(breaksU[i], breaksU[i2 + 1], breaksV[j], breaksV[j2 + 1]), finish));
    }
    return spans;
  }

  /// <summary>Whether a point lies inside any covering span.</summary>
  private static bool IsCovered(List<Span2> covering, float u, float v)
  {
    foreach (var span in covering)
      if (span.Contains(u, v)) return true;
    return false;
  }

  /// <summary>Whether a grid cell is open with a finish.</summary>
  private static bool IsOpenWith(bool[] open, ushort[] finishes, int at, ushort finish) => open[at] && finishes[at] == finish;

  /// <summary>Whether every cell of row j from i1 to i2 (inclusive) is open with a finish.</summary>
  private static bool RowOpenWith(bool[] open, ushort[] finishes, int sizeU, int i1, int i2, int j, ushort finish)
  {
    for (var i = i1; i <= i2; i++)
      if (!IsOpenWith(open, finishes, i + sizeU * j, finish)) return false;
    return true;
  }

  /// <summary>
  /// Sorted bounds along U or V: the rect's ends and grid lines, the piece's ends and every covering bound, clamped to
  /// the rect; values closer than half <see cref="Epsilon"/> count once.
  /// </summary>
  private static List<float> Breakpoints(int min, int max, float pieceMin, float pieceMax, List<Span2> covering, bool alongU)
  {
    var values = new List<float>(max - min + 3 + 2 * covering.Count);
    for (var line = min; line <= max; line++) values.Add(line);
    values.Add(pieceMin);
    values.Add(pieceMax);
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

  /// <summary>A point from a coordinate along the normal and in-plane U, V (as <see cref="FaceAddressing.ToPoint"/>), metres.</summary>
  private static Vector3 ToWorld(EnDimension normal, float n, float u, float v) => normal switch
  {
    EnDimension.X => new Vector3(n, u, v),
    EnDimension.Y => new Vector3(u, n, v),
    _ => new Vector3(u, v, n),
  };
}
