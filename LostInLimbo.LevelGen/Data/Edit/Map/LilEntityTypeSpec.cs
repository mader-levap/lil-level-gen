using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;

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

  /// <summary>Minimum corner of the local box, meters, relative to the pivot; finite and within the coordinate limits.</summary>
  public Vector3 BoxMin { get; init; }

  /// <summary>
  /// Maximum corner of the local box, meters, relative to the pivot; finite, within the coordinate limits and
  /// at least <see cref="BoxMin"/> on every axis (greater on every axis for <see cref="EnOccupancy.Body"/>).
  /// </summary>
  public Vector3 BoxMax { get; init; }

  /// <summary>
  /// Minimum corner of the inner box (how far the drawn box may clip into walls and slabs), meters, relative to the
  /// pivot; finite, at most <see cref="InnerMax"/> on every axis and within the box. Null means <see cref="BoxMin"/>:
  /// the type doesn't clip.
  /// </summary>
  public Vector3? InnerMin { get; init; }

  /// <summary>Maximum corner of the inner box (see <see cref="InnerMin"/>); null means <see cref="BoxMax"/>.</summary>
  public Vector3? InnerMax { get; init; }

  /// <summary>
  /// Minimum corner of the map collision box (the space other things leave free), meters, relative to the pivot; finite, at most
  /// <see cref="BoxMin"/> and at most 1 m below it on every axis. Null means <see cref="BoxMin"/>. Only for placing things in the
  /// map, not the collision of the model.
  /// </summary>
  public Vector3? MapCollisionMin { get; init; }

  /// <summary>
  /// Maximum corner of the map collision box (see <see cref="MapCollisionMin"/>); at least <see cref="BoxMax"/>, which null means.
  /// </summary>
  public Vector3? MapCollisionMax { get; init; }

  /// <summary>Slots the entity claims; only defined flags.</summary>
  public EnOccupancy Occupancy { get; init; }

  /// <summary>
  /// Places where other entities may stand; not null. Each must have finite corners within the coordinate limits,
  /// min at most max on every axis, a non-empty standing area in X and Y, lie within the box, and the type must have
  /// <see cref="EnOccupancy.Body"/>.
  /// </summary>
  public IReadOnlyList<LilEntitySurface> Surfaces { get; init; } = [];

  /// <summary>Faces the type may rest on when carried; only defined flags. Defaults to <see cref="EnRestFaces.Bottom"/> (upright).</summary>
  public EnRestFaces RestFaces { get; init; } = EnRestFaces.Bottom;
}
