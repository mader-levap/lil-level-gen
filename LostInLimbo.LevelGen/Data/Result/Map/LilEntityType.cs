using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// One kind of entity: its semantic key, its box and the slots it claims. Entities refer to it by index
/// (<see cref="LilEntity.Type"/>), so every instance of a key has the same box and collision. Semantic,
/// not a mesh name; theme data maps <see cref="Key"/> to assets, and every asset for a key must fit its box.
/// </summary>
/// <remarks>
/// <para>
/// Entry 0 of <see cref="LilMap.EntityTypes"/> is the fixed "none" entry (key 0, zero box,
/// <see cref="EnOccupancy.None"/>, no surfaces, rest faces <see cref="EnRestFaces.None"/>); no entity uses it.
/// Every other entry has a non-zero key, unique in the table.
/// </para>
/// <para>
/// The box is in the entity's local frame (Z up, +Y forward), in meters, relative to the pivot, which is the
/// entity's attachment point (<see cref="LilEntity.Position"/>). Usual pivots: bottom-center for floor items,
/// back-center for wall items (the box grows toward +Y), top-center for ceiling items.
/// <see cref="BoxMin"/> ≤ <see cref="BoxMax"/> on every axis; a <see cref="EnOccupancy.Body"/> box has a
/// positive extent on every axis.
/// </para>
/// </remarks>
public sealed record LilEntityType
{
  /// <summary>Index in <see cref="LilMap.EntityTypes"/>.</summary>
  public ushort Id { get; set; }

  /// <summary>Semantic key (index into <see cref="LilMap.Strings"/>), e.g. "ent.lamp.standing"; the entry's identity.</summary>
  public int Key { get; set; }

  /// <summary>Minimum corner of the local box, meters, relative to the pivot.</summary>
  public Vector3 BoxMin { get; set; }

  /// <summary>Maximum corner of the local box, meters, relative to the pivot.</summary>
  public Vector3 BoxMax { get; set; }

  /// <summary>
  /// Minimum corner of the inner box, meters, in the same frame as <see cref="BoxMin"/>: how far the drawn box may clip
  /// into walls and slabs when shifting it off them isn't enough. Lies within the box; equal to <see cref="BoxMin"/>
  /// when the type may not clip (the default). Entry 0 has zero.
  /// </summary>
  public Vector3 InnerMin { get; set; }

  /// <summary>Maximum corner of the inner box, meters (see <see cref="InnerMin"/>); equal to <see cref="BoxMax"/> when the type may not clip.</summary>
  public Vector3 InnerMax { get; set; }

  /// <summary>
  /// Minimum corner of the map collision box, meters, in the same frame as <see cref="BoxMin"/>: the space other entities and
  /// features leave free. Holds the box; equal to <see cref="BoxMin"/> when the type needs no more than itself (the default).
  /// Entry 0 has zero. Only for editing and checking the map: a game must not use it as the collision of the model.
  /// </summary>
  public Vector3 MapCollisionMin { get; set; }

  /// <summary>Maximum corner of the map collision box, meters (see <see cref="MapCollisionMin"/>).</summary>
  public Vector3 MapCollisionMax { get; set; }

  /// <summary>Slots the entity claims.</summary>
  public EnOccupancy Occupancy { get; set; }

  /// <summary>
  /// Places where other entities may stand (see <see cref="LilEntitySurface"/>); empty when nothing stands on the
  /// type. Each lies within the box; only <see cref="EnOccupancy.Body"/> types have surfaces. Part of the identity.
  /// </summary>
  public List<LilEntitySurface> Surfaces { get; set; } = new();

  /// <summary>
  /// Faces the type may rest on when carried (<see cref="LilEntity.Support"/>); <see cref="EnRestFaces.None"/> =
  /// never carried (the default here; <see cref="Edit.Map.LilEntityTypeSpec"/> defaults to
  /// <see cref="EnRestFaces.Bottom"/>). An entity on the grid ignores them. Part of the identity.
  /// </summary>
  public EnRestFaces RestFaces { get; set; }

  /// <summary>Value equality, comparing <see cref="Surfaces"/> element by element (a table entry is a value).</summary>
  /// <param name="other">The other entry.</param>
  /// <returns>Whether every field is equal.</returns>
  public bool Equals(LilEntityType? other) =>
    other is not null && Id == other.Id && Key == other.Key && BoxMin == other.BoxMin && BoxMax == other.BoxMax
    && InnerMin == other.InnerMin && InnerMax == other.InnerMax
    && MapCollisionMin == other.MapCollisionMin && MapCollisionMax == other.MapCollisionMax && Occupancy == other.Occupancy && RestFaces == other.RestFaces
    && (ReferenceEquals(Surfaces, other.Surfaces) || (Surfaces is not null && other.Surfaces is not null && Surfaces.SequenceEqual(other.Surfaces)));

  /// <inheritdoc/>
  public override int GetHashCode() =>
    HashCode.Combine(Id, Key, BoxMin, BoxMax, InnerMin, InnerMax, Occupancy,
      HashCode.Combine(MapCollisionMin, MapCollisionMax, RestFaces, Surfaces?.Count ?? -1));
}
