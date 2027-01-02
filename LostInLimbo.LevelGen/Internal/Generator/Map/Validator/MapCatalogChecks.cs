using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Validation;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using static LostInLimbo.LevelGen.Internal.Generator.Map.MapText;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

/// <summary>
/// Stage 4 of map validation: whether the map names only what its theme catalog has, and uses it as the catalog says. Runs only
/// on maps that passed the earlier stages, so references may be indexed without checks.
/// </summary>
/// <remarks>
/// <para>
/// The catalog itself isn't checked and may be broken, as one loaded with a world can be: what it lacks is reported where the map
/// needs it, and nothing here throws on it.
/// </para>
/// <para>
/// A key the catalog lacks is reported once, with the first place that uses it, however many do. Scans run in canonical order, so
/// the issues are the same for the same map. Read-only.
/// </para>
/// </remarks>
internal sealed partial class MapCatalogChecks
{
  /// <summary>The map.</summary>
  private readonly LilMap _map;

  /// <summary>The catalog.</summary>
  private readonly ThmCatalog _catalog;

  /// <summary>Collector receiving the issues.</summary>
  private readonly IssueCollector _issues;

  /// <summary>Token checked between checks, once per chunk and once per opening.</summary>
  private readonly CancellationToken _cancellationToken;

  /// <summary>Resolves theme paths.</summary>
  private readonly ThemeResolver _themes;

  /// <summary>Resolved theme paths by area id; null for an area without a theme the catalog knows.</summary>
  private readonly Dictionary<int, ResolvedPath?> _paths = new();

  /// <summary>Create for a map.</summary>
  private MapCatalogChecks(LilMap map, ThmCatalog catalog, CnfStyle? style, IssueCollector issues, CancellationToken cancellationToken)
  {
    (_map, _catalog, _issues, _cancellationToken) = (map, catalog, issues, cancellationToken);
    _themes = ThemeResolver.ForStyle(catalog, style);
  }

  /// <summary>Runs every check against the catalog.</summary>
  /// <param name="map">Map that passed the earlier stages without errors.</param>
  /// <param name="catalog">The world's catalog.</param>
  /// <param name="style">Style of the world's configuration; null when unknown.</param>
  /// <param name="issues">Collector receiving the issues.</param>
  /// <param name="cancellationToken">Token checked between checks, once per chunk and once per opening.</param>
  /// <exception cref="OperationCanceledException">The token was canceled.</exception>
  public static void Check(LilMap map, ThmCatalog catalog, CnfStyle? style, IssueCollector issues, CancellationToken cancellationToken)
  {
    var checks = new MapCatalogChecks(map, catalog, style, issues, cancellationToken);
    Action[] all =
      [checks.CheckAreas, checks.CheckFinishes, checks.CheckDominantSides, checks.CheckOpenings, checks.CheckRows, checks.CheckEntities, checks.CheckPieces];
    foreach (var check in all)
    {
      cancellationToken.ThrowIfCancellationRequested();
      check();
    }
  }

  #region Areas

  /// <summary>
  /// Every playable leaf has a theme. Unknown themes, subthemes and zones are reported at the area that sets them, and so is a zone its
  /// subtheme doesn't allow, or one without a subtheme in a theme that has some: a zone is always set at or below its subtheme.
  /// </summary>
  private void CheckAreas()
  {
    var parents = new HashSet<int>();
    foreach (var area in MapObjects.Live(_map.Areas)) parents.Add(area.ParentId);
    foreach (var area in MapObjects.Live(_map.Areas))
    {
      var subject = LilIssueSubject.Area(area.Id);
      var ids = LevelMapQueries.ResolveTheme(_map, area.Id);
      if (ThmPath.Of(_map, ids) is not { } path)
      {
        if (area.Role != EnAreaRole.Reserved && !parents.Contains(area.Id))
          _issues.Error(EnIssueCode.MapAreaThemeMissing, Invariant($"Area {area.Id} has no theme, and neither has any area above it."), subject);
        continue;
      }
      if (!_catalog.Themes.TryGetValue(path.Theme, out var theme))
      {
        if (area.Theme != 0) Unknown("theme", path.Theme, "the catalog has none of that key");
        continue;
      }
      var hasSubtheme = path.Subtheme is null || theme.Subthemes.ContainsKey(path.Subtheme);
      if (area.Subtheme != 0 && !hasSubtheme) Unknown("subtheme", path.Subtheme!, $"theme \"{path.Theme}\" has none of that key");
      if (area.Zone == 0) continue;
      if (path.Zone is not { } zone || !theme.Zones.ContainsKey(zone)) Unknown("zone", _map.Strings[area.Zone], $"theme \"{path.Theme}\" has none of that key");
      else if (path.Subtheme is null && theme.Subthemes.Count > 0)
        _issues.Error(EnIssueCode.MapAreaZoneNotAllowed,
          Invariant($"Area {area.Id} has zone \"{zone}\" without a subtheme, but theme \"{path.Theme}\" has subthemes."), subject);
      else if (path.Subtheme is not null && hasSubtheme && theme.Subthemes[path.Subtheme].Zones is { Count: > 0 } allowed && !Contains(allowed, zone))
        _issues.Error(EnIssueCode.MapAreaZoneNotAllowed,
          Invariant($"Area {area.Id} has zone \"{zone}\", which subtheme \"{path.Subtheme}\" of theme \"{path.Theme}\" doesn't allow."), subject);

      void Unknown(string what, string key, string why) =>
        _issues.Error(EnIssueCode.MapAreaThemeUnknown, Invariant($"Area {area.Id} has {what} \"{key}\", but {why}."), subject);
    }
  }

  /// <summary>Whether a list holds a key.</summary>
  private static bool Contains(IReadOnlyList<string> keys, string key)
  {
    foreach (var known in keys)
      if (CatalogKeys.AreEqual(known, key)) return true;
    return false;
  }

  /// <summary>Theme path of the area owning a cell; null for free void, beyond the limits, and without a theme the catalog knows.</summary>
  private ResolvedPath? PathAt(ref SpaceAccessor cells, LilPoint cell)
  {
    if (!CoordinateLimits.IsCellInLimits(cell)) return null;
    var owner = cells.GetOwner(cell);
    if (owner == 0) return null;
    if (!_paths.TryGetValue(owner, out var path)) _paths.Add(owner, path = _themes.Resolve(ThmPath.Of(_map, LevelMapQueries.ResolveTheme(_map, owner))));
    return path;
  }

  #endregion

  #region Faces and finishes

  /// <summary>Every finish is a material, with one color.</summary>
  private void CheckFinishes()
  {
    // Entry 0 is "none".
    for (var index = 1; index < _map.Finishes.Count; index++)
    {
      var key = _map.Strings[_map.Finishes[index].Key];
      if (!_catalog.Assets.Materials.TryGetValue(key, out var material))
      {
        _issues.Error(EnIssueCode.MapFinishUnknown, Invariant($"Finish {index} \"{key}\" is no material of the catalog."), LilIssueSubject.Finish(index));
        continue;
      }
      if (MaterialColorSets.SetOf(material) is { } colors)
        _issues.Error(EnIssueCode.MapFinishColorSet, Invariant($"Finish {index} \"{key}\" has the color set \"{colors}\", but walls and floors need one color."),
          LilIssueSubject.Finish(index));
      if (MaterialTextureSets.SetOf(material) is { } textures)
        _issues.Error(EnIssueCode.MapFinishTextureSet,
          Invariant($"Finish {index} \"{key}\" has the texture set \"{textures}\", but walls and floors can't show single pictures."), LilIssueSubject.Finish(index));
    }
  }

  /// <summary>A face names a dominant side only when a theme is there; otherwise the choice does nothing.</summary>
  private void CheckDominantSides()
  {
    foreach (var space in MapObjects.Live(_map.Spaces))
    {
      var cells = space.CreateAccessor();
      foreach (var (_, chunk) in space.Geometry.SortedChunks())
      {
        _cancellationToken.ThrowIfCancellationRequested();
        for (var index = 0; index < chunk.Faces.Length; index++)
        {
          var face = chunk.Faces[index];
          if (face.IsEmpty || face.Dominant is not { } side) continue;
          var at = chunk.FaceRefAt(index);
          if (PathAt(ref cells, at.GetCell(side)) is null)
            _issues.Warn(EnIssueCode.MapFaceDominantWithoutTheme,
              Invariant($"Face {Describe(at)} of space {space.Id} names side {side} as dominant, but no theme is there."), LilIssueSubject.Face(space.Id, at));
        }
      }
    }
  }

  #endregion

  #region Entities and pieces

  /// <summary>
  /// Every type that entities use, reservations aside, is an entity asset with the same box, map collision box and occupancy, and every entity has a look its
  /// asset has and the walls it needs. A type is reported once, with its first entity.
  /// </summary>
  private void CheckEntities()
  {
    var seen = new HashSet<ushort>();
    foreach (var entity in MapObjects.Live(_map.Entities))
    {
      if (entity.Kind == EnEntityKind.Reserve) continue;
      var type = _map.EntityTypes[entity.Type];
      var key = _map.Strings[type.Key];
      var asset = AssetOf(key, EnThmAssetKind.Entity);
      if (seen.Add(entity.Type)) CheckEntityType(entity, type, key, asset);
      if (asset is not null && entity.Variant is { } variant && variant > asset.Variants.Count)
        _issues.Error(EnIssueCode.MapEntityVariantUnknown,
          Invariant($"Entity {entity.Id} has Variant {variant}, but \"{key}\" has {asset.Variants.Count} besides its base look 0."),
          LilIssueSubject.Entity(entity.Id));
      if (asset is not null && entity.Hold is { } hold && entity.Support != 0 && HoldsOf(entity.Support) is { } holds && hold >= 0 && hold < holds.Count
          && !asset.Tags.Contains(holds[hold].Takes))
        _issues.Error(EnIssueCode.MapEntityHoldInvalid,
          Invariant($"Entity {entity.Id} \"{key}\" is held at hold {hold} of entity {entity.Support}, which takes only what has the tag {holds[hold].Takes}."),
          LilIssueSubject.Entity(entity.Id), LilIssueSubject.Entity(entity.Support));
      if (asset is { NeedsWalls: not EnThmSides.None } && (asset.NeedsWalls & ~WallContact.SidesOf(_map, entity)) is var missing and not EnThmSides.None)
        _issues.Warn(EnIssueCode.MapEntityWallMissing,
          Invariant($"Entity {entity.Id} \"{key}\" needs a wall at its side {asset.NeedsWalls}, but touches none at {missing}."), LilIssueSubject.Entity(entity.Id));
    }
  }

  /// <summary>Compare an entity type with its asset.</summary>
  private void CheckEntityType(LilEntity entity, LilEntityType type, string key, ThmAsset? asset)
  {
    LilIssueSubject[] subjects = [LilIssueSubject.EntityType(entity.Type), LilIssueSubject.Entity(entity.Id)];
    if (asset is null)
    {
      _issues.Error(EnIssueCode.MapEntityTypeNotInCatalog,
        Invariant($"Entity type {entity.Type} \"{key}\" (first used by entity {entity.Id}) is no entity asset of the catalog."),
        subjects);
      return;
    }
    if (asset.Box is not { } box || !IsNear(type.Box.Min, box.Min) || !IsNear(type.Box.Max, box.Max))
      _issues.Error(EnIssueCode.MapEntityTypeDiffers,
        $"Entity type {entity.Type} \"{key}\" has the box {type.Box}, its asset {asset.Box}.", subjects);
    else if (!AreNear(type.MapCollisions, asset.MapCollisions))
      _issues.Error(EnIssueCode.MapEntityTypeDiffers,
        $"Entity type {entity.Type} \"{key}\" has the map collision boxes [{string.Join(", ", type.MapCollisions)}], " +
          $"its asset [{string.Join(", ", asset.MapCollisions)}].", subjects);
    if (!AreNear(type.Holds, asset.Holds.Select(hold => hold.Position).ToArray()))
      _issues.Error(EnIssueCode.MapEntityTypeDiffers,
        $"Entity type {entity.Type} \"{key}\" has the holds [{string.Join(", ", type.Holds.Select(Text))}], its asset [{string.Join(", ", asset.Holds.Select(hold => Text(hold.Position)))}].",
        subjects);

    static string Text(Vector3 point) => Invariant($"{point}");
    if (asset.Occupancy != type.Occupancy)
      _issues.Error(EnIssueCode.MapEntityTypeDiffers, $"Entity type {entity.Type} \"{key}\" has occupancy {type.Occupancy}, its asset {asset.Occupancy}.", subjects);
  }

  /// <summary>
  /// Every piece shows an asset of the catalog. Stand-ins for missing assets are only a warning, since the level can still be played.
  /// An entity's piece is skipped when its type is reported already.
  /// </summary>
  private void CheckPieces()
  {
    var used = new Dictionary<int, (int First, int Count)>();
    var order = new List<int>();
    for (var index = 0; index < _map.Pieces.Count; index++)
    {
      var key = _map.Pieces[index].AssetKey;
      if (used.TryGetValue(key, out var known)) used[key] = known with { Count = known.Count + 1 };
      else
      {
        used.Add(key, (index, 1));
        order.Add(key);
      }
    }
    foreach (var id in order)
    {
      var (first, count) = used[id];
      var key = _map.Strings[id];
      if (CatalogKeys.AreEqual(key, DebugKeys.Missing))
        _issues.Warn(EnIssueCode.MapPieceAssetUnknown,
          Invariant($"{count} piece(s) stand in for something the catalog lacks, first piece {first} ({SourceOf(_map.Pieces[first])})."),
          LilIssueSubject.Piece(first));
      else if (!_catalog.Assets.Assets.ContainsKey(key) && !IsReportedType(_map.Pieces[first], id))
        _issues.Error(EnIssueCode.MapPieceAssetUnknown, Invariant($"{count} piece(s) show \"{key}\", which is no asset of the catalog, first piece {first}."),
          LilIssueSubject.Piece(first));
    }
  }

  /// <summary>What a piece comes from, for messages.</summary>
  private static string SourceOf(LilPiece piece) => piece.Source switch
  {
    { Kind: EnPieceSource.Faces, Rect: { } rect } => Invariant($"on faces {rect.Axis} {rect.Plane} at ({rect.MinU}, {rect.MinV})"),
    { Id: not 0 } source => Invariant($"of {source.Kind} {source.Id}"),
    _ => Invariant($"at {piece.Position}"),
  };

  /// <summary>Whether a piece shows the type of its entity.</summary>
  private bool IsReportedType(LilPiece piece, int key) =>
    piece.Source.Kind == EnPieceSource.Entity && _map.EntityTypes[_map.Entities[piece.Source.Id - 1].Type].Key == key;

  #endregion

  #region Helpers

  /// <summary>An asset of a kind; null when the catalog lacks it or it is of another kind.</summary>
  private ThmAsset? AssetOf(string key, EnThmAssetKind kind) => _catalog.Assets.Assets.TryGetValue(key, out var asset) && asset.Kind == kind ? asset : null;

  /// <summary>The holds of an entity's asset; null when the catalog has none of its key.</summary>
  private IReadOnlyList<ThmHold>? HoldsOf(int entityId) => AssetOf(_map.Strings[_map.EntityTypes[_map.Entities[entityId - 1].Type].Key], EnThmAssetKind.Entity)?.Holds;

  /// <summary>Whether two corners are the same within the tolerance.</summary>
  private static bool IsNear(Vector3 a, Vector3 b) => IsNear(a.X, b.X) && IsNear(a.Y, b.Y) && IsNear(a.Z, b.Z);

  /// <summary>Whether two lists of map collision boxes are the same, box by box in their order, within the tolerance.</summary>
  private static bool AreNear(IReadOnlyList<LilMapCollision> a, IReadOnlyList<LilMapCollision> b)
  {
    if (a.Count != b.Count) return false;
    for (var index = 0; index < a.Count; index++)
      if (a[index].Clear != b[index].Clear || !IsNear(a[index].Min, b[index].Min) || !IsNear(a[index].Max, b[index].Max)) return false;
    return true;
  }

  /// <summary>Whether two lists of points are the same, point by point in their order, within the tolerance.</summary>
  private static bool AreNear(IReadOnlyList<Vector3> a, IReadOnlyList<Vector3> b)
  {
    if (a.Count != b.Count) return false;
    for (var index = 0; index < a.Count; index++)
      if (!IsNear(a[index], b[index])) return false;
    return true;
  }

  /// <summary>Whether two lengths are the same within the tolerance; false for NaN.</summary>
  private static bool IsNear(float a, float b) => MathF.Abs(a - b) <= MapTolerances.PositionEpsilon;

  #endregion
}
