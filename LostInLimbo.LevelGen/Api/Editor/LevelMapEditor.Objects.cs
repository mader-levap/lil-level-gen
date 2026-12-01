using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Serialization;

namespace LostInLimbo.LevelGen.Api.Editor;

/// <summary>Passages and entities: creation with rules, and removal.</summary>
public sealed partial class LevelMapEditor
{
  #region Add passages

  /// <summary>
  /// Create a passage between two areas. It starts <see cref="EnPassageState.Planned"/> with empty element
  /// lists; openings, features and portals join it when created with its id.
  /// </summary>
  /// <param name="spec">The passage's caller-set fields.</param>
  /// <returns>The new passage's id.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// An area is unknown or removed, or both are the same; the kind or direction is undefined, or the
  /// direction is not allowed for the kind; <c>Region</c> is invalid or outside the coordinate limits;
  /// <c>GraphEdgeId</c> is <see cref="Guid.Empty"/>.
  /// </exception>
  public int AddPassage(LilPassageSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    GetLiveArea(spec.AreaA, nameof(spec));
    GetLiveArea(spec.AreaB, nameof(spec));
    if (spec.AreaA == spec.AreaB)
      throw new ArgumentException($"A passage needs two different areas; both are {spec.AreaA}.", nameof(spec));
    if (!EnumBytes<EnPassageKind>.IsDefined((byte)spec.Kind))
      throw new ArgumentException($"Passage kind {spec.Kind} is not defined.", nameof(spec));
    if (!EnumBytes<EnPassageDirection>.IsDefined((byte)spec.Direction))
      throw new ArgumentException($"Passage direction {spec.Direction} is not defined.", nameof(spec));
    if (!spec.Kind.AllowsDirection(spec.Direction))
      throw new ArgumentException($"A {spec.Kind} passage can't be {spec.Direction}.", nameof(spec));
    if (spec.Region is { IsWithinLimits: false } region)
      throw new ArgumentException($"Region {region} is invalid or outside the coordinate limits.", nameof(spec));
    if (spec.GraphEdgeId == Guid.Empty)
      throw new ArgumentException("GraphEdgeId must not be empty; use null for a purely architectural passage.", nameof(spec));

    var passage = new LilPassage
    {
      Id = Map.Passages.Count + 1,
      AreaA = spec.AreaA,
      AreaB = spec.AreaB,
      Region = spec.Region,
      Kind = spec.Kind,
      Direction = spec.Direction,
      Required = spec.Required,
      Secret = spec.Secret,
      GraphEdgeId = spec.GraphEdgeId,
      State = EnPassageState.Planned,
    };
    Map.Passages.Add(passage);
    return passage.Id;
  }

  /// <summary>The live passage a new element links to, or <see langword="null"/> for id 0.</summary>
  /// <exception cref="ArgumentException">No such passage, or it is removed.</exception>
  private LilPassage? GetLinkedPassage(int id, string paramName)
  {
    if (id == 0) return null;
    if (id < 0 || id > Map.Passages.Count) throw new ArgumentException($"Passage {id} does not exist.", paramName);
    var passage = Map.Passages[id - 1];
    if (passage.Removed) throw new ArgumentException($"Passage {id} is removed.", paramName);
    return passage;
  }

  #endregion

  #region Del passages

  /// <summary>
  /// Remove a passage: clears <c>PassageId</c> on its live openings. Features and portals hold no
  /// reference back; the tombstone keeps its element lists as history.
  /// </summary>
  /// <param name="id">Id of a live passage.</param>
  /// <exception cref="ArgumentException">No such passage, or it is removed.</exception>
  public void RemovePassage(int id)
  {
    var passage = GetLive(Map.Passages, id, "Passage", nameof(id));
    foreach (var openingId in passage.OpeningIds)
    {
      var opening = Map.Openings[openingId - 1];
      if (!opening.Removed && opening.PassageId == id) opening.PassageId = 0;
    }
    passage.Removed = true;
  }

  #endregion

  #region Add entities

  /// <summary>
  /// Place an entity. Its area is the owner of its anchor cell, looked up on demand, so it follows later
  /// ownership changes (no stored area id).
  /// </summary>
  /// <remarks>
  /// <para>
  /// <c>Position</c> lies in the closed anchor box <c>[x, x+1] × [y, y+1] × [z, z+1]</c> within
  /// <see cref="MapTolerances.PositionEpsilon"/>; a mounted entity's <c>Position</c> (its attachment point)
  /// also lies on the mounted face's plane within that tolerance: <c>Floor</c> at <c>z</c>, <c>Ceiling</c>
  /// at <c>z + 1</c>, <c>XMinus</c> at <c>x</c>, <c>XPlus</c> at <c>x + 1</c>, likewise for Y.
  /// </para>
  /// <para>
  /// A mount needs support: <c>Floor</c> a boundary type with <see cref="EnBoundaryFlags.BlocksMovement"/>
  /// on that face or a solid cell below; wall faces and <c>Ceiling</c> a boundary type with
  /// <see cref="EnBoundaryFlags.Mountable"/> or a solid cell behind the face. Openings are not considered.
  /// </para>
  /// <para>
  /// Later cell writes under the anchor (a solid fill, <c>SetOwner(…, 0)</c>) are not refused; the
  /// validator reports them.
  /// </para>
  /// </remarks>
  /// <param name="spec">The entity's caller-set fields.</param>
  /// <returns>The new entity's id.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The space is unknown or removed; the kind or mount is undefined; the key is empty; <c>PoiId</c> is
  /// set on a kind other than <see cref="EnEntityKind.Poi"/>, missing on a POI or <see cref="Guid.Empty"/>;
  /// the anchor or position is outside the coordinate limits; the position is not finite, outside the
  /// anchor box or off the mounted face's plane; the rotation is not a finite unit quaternion.
  /// </exception>
  /// <exception cref="InvalidOperationException">
  /// The anchor cell is solid or not owned; the mount has no support; another live entity already
  /// realizes the POI.
  /// </exception>
  public int AddEntity(LilEntitySpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    var space = GetLiveSpace(spec.SpaceId, nameof(spec));
    CheckEntityInput(spec);
    CheckEntityState(space, spec);

    var entity = new LilEntity
    {
      Id = Map.Entities.Count + 1,
      Kind = spec.Kind,
      Key = Intern(spec.Key),
      SpaceId = spec.SpaceId,
      Position = spec.Position,
      Rotation = spec.Rotation,
      Anchor = spec.Anchor,
      Mount = spec.Mount,
      PoiId = spec.PoiId,
    };
    Map.Entities.Add(entity);
    if (entity.PoiId is { } poiId) _poiIds.Add(poiId);
    return entity.Id;
  }

  /// <summary>Checks of an entity spec that need nothing from the map.</summary>
  private static void CheckEntityInput(LilEntitySpec spec)
  {
    const string param = nameof(spec);
    if (!EnumBytes<EnEntityKind>.IsDefined((byte)spec.Kind)) throw new ArgumentException($"Entity kind {spec.Kind} is not defined.", param);
    if (!EnumBytes<EnMount>.IsDefined((byte)spec.Mount)) throw new ArgumentException($"Mount {spec.Mount} is not defined.", param);
    if (string.IsNullOrEmpty(spec.Key)) throw new ArgumentException("The entity key must not be null or empty.", param);
    if ((spec.Kind == EnEntityKind.Poi) != spec.PoiId.HasValue)
      throw new ArgumentException("PoiId must be set exactly when the kind is Poi.", param);
    if (spec.PoiId == Guid.Empty) throw new ArgumentException("PoiId must not be empty.", param);
    if (!CoordinateLimits.IsCellInLimits(spec.Anchor))
      throw new ArgumentException($"Anchor {spec.Anchor} is outside the coordinate limits.", param);
    if (!CoordinateLimits.IsPositionInLimits(spec.Position))
      throw new ArgumentException($"Position {spec.Position} is not finite or outside the coordinate limits.", param);
    if (!IsUnitRotation(spec.Rotation))
      throw new ArgumentException($"Rotation {spec.Rotation} is not a finite unit quaternion.", param);
    if (!MapRules.IsInAnchorBox(spec.Position, spec.Anchor))
      throw new ArgumentException($"Position {spec.Position} lies outside anchor cell {spec.Anchor}.", param);
    if (spec.Mount != EnMount.None && !MapRules.IsOnMountPlane(spec.Position, spec.Anchor, spec.Mount))
      throw new ArgumentException($"Position {spec.Position} is off the plane of mount {spec.Mount} of cell {spec.Anchor}.", param);
  }

  /// <summary>Checks of an entity spec against the map's current state.</summary>
  private void CheckEntityState(LilSpace space, LilEntitySpec spec)
  {
    if (space.GetCell(spec.Anchor).Fill == EnCellFill.Solid)
      throw new InvalidOperationException($"Anchor cell {spec.Anchor} is solid; anchor the entity in the cell in front of the solid.");
    if (space.GetOwner(spec.Anchor) == 0)
      throw new InvalidOperationException($"Anchor cell {spec.Anchor} is not owned by any area.");
    if (spec.Mount != EnMount.None && !MapRules.HasSupport(Map, space, spec.Anchor, spec.Mount))
      throw new InvalidOperationException($"Mount {spec.Mount} of cell {spec.Anchor} has no support.");
    if (spec.PoiId is { } poiId && _poiIds.Contains(poiId))
      throw new InvalidOperationException($"POI {poiId} is already realized by another live entity.");
  }

  /// <summary>Whether a quaternion is finite and of unit length within <see cref="MapTolerances.RotationEpsilon"/>.</summary>
  private static bool IsUnitRotation(Quaternion rotation)
  {
    var length = rotation.Length();
    return !float.IsNaN(length) && !float.IsInfinity(length) && Math.Abs(length - 1f) <= MapTolerances.RotationEpsilon;
  }

  #endregion

  #region Del entities

  /// <summary>
  /// Remove an entity: deletes the pieces sourced from it and frees its POI for another entity. Nothing
  /// else refers to entities.
  /// </summary>
  /// <param name="id">Id of a live entity.</param>
  /// <exception cref="ArgumentException">No such entity, or it is removed.</exception>
  public void RemoveEntity(int id)
  {
    var entity = GetLive(Map.Entities, id, "Entity", nameof(id));
    if (entity.PoiId is { } poiId) _poiIds.Remove(poiId);
    DeletePieces(EnPieceSource.Entity, id);
    entity.Removed = true;
  }

  #endregion
}
