using System;
using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Serialization;
using static LostInLimbo.LevelGen.Internal.Generator.Map.MapText;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// Rules of stacking, shared by the map editor and the validator: an entity carried by another
/// (<see cref="LilEntity.Support"/>) stands on one of the support's surfaces with one of its rest faces down.
/// Pure and deterministic; every method that names a problem returns the first one, or null.
/// </summary>
/// <remarks>
/// An entity carried by another either stands on one of its surfaces (<see cref="PoseProblem"/>) or is held by it at one place
/// (<see cref="LilEntity.Hold"/>, <see cref="HoldProblem"/>).
/// The root of a carried entity is the entity on the grid at the bottom of its chain of supports. Chains have no
/// depth limit: supports have lower ids, so they can't loop. Which way is up comes from <see cref="SupportFrame"/>.
/// An item may overhang an open surface by up to 1 − <see cref="MinContactFraction"/> of its face in contact, at any
/// yaw. The overhanging part is not tested against the support's own box (the stack-overlap test skips supports
/// below), which is harmless while open surfaces lie on top of their boxes.
/// </remarks>
internal static class StackingRules
{
  #region Types

  /// <summary>
  /// First problem of an entity type's stacking data, in this order: the rest faces have undefined bits; entry 0 has
  /// surfaces or rest faces; a type without <see cref="EnOccupancy.Body"/> has surfaces; a surface has a face that is
  /// not exactly one face, a corner not finite or outside the coordinate limits, min above max on an axis, an empty
  /// standing area (on an axis across the face's), or lies outside the type's box.
  /// </summary>
  /// <param name="boxMin">Minimum corner of the type's box.</param>
  /// <param name="boxMax">Maximum corner of the type's box.</param>
  /// <param name="occupancy">The type's occupancy.</param>
  /// <param name="surfaces">Its surfaces; not null.</param>
  /// <param name="restFaces">Its rest faces.</param>
  /// <param name="isEntryZero">Whether the type is entry 0 of the table.</param>
  /// <returns>The problem, or null when the data is valid.</returns>
  public static string? TypeProblem(Vector3 boxMin, Vector3 boxMax, EnOccupancy occupancy,
    IReadOnlyList<LilEntitySurface> surfaces, EnRestFaces restFaces, bool isEntryZero)
  {
    if (!EnumBytes.HasOnlyDefinedBits(restFaces)) return $"rest faces {restFaces} have undefined bits";
    if (isEntryZero && (surfaces.Count > 0 || restFaces != EnRestFaces.None)) return "entry 0 has no surfaces and no rest faces";
    if (surfaces.Count > 0 && (occupancy & EnOccupancy.Body) == 0) return "only a type with Body occupancy may have surfaces";
    for (var index = 0; index < surfaces.Count; index++)
    {
      var (min, max, face) = (surfaces[index].Min, surfaces[index].Max, surfaces[index].Face);
      var name = Invariant($"surface {index} ({min}..{max}, face {face})");
      if (!IsSingleFace(face)) return $"{name} has a face that is not exactly one face";
      if (!CoordinateLimits.IsPositionInLimits(min) || !CoordinateLimits.IsPositionInLimits(max))
        return $"{name} has a corner not finite or outside the coordinate limits";
      if (min.X > max.X || min.Y > max.Y || min.Z > max.Z) return $"{name} has min above max on an axis";
      var (across1, across2) = AcrossFace(face);
      if (Component(min, across1) == Component(max, across1) || Component(min, across2) == Component(max, across2))
        return $"{name} has an empty standing area";
      if (min.X < boxMin.X || min.Y < boxMin.Y || min.Z < boxMin.Z || max.X > boxMax.X || max.Y > boxMax.Y || max.Z > boxMax.Z)
        return Invariant($"{name} lies outside the type's box {boxMin}..{boxMax}");
    }
    return null;
  }

  /// <summary>
  /// First problem of the places at which an entity type holds others: entry 0 has some; one isn't finite, or lies outside the type's box (within
  /// <see cref="MapTolerances.PositionEpsilon"/>).
  /// </summary>
  /// <param name="boxMin">Minimum corner of the type's box.</param>
  /// <param name="boxMax">Maximum corner of the type's box.</param>
  /// <param name="holds">The places; not null.</param>
  /// <param name="isEntryZero">Whether the type is entry 0 of the table.</param>
  /// <returns>The problem, or null when the data is valid.</returns>
  public static string? HoldsProblem(Vector3 boxMin, Vector3 boxMax, IReadOnlyList<Vector3> holds, bool isEntryZero)
  {
    if (isEntryZero && holds.Count > 0) return "entry 0 has no holds";
    var slack = new Vector3(MapTolerances.PositionEpsilon);
    for (var index = 0; index < holds.Count; index++)
    {
      var hold = holds[index];
      if (!CoordinateLimits.IsPositionInLimits(hold)) return Invariant($"hold {index} ({hold}) is not finite or outside the coordinate limits");
      if (Vector3.Clamp(hold, boxMin - slack, boxMax + slack) != hold) return Invariant($"hold {index} ({hold}) lies outside the type's box {boxMin}..{boxMax}");
    }
    return null;
  }

  /// <summary>Whether a rest-face value is exactly one defined face.</summary>
  /// <param name="face">The value.</param>
  /// <returns><see langword="true"/> for one of the six faces.</returns>
  public static bool IsSingleFace(EnRestFaces face) => face is EnRestFaces.Bottom or EnRestFaces.Top or EnRestFaces.XMinus
    or EnRestFaces.XPlus or EnRestFaces.YMinus or EnRestFaces.YPlus;

  /// <summary>The two local axes across a face's normal (X and Y for Bottom/Top).</summary>
  private static (int First, int Second) AcrossFace(EnRestFaces face) => face switch
  {
    EnRestFaces.XMinus or EnRestFaces.XPlus => (1, 2),
    EnRestFaces.YMinus or EnRestFaces.YPlus => (0, 2),
    _ => (0, 1),
  };

  /// <summary>One component of a vector: 0 = X, 1 = Y, 2 = Z.</summary>
  private static float Component(Vector3 value, int axis) => axis switch { 0 => value.X, 1 => value.Y, _ => value.Z };

  #endregion

  #region Support

  /// <summary>
  /// First problem of a carried entity's support: its id is not lower than the entity's; it lies in another space;
  /// for an entity that stands on it, it has no <see cref="EnOccupancy.Body"/> or no surfaces, for one that is held
  /// (<see cref="LilEntity.Hold"/>), it has no such hold; either end is a <see cref="EnEntityKind.Reserve"/>; the entity
  /// has a mount, or stands with rest faces <see cref="EnRestFaces.None"/>; the entity's anchor lies outside the support's footprint. Liveness is not checked (it is a reference rule), so the
  /// answer stays the same while a support and what it carries are being removed together.
  /// </summary>
  /// <param name="map">The map; the support's id and type index are in range.</param>
  /// <param name="entity">The carried entity (<see cref="LilEntity.Support"/> not 0).</param>
  /// <param name="type">Its entity type.</param>
  /// <returns>The problem, or null when the support is fit.</returns>
  public static string? SupportProblem(LilMap map, LilEntity entity, LilEntityType type)
  {
    var support = map.Entities[entity.Support - 1];
    if (entity.Support >= entity.Id) return Invariant($"its support {entity.Support} has an id not lower than its own");
    if (support.SpaceId != entity.SpaceId) return Invariant($"its support {support.Id} lies in space {support.SpaceId}, not {entity.SpaceId}");
    var supportType = support.Type < map.EntityTypes.Count ? map.EntityTypes[support.Type] : null;
    if (entity.Hold is { } hold)
    {
      if (supportType?.Holds is not { } holds || hold < 0 || hold >= holds.Count) return Invariant($"its support {support.Id} has no hold {hold}");
    }
    else if (supportType is null || (supportType.Occupancy & EnOccupancy.Body) == 0 || supportType.Surfaces is not { Count: > 0 })
      return Invariant($"its support {support.Id} has no Body or no surfaces");
    if (entity.Kind == EnEntityKind.Reserve || support.Kind == EnEntityKind.Reserve) return "a Reserve entity neither carries nor is carried";
    if (entity.Mount != EnMount.None) return $"a carried entity has no mount, but it has {entity.Mount}";
    if (entity.Hold is null && type.RestFaces == EnRestFaces.None) return $"its type {type.Id} has no rest faces, so it stands on nothing";
    if (!EntityFootprint.CanCompute(support, supportType)) return null; // the support's own problems are reported elsewhere
    var supportCells = EntityFootprint.Cells(support, supportType);
    if (!supportCells.Contains(entity.Anchor)) return Invariant($"its anchor {Format(entity.Anchor)} lies outside the footprint of its support {support.Id}");
    return null;
  }

  /// <summary>
  /// Ids of the supports below an entity, down to its root (empty on the grid). The walk stops where
  /// <see cref="RootOf"/> would (an id not lower, out of range); removed supports are walked over.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="entity">The entity.</param>
  /// <returns>The ids, from the direct support down.</returns>
  public static HashSet<int> SupportsBelow(LilMap map, LilEntity entity)
  {
    var result = new HashSet<int>();
    var current = entity;
    while (current.Support >= 1 && current.Support < current.Id && current.Support <= map.Entities.Count)
    {
      result.Add(current.Support);
      current = map.Entities[current.Support - 1];
    }
    return result;
  }

  /// <summary>
  /// The root of an entity: the entity on the grid at the bottom of its chain of supports (itself when it stands on
  /// the grid). The walk stops at a support with an id not lower than the current one, at an id out of range, or at a
  /// removed support, returning null, so it ends on any map.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="entity">The entity.</param>
  /// <param name="allowRemoved">Whether removed supports may be walked over (while a group is being removed).</param>
  /// <returns>The root, or null when the chain is broken.</returns>
  public static LilEntity? RootOf(LilMap map, LilEntity entity, bool allowRemoved = false)
  {
    var current = entity;
    while (current.Support != 0)
    {
      if (current.Support < 1 || current.Support >= current.Id || current.Support > map.Entities.Count) return null;
      current = map.Entities[current.Support - 1];
      if (current.Removed && !allowRemoved) return null;
    }
    return current;
  }

  /// <summary>
  /// The root of an entity (<see cref="RootOf"/>) when what depends on it can be computed: it lies in the entity's
  /// space, has a type other than entry 0, and its footprint can be computed. Without a sound root a carried entity
  /// has no slots and no drawn box, so it takes part in nothing.
  /// </summary>
  /// <param name="map">The map; possibly broken.</param>
  /// <param name="entity">The entity.</param>
  /// <param name="allowRemoved">Whether removed supports may be walked over (while a group is being removed).</param>
  /// <returns>The root (the entity itself on the grid), or null when the chain is broken or the root isn't sound.</returns>
  public static LilEntity? SoundRootOf(LilMap map, LilEntity entity, bool allowRemoved = false)
  {
    if (RootOf(map, entity, allowRemoved) is not { } root || root.SpaceId != entity.SpaceId) return null;
    if (root.Type == 0 || root.Type >= map.EntityTypes.Count) return null;
    return EntityFootprint.CanCompute(root, map.EntityTypes[root.Type]) ? root : null;
  }

  #endregion

  #region Pose

  /// <summary>
  /// First problem of the pose of an entity that stands on its support, tested in the support's rest frame
  /// (<see cref="SupportFrame.Frame"/>, the face it rests on turned down): the support rests on no face
  /// (<see cref="SupportFrame.RestingFace"/>); no rest face of the entity is turned down (its turned outward normal has
  /// Z above −1 + <see cref="MapTolerances.RotationEpsilon"/>); the turned box's bottom is at the height of no surface
  /// of that face (within <see cref="MapTolerances.PositionEpsilon"/>); none of them at that height holds it (an open
  /// surface under less than <see cref="MinContactFraction"/> of the face in contact, a compartment not around the whole
  /// box in plan and under its top; within the epsilon); or its top rises above a compartment that a
  /// support below stands in (<see cref="SupportFrame.CompartmentCap"/>).
  /// </summary>
  /// <param name="map">The map (for the chain below the support).</param>
  /// <param name="entity">The carried entity; finite position and unit rotation.</param>
  /// <param name="type">Its entity type.</param>
  /// <param name="support">Its support; finite position and unit rotation.</param>
  /// <param name="supportType">The support's entity type.</param>
  /// <returns>The problem, or null when the entity rests on a surface.</returns>
  public static string? PoseProblem(LilMap map, LilEntity entity, LilEntityType type, LilEntity support, LilEntityType supportType)
  {
    var face = SupportFrame.RestingFace(map, support);
    if (face == EnRestFaces.None)
      return Invariant($"its support {support.Id} rests on no face (tilted on its mount, or not resting itself), so it carries nothing");
    var frame = SupportFrame.Frame(support, face);
    if (!HasRestFaceDown(type.RestFaces, entity.Rotation, Quaternion.Inverse(frame)))
      return Invariant($"no rest face ({type.RestFaces}) is turned down onto its support {support.Id}");

    var seat = Seat(entity, type, support, supportType, face, out var atHeight);
    if (seat < 0)
      return atHeight
        ? Invariant($"it rests less than {MinContactFraction:P0} on any surface of its support {support.Id} (resting on {face}) at its height, or pokes ") +
          "out of a compartment"
        : Invariant($"its box bottom is at no surface of its support {support.Id} (resting on {face})");
    return CapProblem(map, entity, type, support, Vector3.Transform(Vector3.UnitZ, frame));
  }

  /// <summary>
  /// First problem of a held entity's pose: it isn't where its support holds it (within <see cref="MapTolerances.PositionEpsilon"/>), it isn't turned like the
  /// support (within <see cref="MapTolerances.RotationEpsilon"/>), or its top rises above a compartment that the support stands in, like that of something
  /// standing on it. Whether something else is held there is up to the caller.
  /// </summary>
  /// <param name="map">The map (for the chain below the support).</param>
  /// <param name="entity">The held entity, with a fit support (<see cref="SupportProblem"/>); finite position and unit rotation.</param>
  /// <param name="type">Its entity type.</param>
  /// <param name="support">Its support; finite position and unit rotation.</param>
  /// <param name="supportType">The support's entity type.</param>
  /// <returns>The problem, or null when the entity is where it is held.</returns>
  public static string? HoldProblem(LilMap map, LilEntity entity, LilEntityType type, LilEntity support, LilEntityType supportType)
  {
    var place = HoldPosition(support, supportType.Holds[entity.Hold!.Value]);
    var distance = Vector3.Distance(place, entity.Position);
    if (!(distance <= MapTolerances.PositionEpsilon)) return Invariant($"it is {distance:0.###} m away from hold {entity.Hold} of its support {support.Id}, at {place}");
    if (MathF.Abs(Quaternion.Dot(entity.Rotation, support.Rotation)) < 1f - MapTolerances.RotationEpsilon)
      return Invariant($"it isn't turned like its support {support.Id}");
    var face = SupportFrame.RestingFace(map, support);
    return face == EnRestFaces.None ? null : CapProblem(map, entity, type, support, SupportFrame.UpOf(support, face));
  }

  /// <summary>Where something is that an entity holds.</summary>
  /// <param name="support">The entity that holds it.</param>
  /// <param name="hold">The hold, in the frame of the entity (one of <see cref="LilEntityType.Holds"/>).</param>
  /// <returns>Position of the held entity's pivot in the space's frame.</returns>
  public static Vector3 HoldPosition(LilEntity support, Vector3 hold) => support.Position + Vector3.Transform(hold, support.Rotation);

  /// <summary>The problem of a carried entity whose top rises above a compartment that a support below it stands in; null without one.</summary>
  private static string? CapProblem(LilMap map, LilEntity entity, LilEntityType type, LilEntity support, Vector3 up)
  {
    if (support.Support == 0) return null;
    var cap = SupportFrame.CompartmentCap(map, support, up);
    if (float.IsPositiveInfinity(cap)) return null;
    var top = float.NegativeInfinity;
    foreach (var corner in Corners(type.Box.Min, type.Box.Max))
      top = MathF.Max(top, Vector3.Dot(Vector3.Transform(corner, entity.Rotation) + entity.Position, up));
    return top <= cap + MapTolerances.PositionEpsilon ? null
      : Invariant($"its top rises {top - cap:0.###} m above a compartment a support below it stands in");
  }

  /// <summary>
  /// The surface of a support an entity stands on, tested in the support's rest frame for a face: the first surface of
  /// that face whose height is the turned box's bottom and which holds the box, all within
  /// <see cref="MapTolerances.PositionEpsilon"/>. An open surface holds it when at least <see cref="MinContactFraction"/>
  /// of the box face that points down (in plan) lies on it, so the box may overhang; a compartment holds it when the
  /// whole box lies inside in plan and under its top. Rest faces are not checked.
  /// </summary>
  /// <param name="entity">The carried entity; finite position and unit rotation.</param>
  /// <param name="type">Its entity type.</param>
  /// <param name="support">Its support; finite position and unit rotation.</param>
  /// <param name="supportType">The support's entity type.</param>
  /// <param name="face">The face the support rests on (one face).</param>
  /// <param name="atHeight">Whether some surface of that face lies at the box's bottom.</param>
  /// <returns>Index into the support type's surfaces, or −1.</returns>
  public static int Seat(LilEntity entity, LilEntityType type, LilEntity support, LilEntityType supportType, EnRestFaces face, out bool atHeight)
  {
    // Bounds of the box in the rest frame; exact against the surfaces, which are axis-aligned there.
    var toFrame = Quaternion.Inverse(SupportFrame.Frame(support, face));
    var min = new Vector3(float.PositiveInfinity);
    var max = new Vector3(float.NegativeInfinity);
    foreach (var corner in Corners(type.Box.Min, type.Box.Max))
    {
      var local = Vector3.Transform(Vector3.Transform(corner, entity.Rotation) + entity.Position - support.Position, toFrame);
      min = Vector3.Min(min, local);
      max = Vector3.Max(max, local);
    }

    const float epsilon = MapTolerances.PositionEpsilon;
    atHeight = false;
    Vector2[]? contact = null;
    for (var index = 0; index < supportType.Surfaces.Count; index++)
    {
      var surface = supportType.Surfaces[index];
      if (surface.Face != face) continue;
      var (surfaceMin, surfaceMax) = SupportFrame.SurfaceBounds(surface);
      if (MathF.Abs(min.Z - surfaceMin.Z) > epsilon) continue;
      atHeight = true;
      if (surface.IsOpenAbove)
      {
        // Open surface: overhang is allowed while enough of the face in contact lies on it.
        contact ??= LowestFace(entity, type, support.Position, toFrame);
        var fraction = ContactFraction(contact, new Vector2(surfaceMin.X, surfaceMin.Y), new Vector2(surfaceMax.X, surfaceMax.Y));
        if (IsEnoughContact(fraction)) return index;
        continue;
      }
      // Compartment: its walls allow no overhang, and the box stays under its top.
      var inPlan = min.X >= surfaceMin.X - epsilon && max.X <= surfaceMax.X + epsilon
        && min.Y >= surfaceMin.Y - epsilon && max.Y <= surfaceMax.Y + epsilon;
      if (inPlan && max.Z <= surfaceMax.Z + epsilon) return index;
    }
    return -1;
  }

  /// <summary>
  /// The least share of an item's face in contact (the box face turned down onto the surface) that must lie on an open
  /// surface. The rest may overhang; center of mass is not considered.
  /// </summary>
  public const float MinContactFraction = 0.8f;

  /// <summary>Slack on <see cref="MinContactFraction"/> for float rounding.</summary>
  private const float ContactFractionEpsilon = 1e-4f;

  /// <summary>Whether a contact fraction is enough: at least <see cref="MinContactFraction"/>, with slack for rounding.</summary>
  /// <param name="fraction">The fraction, 0..1.</param>
  /// <returns><see langword="true"/> when the item rests on enough.</returns>
  public static bool IsEnoughContact(float fraction) => fraction >= MinContactFraction - ContactFractionEpsilon;

  /// <summary>
  /// The share of a convex polygon's area that lies inside any of a list of axis-aligned rectangles that don't overlap
  /// (the clipped areas add up), at most 1. A polygon of almost no area (under <see cref="MapTolerances.PositionEpsilon"/>
  /// squared) counts as 1 when its center lies in one of them (within that epsilon), else 0.
  /// </summary>
  /// <param name="polygon">Corners of a convex polygon, in order (either winding).</param>
  /// <param name="rectangles">The rectangles, as minimum and maximum corners; may be empty.</param>
  /// <returns>A value in 0..1.</returns>
  public static float ContactFraction(IReadOnlyList<Vector2> polygon, IReadOnlyList<(Vector2 Min, Vector2 Max)> rectangles)
  {
    const float epsilon = MapTolerances.PositionEpsilon;
    var area = MathF.Abs(SignedArea(polygon));
    if (area < epsilon * epsilon)
    {
      foreach (var (min, max) in rectangles)
      {
        if (ContactFraction(polygon, min, max) > 0f) return 1f;
      }
      return 0f;
    }

    var covered = 0f;
    foreach (var (min, max) in rectangles) covered += ClippedArea(polygon, min, max);
    return MathF.Min(1f, covered / area);
  }

  /// <summary>
  /// The share of a convex polygon's area that lies inside an axis-aligned rectangle (clipped by its four edges).
  /// A polygon of almost no area (under <see cref="MapTolerances.PositionEpsilon"/> squared) counts as 1 when its
  /// center lies in the rectangle (within that epsilon), else 0.
  /// </summary>
  /// <param name="polygon">Corners of a convex polygon, in order (either winding); at least 3 for a non-zero area.</param>
  /// <param name="rectangleMin">Minimum corner of the rectangle.</param>
  /// <param name="rectangleMax">Maximum corner of the rectangle.</param>
  /// <returns>A value in 0..1.</returns>
  public static float ContactFraction(IReadOnlyList<Vector2> polygon, Vector2 rectangleMin, Vector2 rectangleMax)
  {
    const float epsilon = MapTolerances.PositionEpsilon;
    var area = MathF.Abs(SignedArea(polygon));
    if (area < epsilon * epsilon)
    {
      var center = Vector2.Zero;
      foreach (var corner in polygon) center += corner;
      if (polygon.Count > 0) center /= polygon.Count;
      var inside = center.X >= rectangleMin.X - epsilon && center.X <= rectangleMax.X + epsilon
        && center.Y >= rectangleMin.Y - epsilon && center.Y <= rectangleMax.Y + epsilon;
      return inside ? 1f : 0f;
    }

    return MathF.Min(1f, ClippedArea(polygon, rectangleMin, rectangleMax) / area);
  }

  /// <summary>The area of the part of a convex polygon inside an axis-aligned rectangle.</summary>
  private static float ClippedArea(IReadOnlyList<Vector2> polygon, Vector2 rectangleMin, Vector2 rectangleMax)
  {
    var clipped = new List<Vector2>(polygon);
    clipped = Clip(clipped, point => point.X - rectangleMin.X);
    clipped = Clip(clipped, point => rectangleMax.X - point.X);
    clipped = Clip(clipped, point => point.Y - rectangleMin.Y);
    clipped = Clip(clipped, point => rectangleMax.Y - point.Y);
    return MathF.Abs(SignedArea(clipped));
  }

  /// <summary>
  /// One step of Sutherland–Hodgman: the part of a polygon where an inside measure is at least 0 (a half-plane whose
  /// edge is an edge of the rectangle).
  /// </summary>
  private static List<Vector2> Clip(List<Vector2> polygon, Func<Vector2, float> inside)
  {
    var result = new List<Vector2>(polygon.Count + 1);
    for (var index = 0; index < polygon.Count; index++)
    {
      var current = polygon[index];
      var next = polygon[(index + 1) % polygon.Count];
      var (currentIn, nextIn) = (inside(current), inside(next));
      if (currentIn >= 0) result.Add(current);
      if ((currentIn >= 0) != (nextIn >= 0))
      {
        // The edge crosses the clip line: add the crossing point, exact on the clip axis.
        var crossing = current + (next - current) * (currentIn / (currentIn - nextIn));
        result.Add(crossing);
      }
    }
    return result;
  }

  /// <summary>Signed area of a polygon (shoelace formula); positive for counter-clockwise corners.</summary>
  private static float SignedArea(IReadOnlyList<Vector2> polygon)
  {
    var twice = 0f;
    for (var index = 0; index < polygon.Count; index++)
    {
      var (current, next) = (polygon[index], polygon[(index + 1) % polygon.Count]);
      twice += current.X * next.Y - next.X * current.Y;
    }
    return twice / 2;
  }

  /// <summary>
  /// The face of an entity's box that points most down in a support's rest frame, as its 4 corners in plan (X, Y of
  /// that frame, relative to the support's pivot), in order around the face.
  /// </summary>
  private static Vector2[] LowestFace(LilEntity entity, LilEntityType type, Vector3 supportPosition, Quaternion toFrame)
  {
    var (lowest, lowestZ) = (FaceNormals[0], float.PositiveInfinity);
    foreach (var candidate in FaceNormals)
    {
      var z = Vector3.Transform(Vector3.Transform(candidate.Normal, entity.Rotation), toFrame).Z;
      if (z < lowestZ) (lowest, lowestZ) = (candidate, z);
    }

    var (boxMin, boxMax) = type.Box;
    var normal = lowest.Normal;
    // The face's plane on its axis, then its rectangle walked around on the other two axes.
    var axis = normal.X != 0 ? 0 : normal.Y != 0 ? 1 : 2;
    var level = Component(normal, axis) < 0 ? Component(boxMin, axis) : Component(boxMax, axis);
    var (first, second) = ((axis + 1) % 3, (axis + 2) % 3);
    var walk = new[] { (false, false), (true, false), (true, true), (false, true) };
    var corners = new Vector2[4];
    for (var index = 0; index < 4; index++)
    {
      var (atFirstMax, atSecondMax) = walk[index];
      var local = new float[3];
      local[axis] = level;
      local[first] = atFirstMax ? Component(boxMax, first) : Component(boxMin, first);
      local[second] = atSecondMax ? Component(boxMax, second) : Component(boxMin, second);
      var corner = new Vector3(local[0], local[1], local[2]);
      var inFrame = Vector3.Transform(Vector3.Transform(corner, entity.Rotation) + entity.Position - supportPosition, toFrame);
      corners[index] = new Vector2(inFrame.X, inFrame.Y);
    }
    return corners;
  }

  /// <summary>
  /// The quarter turn that puts one rest face of a box down (its outward normal to −Z): Bottom none, Top a half turn
  /// about X, XMinus −90° about Y, XPlus +90° about Y, YMinus +90° about X, YPlus −90° about X.
  /// </summary>
  /// <param name="face">One face (a single flag).</param>
  /// <returns>The rotation, relative to the support.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="face"/> is not a single face.</exception>
  public static Quaternion RestRotation(EnRestFaces face) => face switch
  {
    EnRestFaces.Bottom => Quaternion.Identity,
    EnRestFaces.Top => Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI),
    EnRestFaces.XMinus => Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2),
    EnRestFaces.XPlus => Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2),
    EnRestFaces.YMinus => Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2),
    EnRestFaces.YPlus => Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2),
    _ => throw new ArgumentOutOfRangeException(nameof(face), face, "Not a single face."),
  };

  /// <summary>All six faces.</summary>
  public const EnRestFaces AllFaces = EnRestFaces.Bottom | EnRestFaces.Top | EnRestFaces.XMinus | EnRestFaces.XPlus
    | EnRestFaces.YMinus | EnRestFaces.YPlus;

  /// <summary>The outward normal of one face in the type's local frame.</summary>
  /// <param name="face">One face (a single flag).</param>
  /// <returns>A unit axis vector.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="face"/> is not a single face.</exception>
  public static Vector3 FaceNormal(EnRestFaces face)
  {
    foreach (var (candidate, normal) in FaceNormals)
    {
      if (candidate == face) return normal;
    }
    throw new ArgumentOutOfRangeException(nameof(face), face, "Not a single face.");
  }

  /// <summary>The single faces of a rest-face set, in flag order.</summary>
  /// <param name="faces">The set.</param>
  /// <returns>Each face it contains.</returns>
  public static IEnumerable<EnRestFaces> Faces(EnRestFaces faces)
  {
    foreach (var (face, _) in FaceNormals)
    {
      if ((faces & face) != 0) yield return face;
    }
  }

  /// <summary>Bounds of a type's box turned by a rotation about its pivot (no move).</summary>
  /// <param name="type">The entity type.</param>
  /// <param name="rotation">The rotation.</param>
  /// <returns>Minimum and maximum corner, meters, relative to the pivot.</returns>
  public static (Vector3 Min, Vector3 Max) TurnedBounds(LilEntityType type, Quaternion rotation) => TurnedBounds(type.Box.Min, type.Box.Max, rotation);

  /// <summary>Bounds of a local box turned by a rotation about its pivot (no move).</summary>
  /// <param name="boxMin">Minimum corner of the box, meters, relative to the pivot.</param>
  /// <param name="boxMax">Maximum corner of the box, meters, relative to the pivot.</param>
  /// <param name="rotation">The rotation.</param>
  /// <returns>Minimum and maximum corner, meters, relative to the pivot.</returns>
  public static (Vector3 Min, Vector3 Max) TurnedBounds(Vector3 boxMin, Vector3 boxMax, Quaternion rotation)
  {
    var min = new Vector3(float.PositiveInfinity);
    var max = new Vector3(float.NegativeInfinity);
    foreach (var corner in Corners(boxMin, boxMax))
    {
      var turned = Vector3.Transform(corner, rotation);
      min = Vector3.Min(min, turned);
      max = Vector3.Max(max, turned);
    }
    return (min, max);
  }

  /// <summary>Whether one of the rest faces, turned by the entity's rotation into the support's rest frame, faces down.</summary>
  private static bool HasRestFaceDown(EnRestFaces restFaces, Quaternion rotation, Quaternion toSupport)
  {
    foreach (var (face, normal) in FaceNormals)
    {
      if ((restFaces & face) == 0) continue;
      var turned = Vector3.Transform(Vector3.Transform(normal, rotation), toSupport);
      if (turned.Z <= -1f + MapTolerances.RotationEpsilon) return true;
    }
    return false;
  }

  /// <summary>Each rest face with its outward normal in the type's local frame.</summary>
  private static readonly (EnRestFaces Face, Vector3 Normal)[] FaceNormals =
  [
    (EnRestFaces.Bottom, -Vector3.UnitZ), (EnRestFaces.Top, Vector3.UnitZ),
    (EnRestFaces.XMinus, -Vector3.UnitX), (EnRestFaces.XPlus, Vector3.UnitX),
    (EnRestFaces.YMinus, -Vector3.UnitY), (EnRestFaces.YPlus, Vector3.UnitY),
  ];

  /// <summary>The 8 corners of a box.</summary>
  private static IEnumerable<Vector3> Corners(Vector3 min, Vector3 max)
  {
    for (var corner = 0; corner < 8; corner++)
      yield return new Vector3((corner & 1) == 0 ? min.X : max.X, (corner & 2) == 0 ? min.Y : max.Y, (corner & 4) == 0 ? min.Z : max.Z);
  }

  #endregion

  #region Overlap

  /// <summary>
  /// Whether two entities collide: some map collision box of one (<see cref="MapRules.MapCollisionsOf"/>) overlaps some of the
  /// other, and not both are clear. An exact separating-axis test of each two oriented boxes
  /// (their face normals and the cross products of their edges). Boxes overlapping by at most
  /// <see cref="MapTolerances.PositionEpsilon"/> on some axis are apart, so touching is allowed.
  /// </summary>
  /// <param name="first">One entity; finite position and unit rotation.</param>
  /// <param name="firstType">Its entity type.</param>
  /// <param name="second">The other entity, in the same space.</param>
  /// <param name="secondType">Its entity type.</param>
  /// <returns><see langword="true"/> when they collide.</returns>
  public static bool BoxesOverlap(LilEntity first, LilEntityType firstType, LilEntity second, LilEntityType secondType)
  {
    var others = MapRules.MapCollisionsOf(secondType);
    foreach (var collision in MapRules.MapCollisionsOf(firstType))
    {
      var box = OrientedBox.Of(first, collision.Min, collision.Max);
      foreach (var other in others)
        if (!(collision.Clear && other.Clear) && BoxesOverlap(box, OrientedBox.Of(second, other.Min, other.Max))) return true;
    }
    return false;
  }

  /// <summary>
  /// Whether two oriented boxes overlap: the exact separating-axis test of <see cref="BoxesOverlap(LilEntity, LilEntityType, LilEntity, LilEntityType)"/>.
  /// </summary>
  /// <param name="a">One box.</param>
  /// <param name="b">The other.</param>
  /// <returns><see langword="true"/> when they overlap by more than <see cref="MapTolerances.PositionEpsilon"/> on every axis tested.</returns>
  public static bool BoxesOverlap(OrientedBox a, OrientedBox b)
  {
    var offset = b.Center - a.Center;
    for (var i = 0; i < 3; i++)
    {
      if (IsSeparating(a.Axes[i], a, b, offset) || IsSeparating(b.Axes[i], a, b, offset)) return false;
    }
    for (var i = 0; i < 3; i++)
    {
      for (var j = 0; j < 3; j++)
      {
        var axis = Vector3.Cross(a.Axes[i], b.Axes[j]);
        var lengthSquared = axis.LengthSquared();
        if (lengthSquared < ParallelAxisLengthSquared) continue; // parallel edges: the face axes decide
        if (IsSeparating(axis / MathF.Sqrt(lengthSquared), a, b, offset)) return false;
      }
    }
    return true;
  }

  /// <summary>Squared length under which a cross product of two unit edge directions counts as zero.</summary>
  private const float ParallelAxisLengthSquared = 1e-6f;

  /// <summary>Whether the boxes' projections on a unit axis overlap by at most the position epsilon.</summary>
  private static bool IsSeparating(Vector3 axis, OrientedBox a, OrientedBox b, Vector3 offset)
  {
    var overlap = a.Radius(axis) + b.Radius(axis) - MathF.Abs(Vector3.Dot(offset, axis));
    return overlap <= MapTolerances.PositionEpsilon;
  }

  #endregion
}
