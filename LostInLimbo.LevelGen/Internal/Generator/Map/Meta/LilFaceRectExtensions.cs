using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Meta;

/// <summary>
/// Face enumeration over a <see cref="LilFaceRect"/>, shared by the editor, queries, rules and the validator.
/// </summary>
/// <remarks>
/// Extension methods: called as <c>rect.Faces()</c>, yet they add nothing to the public
/// <see cref="LilFaceRect"/> contract. Deterministic: the order is fixed by the rect alone.
/// </remarks>
internal static class LilFaceRectExtensions
{
  /// <summary>
  /// Enumerate the faces in canonical order: V outer, U inner. For every axis this matches the
  /// grid's (Z, Y, X) order.
  /// </summary>
  /// <param name="rect">Rect to enumerate.</param>
  /// <returns>The faces of the rect; empty for an invalid rect.</returns>
  public static IEnumerable<LilFaceRef> Faces(this LilFaceRect rect)
  {
    for (var v = rect.MinV; v < rect.MaxV; v++)
      for (var u = rect.MinU; u < rect.MaxU; u++)
        yield return rect.GetFace(u, v);
  }
}
