using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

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
/// Its min is at most its max on every axis; a <see cref="EnOccupancy.Body"/> box has a positive extent on every axis.
/// </para>
/// </remarks>
public sealed record LilEntityType
{
  /// <summary>Index in <see cref="LilMap.EntityTypes"/>.</summary>
  public ushort Id { get; set; }

  /// <summary>Semantic key (index into <see cref="LilMap.Strings"/>), e.g. "ent.lamp.standing"; the entry's identity.</summary>
  public int Key { get; set; }

  /// <summary>The local box, meters, relative to the pivot. Entry 0 has <see cref="LilLocalBox.Zero"/>.</summary>
  public LilLocalBox Box { get; set; } = LilLocalBox.Zero;

  /// <summary>
  /// The inner box, in the same frame as <see cref="Box"/>: how far the drawn box may clip into walls and slabs when shifting it
  /// off them isn't enough. Lies within the box; equal to it when the type may not clip (the default). Entry 0 has zero.
  /// </summary>
  public LilLocalBox InnerBox { get; set; } = LilLocalBox.Zero;

  /// <summary>
  /// The space other entities and features leave free, in the same frame as <see cref="Box"/>; empty when that is the box itself
  /// (the default, and entry 0). Otherwise only these boxes count, so the list names the body too if that is to collide. Only for
  /// editing and checking the map: a game must not use it as the collision of the model. Part of the identity.
  /// </summary>
  public List<LilMapCollision> MapCollisions { get; set; } = new();

  /// <summary>Slots the entity claims.</summary>
  public EnOccupancy Occupancy { get; set; }

  /// <summary>
  /// Places where other entities may stand (see <see cref="LilEntitySurface"/>); empty when nothing stands on the
  /// type. Each lies within the box; only <see cref="EnOccupancy.Body"/> types have surfaces. Part of the identity.
  /// </summary>
  public List<LilEntitySurface> Surfaces { get; set; } = new();

  /// <summary>
  /// Places at which the type holds another entity (<see cref="LilEntity.Hold"/>): where the pivot of the held one is, in the same frame as <see cref="Box"/>
  /// and within it. One entity for each. Any type may have them, also one without <see cref="EnOccupancy.Body"/>. Part of the identity.
  /// </summary>
  public List<Vector3> Holds { get; set; } = new();

  /// <summary>
  /// Faces the type may rest on when it stands on another (<see cref="LilEntity.Support"/>); <see cref="EnRestFaces.None"/> =
  /// it never does, but it may be held (the default here; <see cref="Edit.Map.LilEntityTypeSpec"/> defaults to
  /// <see cref="EnRestFaces.Bottom"/>). An entity on the grid ignores them. Part of the identity.
  /// </summary>
  public EnRestFaces RestFaces { get; set; }

  /// <summary>Value equality, comparing <see cref="MapCollisions"/>, <see cref="Surfaces"/> and <see cref="Holds"/> element by element (a table entry is a value).</summary>
  /// <param name="other">The other entry.</param>
  /// <returns>Whether every field is equal.</returns>
  public bool Equals(LilEntityType? other) =>
    other is not null && Id == other.Id && Key == other.Key && Box == other.Box && InnerBox == other.InnerBox
    && Occupancy == other.Occupancy && RestFaces == other.RestFaces && AreEqual(MapCollisions, other.MapCollisions) && AreEqual(Surfaces, other.Surfaces)
    && AreEqual(Holds, other.Holds);

  /// <summary>Whether two lists have equal elements; a missing list equals only another missing one.</summary>
  private static bool AreEqual<T>(List<T>? first, List<T>? second) =>
    ReferenceEquals(first, second) || (first is not null && second is not null && first.SequenceEqual(second));

  /// <inheritdoc/>
  public override int GetHashCode() =>
    HashCode.Combine(Id, Key, Box, InnerBox, Occupancy, RestFaces, MapCollisions?.Count ?? -1, HashCode.Combine(Surfaces?.Count ?? -1, Holds?.Count ?? -1));
}
