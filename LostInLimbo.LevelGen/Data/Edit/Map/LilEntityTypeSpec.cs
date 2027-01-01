using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Edit.Map;

/// <summary>
/// Input of <see cref="Api.Editor.LevelMapEditor.AddEntityType"/>: the caller-set fields of a
/// <see cref="LilEntityType"/>. The editor interns <see cref="Key"/> and assigns the table index.
/// </summary>
/// <remarks>
/// <see cref="Key"/> is the entry's identity: adding the same key again with identical fields returns
/// the existing index, with different fields it is rejected.
/// </remarks>
public sealed record LilEntityTypeSpec
{
  /// <summary>Semantic key, e.g. "ent.lamp.standing"; non-empty.</summary>
  public string Key { get; init; } = "";

  /// <summary>
  /// The local box, meters, relative to the pivot; not null. Its corners are finite and within the coordinate limits, and its max is
  /// at least its min on every axis (greater on every axis for <see cref="EnOccupancy.Body"/>). It is no larger than 262,144 m³, where a
  /// side below 1 m counts as 1 m.
  /// </summary>
  public LilLocalBox Box { get; init; } = LilLocalBox.Zero;

  /// <summary>
  /// The inner box (how far the drawn box may clip into walls and slabs), meters, relative to the pivot; corners finite, min at most
  /// max on every axis, within <see cref="Box"/>. Null means the box itself: the type doesn't clip.
  /// </summary>
  public LilLocalBox? InnerBox { get; init; }

  /// <summary>
  /// The space other things leave free, meters, relative to the pivot; not null. Empty means <see cref="Box"/>. Otherwise
  /// only these boxes count: corners finite, min below max on every axis, reaching at most 1 m past the box on each side. Only for placing things in the map, not the
  /// collision of the model.
  /// </summary>
  public IReadOnlyList<LilMapCollision> MapCollisions { get; init; } = [];

  /// <summary>Slots the entity claims; only defined flags.</summary>
  public EnOccupancy Occupancy { get; init; }

  /// <summary>
  /// Places where other entities may stand; not null. Each must have finite corners within the coordinate limits,
  /// min at most max on every axis, a non-empty standing area in X and Y, lie within the box, and the type must have
  /// <see cref="EnOccupancy.Body"/>.
  /// </summary>
  public IReadOnlyList<LilEntitySurface> Surfaces { get; init; } = [];

  /// <summary>
  /// Places at which the type holds another entity, as where the pivot of that one is, meters, relative to the own pivot; not null. Each must be finite and lie
  /// within the box.
  /// </summary>
  public IReadOnlyList<Vector3> Holds { get; init; } = [];

  /// <summary>Faces the type may rest on when it stands on another; only defined flags. Defaults to <see cref="EnRestFaces.Bottom"/> (upright).</summary>
  public EnRestFaces RestFaces { get; init; } = EnRestFaces.Bottom;
}
