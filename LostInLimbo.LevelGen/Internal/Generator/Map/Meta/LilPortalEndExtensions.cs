using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Meta;

/// <summary>
/// Face-side enumeration over a <see cref="LilPortalEnd"/>, shared by the portal index, the editor and the validator.
/// </summary>
/// <remarks>
/// Extension methods: called as <c>end.FaceSides()</c>, yet they add nothing to the public
/// <see cref="LilPortalEnd"/> contract.
/// </remarks>
internal static class LilPortalEndExtensions
{
  /// <summary>
  /// Enumerates the face sides of an end: one per face of its rect, in the order of
  /// <see cref="LilFaceRectExtensions.Faces"/>, all in the end's space and on its side.
  /// </summary>
  /// <remarks>No bounds check: callers that must skip a broken end test <c>Rect.IsWithinLimits</c> first.</remarks>
  /// <param name="end">Portal end to enumerate.</param>
  /// <returns>Face sides of the end, lazily enumerated.</returns>
  public static IEnumerable<LilFaceSideRef> FaceSides(this LilPortalEnd end)
  {
    foreach (var face in end.Rect.Faces()) yield return new LilFaceSideRef(end.SpaceId, face, end.Side);
  }
}
