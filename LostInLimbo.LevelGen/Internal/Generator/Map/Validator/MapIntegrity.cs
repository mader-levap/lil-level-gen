using System;
using System.Collections.Generic;
using System.Threading;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Validation;
using static LostInLimbo.LevelGen.Internal.Generator.Map.MapText;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

/// <summary>
/// The map checks that anything indexing a map relies on: fundamentals (stage 1) and references
/// (stage 2). Shared by the map validator, which reports every issue, and map editor construction,
/// which throws on the first one (<see cref="ThrowIfBroken"/>).
/// </summary>
/// <remarks>
/// <para>
/// Scans run in canonical order: lists in id order, spaces by id, chunks in (Z, Y, X) key order, cells
/// and faces in chunk index order. So the issues, and which ones survive the per-code cap, are the
/// same for the same map. Read-only and deterministic.
/// </para>
/// <para>
/// Strictly ascending chunk keys are not checked: in memory the chunk grid guarantees them (unique
/// dictionary keys, sorted key cache), and the binary reader enforces them for loaded data.
/// </para>
/// </remarks>
internal static class MapIntegrity
{
  #region Entry points

  /// <summary>
  /// Stage 1: the map exists, no list or entry is <see langword="null"/>, ids are dense, the string, boundary
  /// type, finish and entity type tables hold their reserved entry 0 and the last three are within
  /// <see cref="LilMap.MaxTableCount"/>, and chunk keys lie within the key range of the coordinate limits. Every
  /// check runs and guards itself against what the others report.
  /// </summary>
  /// <param name="map">Map to check.</param>
  /// <param name="issues">Collector receiving the issues.</param>
  /// <param name="cancellationToken">Token checked between checks and once per space.</param>
  /// <exception cref="OperationCanceledException">The token was canceled.</exception>
  public static void CheckFundamentals(LilMap? map, IssueCollector issues, CancellationToken cancellationToken)
  {
    if (map is null)
    {
      issues.Error(EnIssueCode.MapNull, "Map is null.");
      return;
    }

    MapChecks.RunChecks(map, issues, cancellationToken, CheckNullLists, CheckNullEntries, CheckDenseIds, CheckTableSizes, CheckChunkKeys);
  }

  /// <summary>
  /// Stage 2: every id reference, string id and table index is in range, and every id names a live
  /// object (0 only where allowed). Checks live objects; of removed ones only an area's
  /// <see cref="LilMapArea.ParentId"/> (which must name an existing area, live or removed). A live
  /// parent's <see cref="LilMapArea.ChildIds"/> may name removed children. Grids are checked in every
  /// space, removed ones included.
  /// </summary>
  /// <param name="map">Map that passed <see cref="CheckFundamentals"/> without errors.</param>
  /// <param name="issues">Collector receiving the issues.</param>
  /// <param name="cancellationToken">Token checked between checks and once per chunk.</param>
  /// <exception cref="OperationCanceledException">The token was canceled.</exception>
  public static void CheckReferences(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    MapChecks.RunChecks(map, issues, cancellationToken,
      CheckTableKeys, CheckAreaReferences, CheckObjectReferences, CheckPieceReferences, CheckGridReferences);
  }

  /// <summary>
  /// Runs stages 1 and 2 (stage 2 only when stage 1 found no error) and throws on the first issue.
  /// Keeps at most one issue per code, so even a corrupt grid costs little. Not cancellable.
  /// </summary>
  /// <param name="map">Map to check.</param>
  /// <param name="paramName">Parameter name for the exception; null to name none.</param>
  /// <exception cref="ArgumentException">The map fails a fundamental or reference check; the message names the first issue.</exception>
  public static void ThrowIfBroken(LilMap? map, string? paramName)
  {
    var issues = new IssueCollector(maxIssuesPerCode: 1);
    CheckFundamentals(map, issues, CancellationToken.None);
    if (!issues.HasErrors) CheckReferences(map!, issues, CancellationToken.None);
    if (!issues.HasErrors) return;

    var first = issues.ToResult().Issues[0];
    throw new ArgumentException($"The map is broken: {first.Message} Run LevelMapValidation to list every issue.", paramName);
  }

  #endregion

  #region Stage 1: fundamentals

  /// <summary>
  /// Reports <see langword="null"/> top-level lists and <see langword="null"/> lists inside objects (tombstones included);
  /// an entity type's surfaces are covered by <see cref="CheckDenseIds"/>.
  /// </summary>
  private static void CheckNullLists(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    (string Name, object? List)[] lists =
    [
      (nameof(map.Strings), map.Strings), (nameof(map.Spaces), map.Spaces), (nameof(map.Areas), map.Areas),
      (nameof(map.BoundaryTypes), map.BoundaryTypes), (nameof(map.Finishes), map.Finishes), (nameof(map.EntityTypes), map.EntityTypes),
      (nameof(map.Openings), map.Openings),
      (nameof(map.Features), map.Features), (nameof(map.Passages), map.Passages), (nameof(map.Portals), map.Portals),
      (nameof(map.Entities), map.Entities), (nameof(map.ObjectLinks), map.ObjectLinks), (nameof(map.Pieces), map.Pieces),
    ];
    foreach (var (name, list) in lists)
    {
      if (list is null) issues.Error(EnIssueCode.MapListNull, $"Map list {name} is null.");
    }

    ForEachEntry(map.Areas, (area, index) =>
    {
      var subject = LilIssueSubject.Area(index + 1);
      if (area.Tags is null) issues.Error(EnIssueCode.MapListNull, Invariant($"Area {index + 1} Tags is null."), subject);
      if (area.GraphNodeIds is null) issues.Error(EnIssueCode.MapListNull, Invariant($"Area {index + 1} GraphNodeIds is null."), subject);
      if (area.PoiIds is null) issues.Error(EnIssueCode.MapListNull, Invariant($"Area {index + 1} PoiIds is null."), subject);
      if (area.Facades is null) issues.Error(EnIssueCode.MapListNull, Invariant($"Area {index + 1} Facades is null."), subject);
      ForEachEntry(area.Facades, (facade, facadeIndex) =>
      {
        if (facade.Bays is null) issues.Error(EnIssueCode.MapListNull, Invariant($"Area {index + 1} facade {facadeIndex} Bays is null."), subject);
      });
      if (area.ChildIds is null) issues.Error(EnIssueCode.MapListNull, Invariant($"Area {index + 1} ChildIds is null."), subject);
    });
    ForEachEntry(map.Openings, (opening, index) =>
    {
      if (opening.Locks is null) issues.Error(EnIssueCode.MapListNull, Invariant($"Opening {index + 1} Locks is null."), LilIssueSubject.Opening(index + 1));
    });
    ForEachEntry(map.Passages, (passage, index) =>
    {
      var subject = LilIssueSubject.Passage(index + 1);
      if (passage.OpeningIds is null) issues.Error(EnIssueCode.MapListNull, Invariant($"Passage {index + 1} OpeningIds is null."), subject);
      if (passage.FeatureIds is null) issues.Error(EnIssueCode.MapListNull, Invariant($"Passage {index + 1} FeatureIds is null."), subject);
      if (passage.PortalIds is null) issues.Error(EnIssueCode.MapListNull, Invariant($"Passage {index + 1} PortalIds is null."), subject);
    });
  }

  /// <summary>Reports <see langword="null"/> objects, table entries, strings, facades and locks.</summary>
  private static void CheckNullEntries(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    ReportNullEntries(map.Strings, "string", LilIssueSubject.String, issues);
    ReportNullEntries(map.Spaces, "space", id => LilIssueSubject.Space(id + 1), issues);
    ReportNullEntries(map.Areas, "area", id => LilIssueSubject.Area(id + 1), issues);
    ReportNullEntries(map.BoundaryTypes, "boundary type", LilIssueSubject.BoundaryType, issues);
    ReportNullEntries(map.Finishes, "finish", LilIssueSubject.Finish, issues);
    ReportNullEntries(map.EntityTypes, "entity type", LilIssueSubject.EntityType, issues);
    ReportNullEntries(map.Openings, "opening", id => LilIssueSubject.Opening(id + 1), issues);
    ReportNullEntries(map.Features, "feature", id => LilIssueSubject.Feature(id + 1), issues);
    ReportNullEntries(map.Passages, "passage", id => LilIssueSubject.Passage(id + 1), issues);
    ReportNullEntries(map.Portals, "portal", id => LilIssueSubject.Portal(id + 1), issues);
    ReportNullEntries(map.Entities, "entity", id => LilIssueSubject.Entity(id + 1), issues);
    ReportNullEntries(map.ObjectLinks, "object link", id => LilIssueSubject.ObjectLink(id + 1), issues);
    ReportNullEntries(map.Pieces, "piece", LilIssueSubject.Piece, issues);

    ForEachEntry(map.Areas, (area, index) =>
    {
      if (area.Facades is null) return;
      for (var facadeIndex = 0; facadeIndex < area.Facades.Count; facadeIndex++)
      {
        if (area.Facades[facadeIndex] is null)
          issues.Error(EnIssueCode.MapEntryNull, Invariant($"Area {index + 1} facade {facadeIndex} is null."), LilIssueSubject.Area(index + 1));
      }
    });
    ForEachEntry(map.Openings, (opening, index) =>
    {
      if (opening.Locks is null) return;
      for (var lockIndex = 0; lockIndex < opening.Locks.Count; lockIndex++)
      {
        if (opening.Locks[lockIndex] is null)
          issues.Error(EnIssueCode.MapEntryNull, Invariant($"Opening {index + 1} lock {lockIndex} is null."), LilIssueSubject.Opening(index + 1));
      }
    });
  }

  /// <summary>
  /// Reports objects whose id is not index + 1 and table entries whose id is not their index; also entity types with a
  /// <see langword="null"/> box or list.
  /// </summary>
  private static void CheckDenseIds(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    ReportObjectIds(map.Spaces, "Space", id => LilIssueSubject.Space(id), issues);
    ReportObjectIds(map.Areas, "Area", LilIssueSubject.Area, issues);
    ReportObjectIds(map.Openings, "Opening", LilIssueSubject.Opening, issues);
    ReportObjectIds(map.Features, "Feature", LilIssueSubject.Feature, issues);
    ReportObjectIds(map.Passages, "Passage", LilIssueSubject.Passage, issues);
    ReportObjectIds(map.Portals, "Portal", LilIssueSubject.Portal, issues);
    ReportObjectIds(map.Entities, "Entity", LilIssueSubject.Entity, issues);
    ReportObjectIds(map.ObjectLinks, "Object link", LilIssueSubject.ObjectLink, issues);

    ForEachEntry(map.BoundaryTypes, (entry, index) =>
    {
      if (entry.Id != index)
        issues.Error(EnIssueCode.MapIdNotDense, Invariant($"Boundary type at index {index} has id {entry.Id}."), LilIssueSubject.BoundaryType(index));
    });
    ForEachEntry(map.Finishes, (entry, index) =>
    {
      if (entry.Id != index)
        issues.Error(EnIssueCode.MapIdNotDense, Invariant($"Finish at index {index} has id {entry.Id}."), LilIssueSubject.Finish(index));
    });
    ForEachEntry(map.EntityTypes, (entry, index) =>
    {
      if (entry.Id != index)
        issues.Error(EnIssueCode.MapIdNotDense, Invariant($"Entity type at index {index} has id {entry.Id}."), LilIssueSubject.EntityType(index));
      foreach (var (name, value) in new (string, object?)[]
        { ("Box", entry.Box), ("InnerBox", entry.InnerBox), ("MapCollisions", entry.MapCollisions), ("Surfaces", entry.Surfaces), ("Holds", entry.Holds) })
      {
        if (value is null) issues.Error(EnIssueCode.MapListNull, Invariant($"Entity type {index} {name} is null."), LilIssueSubject.EntityType(index));
      }
      for (var box = 0; box < entry.MapCollisions?.Count; box++)
      {
        if (entry.MapCollisions[box] is null)
          issues.Error(EnIssueCode.MapEntryNull, Invariant($"Entity type {index} map collision box {box} is null."), LilIssueSubject.EntityType(index));
      }
    });
  }

  /// <summary>
  /// Reports string, boundary type, finish and entity type tables without entries (their reserved entry 0 is missing),
  /// and, except for strings, tables over <see cref="LilMap.MaxTableCount"/> entries.
  /// </summary>
  private static void CheckTableSizes(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    (string Name, int? Count)[] tables =
    [
      ("string", map.Strings?.Count), ("boundary type", map.BoundaryTypes?.Count),
      ("finish", map.Finishes?.Count), ("entity type", map.EntityTypes?.Count),
    ];
    foreach (var (name, count) in tables)
      if (count == 0) issues.Error(EnIssueCode.MapTableEmpty, $"The {name} table has no entries; its reserved entry 0 must exist.");

    if (map.BoundaryTypes is { Count: > LilMap.MaxTableCount } boundaryTypes)
      issues.Error(EnIssueCode.MapTableTooLarge,
        Invariant($"Boundary type table holds {boundaryTypes.Count} entries; at most {LilMap.MaxTableCount} are allowed."));
    if (map.Finishes is { Count: > LilMap.MaxTableCount } finishes)
      issues.Error(EnIssueCode.MapTableTooLarge, Invariant($"Finish table holds {finishes.Count} entries; at most {LilMap.MaxTableCount} are allowed."));
    if (map.EntityTypes is { Count: > LilMap.MaxTableCount } entityTypes)
      issues.Error(EnIssueCode.MapTableTooLarge,
        Invariant($"Entity type table holds {entityTypes.Count} entries; at most {LilMap.MaxTableCount} are allowed."));
  }

  /// <summary>Reports chunk keys outside the key range, in both grids of every space (removed ones included).</summary>
  private static void CheckChunkKeys(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    ForEachEntry(map.Spaces, (space, index) =>
    {
      cancellationToken.ThrowIfCancellationRequested();
      var spaceId = index + 1;
      ReportChunkKeys(space.Geometry.SortedKeys, "geometry", spaceId, issues);
      ReportChunkKeys(space.Owners.SortedKeys, "owner", spaceId, issues);
    });
  }

  /// <summary>Reports the out-of-range keys of one grid.</summary>
  private static void ReportChunkKeys(IReadOnlyList<LilPoint> keys, string grid, int spaceId, IssueCollector issues)
  {
    var chunkSize = new LilPoint(ChunkAddressing.ChunkSizeX, ChunkAddressing.ChunkSizeY, ChunkAddressing.ChunkSizeZ);
    foreach (var key in keys)
    {
      if (ChunkAddressing.IsKeyInLimits(key)) continue;
      issues.Error(EnIssueCode.MapChunkKeyOutOfLimits, Invariant($"Space {spaceId} {grid} chunk {Format(key)} lies outside the coordinate limits."),
        LilIssueSubject.Space(spaceId), LilIssueSubject.Cells(spaceId, new LilBox(ChunkAddressing.OriginOf(key), chunkSize)));
    }
  }

  /// <summary>Reports the <see langword="null"/> entries of one list (a <see langword="null"/> list is reported elsewhere).</summary>
  private static void ReportNullEntries<T>(List<T>? list, string what, Func<int, LilIssueSubject> subjectAt, IssueCollector issues)
    where T : class
  {
    if (list is null) return;
    for (var index = 0; index < list.Count; index++)
    {
      if (list[index] is null) issues.Error(EnIssueCode.MapEntryNull, Invariant($"The {what} at index {index} is null."), subjectAt(index));
    }
  }

  /// <summary>Reports the objects of one list whose id is not index + 1.</summary>
  private static void ReportObjectIds<T>(List<T>? list, string what, Func<int, LilIssueSubject> subjectOf, IssueCollector issues)
    where T : class, IMapObject
  {
    ForEachEntry(list, (item, index) =>
    {
      if (item.Id != index + 1)
        issues.Error(EnIssueCode.MapIdNotDense, Invariant($"{what} at index {index} has id {item.Id}; expected {index + 1}."), subjectOf(index + 1));
    });
  }

  /// <summary>Calls <paramref name="visit"/> for every non-<see langword="null"/> entry of a list that may itself be <see langword="null"/>.</summary>
  private static void ForEachEntry<T>(List<T>? list, Action<T, int> visit) where T : class
  {
    if (list is null) return;
    for (var index = 0; index < list.Count; index++)
    {
      if (list[index] is { } item) visit(item, index);
    }
  }

  #endregion

  #region Stage 2: references

  /// <summary>Checks the keys (string ids) of the boundary type, finish and entity type tables.</summary>
  private static void CheckTableKeys(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    for (var index = 0; index < map.BoundaryTypes.Count; index++)
      CheckString(map, issues, map.BoundaryTypes[index].Key, new FieldName("Boundary type", index, "Key"), LilIssueSubject.BoundaryType(index));
    for (var index = 0; index < map.Finishes.Count; index++)
      CheckString(map, issues, map.Finishes[index].Key, new FieldName("Finish", index, "Key"), LilIssueSubject.Finish(index));
    for (var index = 0; index < map.EntityTypes.Count; index++)
      CheckString(map, issues, map.EntityTypes[index].Key, new FieldName("Entity type", index, "Key"), LilIssueSubject.EntityType(index));
  }

  /// <summary>Checks areas: space, parent, children and string ids of live areas; the parent of removed ones.</summary>
  private static void CheckAreaReferences(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var area in map.Areas)
    {
      var subject = LilIssueSubject.Area(area.Id);
      if (area.Removed)
      {
        // A tombstone keeps its place in the tree, so its parent must still exist.
        CheckId(map.Areas, area.ParentId, required: false, allowRemoved: true, issues, subject,
          new FieldName("Area", area.Id, "ParentId"), LilIssueSubject.Area);
        continue;
      }

      CheckId(map.Spaces, area.SpaceId, required: true, allowRemoved: false, issues, subject, new FieldName("Area", area.Id, "SpaceId"), LilIssueSubject.Space);
      CheckId(map.Areas, area.ParentId, required: false, allowRemoved: false, issues, subject,
        new FieldName("Area", area.Id, "ParentId"), LilIssueSubject.Area);
      foreach (var childId in area.ChildIds)
        CheckId(map.Areas, childId, required: true, allowRemoved: true, issues, subject, new FieldName("Area", area.Id, "ChildIds"), LilIssueSubject.Area);

      CheckString(map, issues, area.Theme, new FieldName("Area", area.Id, "Theme"), subject);
      CheckString(map, issues, area.Subtheme, new FieldName("Area", area.Id, "Subtheme"), subject);
      CheckString(map, issues, area.Zone, new FieldName("Area", area.Id, "Zone"), subject);
      CheckString(map, issues, area.Builder, new FieldName("Area", area.Id, "Builder"), subject);
      foreach (var tag in area.Tags) CheckString(map, issues, tag, new FieldName("Area", area.Id, "Tags"), subject);
    }
  }

  /// <summary>Checks live openings, features, passages, portals, entities and object links.</summary>
  private static void CheckObjectReferences(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var opening in MapObjects.Live(map.Openings))
    {
      var subject = LilIssueSubject.Opening(opening.Id);
      CheckId(map.Spaces, opening.SpaceId, required: true, allowRemoved: false, issues, subject,
        new FieldName("Opening", opening.Id, "SpaceId"), LilIssueSubject.Space);
      CheckId(map.Passages, opening.PassageId, required: false, allowRemoved: false, issues, subject,
        new FieldName("Opening", opening.Id, "PassageId"), LilIssueSubject.Passage);
      CheckString(map, issues, opening.Asset, new FieldName("Opening", opening.Id, "Asset"), subject);
      CheckString(map, issues, opening.DressingFront, new FieldName("Opening", opening.Id, "DressingFront"), subject);
      CheckString(map, issues, opening.DressingBack, new FieldName("Opening", opening.Id, "DressingBack"), subject);
    }

    foreach (var feature in MapObjects.Live(map.Features))
    {
      CheckId(map.Spaces, feature.SpaceId, required: true, allowRemoved: false, issues,
        LilIssueSubject.Feature(feature.Id), new FieldName("Feature", feature.Id, "SpaceId"), LilIssueSubject.Space);
    }

    foreach (var passage in MapObjects.Live(map.Passages))
    {
      var subject = LilIssueSubject.Passage(passage.Id);
      CheckId(map.Areas, passage.AreaA, required: true, allowRemoved: false, issues, subject,
        new FieldName("Passage", passage.Id, "AreaA"), LilIssueSubject.Area);
      CheckId(map.Areas, passage.AreaB, required: true, allowRemoved: false, issues, subject,
        new FieldName("Passage", passage.Id, "AreaB"), LilIssueSubject.Area);
      foreach (var id in passage.OpeningIds)
        CheckId(map.Openings, id, required: true, allowRemoved: false, issues, subject,
          new FieldName("Passage", passage.Id, "OpeningIds"), LilIssueSubject.Opening);
      foreach (var id in passage.FeatureIds)
        CheckId(map.Features, id, required: true, allowRemoved: false, issues, subject,
          new FieldName("Passage", passage.Id, "FeatureIds"), LilIssueSubject.Feature);
      foreach (var id in passage.PortalIds)
        CheckId(map.Portals, id, required: true, allowRemoved: false, issues, subject,
          new FieldName("Passage", passage.Id, "PortalIds"), LilIssueSubject.Portal);
    }

    foreach (var portal in MapObjects.Live(map.Portals))
    {
      var subject = LilIssueSubject.Portal(portal.Id);
      CheckId(map.Spaces, portal.From.SpaceId, required: true, allowRemoved: false, issues, subject,
        new FieldName("Portal", portal.Id, "From.SpaceId"), LilIssueSubject.Space);
      CheckId(map.Spaces, portal.To.SpaceId, required: true, allowRemoved: false, issues, subject,
        new FieldName("Portal", portal.Id, "To.SpaceId"), LilIssueSubject.Space);
    }

    foreach (var entity in MapObjects.Live(map.Entities))
    {
      var subject = LilIssueSubject.Entity(entity.Id);
      CheckId(map.Spaces, entity.SpaceId, required: true, allowRemoved: false, issues, subject,
        new FieldName("Entity", entity.Id, "SpaceId"), LilIssueSubject.Space);
      CheckId(map.Entities, entity.Support, required: false, allowRemoved: false, issues, subject,
        new FieldName("Entity", entity.Id, "Support"), LilIssueSubject.Entity);
      if (entity.Type >= map.EntityTypes.Count)
        issues.Error(EnIssueCode.MapTableIndexOutOfRange,
          Invariant($"Entity {entity.Id} has Type {entity.Type}; the entity type table has {map.EntityTypes.Count} entries."), subject);
    }

    foreach (var link in MapObjects.Live(map.ObjectLinks))
    {
      var subject = LilIssueSubject.ObjectLink(link.Id);
      CheckRef(map, link.A, issues, subject, new FieldName("Object link", link.Id, "A"));
      CheckRef(map, link.B, issues, subject, new FieldName("Object link", link.Id, "B"));
    }
  }

  /// <summary>Checks pieces: space, asset key, finishes, and the source id of sources that name an object.</summary>
  private static void CheckPieceReferences(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    const string head = "Piece at index";
    for (var index = 0; index < map.Pieces.Count; index++)
    {
      var piece = map.Pieces[index];
      var subject = LilIssueSubject.Piece(index);
      CheckId(map.Spaces, piece.SpaceId, required: true, allowRemoved: false, issues, subject, new FieldName(head, index, "SpaceId"), LilIssueSubject.Space);
      CheckString(map, issues, piece.AssetKey, new FieldName(head, index, "AssetKey"), subject);
      CheckPieceFinish(map, index, 0, piece.Materials.M0, issues, subject);
      CheckPieceFinish(map, index, 1, piece.Materials.M1, issues, subject);
      CheckPieceFinish(map, index, 2, piece.Materials.M2, issues, subject);

      var source = new FieldName(head, index, "Source.Id");
      switch (piece.Source.Kind)
      {
        case EnPieceSource.Opening:
          CheckId(map.Openings, piece.Source.Id, required: true, allowRemoved: false, issues, subject, source, LilIssueSubject.Opening);
          break;
        case EnPieceSource.Feature:
          CheckId(map.Features, piece.Source.Id, required: true, allowRemoved: false, issues, subject, source, LilIssueSubject.Feature);
          break;
        case EnPieceSource.Entity:
          CheckId(map.Entities, piece.Source.Id, required: true, allowRemoved: false, issues, subject, source, LilIssueSubject.Entity);
          break;
      }
    }
  }

  /// <summary>Reports a piece material outside the finish table.</summary>
  private static void CheckPieceFinish(LilMap map, int index, int number, ushort finish, IssueCollector issues, LilIssueSubject subject)
  {
    var finishCount = map.Finishes.Count;
    if (finish < finishCount) return;
    issues.Error(EnIssueCode.MapTableIndexOutOfRange,
      Invariant($"Piece at index {index} has Materials.M{number} {finish}; the finish table has {finishCount} entries."), subject);
  }

  /// <summary>Checks the table indices and id references of every grid entry, chunk by chunk.</summary>
  private static void CheckGridReferences(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var space in map.Spaces)
    {
      foreach (var (_, chunk) in space.Geometry.SortedChunks())
      {
        cancellationToken.ThrowIfCancellationRequested();
        CheckGeometryChunk(map, space.Id, chunk, issues);
      }

      foreach (var (_, chunk) in space.Owners.SortedChunks())
      {
        cancellationToken.ThrowIfCancellationRequested();
        CheckOwnerChunk(map, space.Id, chunk, issues);
      }
    }
  }

  /// <summary>Checks the cells and faces of one geometry chunk.</summary>
  private static void CheckGeometryChunk(LilMap map, int spaceId, LilGeometryChunk chunk, IssueCollector issues)
  {
    var finishCount = map.Finishes.Count;
    var boundaryCount = map.BoundaryTypes.Count;
    for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
    {
      var cell = chunk.Cells[index];
      // Sound entries (nearly all) are skipped before any name or subject is built.
      if (cell.Material < finishCount && !IsBadGridId(map.Features, cell.Feature)) continue;

      var point = ChunkAddressing.CellAt(chunk.Origin, index);
      var subject = LilIssueSubject.Cell(spaceId, point);
      if (cell.Material >= finishCount)
        issues.Error(EnIssueCode.MapTableIndexOutOfRange,
          Invariant($"Cell {Format(point)} of space {spaceId} has Material {cell.Material}; the finish table has {finishCount} entries."), subject);
      CheckGridId(map.Features, cell.Feature, issues, subject, Invariant($"Cell {Format(point)} of space {spaceId} Feature"), LilIssueSubject.Feature);
    }

    for (var faceIndex = 0; faceIndex < ChunkAddressing.FacesPerChunk; faceIndex++)
    {
      var face = chunk.Faces[faceIndex];
      if (face.BoundaryType < boundaryCount && face.FinishA < finishCount && face.FinishB < finishCount
          && !IsBadGridId(map.Openings, face.Opening)) continue;

      var faceRef = chunk.FaceRefAt(faceIndex);
      var subject = LilIssueSubject.Face(spaceId, faceRef);
      var name = Invariant($"Face ({Format(faceRef.Cell)}, {faceRef.Axis}) of space {spaceId}");
      if (face.BoundaryType >= boundaryCount)
        issues.Error(EnIssueCode.MapTableIndexOutOfRange,
          Invariant($"{name} has BoundaryType {face.BoundaryType}; the boundary type table has {boundaryCount} entries."), subject);
      if (face.FinishA >= finishCount)
        issues.Error(EnIssueCode.MapTableIndexOutOfRange,
          Invariant($"{name} has FinishA {face.FinishA}; the finish table has {finishCount} entries."), subject);
      if (face.FinishB >= finishCount)
        issues.Error(EnIssueCode.MapTableIndexOutOfRange,
          Invariant($"{name} has FinishB {face.FinishB}; the finish table has {finishCount} entries."), subject);
      CheckGridId(map.Openings, face.Opening, issues, subject, $"{name} Opening", LilIssueSubject.Opening);
    }
  }

  /// <summary>Checks the owner entries of one owner chunk.</summary>
  private static void CheckOwnerChunk(LilMap map, int spaceId, LilOwnerChunk chunk, IssueCollector issues)
  {
    for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
    {
      var owner = chunk.Owner[index];
      if (!IsBadGridId(map.Areas, owner)) continue;

      var point = ChunkAddressing.CellAt(chunk.Origin, index);
      CheckGridId(map.Areas, owner, issues, LilIssueSubject.Cell(spaceId, point),
        Invariant($"Owner of cell {Format(point)} of space {spaceId}"), LilIssueSubject.Area);
    }
  }

  /// <summary>Reports a string id outside the string table.</summary>
  private static void CheckString(LilMap map, IssueCollector issues, int stringId, FieldName field, LilIssueSubject holder)
  {
    if (stringId >= 0 && stringId < map.Strings.Count) return;
    issues.Error(EnIssueCode.MapStringIdOutOfRange, Invariant($"{field} {stringId} lies outside the string table ({map.Strings.Count} entries)."), holder);
  }

  /// <summary>
  /// Reports an object's id reference that names no object (beyond the list, or 0 when
  /// <paramref name="required"/>) or, unless <paramref name="allowRemoved"/>, a removed one.
  /// </summary>
  private static void CheckId<T>(List<T> list, int id, bool required, bool allowRemoved, IssueCollector issues,
    LilIssueSubject holder, FieldName field, Func<int, LilIssueSubject> subjectOf) where T : IMapObject
  {
    if (id == 0 && !required) return;
    if (id <= 0 || id > list.Count)
    {
      issues.Error(EnIssueCode.MapReferenceMissing, Invariant($"{field} {id} does not exist."), holder);
      return;
    }

    if (!allowRemoved && list[id - 1].Removed)
      issues.Error(EnIssueCode.MapReferenceRemoved, Invariant($"{field} {id} names a removed object."), holder, subjectOf(id));
  }

  /// <summary>Reports a link end whose kind names no linkable list, or whose id names no live object of its list.</summary>
  private static void CheckRef(LilMap map, LilMapObjectRef reference, IssueCollector issues, LilIssueSubject holder, FieldName field)
  {
    switch (reference.Kind)
    {
      case EnMapObjectKind.Opening:
        CheckId(map.Openings, reference.Id, required: true, allowRemoved: false, issues, holder, field, LilIssueSubject.Opening);
        break;
      case EnMapObjectKind.Feature:
        CheckId(map.Features, reference.Id, required: true, allowRemoved: false, issues, holder, field, LilIssueSubject.Feature);
        break;
      case EnMapObjectKind.Entity:
        CheckId(map.Entities, reference.Id, required: true, allowRemoved: false, issues, holder, field, LilIssueSubject.Entity);
        break;
      default: issues.Error(EnIssueCode.MapReferenceMissing, $"{field} names object kind {reference.Kind}, which cannot be linked.", holder); break;
    }
  }

  /// <summary>Reports a grid entry's id (0 = none) that names no object or a removed one.</summary>
  private static void CheckGridId<T>(List<T> list, int id, IssueCollector issues, LilIssueSubject location, string field,
    Func<int, LilIssueSubject> subjectOf) where T : IMapObject
  {
    if (id == 0) return;
    if (id < 0 || id > list.Count)
      issues.Error(EnIssueCode.MapGridReferenceMissing, Invariant($"{field} {id} does not exist."), location);
    else if (list[id - 1].Removed)
      issues.Error(EnIssueCode.MapGridReferenceRemoved, Invariant($"{field} {id} names a removed object."), location, subjectOf(id));
  }

  /// <summary>Whether <see cref="CheckGridId"/> would report a grid entry's id: non-zero and naming no object or a removed one.</summary>
  private static bool IsBadGridId<T>(List<T> list, int id) where T : IMapObject =>
    id != 0 && (id < 0 || id > list.Count || list[id - 1].Removed);

  #endregion
}
