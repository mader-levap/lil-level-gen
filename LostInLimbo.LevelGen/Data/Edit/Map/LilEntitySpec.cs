using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Edit.Map;

/// <summary>
/// Input of <see cref="Api.Editor.LevelMapEditor.AddEntity"/>: the caller-set fields of a new
/// <see cref="LilEntity"/>. The editor sets the id.
/// </summary>
public sealed record LilEntitySpec
{
  /// <summary>Kind of entity.</summary>
  public EnEntityKind Kind { get; init; }

  /// <summary>Entity type: an index returned by <see cref="Api.Editor.LevelMapEditor.AddEntityType"/>; never 0.</summary>
  public ushort Type { get; init; }

  /// <summary>Id of the live space the entity lies in.</summary>
  public int SpaceId { get; init; }

  /// <summary>
  /// Position in the space's frame, meters: within <see cref="MapTolerances.PositionEpsilon"/> of the closed
  /// anchor box (for a carried entity, of the closed box of its own footprint), and on the mounted face's plane when
  /// <see cref="Mount"/> is set.
  /// </summary>
  public Vector3 Position { get; init; }

  /// <summary>Full rotation; a unit quaternion within <see cref="MapTolerances.RotationEpsilon"/>.</summary>
  public Quaternion Rotation { get; init; } = Quaternion.Identity;

  /// <summary>Cell the entity is in: not solid, and owned (its owner is the entity's area).</summary>
  public LilPoint Anchor { get; init; }

  /// <summary>Face of the anchor cell it hangs on, which must give support; <see cref="EnMount.None"/> = free-standing.</summary>
  public EnMount Mount { get; init; }

  /// <summary>
  /// Id of the live entity that carries this one (its support), 0 = none (on the grid). See <see cref="LilEntity.Support"/>.
  /// </summary>
  public int Support { get; init; }

  /// <summary>
  /// Index of the place at which the support holds it, at least 0; <see langword="null"/> = it stands on the support. Only with a <see cref="Support"/>. See
  /// <see cref="LilEntity.Hold"/>.
  /// </summary>
  public int? Hold { get; init; }

  /// <summary>Graph POI this entity realizes; set exactly when <see cref="Kind"/> is <see cref="EnEntityKind.Poi"/>, unique among live entities.</summary>
  public Guid? PoiId { get; init; }

  /// <summary>
  /// Look of its asset: 0 = the base look, i = its i-th variant, at least 0; <see langword="null"/> = drawn when realized.
  /// Not for a <see cref="EnEntityKind.Reserve"/>.
  /// </summary>
  public int? Variant { get; init; }
}
