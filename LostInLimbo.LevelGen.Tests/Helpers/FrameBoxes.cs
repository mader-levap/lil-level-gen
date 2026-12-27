using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Boxes of door and window frames, for checks that nothing is drawn into them.</summary>
internal static class FrameBoxes
{
  /// <summary>The box a frame takes: the opening's clear area and frame, as deep as its wall and standing out of it on both sides.</summary>
  /// <param name="map">The map.</param>
  /// <param name="opening">A live opening.</param>
  /// <returns>Minimum and maximum corner, meters.</returns>
  public static (Vector3 Min, Vector3 Max) Of(LilMap map, LilOpening opening)
  {
    var rect = opening.Rect;
    var face = map.Spaces[opening.SpaceId - 1].GetFace(rect.GetFace(rect.MinU, rect.MinV));
    var half = map.BoundaryTypes[face.BoundaryType].Thickness / 2 + opening.FrameProtrusion;
    var (inset, frame) = (opening.Inset, opening.Frame);
    var low = At(rect.MinU + inset.MinU - frame.MinU, rect.MinV + inset.MinV - frame.MinV);
    var high = At(rect.MaxU - inset.MaxU + frame.MaxU, rect.MaxV - inset.MaxV + frame.MaxV);
    var depth = rect.Axis switch
    {
      EnDimension.X => new Vector3(half, 0f, 0f),
      EnDimension.Y => new Vector3(0f, half, 0f),
      _ => new Vector3(0f, 0f, half),
    };
    return (low - depth, high + depth);

    Vector3 At(float u, float v) => rect.Axis switch
    {
      EnDimension.X => new Vector3(rect.Plane, u, v),
      EnDimension.Y => new Vector3(u, rect.Plane, v),
      _ => new Vector3(u, v, rect.Plane),
    };
  }

  /// <summary>Whether two boxes overlap by more than the position tolerance on every axis.</summary>
  /// <param name="minA">Minimum corner of one box.</param>
  /// <param name="maxA">Its maximum corner.</param>
  /// <param name="minB">Minimum corner of the other box.</param>
  /// <param name="maxB">Its maximum corner.</param>
  /// <returns>Whether they overlap.</returns>
  public static bool Overlap(Vector3 minA, Vector3 maxA, Vector3 minB, Vector3 maxB)
  {
    var overlap = Vector3.Min(maxA, maxB) - Vector3.Max(minA, minB);
    return MathF.Min(overlap.X, MathF.Min(overlap.Y, overlap.Z)) > MapTolerances.PositionEpsilon;
  }
}
