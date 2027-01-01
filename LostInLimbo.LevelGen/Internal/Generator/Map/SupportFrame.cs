using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// Which way is up for supports, shared by the stacking rules, the headroom query and builders. A support offers only
/// the surfaces of the face it rests on (<see cref="LilEntitySurface.Face"/>), and its rest frame turns that face down,
/// so up is the same all along a chain of supports. Pure and deterministic.
/// </summary>
/// <remarks>
/// The face a support rests on:
/// <list type="bullet">
/// <item>a root mounted on a floor or a ceiling: the face of its box turned toward that face (none when tilted);</item>
/// <item>any other root: <see cref="EnRestFaces.Bottom"/>, in its own frame whatever its orientation;</item>
/// <item>a support that stands on another: the rest face of its type turned against its root's up (none when no such face);</item>
/// <item>a support that is held: none.</item>
/// </list>
/// </remarks>
internal static class SupportFrame
{
  /// <summary>
  /// The face an entity rests on while it carries things (see the remarks of <see cref="SupportFrame"/>), or
  /// <see cref="EnRestFaces.None"/> when nothing stands on it: tilted on its mount, held itself (<see cref="LilEntity.Hold"/>), a broken chain, or an entity (or root)
  /// whose rotation isn't a finite unit quaternion.
  /// </summary>
  /// <param name="map">The map; the entity's type index must be in range.</param>
  /// <param name="entity">The entity.</param>
  /// <returns>One face, or <see cref="EnRestFaces.None"/>.</returns>
  public static EnRestFaces RestingFace(LilMap map, LilEntity entity)
  {
    if (!MapRules.IsUnitRotation(entity.Rotation)) return EnRestFaces.None;
    if (entity.Support == 0) return RootFace(entity);
    if (entity.Hold is not null) return EnRestFaces.None;
    if (StackingRules.RootOf(map, entity, allowRemoved: true) is not { } root || !MapRules.IsUnitRotation(root.Rotation)) return EnRestFaces.None;
    var rootFace = RootFace(root);
    if (rootFace == EnRestFaces.None) return EnRestFaces.None;
    var up = UpOf(root, rootFace);
    if (entity.Type >= map.EntityTypes.Count) return EnRestFaces.None;
    foreach (var face in StackingRules.Faces(map.EntityTypes[entity.Type].RestFaces))
    {
      if (Vector3.Dot(Vector3.Transform(StackingRules.FaceNormal(face), entity.Rotation), up) <= -1f + MapTolerances.RotationEpsilon) return face;
    }
    return EnRestFaces.None;
  }

  /// <summary>
  /// The rest frame of an entity resting on a face: its rotation with that face turned down, so the frame's +Z is up.
  /// Surfaces of that face are axis-aligned in it (<see cref="SurfaceBounds"/>).
  /// </summary>
  /// <param name="entity">The entity; unit rotation.</param>
  /// <param name="face">One face.</param>
  /// <returns>Local-to-world rotation of the frame.</returns>
  public static Quaternion Frame(LilEntity entity, EnRestFaces face) =>
    Quaternion.Concatenate(Quaternion.Inverse(StackingRules.RestRotation(face)), entity.Rotation);

  /// <summary>World up of an entity resting on a face: the frame's +Z, opposite the face's turned outward normal.</summary>
  /// <param name="entity">The entity; unit rotation.</param>
  /// <param name="face">One face.</param>
  /// <returns>A unit vector.</returns>
  public static Vector3 UpOf(LilEntity entity, EnRestFaces face) => -Vector3.Transform(StackingRules.FaceNormal(face), entity.Rotation);

  /// <summary>
  /// A surface's box in the rest frame of its face (see <see cref="Frame"/>): turned with the face down, so things
  /// stand at <c>Min.Z</c>. A surface that is open above has <c>Max.Z == Min.Z</c> exactly.
  /// </summary>
  /// <param name="surface">The surface; its face is one face.</param>
  /// <returns>Minimum and maximum corner in the frame, meters, relative to the pivot.</returns>
  public static (Vector3 Min, Vector3 Max) SurfaceBounds(LilEntitySurface surface)
  {
    var (min, max) = StackingRules.TurnedBounds(surface.Min, surface.Max, StackingRules.RestRotation(surface.Face));
    return surface.IsOpenAbove ? (min, max with { Z = min.Z }) : (min, max); // flat exactly, despite rounding in the turn
  }

  /// <summary>
  /// The lowest top, along <paramref name="up"/>, of the compartments the supports below an entity stand in: walking
  /// down from the entity, for each carried entity on its support, the surface it stands in; a compartment caps
  /// everything above it. The walk stops at the root, or where the chain can't be read (a removed or broken link, a
  /// type out of range or with invalid stacking data, a support resting on no face).
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="entity">The entity whose supports are walked (the entity itself is the first one tested).</param>
  /// <param name="up">World up of the chain, unit.</param>
  /// <returns>World coordinate along <paramref name="up"/>; <see cref="float.PositiveInfinity"/> when nothing caps.</returns>
  public static float CompartmentCap(LilMap map, LilEntity entity, Vector3 up)
  {
    var cap = float.PositiveInfinity;
    var current = entity;
    while (current.Support != 0)
    {
      if (current.Support < 1 || current.Support >= current.Id || current.Support > map.Entities.Count) break;
      var support = map.Entities[current.Support - 1];
      if (!IsReadable(map, current) || !IsReadable(map, support)) break;
      var face = RestingFace(map, support);
      if (face == EnRestFaces.None) break;
      var supportType = map.EntityTypes[support.Type];
      var seat = StackingRules.Seat(current, map.EntityTypes[current.Type], support, supportType, face, out _);
      if (seat >= 0 && !supportType.Surfaces[seat].IsOpenAbove)
        cap = MathF.Min(cap, Vector3.Dot(support.Position, up) + SurfaceBounds(supportType.Surfaces[seat]).Max.Z);
      current = support;
    }
    return cap;
  }

  /// <summary>The face of a root's box turned toward its floor or ceiling mount, else Bottom.</summary>
  private static EnRestFaces RootFace(LilEntity root)
  {
    var down = root.Mount switch
    {
      EnMount.Floor => -Vector3.UnitZ,
      EnMount.Ceiling => Vector3.UnitZ,
      _ => Vector3.Zero,
    };
    if (down == Vector3.Zero) return EnRestFaces.Bottom;
    foreach (var face in StackingRules.Faces(StackingRules.AllFaces))
    {
      if (Vector3.Dot(Vector3.Transform(StackingRules.FaceNormal(face), root.Rotation), down) >= 1f - MapTolerances.RotationEpsilon) return face;
    }
    return EnRestFaces.None;
  }

  /// <summary>Whether an entity's pose and type can be read for the compartment walk.</summary>
  private static bool IsReadable(LilMap map, LilEntity entity) =>
    !entity.Removed && entity.Type >= 1 && entity.Type < map.EntityTypes.Count && MapRules.IsUnitRotation(entity.Rotation)
    && CoordinateLimits.IsPositionInLimits(entity.Position)
    && StackingRules.TypeProblem(map.EntityTypes[entity.Type].Box.Min, map.EntityTypes[entity.Type].Box.Max, map.EntityTypes[entity.Type].Occupancy,
      map.EntityTypes[entity.Type].Surfaces, map.EntityTypes[entity.Type].RestFaces, isEntryZero: false) is null;
}
