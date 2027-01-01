using LostInLimbo.LevelGen.Api.Map;
using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Serialization;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Utils;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Api.Editor;

/// <summary>
/// The only writer of one <see cref="LilMap"/>: interns strings, creates objects and table entries, and
/// keeps ids, links and bookkeeping consistent. Used by the generator and the editor app alike.
/// </summary>
/// <remarks>
/// <para>
/// Construction checks the fundamentals and references the editor indexes with (see
/// <see cref="LevelMapValidation"/>), then rebuilds all bookkeeping from the map: the string interner,
/// the table key dictionaries (boundary types, finishes, entity types), the portal index, the POI ids of
/// live entities and the bounds counts. It rewrites the stored <c>Bounds</c> of every area and space
/// from the grids, so bounds left stale by hand edits are repaired.
/// An editor constructed on the same map continues with the same ids, strings and bounds, so generation
/// can pause and resume deterministically.
/// </para>
/// <para>
/// Every method validates its input first and throws <see cref="ArgumentException"/> (or
/// <see cref="ArgumentOutOfRangeException"/>) for bad input, or <see cref="InvalidOperationException"/>
/// for a write that would break a rule the editor owns; a rejected call changes nothing. Deterministic.
/// Not thread-safe: one editor per map at a time. Changing the map behind its back (lists by hand, a
/// second editor) makes it stale; construct a new one.
/// </para>
/// <para>
/// Removal: each <c>Remove*</c> method first clears every live reference to the object, then sets
/// <c>Removed</c>. The object stays in its list as a tombstone, so ids are never reused; pieces sourced
/// from it are deleted.
/// </para>
/// <para>
/// Chunk revisions: a successful write stamps the chunks it changes with <see cref="LilMap.Revision"/>
/// (<see cref="BeginRevision"/> starts a new one): cells and owners per changed cell, face writes per chunk of the
/// written faces (a face belongs to its cell on side B), openings, features and portals by their faces and cells,
/// entities by their footprint cells, pieces by the cell of their position. Pieces are stale in the chunks stamped
/// after <see cref="LilMap.RealizedRevision"/> (see <see cref="MarkRealized"/>). Area-only writes, table additions and
/// passages stamp nothing.
/// </para>
/// </remarks>
public sealed partial class LevelMapEditor
{
  #region State

  /// <summary>String → id, kept in step with <see cref="LilMap.Strings"/>.</summary>
  private readonly Dictionary<string, int> _stringIds;

  /// <summary>Key, in any spelling → index in <see cref="LilMap.BoundaryTypes"/>; entry 0 not included.</summary>
  private readonly Dictionary<string, ushort> _boundaryTypesByKey = new(CatalogKeys.Comparer);

  /// <summary>Key, in any spelling → index in <see cref="LilMap.Finishes"/>; entry 0 not included.</summary>
  private readonly Dictionary<string, ushort> _finishesByKey = new(CatalogKeys.Comparer);

  /// <summary>Key, in any spelling → index in <see cref="LilMap.EntityTypes"/>; entry 0 not included.</summary>
  private readonly Dictionary<string, ushort> _entityTypesByKey = new(CatalogKeys.Comparer);

  /// <summary>Per-layer counts keeping area and space bounds tight.</summary>
  private readonly BoundsTracker _bounds;

  /// <summary>POI id → id of the live entity realizing it (the lowest id on a broken map).</summary>
  private readonly Dictionary<Guid, int> _poiIds = [];

  /// <summary>
  /// Occupancy index: collision slot → the live entities holding it (any number of either sort: entities that are not
  /// reservations share slots as long as their drawn boxes don't overlap). Derived from live entities, never stored in
  /// the map.
  /// </summary>
  private readonly SlotOccupancy _occupancy = new();

  /// <summary>
  /// Support index: live support id → ids of the live entities it carries, ascending. Derived from live entities,
  /// never stored in the map; drives the removal cascade and the exact overlap test between carried entities.
  /// </summary>
  private readonly Dictionary<int, SortedSet<int>> _carriedBySupport = [];

  /// <summary>Linked object → ids of the live links touching it, ascending. Derived from live links, never stored in the map.</summary>
  private readonly Dictionary<LilMapObjectRef, SortedSet<int>> _linksByObject = [];

  /// <summary>The last chunk stamp a piece wrote (pieces come in runs within one chunk); no space before the first.</summary>
  private (LilSpace? Space, LilPoint Key, long Revision) _lastPieceStamp;

  #endregion

  /// <summary>Wrap a map for editing, rebuilding all bookkeeping from it.</summary>
  /// <param name="map">Map to edit; usually a private copy (e.g. a session's world).</param>
  /// <param name="worldSeed">World seed (<c>CnfGeneral.Seed</c>), from which root area seeds derive.</param>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The map fails a fundamental or reference check (null lists, non-dense ids, a dangling or removed
  /// reference, an index out of range, a parent cycle); the message names the first issue. Run
  /// <see cref="LevelMapValidation.Validate"/> to list them all.
  /// </exception>
  public LevelMapEditor(LilMap map, long worldSeed)
  {
    if (map is null) throw new ArgumentNullException(nameof(map));
    MapIntegrity.ThrowIfBroken(map, nameof(map));
    _bounds = new BoundsTracker(map, nameof(map));

    Map = map;
    WorldSeed = worldSeed;
    _stringIds = new Dictionary<string, int>(LevelMapQueries.GetStringIds(map), StringComparer.Ordinal);
    IndexTable(map.BoundaryTypes, entry => entry.Key, _boundaryTypesByKey);
    IndexTable(map.Finishes, entry => entry.Key, _finishesByKey);
    IndexTable(map.EntityTypes, entry => entry.Key, _entityTypesByKey);
    PortalIndex = new Dictionary<LilFaceSideRef, LilPortalEndRef>(LevelMapQueries.GetPortalIndex(map));
    foreach (var entity in map.Entities)
    {
      if (entity.Removed) continue;
      if (entity.PoiId is { } poiId && !_poiIds.ContainsKey(poiId)) _poiIds.Add(poiId, entity.Id);
      HoldSlots(entity);
      IndexSupport(entity);
    }
    foreach (var link in MapObjects.Live(map.ObjectLinks)) IndexLink(link);
  }

  /// <summary>The map being edited.</summary>
  public LilMap Map { get; }

  /// <summary>World seed (<c>CnfGeneral.Seed</c>), from which root area seeds derive.</summary>
  internal long WorldSeed { get; }

  /// <summary>Face side → portal end of every live portal (lowest portal id wins on a shared face side).</summary>
  internal Dictionary<LilFaceSideRef, LilPortalEndRef> PortalIndex { get; }

  #region Strings

  /// <summary>Get the id of a string, appending it to <see cref="LilMap.Strings"/> on first use.</summary>
  /// <param name="value">String to intern; compared ordinally.</param>
  /// <returns>Its id; 0 for <c>""</c>. Ids follow first use, so they are deterministic.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException"><paramref name="value"/> has broken Unicode (an unpaired surrogate or U+FFFE).</exception>
  public int Intern(string value)
  {
    if (value is null) throw new ArgumentNullException(nameof(value));
    if (_stringIds.TryGetValue(value, out var id)) return id;
    CheckText(value, "Text", nameof(value));

    id = Map.Strings.Count;
    Map.Strings.Add(value);
    _stringIds.Add(value, id);
    return id;
  }

  /// <summary>Look up the id of a string without interning it.</summary>
  /// <param name="value">String to look up; compared ordinally.</param>
  /// <param name="id">Its id when found; 0 otherwise.</param>
  /// <returns><see langword="true"/> when the string is in <see cref="LilMap.Strings"/>.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
  public bool TryGetStringId(string value, out int id)
  {
    if (value is null) throw new ArgumentNullException(nameof(value));
    return _stringIds.TryGetValue(value, out id);
  }

  #endregion

  #region Tables

  /// <summary>
  /// Add a boundary type, or find the identical one already in the table. The key identifies an entry:
  /// the same key, in any mix of upper and lower case, with identical fields returns the existing index.
  /// </summary>
  /// <param name="spec">The boundary type.</param>
  /// <returns>Its index in <see cref="LilMap.BoundaryTypes"/> (never 0).</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> or its key is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The key is empty or has broken Unicode (an unpaired surrogate or U+FFFE), the kind is
  /// <see cref="EnBoundaryKind.None"/> or undefined, a flag bit is undefined, or the thickness is not finite with 0
  /// &lt; thickness &lt; 1.
  /// </exception>
  /// <exception cref="InvalidOperationException">
  /// The key exists with different fields, or the table already holds <see cref="LilMap.MaxTableCount"/> entries.
  /// </exception>
  public ushort AddBoundaryType(LilBoundaryTypeSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    CheckKey(spec.Key, nameof(spec));
    CheckText(spec.Key, "Key", nameof(spec));
    if (!MapRules.IsValidBoundaryKind(spec.Kind, isEntryZero: false))
      throw new ArgumentException($"Boundary kind {spec.Kind} is not allowed; None is reserved for entry 0.", nameof(spec));
    if (!MapRules.IsValidBoundaryFlags(spec.Flags, isEntryZero: false))
      throw new ArgumentException($"Boundary flags {spec.Flags} use undefined bits.", nameof(spec));
    if (!MapRules.IsValidBoundaryThickness(spec.Thickness, isEntryZero: false))
      throw new ArgumentException(Invariant($"Boundary thickness {spec.Thickness} must be finite, greater than 0 and less than 1 m."), nameof(spec));

    if (_boundaryTypesByKey.TryGetValue(spec.Key, out var existing))
    {
      var entry = Map.BoundaryTypes[existing];
      if (entry.Kind == spec.Kind && entry.Flags == spec.Flags && entry.Thickness.Equals(spec.Thickness)) return existing;
      throw new InvalidOperationException(
        Invariant($"Boundary type \"{spec.Key}\" already exists with different fields (kind {entry.Kind}, flags {entry.Flags}, thickness {entry.Thickness})."));
    }

    CheckTableRoom(Map.BoundaryTypes.Count, "boundary type");
    var index = (ushort)Map.BoundaryTypes.Count;
    var key = Intern(spec.Key);
    Map.BoundaryTypes.Add(new LilBoundaryType { Id = index, Kind = spec.Kind, Flags = spec.Flags, Thickness = spec.Thickness, Key = key });
    _boundaryTypesByKey.Add(spec.Key, index);
    return index;
  }

  /// <summary>Add a finish, or find the one with the same key, in any mix of upper and lower case, already in the table.</summary>
  /// <param name="key">Semantic key, e.g. "plaster.white"; non-empty.</param>
  /// <returns>Its index in <see cref="LilMap.Finishes"/> (never 0).</returns>
  /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException"><paramref name="key"/> is empty or has broken Unicode (an unpaired surrogate or U+FFFE).</exception>
  /// <exception cref="InvalidOperationException">The table already holds <see cref="LilMap.MaxTableCount"/> entries.</exception>
  public ushort AddFinish(string key)
  {
    CheckKey(key, nameof(key));
    CheckText(key, "Key", nameof(key));
    if (TryGetFinish(key, out var existing)) return existing;

    CheckTableRoom(Map.Finishes.Count, "finish");
    var index = (ushort)Map.Finishes.Count;
    var keyId = Intern(key);
    Map.Finishes.Add(new LilFinish { Id = index, Key = keyId });
    _finishesByKey.Add(key, index);
    return index;
  }

  /// <summary>
  /// Add an entity type, or find the identical one already in the table. The key identifies an entry:
  /// the same key, in any mix of upper and lower case, with identical fields returns the existing index.
  /// </summary>
  /// <param name="spec">The entity type.</param>
  /// <returns>Its index in <see cref="LilMap.EntityTypes"/> (never 0).</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> or its key is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The key is empty or has broken Unicode (an unpaired surrogate or U+FFFE), an occupancy bit is undefined, or the
  /// box is null or invalid: a corner not finite or outside the coordinate limits, min above max on an
  /// axis, more than 262,144 m³ (a side below 1 m counts as 1 m), or a <see cref="EnOccupancy.Body"/> box without a
  /// positive extent on every axis; the inner box (when given) has a corner not finite, min above max on an axis, or a corner outside the box; the map collision boxes are null,
  /// more than one, or one is null, has a corner not finite, doesn't hold the box, or reaches more than 1 m past it; the surfaces are null or invalid
  /// (a corner not finite or outside the coordinate limits, min above max on an axis, an empty standing area, outside
  /// the box, or on a type without <see cref="EnOccupancy.Body"/>); a rest-face bit is undefined.
  /// </exception>
  /// <exception cref="InvalidOperationException">
  /// The key exists with different fields (box, inner box, map collision boxes, occupancy, surfaces or rest faces), or the table already
  /// holds <see cref="LilMap.MaxTableCount"/> entries.
  /// </exception>
  public ushort AddEntityType(LilEntityTypeSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    CheckKey(spec.Key, nameof(spec));
    CheckText(spec.Key, "Key", nameof(spec));
    if (!MapRules.IsValidOccupancy(spec.Occupancy, isEntryZero: false))
      throw new ArgumentException($"Occupancy {spec.Occupancy} uses undefined bits, or Exact not with Body alone.", nameof(spec));
    if (spec.Box is null) throw new ArgumentException("Box is null.", nameof(spec));
    if (!MapRules.IsValidEntityTypeBox(spec.Box.Min, spec.Box.Max, spec.Occupancy, isEntryZero: false))
      throw new ArgumentException(
        Invariant($"Entity type box {spec.Box} is invalid: corners must be finite and within the coordinate limits, min at most max ") +
          Invariant($"on every axis, no more than {MapRules.MaxFootprintCells} m³, and a Body box needs volume."),
        nameof(spec));
    var inner = spec.InnerBox ?? spec.Box;
    if (!MapRules.IsValidInnerBox(spec.Box.Min, spec.Box.Max, inner.Min, inner.Max, isEntryZero: false))
      throw new ArgumentException(
        $"Entity type inner box {inner} is invalid: corners must be finite, min at most max on every axis, and within the box {spec.Box}.", nameof(spec));
    if (spec.MapCollisions is null) throw new ArgumentException("MapCollisions is null; use an empty list for none.", nameof(spec));
    if (spec.MapCollisions.Contains(null!)) throw new ArgumentException("MapCollisions has a null entry.", nameof(spec)); // callers may ignore nullability
    if (MapRules.MapCollisionProblem(spec.Box, spec.MapCollisions, isEntryZero: false) is { } collisionProblem)
      throw new ArgumentException($"The map collision boxes of entity type \"{spec.Key}\" are invalid: {collisionProblem}.", nameof(spec));
    if (spec.Surfaces is null) throw new ArgumentException("Surfaces is null; use an empty list for none.", nameof(spec));
    if (StackingRules.TypeProblem(spec.Box.Min, spec.Box.Max, spec.Occupancy, spec.Surfaces, spec.RestFaces, isEntryZero: false) is { } problem)
      throw new ArgumentException($"Entity type \"{spec.Key}\" has invalid stacking data: {problem}.", nameof(spec));
    if (spec.Holds is null) throw new ArgumentException("Holds is null; use an empty list for none.", nameof(spec));
    if (StackingRules.HoldsProblem(spec.Box.Min, spec.Box.Max, spec.Holds, isEntryZero: false) is { } holdProblem)
      throw new ArgumentException($"Entity type \"{spec.Key}\" has invalid stacking data: {holdProblem}.", nameof(spec));

    if (_entityTypesByKey.TryGetValue(spec.Key, out var existing))
    {
      var entry = Map.EntityTypes[existing];
      if (entry.Box == spec.Box && entry.InnerBox == inner && entry.MapCollisions.SequenceEqual(spec.MapCollisions) && entry.Occupancy == spec.Occupancy
        && entry.RestFaces == spec.RestFaces && entry.Surfaces.SequenceEqual(spec.Surfaces) && entry.Holds.SequenceEqual(spec.Holds))
        return existing;
      throw new InvalidOperationException(
        Invariant($"Entity type \"{spec.Key}\" already exists with different fields (box {entry.Box}, ") +
          $"inner {entry.InnerBox}, map collisions [{string.Join(", ", entry.MapCollisions)}], " +
          Invariant($"occupancy {entry.Occupancy}, {entry.Surfaces.Count} surface(s), {entry.Holds.Count} hold(s), rest faces {entry.RestFaces})."));
    }

    CheckTableRoom(Map.EntityTypes.Count, "entity type");
    var index = (ushort)Map.EntityTypes.Count;
    var key = Intern(spec.Key);
    Map.EntityTypes.Add(new LilEntityType
    {
      Id = index, Key = key, Box = spec.Box, InnerBox = inner, MapCollisions = [.. spec.MapCollisions], Occupancy = spec.Occupancy,
      Surfaces = [.. spec.Surfaces], Holds = [.. spec.Holds], RestFaces = spec.RestFaces,
    });
    _entityTypesByKey.Add(spec.Key, index);
    return index;
  }

  /// <summary>Look up a boundary type by key.</summary>
  /// <param name="key">Semantic key; upper and lower case make no difference.</param>
  /// <param name="index">Its index when found; 0 otherwise.</param>
  /// <returns><see langword="true"/> when an entry (other than entry 0) has this key.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
  public bool TryGetBoundaryType(string key, out ushort index)
  {
    index = 0;
    return _boundaryTypesByKey.TryGetValue(key, out index);
  }

  /// <summary>Look up a finish by key.</summary>
  /// <param name="key">Semantic key; upper and lower case make no difference.</param>
  /// <param name="index">Its index when found; 0 otherwise.</param>
  /// <returns><see langword="true"/> when an entry (other than entry 0) has this key.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
  public bool TryGetFinish(string key, out ushort index)
  {
    index = 0;
    return _finishesByKey.TryGetValue(key, out index);
  }

  /// <summary>Look up an entity type by key.</summary>
  /// <param name="key">Semantic key; upper and lower case make no difference.</param>
  /// <param name="index">Its index when found; 0 otherwise.</param>
  /// <returns><see langword="true"/> when an entry (other than entry 0) has this key.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
  public bool TryGetEntityType(string key, out ushort index)
  {
    index = 0;
    return _entityTypesByKey.TryGetValue(key, out index);
  }

  #endregion

  #region Helpers

  /// <summary>Reject a cell outside the coordinate limits.</summary>
  private static void CheckCellInLimits(LilPoint cell, string paramName)
  {
    if (!CoordinateLimits.IsCellInLimits(cell)) throw new ArgumentOutOfRangeException(paramName, cell, "Cell is outside the coordinate limits.");
  }

  /// <summary>Reject an invalid box or one outside the coordinate limits; <paramref name="what"/> names it in the message.</summary>
  private static void CheckBox(LilBox box, string paramName, string what = "Box")
  {
    if (!box.IsWithinLimits) throw new ArgumentException(Invariant($"{what} {box} is invalid or outside the coordinate limits."), paramName);
  }

  /// <summary>Reject an invalid face rect or one outside the coordinate limits; <paramref name="what"/> names it in the message.</summary>
  private static void CheckRect(LilFaceRect rect, string paramName, string what = "Rect")
  {
    if (!rect.IsWithinLimits) throw new ArgumentException(Invariant($"{what} {rect} is invalid or outside the coordinate limits."), paramName);
  }

  /// <summary>Get a live object of a list by id.</summary>
  /// <exception cref="ArgumentException">No such object, or it is removed.</exception>
  private static T GetLive<T>(List<T> objects, int id, string what, string paramName) where T : IMapObject
  {
    if (id <= 0 || id > objects.Count) throw new ArgumentException(Invariant($"{what} {id} does not exist."), paramName);
    var item = objects[id - 1];
    if (item.Removed) throw new ArgumentException(Invariant($"{what} {id} is removed."), paramName);
    return item;
  }

  /// <summary>Get a live space by id.</summary>
  /// <exception cref="ArgumentException">No such space, or it is removed.</exception>
  private LilSpace GetLiveSpace(int id, string paramName) => GetLive(Map.Spaces, id, "Space", paramName);

  /// <summary>Get a live area by id.</summary>
  /// <exception cref="ArgumentException">No such area, or it is removed.</exception>
  private LilMapArea GetLiveArea(int id, string paramName) => GetLive(Map.Areas, id, "Area", paramName);

  /// <summary>Whether an area has a child that is not removed.</summary>
  private bool HasLiveChildren(LilMapArea area) => Map.Areas.AnyLive(area.ChildIds);

  /// <summary>Reject an area with live children: only leaves own cells.</summary>
  private void CheckLeaf(LilMapArea area)
  {
    if (HasLiveChildren(area))
      throw new InvalidOperationException(Invariant($"Area {area.Id} has live children; only leaves own cells."));
  }

  /// <summary>Intern an optional string; <see langword="null"/> or empty gives 0.</summary>
  private int InternOptional(string? value) => string.IsNullOrEmpty(value) ? 0 : Intern(value!);

  /// <summary>Fill a key → index dictionary from a table, skipping entry 0; the lowest index wins on duplicate keys.</summary>
  private void IndexTable<T>(List<T> table, Func<T, int> keyOf, Dictionary<string, ushort> index)
  {
    for (var position = 1; position < table.Count; position++)
    {
      var key = keyOf(table[position]);
      if (key != 0) index.TryAdd(Map.Strings[key], (ushort)position);
    }
  }

  /// <summary>Reject an undefined value of a byte enum; the message reads "<paramref name="what"/> {value} is not defined."</summary>
  private static void CheckDefined<T>(T value, string what, string paramName) where T : struct, Enum
  {
    if (!EnumBytes.IsDefined(value)) throw new ArgumentException($"{what} {value} is not defined.", paramName);
  }

  /// <summary>Reject a missing or empty table key.</summary>
  private static void CheckKey(string? key, string paramName)
  {
    if (key is null) throw new ArgumentNullException(paramName, "The key must not be null.");
    if (key.Length == 0) throw new ArgumentException("The key must not be empty.", paramName);
  }

  /// <summary>
  /// Reject a text with broken Unicode (see <see cref="TextChecks.CanNormalize"/>): a map holding an unpaired surrogate
  /// can't be saved, and U+FFFE is never valid text. <see langword="null"/> passes. The message starts with
  /// <paramref name="what"/>, not with the text.
  /// </summary>
  private static void CheckText(string? value, string what, string paramName)
  {
    if (value is not null && !TextChecks.CanNormalize(value))
      throw new ArgumentException($"{what} contains a broken Unicode character (an unpaired surrogate or U+FFFE).", paramName);
  }

  /// <summary>Reject adding to a full table.</summary>
  private static void CheckTableRoom(int count, string what)
  {
    if (count >= LilMap.MaxTableCount)
      throw new InvalidOperationException(Invariant($"The {what} table is full ({LilMap.MaxTableCount} entries)."));
  }

  /// <summary>The live passage whose list (picked by <paramref name="listOf"/>) holds an id; the lowest id wins.</summary>
  private LilPassage? FindListingPassage(Func<LilPassage, List<int>> listOf, int id)
  {
    foreach (var passage in Map.Passages)
    {
      if (!passage.Removed && listOf(passage).Contains(id)) return passage;
    }
    return null;
  }

  /// <summary>Drop an id from the live passage listing it (see <see cref="FindListingPassage"/>), if any.</summary>
  private void UnlinkFromListingPassage(Func<LilPassage, List<int>> listOf, int id)
  {
    if (FindListingPassage(listOf, id) is { } listing) DropFromPassage(listing, listOf, id);
  }

  /// <summary>Drop an id from a passage's list; a realized passage goes back to planned.</summary>
  private static void DropFromPassage(LilPassage passage, Func<LilPassage, List<int>> listOf, int id)
  {
    if (!listOf(passage).Remove(id)) return;
    if (passage.State == EnPassageState.Realized) passage.State = EnPassageState.Planned;
  }

  /// <summary>Delete the pieces sourced from one opening, feature or entity, keeping the others in order; marks their chunks.</summary>
  private void DeletePieces(EnPieceSource kind, int id) =>
    Map.Pieces.RemoveAll(piece =>
    {
      if (piece.Source.Kind != kind || piece.Source.Id != id) return false;
      TouchPiece(piece);
      return true;
    });

  #endregion

  #region Chunk revisions

  /// <summary>
  /// Start a new revision: raise <see cref="LilMap.Revision"/> by 1. Later writes stamp the chunks they change with
  /// it, so a consumer can redraw only the chunks changed since the revision it last drew
  /// (<see cref="LilSpace.ChunksChangedSince"/>). Marks nothing.
  /// </summary>
  /// <returns>The new revision.</returns>
  public long BeginRevision() => ++Map.Revision;

  /// <summary>
  /// Stamp the chunk of a cell with the current revision; nothing for a chunk outside the limits (loaded maps). Checks
  /// the chunk, not the cell: the cell owning a face on plane <c>MaxCoordinate</c> is one step outside the cell limits.
  /// </summary>
  private void Touch(LilSpace space, LilPoint cell)
  {
    var key = ChunkAddressing.ChunkKeyOf(cell);
    if (ChunkAddressing.IsKeyInLimits(key)) space.MarkChunk(key, Map.Revision);
  }

  /// <summary>Stamp every chunk a box of cells reaches with the current revision; nothing for a box not within the limits (loaded maps).</summary>
  private void Touch(LilSpace space, LilBox cells)
  {
    if (cells.IsWithinLimits) space.MarkChunks(cells, Map.Revision);
  }

  /// <summary>Stamp the chunks holding a rect's faces (a face belongs to its cell on side B); a broken rect (loaded map) stamps nothing.</summary>
  private void TouchFaces(LilSpace space, LilFaceRect rect)
  {
    // Not Touch: the cells of a rect on plane MaxCoordinate lie outside the cell limits, but their chunks are valid.
    if (rect.IsWithinLimits) space.MarkChunks(rect.GetCells(EnFaceSide.B), Map.Revision);
  }

  /// <summary>
  /// Stamp the chunks of an entity's footprint cells; only its anchor's chunk when the footprint can't be computed,
  /// and nothing when its space is broken (loaded maps).
  /// </summary>
  private void TouchEntity(LilEntity entity)
  {
    if (entity.SpaceId < 1 || entity.SpaceId > Map.Spaces.Count) return;
    var space = Map.Spaces[entity.SpaceId - 1];
    var type = entity.Type >= 1 && entity.Type < Map.EntityTypes.Count ? Map.EntityTypes[entity.Type] : null;
    if (type is not null && EntityFootprint.CanCompute(entity, type)) Touch(space, EntityFootprint.Cells(entity, type));
    else Touch(space, entity.Anchor);
  }

  /// <summary>Stamp the chunk of the cell holding a piece's position; nothing for a broken space or position (loaded maps).</summary>
  private void TouchPiece(LilPiece piece)
  {
    if (piece.SpaceId < 1 || piece.SpaceId > Map.Spaces.Count || !CoordinateLimits.IsPositionInLimits(piece.Position)) return;
    var position = piece.Position;
    var space = Map.Spaces[piece.SpaceId - 1];
    var key = ChunkAddressing.ChunkKeyOf(new LilPoint((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), (int)MathF.Floor(position.Z)));
    // Stamps are only ever raised, so repeating the last one (same space, chunk and revision) changes nothing.
    if (ReferenceEquals(space, _lastPieceStamp.Space) && key == _lastPieceStamp.Key && Map.Revision == _lastPieceStamp.Revision) return;
    space.MarkChunk(key, Map.Revision);
    _lastPieceStamp = (space, key, Map.Revision);
  }

  #endregion
}
