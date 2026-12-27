using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// What an opening really takes of the faces it cuts: its clear area and the frame around it. The rest of its faces is wall.
/// Pure and deterministic.
/// </summary>
/// <remarks>
/// <para>A doorway and an arch take everything below them too, down to the edge of the rect: their frame stands on the floor.</para>
/// <para>
/// The whole face counts as taken where the opening is dressed, since a curtain may be wider than the window, and where the map is
/// broken: an unknown or removed opening, a face outside its rect, an invalid inset or frame.
/// </para>
/// </remarks>
internal static class OpeningOutline
{
  /// <summary>The part of a face an opening takes, as seen from one side of the wall.</summary>
  /// <param name="map">The map.</param>
  /// <param name="face">The face.</param>
  /// <param name="openingId">Id of the opening that cuts it; not 0.</param>
  /// <param name="side">The side, whose dressing counts; null for the frame alone.</param>
  /// <returns>The part in the plane's (U, V), meters; null when the opening takes nothing of this face.</returns>
  public static PlaneSpan? InFace(LilMap map, LilFaceRef face, int openingId, EnFaceSide? side)
  {
    var (plane, u, v) = FaceAddressing.FromPoint(face.Axis, face.Cell);
    var whole = new PlaneSpan(u, u + 1, v, v + 1);
    if (openingId < 1 || openingId > map.Openings.Count || map.Openings[openingId - 1] is not { Removed: false } opening) return whole;
    var rect = opening.Rect;
    if (rect.Axis != face.Axis || rect.Plane != plane || u < rect.MinU || u >= rect.MaxU || v < rect.MinV || v >= rect.MaxV) return whole;
    if (side is { } seen && (seen == opening.Front ? opening.DressingFront : opening.DressingBack) != 0) return whole;
    if (Of(opening) is not { } outline) return whole;

    var part = new PlaneSpan(MathF.Max(outline.MinU, whole.MinU), MathF.Min(outline.MaxU, whole.MaxU),
      MathF.Max(outline.MinV, whole.MinV), MathF.Min(outline.MaxV, whole.MaxV));
    return part.SizeU > MapTolerances.PositionEpsilon && part.SizeV > MapTolerances.PositionEpsilon ? part : null;
  }

  /// <summary>The outline of a whole opening, without its dressings.</summary>
  /// <param name="opening">The opening.</param>
  /// <returns>The outline in the plane's (U, V), meters; null when its inset or frame is invalid.</returns>
  public static PlaneSpan? Of(LilOpening opening) => Of(opening.Kind, opening.Rect, opening.Inset, opening.Frame);

  /// <summary>The outline of an opening that needn't be in a map yet.</summary>
  /// <param name="kind">Its kind.</param>
  /// <param name="rect">The faces it cuts.</param>
  /// <param name="inset">Its inset.</param>
  /// <param name="frame">Widths of its frame.</param>
  /// <returns>The outline in the plane's (U, V), meters; null when inset or frame is invalid.</returns>
  public static PlaneSpan? Of(EnOpeningKind kind, LilFaceRect rect, LilInset inset, LilInset frame)
  {
    if (!inset.IsValidFor(rect) || !MapRules.IsValidFrame(frame, inset)) return null;
    var standsOnFloor = kind is EnOpeningKind.Doorway or EnOpeningKind.Arch;
    return new PlaneSpan(rect.MinU + inset.MinU - frame.MinU, rect.MaxU - inset.MaxU + frame.MaxU,
      standsOnFloor ? rect.MinV : rect.MinV + inset.MinV - frame.MinV, rect.MaxV - inset.MaxV + frame.MaxV);
  }

  /// <summary>The box over a part of a plane, reaching equally far to both sides of it.</summary>
  /// <param name="face">A face in the plane.</param>
  /// <param name="part">The part of the plane.</param>
  /// <param name="half">How far the box reaches to each side, meters.</param>
  /// <returns>Minimum and maximum corner, meters.</returns>
  public static (Vector3 Min, Vector3 Max) Box(LilFaceRef face, PlaneSpan part, float half)
  {
    var plane = DrawnFit.Get(face.Cell, face.Axis);
    return (PanelFrame.ToWorld(face.Axis, plane - half, part.MinU, part.MinV), PanelFrame.ToWorld(face.Axis, plane + half, part.MaxU, part.MaxV));
  }
}
