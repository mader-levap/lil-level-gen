using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// A box in world space as center, unit axes and half extents (meters), for exact overlap tests
/// (<see cref="StackingRules.BoxesOverlap(OrientedBox, OrientedBox)"/>).
/// </summary>
internal readonly struct OrientedBox
{
  /// <summary>Create a box.</summary>
  /// <param name="center">Center, meters.</param>
  /// <param name="axes">Its X, Y and Z axes in world space, unit length.</param>
  /// <param name="half">Half extents along the axes, ≥ 0.</param>
  public OrientedBox(Vector3 center, Vector3[] axes, Vector3 half)
  {
    Center = center;
    Axes = axes;
    Half = half;
  }

  /// <summary>Center, meters.</summary>
  public Vector3 Center { get; }

  /// <summary>The box's local X, Y and Z axes in world space.</summary>
  public Vector3[] Axes { get; }

  /// <summary>Half extents along the axes.</summary>
  public Vector3 Half { get; }

  /// <summary>The box of an entity: its type's local box, turned by its rotation and moved to its position.</summary>
  /// <param name="entity">The entity; finite position and unit rotation.</param>
  /// <param name="type">Its entity type.</param>
  /// <returns>The box.</returns>
  public static OrientedBox Of(LilEntity entity, LilEntityType type) => Of(entity, type.Box.Min, type.Box.Max);

  /// <summary>The map collision box of an entity (<see cref="MapRules.MapCollisionBoxOf"/>): the space other things leave free.</summary>
  /// <param name="entity">The entity; finite position and unit rotation.</param>
  /// <param name="type">Its entity type.</param>
  /// <returns>The box; the entity's own when its type needs no more.</returns>
  public static OrientedBox OfMapCollision(LilEntity entity, LilEntityType type)
  {
    var (min, max, _) = MapRules.MapCollisionBoxOf(type);
    return Of(entity, min, max);
  }

  /// <summary>A local box, turned by an entity's rotation and moved to its position.</summary>
  private static OrientedBox Of(LilEntity entity, Vector3 min, Vector3 max)
  {
    var rotation = entity.Rotation;
    var axes = new[] { Vector3.Transform(Vector3.UnitX, rotation), Vector3.Transform(Vector3.UnitY, rotation), Vector3.Transform(Vector3.UnitZ, rotation) };
    var center = entity.Position + Vector3.Transform((min + max) / 2, rotation);
    return new OrientedBox(center, axes, (max - min) / 2);
  }

  /// <summary>An axis-aligned box between two corners.</summary>
  /// <param name="min">Minimum corner, meters.</param>
  /// <param name="max">Maximum corner, meters; ≥ <paramref name="min"/> on every axis.</param>
  /// <returns>The box.</returns>
  public static OrientedBox AxisAligned(Vector3 min, Vector3 max) =>
    new((min + max) / 2, [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ], (max - min) / 2);

  /// <summary>Half the length of the box's projection on a unit axis.</summary>
  /// <param name="axis">A unit axis.</param>
  /// <returns>The half length, meters.</returns>
  public float Radius(Vector3 axis) =>
    Half.X * MathF.Abs(Vector3.Dot(Axes[0], axis)) + Half.Y * MathF.Abs(Vector3.Dot(Axes[1], axis)) + Half.Z * MathF.Abs(Vector3.Dot(Axes[2], axis));
}
