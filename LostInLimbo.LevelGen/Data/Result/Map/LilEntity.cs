using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Anything placed freely rather than snapped to the grid: furniture, props, spawn points, markers,
/// and the physical form of graph POIs. Its area is the owner of its <see cref="Anchor"/> cell.
/// </summary>
public sealed record LilEntity : IMapObject
{
  /// <inheritdoc/>
  public int Id { get; set; }

  /// <inheritdoc/>
  public bool Removed { get; set; }

  /// <summary>Kind of entity.</summary>
  public EnEntityKind Kind { get; set; }

  /// <summary>
  /// Entity type: index into <see cref="LilMap.EntityTypes"/>, never 0. Gives the semantic key (realization
  /// picks the asset from it), the box and the slots the entity claims.
  /// </summary>
  public ushort Type { get; set; }

  /// <summary>Id of the space the entity lies in.</summary>
  public int SpaceId { get; set; }

  /// <summary>Position in the space's frame, meters; the attachment point, on the mounted face's plane when mounted.</summary>
  public Vector3 Position { get; set; }

  /// <summary>Full rotation; a unit quaternion. Defaults to <see cref="Quaternion.Identity"/>.</summary>
  public Quaternion Rotation { get; set; } = Quaternion.Identity;

  /// <summary>Cell the entity is in (never solid); its owner is the entity's area.</summary>
  public LilPoint Anchor { get; set; }

  /// <summary>Face of the anchor cell it hangs on; <see cref="EnMount.None"/> = free-standing.</summary>
  public EnMount Mount { get; set; }

  /// <summary>
  /// Id of the entity that carries this one (its support), 0 = none (on the grid). A carried entity either stands on the support, resting on one of its
  /// surfaces with one of its rest faces down, or is held by it (<see cref="Hold"/>). It has no mount, and its anchor is a footprint cell of the
  /// support; the support has a lower id. Removing the support removes it.
  /// </summary>
  public int Support { get; set; }

  /// <summary>
  /// Index of the place at which its <see cref="Support"/> holds it (<see cref="LilEntityType.Holds"/>): it is exactly there, turned like the support, and the
  /// only one there. <see langword="null"/> = it isn't held: it stands on a surface of the support, or on the grid.
  /// </summary>
  public int? Hold { get; set; }

  /// <summary>Graph POI this entity realizes; set exactly when <see cref="Kind"/> is <see cref="EnEntityKind.Poi"/>.</summary>
  public Guid? PoiId { get; set; }

  /// <summary>
  /// Look of its asset: 0 = the base look, i = its i-th variant; <see langword="null"/> (the usual case) = drawn when realized.
  /// Always <see langword="null"/> on a <see cref="EnEntityKind.Reserve"/>, which has no look.
  /// </summary>
  public int? Variant { get; set; }
}
