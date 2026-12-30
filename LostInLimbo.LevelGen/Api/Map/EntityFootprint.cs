using System;
using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Api.Map;

/// <summary>
/// Entity collision geometry: the world box of an entity, the cells it covers (its footprint) and the
/// collision slots it claims. Pure and deterministic; reads only the entities and types passed in, never map
/// contents, so the same claims can be recomputed at any time.
/// </summary>
/// <remarks>
/// <para>
/// Coordinates are in the entity's space, meters; cell <c>(x, y, z)</c> spans <c>[x, x + 1) × [y, y + 1) × [z, z + 1)</c>.
/// </para>
/// <para>
/// <b>Footprint.</b> Per axis, the world interval shrinks by <see cref="MapTolerances.PositionEpsilon"/> on
/// each side, so a box touching a grid plane does not leak into the next cell. An interval narrower than
/// twice the epsilon (a flat item, a point marker) collapses to its midpoint; when that lies on a grid
/// plane (within the epsilon), it covers the entity's anchor cell if the anchor is one of the two neighbors,
/// otherwise the cell holding the midpoint.
/// </para>
/// <para>
/// <b>Slots.</b> <see cref="EnOccupancy.Body"/> claims the volume of every footprint cell, plus the surface
/// of each outer face of the footprint that the world box comes within
/// <see cref="MapTolerances.WallContactDistance"/> of (with <see cref="MapTolerances.PositionEpsilon"/> as slack), except
/// faces in the mount's direction.
/// <see cref="EnOccupancy.Surface"/> claims the mounted face's surface in every footprint cell on the
/// mount's side; without a mount it claims nothing (the editor and the validator reject that). Faces
/// between two footprint cells are never claimed.
/// </para>
/// <para>
/// <b>Carried entities</b> (<see cref="LilEntity.Support"/> not 0) claim no slot in a footprint cell of their root,
/// the entity on the grid at the bottom of their chain of supports: what stands on a shelf doesn't claim the cells
/// the shelf holds; the entities on the same root are tested against each other exactly instead.
/// </para>
/// <para>
/// <b>Size.</b> An entity covers at most 262,144 cells (<c>MapRules.MaxFootprintCells</c>); a larger one is refused, so that a broken
/// map can't use up the memory.
/// </para>
/// <para>
/// Slots decide conflicts only between a reservation (<see cref="EnEntityKind.Reserve"/>) and anything else. Other
/// entities share slots freely: the slots only find which entities to test against each other by their drawn boxes.
/// </para>
/// </remarks>
public static class EntityFootprint
{
  #region Public API

  /// <summary>
  /// Get the world axis-aligned box of an entity: its type's local box, rotated by
  /// <see cref="LilEntity.Rotation"/> and moved to <see cref="LilEntity.Position"/>. A rotation off the
  /// quarter turns gives a box somewhat larger than the item.
  /// </summary>
  /// <param name="entity">The entity.</param>
  /// <param name="type">Its entity type.</param>
  /// <returns>Minimum and maximum corner, meters.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="entity"/> or <paramref name="type"/> is null.</exception>
  /// <exception cref="ArgumentException">
  /// The position is not finite, the rotation is not a unit quaternion, the type's box or occupancy is invalid, or it covers too many cells.
  /// </exception>
  public static (Vector3 Min, Vector3 Max) WorldBox(LilEntity entity, LilEntityType type)
  {
    CheckInput(entity, type);
    return ComputeWorldBox(entity, type);
  }

  /// <summary>
  /// Get the footprint of an entity: the box of cells its world box covers (see the remarks of
  /// <see cref="EntityFootprint"/>). Always at least one cell; <see cref="LilBox.Cells"/> lists it in (Z, Y, X) order.
  /// </summary>
  /// <param name="entity">The entity.</param>
  /// <param name="type">Its entity type.</param>
  /// <returns>The footprint; may lie partly outside the coordinate limits for an entity near them.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="entity"/> or <paramref name="type"/> is null.</exception>
  /// <exception cref="ArgumentException">
  /// The position is not finite, the rotation is not a unit quaternion, the type's box or occupancy is invalid, or it covers too many cells.
  /// </exception>
  public static LilBox Cells(LilEntity entity, LilEntityType type)
  {
    CheckInput(entity, type);
    return ComputeCells(entity, ComputeWorldBox(entity, type));
  }

  /// <summary>
  /// Get the collision slots an entity on the grid claims (see the remarks of <see cref="EntityFootprint"/>).
  /// </summary>
  /// <param name="entity">The entity; not carried (<see cref="LilEntity.Support"/> is 0).</param>
  /// <param name="type">Its entity type.</param>
  /// <returns>
  /// Distinct slots in the entity's space, cells in (Z, Y, X) order, then by slot value (volume first,
  /// then faces in <see cref="EnMount"/> order); empty when the type claims nothing.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="entity"/> or <paramref name="type"/> is null.</exception>
  /// <exception cref="ArgumentException">
  /// The entity is carried (its slots depend on its root: use <see cref="Slots(LilEntity, LilEntityType, LilEntity, LilEntityType)"/>);
  /// the position is not finite, the rotation is not a unit quaternion, the type's box or occupancy is invalid, or it covers too many cells.
  /// </exception>
  public static IReadOnlyList<LilSlotRef> Slots(LilEntity entity, LilEntityType type)
  {
    CheckInput(entity, type);
    if (entity.Support != 0)
      throw new ArgumentException(
        Invariant($"Entity {entity.Id} is carried by entity {entity.Support}; its slots depend on its root, so pass the root too."), nameof(entity));
    return ComputeSlots(entity, type);
  }

  /// <summary>
  /// Get the collision slots a carried entity claims: those an entity on the grid would claim, minus every slot
  /// (volume or face) in a footprint cell of its root (see the remarks of <see cref="EntityFootprint"/>). The chain
  /// from the entity down to the root is not checked: this method reads no map.
  /// </summary>
  /// <param name="entity">The carried entity (<see cref="LilEntity.Support"/> is not 0).</param>
  /// <param name="type">Its entity type.</param>
  /// <param name="root">The entity on the grid at the bottom of its chain of supports, in the same space.</param>
  /// <param name="rootType">The root's entity type.</param>
  /// <returns>The slots, ordered as by <see cref="Slots(LilEntity, LilEntityType)"/>.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">
  /// The entity is not carried, the root is carried or lies in another space, or a position, rotation, type box or
  /// occupancy is invalid.
  /// </exception>
  public static IReadOnlyList<LilSlotRef> Slots(LilEntity entity, LilEntityType type, LilEntity root, LilEntityType rootType)
  {
    CheckInput(entity, type);
    if (root == null) throw new ArgumentNullException(nameof(root));
    if (rootType == null) throw new ArgumentNullException(nameof(rootType));
    if (FindInputProblem(root, rootType) is { } problem) throw new ArgumentException(problem.Message, nameof(root));
    if (entity.Support == 0) throw new ArgumentException(Invariant($"Entity {entity.Id} is not carried; use the overload without a root."), nameof(entity));
    if (root.Support != 0) throw new ArgumentException(Invariant($"Root entity {root.Id} is itself carried; the root stands on the grid."), nameof(root));
    if (root.SpaceId != entity.SpaceId)
      throw new ArgumentException(
        Invariant($"Root entity {root.Id} lies in space {root.SpaceId}, entity {entity.Id} in space {entity.SpaceId}."), nameof(root));

    var rootCells = ComputeCells(root, ComputeWorldBox(root, rootType));
    var slots = ComputeSlots(entity, type);
    var kept = new List<LilSlotRef>(slots.Count);
    foreach (var slot in slots)
    {
      if (!rootCells.Contains(slot.Cell)) kept.Add(slot);
    }
    return kept;
  }

  #endregion

  #region Helpers

  /// <summary>Slots of an entity with valid input, ignoring its support.</summary>
  private static IReadOnlyList<LilSlotRef> ComputeSlots(LilEntity entity, LilEntityType type)
  {
    var body = (type.Occupancy & EnOccupancy.Body) != 0;
    var surface = (type.Occupancy & EnOccupancy.Surface) != 0 && entity.Mount != EnMount.None;
    if (!body && !surface) return Array.Empty<LilSlotRef>();

    var world = ComputeWorldBox(entity, type);
    var cells = ComputeCells(entity, world);
    var claimed = ClaimedFaces(entity.Mount, body, surface, world, cells);
    var slots = new List<LilSlotRef>();
    foreach (var cell in cells.Cells())
    {
      if (body) slots.Add(new LilSlotRef(entity.SpaceId, cell, EnMount.None));
      for (var face = FirstFace; face <= LastFace; face++)
        if (claimed[(int)face] && IsInLayerToward(cell, cells, face))
          slots.Add(new LilSlotRef(entity.SpaceId, cell, face));
    }
    return slots;
  }

  /// <summary>First and last face value of <see cref="EnMount"/>.</summary>
  private const EnMount FirstFace = EnMount.Floor, LastFace = EnMount.YPlus;

  /// <summary>
  /// Whether the footprint methods accept an entity and type: finite position, unit rotation, not too many cells, valid type
  /// box and occupancy. Lets callers over a possibly broken map skip an entity instead of catching.
  /// </summary>
  /// <param name="entity">The entity.</param>
  /// <param name="type">Its entity type.</param>
  /// <returns><see langword="true"/> when <see cref="WorldBox"/>, <see cref="Cells"/> and the slot methods would not
  /// throw (for valid support arguments).</returns>
  internal static bool CanCompute(LilEntity entity, LilEntityType type) => FindInputProblem(entity, type) is null;

  /// <summary>
  /// Both <see cref="WorldBox"/> and <see cref="Cells"/>, checking the input and computing the world box once.
  /// </summary>
  /// <param name="entity">The entity.</param>
  /// <param name="type">Its entity type.</param>
  /// <returns>The world box and the footprint.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="entity"/> or <paramref name="type"/> is null.</exception>
  /// <exception cref="ArgumentException">
  /// The position is not finite, the rotation is not a unit quaternion, the type's box or occupancy is invalid, or it covers too many cells.
  /// </exception>
  internal static ((Vector3 Min, Vector3 Max) World, LilBox Cells) WorldBoxAndCells(LilEntity entity, LilEntityType type)
  {
    CheckInput(entity, type);
    var world = ComputeWorldBox(entity, type);
    return (world, ComputeCells(entity, world));
  }

  /// <summary>Validate the inputs of the public methods.</summary>
  private static void CheckInput(LilEntity entity, LilEntityType type)
  {
    if (entity == null) throw new ArgumentNullException(nameof(entity));
    if (type == null) throw new ArgumentNullException(nameof(type));
    if (FindInputProblem(entity, type) is { } problem) throw new ArgumentException(problem.Message, problem.ParamName);
  }

  /// <summary>First problem of a non-null entity and type, with the parameter it belongs to; null when none.</summary>
  private static (string Message, string ParamName)? FindInputProblem(LilEntity entity, LilEntityType type)
  {
    if (FindShapeProblem(entity, type) is { } problem) return problem;
    return CoversTooMuch(entity, type) ? (Invariant($"Entity {entity.Id} covers more than {MapRules.MaxFootprintCells} cells."), nameof(entity)) : null;
  }

  /// <summary>As <see cref="FindInputProblem"/>, but without the number of cells it covers.</summary>
  private static (string Message, string ParamName)? FindShapeProblem(LilEntity entity, LilEntityType type)
  {
    var position = entity.Position;
    if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
      return (Invariant($"Entity {entity.Id} has a non-finite position {position}."), nameof(entity));
    var rotation = entity.Rotation;
    if (!float.IsFinite(rotation.X) || !float.IsFinite(rotation.Y) || !float.IsFinite(rotation.Z) || !float.IsFinite(rotation.W))
      return (Invariant($"Entity {entity.Id} has a non-finite rotation {MapText.Format(rotation)}."), nameof(entity));
    // Any other rotation scales the box as well, in a broken map up to any size.
    if (!MapRules.IsUnitRotation(rotation))
      return (Invariant($"Entity {entity.Id} has rotation {MapText.Format(rotation)}, which is not a unit quaternion."), nameof(entity));
    if (!MapRules.IsValidOccupancy(type.Occupancy, isEntryZero: false))
      return ($"Entity type {type.Id} has invalid occupancy {type.Occupancy}.", nameof(type));
    if (!MapRules.IsValidEntityTypeBox(type.Box.Min, type.Box.Max, type.Occupancy, isEntryZero: false))
      return (Invariant($"Entity type {type.Id} has an invalid box {type.Box}."), nameof(type));
    return null;
  }

  /// <summary>
  /// Whether an entity whose input is valid otherwise covers more than <see cref="MapRules.MaxFootprintCells"/> cells, as it is turned.
  /// </summary>
  private static bool CoversTooMuch(LilEntity entity, LilEntityType type)
  {
    // However it is turned, it spans no more than its diagonal along any axis, and at most two cells more: 64 with this one.
    const float smallDiagonal = 62f;
    if (Vector3.Distance(type.Box.Min, type.Box.Max) <= smallDiagonal) return false;
    var size = ComputeCells(entity, ComputeWorldBox(entity, type)).Size;
    return (long)size.X * size.Y * size.Z > MapRules.MaxFootprintCells;
  }

  /// <summary>Whether an entity covers too many cells (see the remarks of <see cref="EntityFootprint"/>), with its other input valid.</summary>
  /// <param name="entity">The entity.</param>
  /// <param name="type">Its entity type.</param>
  /// <returns><see langword="true"/> when that is why <see cref="CanCompute"/> doesn't hold; false when something else is wrong.</returns>
  internal static bool IsTooLarge(LilEntity entity, LilEntityType type) => FindShapeProblem(entity, type) is null && CoversTooMuch(entity, type);

  /// <summary>Rotate the 8 corners of the local box, move them and take their bounds.</summary>
  private static (Vector3 Min, Vector3 Max) ComputeWorldBox(LilEntity entity, LilEntityType type)
  {
    var min = new Vector3(float.PositiveInfinity);
    var max = new Vector3(float.NegativeInfinity);
    for (var corner = 0; corner < 8; corner++)
    {
      var local = new Vector3(
        (corner & 1) == 0 ? type.Box.Min.X : type.Box.Max.X,
        (corner & 2) == 0 ? type.Box.Min.Y : type.Box.Max.Y,
        (corner & 4) == 0 ? type.Box.Min.Z : type.Box.Max.Z);
      var world = Vector3.Transform(local, entity.Rotation) + entity.Position;
      min = Vector3.Min(min, world);
      max = Vector3.Max(max, world);
    }
    return (min, max);
  }

  /// <summary>Footprint from the world box, axis by axis.</summary>
  private static LilBox ComputeCells(LilEntity entity, (Vector3 Min, Vector3 Max) world)
  {
    var (minX, maxX) = AxisCells(world.Min.X, world.Max.X, entity.Anchor.X);
    var (minY, maxY) = AxisCells(world.Min.Y, world.Max.Y, entity.Anchor.Y);
    var (minZ, maxZ) = AxisCells(world.Min.Z, world.Max.Z, entity.Anchor.Z);
    return new LilBox(new LilPoint(minX, minY, minZ), new LilPoint(maxX - minX + 1, maxY - minY + 1, maxZ - minZ + 1));
  }

  /// <summary>
  /// First and last cell (inclusive) one axis of a box covers: the interval shrunk by the epsilon, or, when
  /// that is empty, the cell of the midpoint (the anchor's cell when the midpoint lies on a grid plane next to it).
  /// </summary>
  private static (int First, int Last) AxisCells(float min, float max, int anchor)
  {
    const float epsilon = MapTolerances.PositionEpsilon;
    var low = min + epsilon;
    var high = max - epsilon;
    if (low <= high) return (FloorToInt(low), FloorToInt(high));

    var middle = (min + max) / 2;
    var below = FloorToInt(middle - epsilon);
    var above = FloorToInt(middle + epsilon);
    var cell = below == above ? below : anchor == below || anchor == above ? anchor : FloorToInt(middle);
    return (cell, cell);
  }

  /// <summary>Floor of a finite float as an int.</summary>
  private static int FloorToInt(float value) => (int)MathF.Floor(value);

  /// <summary>
  /// Which outer faces of the footprint are claimed, indexed by <see cref="EnMount"/>: the mounted face for a
  /// surface item, and for a body every face within the contact distance except in the mount's direction.
  /// </summary>
  private static bool[] ClaimedFaces(EnMount mount, bool body, bool surface, (Vector3 Min, Vector3 Max) world, LilBox cells)
  {
    var claimed = new bool[(int)LastFace + 1];
    for (var face = FirstFace; face <= LastFace; face++)
    {
      var isMount = face == mount;
      claimed[(int)face] = isMount ? surface : body && MapRules.IsInWallContact(Gap(face, world, cells));
    }
    return claimed;
  }

  /// <summary>Distance from the world box to the footprint's outer plane in a face's direction; ≤ 0 when touching.</summary>
  private static float Gap(EnMount face, (Vector3 Min, Vector3 Max) world, LilBox cells)
  {
    var (axis, positive) = DirectionOf(face);
    return positive
      ? Component(cells.Max, axis) - Component(world.Max, axis)
      : Component(world.Min, axis) - Component(cells.Min, axis);
  }

  /// <summary>Whether a footprint cell lies in the footprint's outer layer in a face's direction.</summary>
  private static bool IsInLayerToward(LilPoint cell, LilBox cells, EnMount face)
  {
    var (axis, positive) = DirectionOf(face);
    var coordinate = Component(cell, axis);
    return positive ? coordinate == Component(cells.Max, axis) - 1 : coordinate == Component(cells.Min, axis);
  }

  /// <summary>Axis and sign of the outward normal of a cell face.</summary>
  private static (EnDimension Axis, bool Positive) DirectionOf(EnMount face)
  {
    return face switch
    {
      EnMount.Floor => (EnDimension.Z, false),
      EnMount.Ceiling => (EnDimension.Z, true),
      EnMount.XMinus => (EnDimension.X, false),
      EnMount.XPlus => (EnDimension.X, true),
      EnMount.YMinus => (EnDimension.Y, false),
      EnMount.YPlus => (EnDimension.Y, true),
      _ => throw new ArgumentOutOfRangeException(nameof(face), face, "Not a cell face."),
    };
  }

  /// <summary>Component of a vector along an axis.</summary>
  private static float Component(Vector3 value, EnDimension axis) =>
    axis switch { EnDimension.X => value.X, EnDimension.Y => value.Y, _ => value.Z };

  /// <summary>Component of a point along an axis.</summary>
  private static int Component(LilPoint value, EnDimension axis) =>
    axis switch { EnDimension.X => value.X, EnDimension.Y => value.Y, _ => value.Z };

  #endregion
}
