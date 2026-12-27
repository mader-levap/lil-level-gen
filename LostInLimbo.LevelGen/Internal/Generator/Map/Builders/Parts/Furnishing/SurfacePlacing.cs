using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>What everybody needs who puts things on furniture. Pure.</summary>
internal static class SurfacePlacing
{
  /// <summary>
  /// The rest faces of an item whose turned height fits a surface's headroom (within
  /// <see cref="MapTolerances.PositionEpsilon"/>), in flag order.
  /// </summary>
  /// <param name="item">The item's type.</param>
  /// <param name="headroom">Room above the surface, meters (<see cref="Api.Editor.LevelMapEditor.FindSurfaceHeadroom"/>).</param>
  /// <returns>The faces; empty when the item fits in no pose.</returns>
  public static List<EnRestFaces> FittingFaces(LilEntityType item, float headroom) =>
    StackingRules.Faces(item.RestFaces).Where(face =>
    {
      var (min, max) = StackingRules.TurnedBounds(item.Box.Min, item.Box.Max, StackingRules.RestRotation(face));
      return max.Z - min.Z <= headroom + MapTolerances.PositionEpsilon;
    }).ToList();

  /// <summary>
  /// The anchor of an item on a surface: the cell holding its position, clamped into the support's footprint, so the
  /// anchor stays the support's when the position lies on a cell's far plane (a top at a grid plane).
  /// </summary>
  /// <param name="position">The item's position, meters.</param>
  /// <param name="supportCells">The support's footprint, <c>[Min, Max)</c>.</param>
  /// <returns>A cell of the footprint.</returns>
  public static LilPoint SurfaceAnchor(Vector3 position, LilBox supportCells)
  {
    static int Clamp(float value, int min, int maxExclusive) => Math.Min(Math.Max((int)MathF.Floor(value), min), maxExclusive - 1);
    return new LilPoint(Clamp(position.X, supportCells.Min.X, supportCells.Max.X), Clamp(position.Y, supportCells.Min.Y, supportCells.Max.Y),
      Clamp(position.Z, supportCells.Min.Z, supportCells.Max.Z));
  }
}
