using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// A link between two different live map objects (openings, features, entities, in any combination the kind allows);
/// its <see cref="Kind"/> says what it means. The ends are stored in order (<see cref="A"/>, <see cref="B"/>) so directed
/// kinds can come later; the symmetric kinds so far ignore the order. When an object is removed, every link touching it
/// is removed too.
/// </summary>
public sealed record LilObjectLink : IMapObject
{
  /// <inheritdoc/>
  public int Id { get; set; }

  /// <inheritdoc/>
  public bool Removed { get; set; }

  /// <summary>Kind of link; never <see cref="EnObjectLinkKind.None"/>.</summary>
  public EnObjectLinkKind Kind { get; set; }

  /// <summary>First end (by convention the owner, e.g. the wardrobe).</summary>
  public LilMapObjectRef A { get; set; }

  /// <summary>Second end (e.g. the wardrobe's clearance); never <see cref="A"/>.</summary>
  public LilMapObjectRef B { get; set; }
}
