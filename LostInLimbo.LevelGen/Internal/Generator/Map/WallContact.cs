using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// Which walls something touches where it is drawn (<see cref="DrawnFit"/>). Decides which version of an asset stands somewhere, so the generator and
/// the validator ask the same question. Reads only boundaries, cells and openings, and of entities only what carries the asked one. Deterministic.
/// </summary>
internal static class WallContact
{
  /// <summary>The upright sides of an entity, in its own frame, and where they are. The one behind it comes first.</summary>
  private static readonly (EnThmSides Side, Vector3 Toward)[] Sides =
  [
    (EnThmSides.YMinus, -Vector3.UnitY), (EnThmSides.XMinus, -Vector3.UnitX), (EnThmSides.XPlus, Vector3.UnitX), (EnThmSides.YPlus, Vector3.UnitY),
  ];

  /// <summary>
  /// The sides at which an entity touches a wall, all along and all the way up. None when it is turned by anything but quarter turns, or lies on a side.
  /// </summary>
  /// <param name="map">The map; boundary type indices and supports must be sound.</param>
  /// <param name="entity">An entity with a sound footprint, in a live space; need not be in the map yet.</param>
  /// <returns>The sides in the entity's own frame.</returns>
  public static EnThmSides SidesOf(LilMap map, LilEntity entity)
  {
    if (!IsUpright(entity)) return EnThmSides.None;
    var (min, max) = BoxOf(map, entity);
    var space = map.Spaces[entity.SpaceId - 1];
    var touched = EnThmSides.None;
    foreach (var (side, toward) in Sides)
      if (WallToward(Vector3.Transform(toward, entity.Rotation)) is { } wall && IsWallAt(map, space, wall, min, max)) touched |= side;
    return touched;
  }

  /// <summary>
  /// The wall that an entity touches, as <see cref="SidesOf"/> tells it: the one behind it, otherwise the one at its −X, its +X and last its +Y side.
  /// </summary>
  /// <param name="map">The map; boundary type indices and supports must be sound.</param>
  /// <param name="entity">An entity with a sound footprint, in a live space.</param>
  /// <returns>The face of the wall at the middle of that side, at the entity's lower end, and the side of the face that looks at the entity; null without a wall.</returns>
  public static (LilFaceRef Face, EnFaceSide Side)? TouchedFace(LilMap map, LilEntity entity)
  {
    if (!IsUpright(entity)) return null;
    var (min, max) = BoxOf(map, entity);
    var space = map.Spaces[entity.SpaceId - 1];
    foreach (var (_, toward) in Sides)
    {
      if (WallToward(Vector3.Transform(toward, entity.Rotation)) is not { } wall || !IsWallAt(map, space, wall, min, max)) continue;
      var along = WallFrame.Along(wall);
      var middle = (DrawnFit.Get(min, along) + DrawnFit.Get(max, along)) / 2;
      return FaceAddressing.FaceOf(CornerAt(wall, min, max).Move(along, (int)MathF.Floor(middle + MapTolerances.PositionEpsilon))
        .Move(EnDimension.Z, (int)MathF.Floor(min.Z + MapTolerances.PositionEpsilon)), wall);
    }
    return null;
  }

  /// <summary>Whether a wall stands right at one side of a box, touching it, all along and all the way up, and without an opening there.</summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="space">Space of the box.</param>
  /// <param name="wall">The side of the box.</param>
  /// <param name="min">Lowest corner of the box as it is drawn (<see cref="DrawnFit"/>), meters.</param>
  /// <param name="max">Its highest corner.</param>
  /// <returns>True when it does.</returns>
  public static bool IsWallAt(LilMap map, LilSpace space, EnMount wall, Vector3 min, Vector3 max)
  {
    const float epsilon = MapTolerances.PositionEpsilon;
    var (axis, along) = (DrawnFit.MountAxis(wall), WallFrame.Along(wall));
    var edge = DrawnFit.Get(DrawnFit.IsPositive(wall) ? max : min, axis);
    var corner = CornerAt(wall, min, max);
    var gap = MathF.Abs(WallFrame.Plane(corner, wall) - edge);
    for (var z = (int)MathF.Floor(min.Z + epsilon); z < max.Z - epsilon; z++)
      for (var u = (int)MathF.Floor(DrawnFit.Get(min, along) + epsilon); u < DrawnFit.Get(max, along) - epsilon; u++)
      {
        var cell = corner.Move(along, u).Move(EnDimension.Z, z);
        if (!IsWallBehind(map, space, cell, wall, min, max)) return false;
        var thickness = map.BoundaryTypes[space.GetFace(FaceAddressing.FaceOf(cell, wall).Face).BoundaryType].Thickness;
        if (MathF.Abs(thickness / 2 - gap) > epsilon) return false;
      }
    return true;
  }

  /// <summary>
  /// Whether a cell that belongs to an area has a wall at a side, and a box in front of it is beside the wall's opening if there is one. How far the box is
  /// from the wall doesn't count.
  /// </summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="space">Space of the cell.</param>
  /// <param name="cell">The cell.</param>
  /// <param name="wall">Side of the cell.</param>
  /// <param name="min">Lowest corner of the box as it is drawn, meters.</param>
  /// <param name="max">Its highest corner.</param>
  /// <returns>True when there is wall behind the box.</returns>
  public static bool IsWallBehind(LilMap map, LilSpace space, LilPoint cell, EnMount wall, Vector3 min, Vector3 max)
  {
    const float epsilon = MapTolerances.PositionEpsilon;
    if (!CoordinateLimits.IsCellInLimits(cell) || space.GetOwner(cell) == 0 || !MapRules.HasSupport(map, space, cell, wall)) return false;
    var (face, side) = FaceAddressing.FaceOf(cell, wall);
    var opening = space.GetFace(face).Opening;
    if (opening == 0 || OpeningOutline.InFace(map, face, opening, side) is not { } taken) return true;
    var along = WallFrame.Along(wall);
    return DrawnFit.Get(max, along) <= taken.MinU + epsilon || DrawnFit.Get(min, along) >= taken.MaxU - epsilon
      || max.Z <= taken.MinV + epsilon || min.Z >= taken.MaxV - epsilon;
  }

  /// <summary>Whether an entity stands upright, however it is turned.</summary>
  private static bool IsUpright(LilEntity entity) =>
    Vector3.Distance(Vector3.Transform(Vector3.UnitZ, entity.Rotation), Vector3.UnitZ) <= MapTolerances.RotationEpsilon;

  /// <summary>The box of an entity as it is drawn.</summary>
  private static (Vector3 Min, Vector3 Max) BoxOf(LilMap map, LilEntity entity)
  {
    var root = entity;
    while (root.Support != 0) root = map.Entities[root.Support - 1];
    return DrawnFit.DrawnBox(map, entity, map.EntityTypes[entity.Type], root);
  }

  /// <summary>A cell in the layer in which a box ends toward a wall, at 0 along the wall and up.</summary>
  private static LilPoint CornerAt(EnMount wall, Vector3 min, Vector3 max)
  {
    const float epsilon = MapTolerances.PositionEpsilon;
    var axis = DrawnFit.MountAxis(wall);
    // The plane of the wall lies as far beyond the box as half the wall is thick, so the box ends in the cell before it.
    var edge = DrawnFit.Get(DrawnFit.IsPositive(wall) ? max : min, axis);
    var layer = DrawnFit.IsPositive(wall) ? (int)MathF.Ceiling(edge - epsilon) - 1 : (int)MathF.Floor(edge + epsilon);
    return axis == EnDimension.X ? new LilPoint(layer, 0, 0) : new LilPoint(0, layer, 0);
  }

  /// <summary>The wall side in a direction; null when that isn't along an axis.</summary>
  private static EnMount? WallToward(Vector3 direction)
  {
    foreach (var wall in WallFrame.Walls)
      if (Vector3.Distance(DrawnFit.Outward(wall), direction) <= MapTolerances.RotationEpsilon) return wall;
    return null;
  }
}
