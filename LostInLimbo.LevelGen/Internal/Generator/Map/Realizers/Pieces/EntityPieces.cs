using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>
/// Pieces of entities, except reservations: the entity's type with its rotation, moved by its fit (<see cref="DrawnFit"/>) off
/// the boundary it is mounted on and the walls around it, since logical positions lie on the grid planes. A carried entity
/// (<see cref="LilEntity.Support"/>) takes its root's shift instead, so it moves with what it stands on. Deterministic.
/// </summary>
/// <remarks>
/// A slot that takes the finish of a wall gets that of the wall the entity touches (<see cref="WallContact.TouchedFace"/>), as the wall itself shows it.
/// The look is the entity's own when it names one, otherwise that of the area owning its anchor. A type the catalog lacks
/// keeps its key, in the base look, and so does a look the asset lacks.
/// </remarks>
internal sealed class EntityPieces
{
  /// <summary>What the realization knows.</summary>
  private readonly PieceContext _context;

  /// <summary>Create for a realization.</summary>
  /// <param name="context">What it knows.</param>
  public EntityPieces(PieceContext context) => _context = context;

  /// <summary>Add the piece of every live entity that touches a dirty chunk.</summary>
  public void Add()
  {
    var (map, dirty) = (_context.Map, _context.Dirty);
    foreach (var entity in map.Entities)
    {
      // A space without dirty chunks has nothing to redo; test that before computing a footprint.
      if (entity.Removed || entity.Kind == EnEntityKind.Reserve || !dirty.HasAny(entity.SpaceId)) continue;
      if (IsDirty(map, dirty, entity) == true) Add(entity);
    }
  }

  /// <summary>
  /// Whether an entity must be redone: a dirty chunk touches the cells its fit reads or, for a carried entity, those its
  /// root's fit reads.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="dirty">The dirty chunks.</param>
  /// <param name="entity">A live entity.</param>
  /// <returns>Null when the entity can't be realized.</returns>
  public static bool? IsDirty(LilMap map, DirtyChunks dirty, LilEntity entity)
  {
    if (!IsRealizable(map, entity, out var root)) return null;
    if (dirty.Touches(entity.SpaceId, DrawnFit.DependencyCells(EntityFootprint.Cells(entity, map.EntityTypes[entity.Type])))) return true;
    return root.Id != entity.Id && dirty.Touches(root.SpaceId, DrawnFit.DependencyCells(EntityFootprint.Cells(root, map.EntityTypes[root.Type])));
  }

  /// <summary>
  /// Whether an entity can be realized: its type and footprint are sound, and so are its root's (itself on the grid; for a
  /// carried entity, the entity on the grid at the bottom of its chain, which must be live).
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="entity">A live entity.</param>
  /// <param name="root">Its root.</param>
  /// <returns>True when it can.</returns>
  public static bool IsRealizable(LilMap map, LilEntity entity, out LilEntity root)
  {
    root = entity;
    if (!HasSoundFootprint(map, entity)) return false;
    if (entity.Support == 0) return true;
    if (StackingRules.RootOf(map, entity) is not { } found || found.SpaceId != entity.SpaceId || !HasSoundFootprint(map, found)) return false;
    root = found;
    return true;
  }

  /// <summary>Whether an entity's type index is valid and its footprint can be computed.</summary>
  private static bool HasSoundFootprint(LilMap map, LilEntity entity) =>
    entity.Type >= 1 && entity.Type < map.EntityTypes.Count && EntityFootprint.CanCompute(entity, map.EntityTypes[entity.Type]);

  /// <summary>Add an entity's piece.</summary>
  private void Add(LilEntity entity)
  {
    var map = _context.Map;
    IsRealizable(map, entity, out var root);
    var shift = DrawnFit.Of(map, root).Shift;
    var asset = _context.Assets.Of(map.EntityTypes[entity.Type].Key);
    var look = LookOf(entity, asset);
    var colorSeed = _context.ColorSeedOf(asset, look, AreaOf(entity), PieceContext.SourceOf(entity.Id, 0));
    _context.Add(new PieceData(asset.KeyId, look, entity.Position + shift, entity.Rotation, Vector3.One, MaterialsOf(entity, asset), colorSeed), entity.SpaceId,
      new LilPieceSource(EnPieceSource.Entity, null, null, entity.Id));
  }

  /// <summary>The materials of an entity: none, except for one that takes the finish of the wall it touches.</summary>
  private LilPieceMaterials MaterialsOf(LilEntity entity, PieceAsset asset)
  {
    if (asset.Asset is not { } found || !AssetRules.TakesWallFinish(found) || WallContact.TouchedFace(_context.Map, entity) is not var (face, side)) return default;
    var finish = _context.FacesOf(entity.SpaceId).FinishOf(face, _context.Map.Spaces[entity.SpaceId - 1].GetFace(face), side);
    return new LilPieceMaterials(finish, 0, 0);
  }

  /// <summary>The area that decides how an entity looks; null for none.</summary>
  private LookScope? AreaOf(LilEntity entity) => _context.FacesOf(entity.SpaceId).AreaAt(entity.Anchor)?.Leaf;

  /// <summary>The look of an entity.</summary>
  private int LookOf(LilEntity entity, PieceAsset asset)
  {
    if (asset.Asset is not { } found) return 0;
    if (entity.Variant is { } own) return PieceVariants.Shared(found, own);
    return _context.LookOf(asset, AreaOf(entity), PieceContext.SourceOf(entity.Id, 0));
  }
}
