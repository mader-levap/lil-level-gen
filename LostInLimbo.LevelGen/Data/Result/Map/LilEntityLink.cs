using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// A link between two different live entities; its <see cref="Kind"/> says what it means. The ends are stored in
/// order (<see cref="EntityA"/>, <see cref="EntityB"/>) so directed kinds can come later; a symmetric kind such as
/// <see cref="EnEntityLinkKind.Bound"/> ignores the order. When an entity is removed, every link touching it is removed too.
/// </summary>
public sealed record LilEntityLink : IMapObject
{
  /// <inheritdoc/>
  public int Id { get; set; }

  /// <inheritdoc/>
  public bool Removed { get; set; }

  /// <summary>Kind of link; never <see cref="EnEntityLinkKind.None"/>.</summary>
  public EnEntityLinkKind Kind { get; set; }

  /// <summary>Id of the first entity (by convention the owner, e.g. the wardrobe).</summary>
  public int EntityA { get; set; }

  /// <summary>Id of the second entity (e.g. the wardrobe's clearance); never <see cref="EntityA"/>.</summary>
  public int EntityB { get; set; }
}
