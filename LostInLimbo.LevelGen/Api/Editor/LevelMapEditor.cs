using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Serialization;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Api.Editor;

/// <summary>
/// The only writer of one <see cref="LilMap"/>: interns strings, creates objects and table entries, and
/// keeps ids, links and bookkeeping consistent. Used by the generator and the editor app alike.
/// </summary>
/// <remarks>
/// <para>
/// Construction checks the fundamentals and references the editor indexes with (see
/// <see cref="LevelMapValidation"/>), then rebuilds all bookkeeping from the map: the string interner,
/// the table key dictionaries, the portal index, the POI ids of live entities and the bounds counts. It rewrites the stored
/// <c>Bounds</c> of every area and space from the grids, so bounds left stale by hand edits are repaired.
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
/// </remarks>
public sealed partial class LevelMapEditor
{
  #region State

  /// <summary>String → id, kept in step with <see cref="LilMap.Strings"/>.</summary>
  private readonly Dictionary<string, int> _stringIds;

  /// <summary>Key (string id) → index in <see cref="LilMap.BoundaryTypes"/>; entry 0 not included.</summary>
  private readonly Dictionary<int, ushort> _boundaryTypesByKey = [];

  /// <summary>Key (string id) → index in <see cref="LilMap.Finishes"/>; entry 0 not included.</summary>
  private readonly Dictionary<int, ushort> _finishesByKey = [];

  /// <summary>Per-layer counts keeping area and space bounds tight.</summary>
  private readonly BoundsTracker _bounds;

  /// <summary>POI ids realized by live entities.</summary>
  private readonly HashSet<Guid> _poiIds = [];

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
    PortalIndex = new Dictionary<LilFaceSideRef, LilPortalEndRef>(LevelMapQueries.GetPortalIndex(map));
    foreach (var entity in map.Entities)
    {
      if (!entity.Removed && entity.PoiId is { } poiId) _poiIds.Add(poiId);
    }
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
  public int Intern(string value)
  {
    if (value is null) throw new ArgumentNullException(nameof(value));
    if (_stringIds.TryGetValue(value, out var id)) return id;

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
  /// the same key with identical fields returns the existing index.
  /// </summary>
  /// <param name="spec">The boundary type.</param>
  /// <returns>Its index in <see cref="LilMap.BoundaryTypes"/> (never 0).</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> or its key is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The key is empty, the kind is <see cref="EnBoundaryKind.None"/> or undefined, a flag bit is undefined,
  /// or the thickness is not finite with 0 &lt; thickness &lt; 1.
  /// </exception>
  /// <exception cref="InvalidOperationException">
  /// The key exists with different fields, or the table already holds <see cref="LilMap.MaxTableCount"/> entries.
  /// </exception>
  public ushort AddBoundaryType(LilBoundaryTypeSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    CheckKey(spec.Key, nameof(spec));
    if (spec.Kind == EnBoundaryKind.None || !EnumBytes<EnBoundaryKind>.IsDefined((byte)spec.Kind))
      throw new ArgumentException($"Boundary kind {spec.Kind} is not allowed; None is reserved for entry 0.", nameof(spec));
    if (!EnumBytes<EnBoundaryFlags>.HasOnlyDefinedBits((byte)spec.Flags))
      throw new ArgumentException($"Boundary flags {spec.Flags} use undefined bits.", nameof(spec));
    if (!float.IsFinite(spec.Thickness) || spec.Thickness <= 0f || spec.Thickness >= 1f)
      throw new ArgumentException($"Boundary thickness {spec.Thickness} must be finite, greater than 0 and less than 1 m.", nameof(spec));

    if (TryGetStringId(spec.Key, out var key) && _boundaryTypesByKey.TryGetValue(key, out var existing))
    {
      var entry = Map.BoundaryTypes[existing];
      if (entry.Kind == spec.Kind && entry.Flags == spec.Flags && entry.Thickness.Equals(spec.Thickness)) return existing;
      throw new InvalidOperationException(
        $"Boundary type \"{spec.Key}\" already exists with different fields (kind {entry.Kind}, flags {entry.Flags}, thickness {entry.Thickness}).");
    }

    CheckTableRoom(Map.BoundaryTypes.Count, "boundary type");
    var index = (ushort)Map.BoundaryTypes.Count;
    key = Intern(spec.Key);
    Map.BoundaryTypes.Add(new LilBoundaryType { Id = index, Kind = spec.Kind, Flags = spec.Flags, Thickness = spec.Thickness, Key = key });
    _boundaryTypesByKey.Add(key, index);
    return index;
  }

  /// <summary>Add a finish, or find the one with the same key already in the table.</summary>
  /// <param name="key">Semantic key, e.g. "plaster.white"; non-empty.</param>
  /// <returns>Its index in <see cref="LilMap.Finishes"/> (never 0).</returns>
  /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException"><paramref name="key"/> is empty.</exception>
  /// <exception cref="InvalidOperationException">The table already holds <see cref="LilMap.MaxTableCount"/> entries.</exception>
  public ushort AddFinish(string key)
  {
    CheckKey(key, nameof(key));
    if (TryGetFinish(key, out var existing)) return existing;

    CheckTableRoom(Map.Finishes.Count, "finish");
    var index = (ushort)Map.Finishes.Count;
    var keyId = Intern(key);
    Map.Finishes.Add(new LilFinish { Id = index, Key = keyId });
    _finishesByKey.Add(keyId, index);
    return index;
  }

  /// <summary>Look up a boundary type by key.</summary>
  /// <param name="key">Semantic key.</param>
  /// <param name="index">Its index when found; 0 otherwise.</param>
  /// <returns><see langword="true"/> when an entry (other than entry 0) has this key.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
  public bool TryGetBoundaryType(string key, out ushort index)
  {
    index = 0;
    return TryGetStringId(key, out var keyId) && _boundaryTypesByKey.TryGetValue(keyId, out index);
  }

  /// <summary>Look up a finish by key.</summary>
  /// <param name="key">Semantic key.</param>
  /// <param name="index">Its index when found; 0 otherwise.</param>
  /// <returns><see langword="true"/> when an entry (other than entry 0) has this key.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
  public bool TryGetFinish(string key, out ushort index)
  {
    index = 0;
    return TryGetStringId(key, out var keyId) && _finishesByKey.TryGetValue(keyId, out index);
  }

  #endregion

  #region Spaces

  /// <summary>Add an empty space (a new coordinate frame with its own grids).</summary>
  /// <returns>Its id (<c>Count + 1</c>).</returns>
  public int AddSpace()
  {
    var id = Map.Spaces.Count + 1;
    Map.Spaces.Add(new LilSpace { Id = id });
    return id;
  }

  #endregion

  #region Geometry and ownership

  /// <summary>Write one cell, keeping the space's bounds tight.</summary>
  /// <remarks>Feature cells are written only by features; a cell of a feature can't be overwritten (remove the feature first).</remarks>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="cell">Cell coordinates within the coordinate limits.</param>
  /// <param name="value">New cell: canonical, not <see cref="EnCellFill.Feature"/>, material within the finish table.</param>
  /// <exception cref="ArgumentException">The space is unknown or removed, or the cell is not canonical or is a feature cell.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The cell lies outside the coordinate limits, or the material outside the finish table.</exception>
  /// <exception cref="InvalidOperationException">The cell currently belongs to a feature.</exception>
  public void SetCell(int spaceId, LilPoint cell, LilCell value)
  {
    var space = GetLiveSpace(spaceId, nameof(spaceId));
    CheckCellInLimits(cell, nameof(cell));
    CheckCellValue(value, nameof(value));
    var current = space.GetCell(cell);
    CheckNotFeature(current, cell);
    WriteCellTracked(space, cell, current, value);
  }

  /// <summary>Write every cell of a box, keeping the space's bounds tight.</summary>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="box">Box within the coordinate limits.</param>
  /// <param name="value">New cell; see <see cref="SetCell"/>.</param>
  /// <exception cref="ArgumentException">The space is unknown or removed, the box is invalid or outside the limits, or the cell is not canonical or is a feature cell.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The material lies outside the finish table.</exception>
  /// <exception cref="InvalidOperationException">A cell of the box belongs to a feature.</exception>
  public void FillCells(int spaceId, LilBox box, LilCell value)
  {
    var space = GetLiveSpace(spaceId, nameof(spaceId));
    CheckBox(box, nameof(box));
    CheckCellValue(value, nameof(value));
    ForEachCellIn(box, cell => CheckNotFeature(space.GetCell(cell), cell));

    // Everything is checked; from here on the call only writes.
    ForEachCellIn(box, cell => WriteCellTracked(space, cell, space.GetCell(cell), value));
  }

  /// <summary>Write one face's boundary type and finishes. Faces never change bounds.</summary>
  /// <remarks>Openings are stamped and cleared only by opening methods, so <paramref name="value"/> keeps the face's current opening.</remarks>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="face">Face within the coordinate limits (planes up to <c>MaxCoordinate</c>).</param>
  /// <param name="value">New face: table indices in range, <see cref="LilFace.Opening"/> equal to the face's current one.</param>
  /// <exception cref="ArgumentException">The space is unknown or removed, or <paramref name="value"/> changes the face's opening.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The face lies outside the limits or has an undefined axis, or a table index is out of range.</exception>
  public void SetFace(int spaceId, LilFaceRef face, LilFace value)
  {
    var space = GetLiveSpace(spaceId, nameof(spaceId));
    LilSpace.CheckAxis(face.Axis, nameof(face));
    if (!face.IsWithinLimits) throw new ArgumentOutOfRangeException(nameof(face), face, "Face is outside the coordinate limits.");
    CheckFaceValue(value, nameof(value));
    CheckSameOpening(space.GetFace(face), value, face);
    space.WriteFace(face, value);
  }

  /// <summary>Write every face of a rect; see <see cref="SetFace"/>.</summary>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="rect">Rect within the coordinate limits.</param>
  /// <param name="value">New face; its opening must equal every face's current one.</param>
  /// <exception cref="ArgumentException">The space is unknown or removed, the rect is invalid, has an undefined axis or lies outside the limits, or <paramref name="value"/> changes a face's opening.</exception>
  /// <exception cref="ArgumentOutOfRangeException">A table index is out of range.</exception>
  public void FillFaces(int spaceId, LilFaceRect rect, LilFace value)
  {
    var space = GetLiveSpace(spaceId, nameof(spaceId));
    if (!rect.IsWithinLimits) throw new ArgumentException("Rect is invalid or outside the coordinate limits.", nameof(rect));
    CheckFaceValue(value, nameof(value));
    foreach (var face in rect.Faces()) CheckSameOpening(space.GetFace(face), value, face);
    space.FillFaces(rect, value);
  }

  /// <summary>
  /// Set the owner of one cell: the single ownership write. Keeps the bounds of the old and new owner, their
  /// ancestors in this space, and the space tight.
  /// </summary>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="cell">Cell coordinates within the coordinate limits.</param>
  /// <param name="areaId">0 (free void), or a live leaf area of this space.</param>
  /// <exception cref="ArgumentException">The space or area is unknown or removed, or the area lies in another space.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The cell lies outside the coordinate limits.</exception>
  /// <exception cref="InvalidOperationException">The area has live children (only leaves own cells).</exception>
  public void SetOwner(int spaceId, LilPoint cell, int areaId)
  {
    var space = GetLiveSpace(spaceId, nameof(spaceId));
    CheckCellInLimits(cell, nameof(cell));
    CheckOwner(spaceId, areaId);
    WriteOwnerTracked(space, cell, areaId);
  }

  /// <summary>Set the owner of every cell of a box; see <see cref="SetOwner"/>.</summary>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="box">Box within the coordinate limits.</param>
  /// <param name="areaId">0 (free void), or a live leaf area of this space.</param>
  /// <exception cref="ArgumentException">The space or area is unknown or removed, the area lies in another space, or the box is invalid or outside the limits.</exception>
  /// <exception cref="InvalidOperationException">The area has live children.</exception>
  public void FillOwners(int spaceId, LilBox box, int areaId)
  {
    var space = GetLiveSpace(spaceId, nameof(spaceId));
    CheckBox(box, nameof(box));
    CheckOwner(spaceId, areaId);
    ForEachCellIn(box, cell => WriteOwnerTracked(space, cell, areaId));
  }

  /// <summary>Write a checked cell and update the space's in-use counts.</summary>
  private void WriteCellTracked(LilSpace space, LilPoint cell, LilCell current, LilCell value)
  {
    if (current == value) return;
    var owned = space.GetOwner(cell) != 0;
    space.WriteCell(cell, value);
    _bounds.UpdateInUse(space, cell, current.Fill != EnCellFill.Empty || owned, value.Fill != EnCellFill.Empty || owned);
  }

  /// <summary>Write a checked owner and update the area and space counts.</summary>
  private void WriteOwnerTracked(LilSpace space, LilPoint cell, int areaId)
  {
    var current = space.GetOwner(cell);
    if (current == areaId) return;
    var filled = space.GetCell(cell).Fill != EnCellFill.Empty;
    _bounds.ChangeOwner(space.Id, cell, current, areaId);
    space.WriteOwner(cell, areaId);
    _bounds.UpdateInUse(space, cell, filled || current != 0, filled || areaId != 0);
  }

  /// <summary>Reject a cell value the editor can't write.</summary>
  private void CheckCellValue(LilCell value, string paramName)
  {
    if (!value.IsCanonical) throw new ArgumentException($"Cell {value} is not canonical.", paramName);
    if (value.Fill == EnCellFill.Feature) throw new ArgumentException("Feature cells are written only by features.", paramName);
    if (value.Material >= Map.Finishes.Count)
      throw new ArgumentOutOfRangeException(paramName, value.Material, $"Material {value.Material} is outside the finish table ({Map.Finishes.Count} entries).");
  }

  /// <summary>Reject a face value with a table index out of range.</summary>
  private void CheckFaceValue(LilFace value, string paramName)
  {
    if (value.BoundaryType >= Map.BoundaryTypes.Count)
      throw new ArgumentOutOfRangeException(paramName, value.BoundaryType, $"Boundary type {value.BoundaryType} is outside the table ({Map.BoundaryTypes.Count} entries).");
    if (value.FinishA >= Map.Finishes.Count || value.FinishB >= Map.Finishes.Count)
      throw new ArgumentOutOfRangeException(paramName, value, $"A finish of {value} is outside the finish table ({Map.Finishes.Count} entries).");
  }

  /// <summary>Reject an owner that is not 0 or a live leaf of the space.</summary>
  private void CheckOwner(int spaceId, int areaId)
  {
    if (areaId == 0) return;
    var area = GetLiveArea(areaId, nameof(areaId));
    if (area.SpaceId != spaceId)
      throw new ArgumentException($"Area {areaId} lies in space {area.SpaceId}, not {spaceId}.", nameof(areaId));
    if (HasLiveChildren(area))
      throw new InvalidOperationException($"Area {areaId} has live children; only leaves own cells.");
  }

  /// <summary>Reject overwriting a feature's cell.</summary>
  private static void CheckNotFeature(LilCell current, LilPoint cell)
  {
    if (current.Fill == EnCellFill.Feature)
      throw new InvalidOperationException($"Cell ({cell.X}, {cell.Y}, {cell.Z}) belongs to feature {current.Feature}; remove the feature first.");
  }

  /// <summary>Reject a face write that would stamp or clear an opening.</summary>
  private static void CheckSameOpening(LilFace current, LilFace value, LilFaceRef face)
  {
    if (current.Opening != value.Opening)
      throw new ArgumentException(
        $"Face ({face.Cell.X}, {face.Cell.Y}, {face.Cell.Z}, {face.Axis}) has opening {current.Opening}; face writes keep it (got {value.Opening}).", "value");
  }

  /// <summary>Reject a cell outside the coordinate limits.</summary>
  private static void CheckCellInLimits(LilPoint cell, string paramName)
  {
    if (!CoordinateLimits.IsCellInLimits(cell)) throw new ArgumentOutOfRangeException(paramName, cell, "Cell is outside the coordinate limits.");
  }

  /// <summary>Reject an invalid box or one outside the coordinate limits.</summary>
  private static void CheckBox(LilBox box, string paramName)
  {
    if (!box.IsWithinLimits) throw new ArgumentException("Box is invalid or outside the coordinate limits.", paramName);
  }

  /// <summary>Visit every cell of a valid box in (Z, Y, X) order.</summary>
  private static void ForEachCellIn(LilBox box, Action<LilPoint> visit)
  {
    var max = box.Max;
    for (var z = box.Min.Z; z < max.Z; z++)
      for (var y = box.Min.Y; y < max.Y; y++)
        for (var x = box.Min.X; x < max.X; x++)
          visit(new LilPoint(x, y, z));
  }

  #endregion

  #region Areas

  /// <summary>
  /// Add an area to the tree. It starts <see cref="EnAreaState.Planned"/>; a <see cref="EnAreaState.Planned"/>
  /// parent becomes <see cref="EnAreaState.Expanded"/>.
  /// </summary>
  /// <remarks>
  /// The editor sets <c>Id = Count + 1</c>, <c>Depth</c> (parent's + 1, roots 0), appends the id to the
  /// parent's <see cref="LilMapArea.ChildIds"/>, and derives the seed from the position, never from the id:
  /// a root from the world seed and its index among roots (removed roots included), a child from its
  /// parent's seed and its index in the parent's <see cref="LilMapArea.ChildIds"/> (removed children
  /// included). Strings are interned; tags are stored sorted by string id, graph node ids by
  /// <see cref="Guid.CompareTo(Guid)"/>.
  /// </remarks>
  /// <param name="spec">The area.</param>
  /// <returns>Its id.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The space or a non-zero parent is unknown or removed, the role is undefined, a list is
  /// <see langword="null"/>, a tag is <see langword="null"/>, empty or repeated, or a graph node id is
  /// empty or repeated.
  /// </exception>
  /// <exception cref="InvalidOperationException">The parent is <see cref="EnAreaState.Finalized"/> (reset it first).</exception>
  public int AddArea(LilAreaSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    GetLiveSpace(spec.SpaceId, nameof(spec));
    var parent = spec.ParentId == 0 ? null : GetLiveArea(spec.ParentId, nameof(spec));
    if (parent is { State: EnAreaState.Finalized })
      throw new InvalidOperationException($"Area {parent.Id} is finalized; reset it before adding children.");
    if (!EnumBytes<EnAreaRole>.IsDefined((byte)spec.Role))
      throw new ArgumentException($"Area role {spec.Role} is not defined.", nameof(spec));
    CheckTags(spec.Tags, nameof(spec));
    var nodeIds = SortedNodeIds(spec.GraphNodeIds, nameof(spec));

    // Everything is checked; from here on the call only writes.
    var tags = new List<int>(spec.Tags.Count);
    foreach (var tag in spec.Tags) tags.Add(Intern(tag));
    tags.Sort();

    var id = Map.Areas.Count + 1;
    var area = new LilMapArea
    {
      Id = id,
      ParentId = spec.ParentId,
      Depth = parent is null ? 0 : parent.Depth + 1,
      Priority = spec.Priority,
      SpaceId = spec.SpaceId,
      Role = spec.Role,
      Theme = InternOptional(spec.Theme),
      Subtheme = InternOptional(spec.Subtheme),
      Zone = InternOptional(spec.Zone),
      Builder = InternOptional(spec.Builder),
      Seed = parent is null
        ? SeedDerivation.Derive(WorldSeed, SeedChannels.Map, CountRoots())
        : SeedDerivation.Derive(parent.Seed, parent.ChildIds.Count),
      Tags = tags,
      GraphNodeIds = nodeIds,
      State = EnAreaState.Planned,
    };
    Map.Areas.Add(area);

    if (parent is not null)
    {
      parent.ChildIds.Add(id);
      if (parent.State == EnAreaState.Planned) parent.State = EnAreaState.Expanded;
    }

    return id;
  }

  /// <summary>Mark a planned leaf as done: <see cref="EnAreaState.Planned"/> → <see cref="EnAreaState.Finalized"/>.</summary>
  /// <param name="id">Id of a live area.</param>
  /// <exception cref="ArgumentException"><paramref name="id"/> names no live area.</exception>
  /// <exception cref="InvalidOperationException">The area is not <see cref="EnAreaState.Planned"/>, or it has live children.</exception>
  public void FinalizeArea(int id)
  {
    var area = GetLiveArea(id, nameof(id));
    if (area.State != EnAreaState.Planned)
      throw new InvalidOperationException($"Area {id} is {area.State}; only a planned area can be finalized.");
    if (HasLiveChildren(area))
      throw new InvalidOperationException($"Area {id} has live children; only a leaf can be finalized.");
    area.State = EnAreaState.Finalized;
  }

  /// <summary>
  /// Return an area without live children to <see cref="EnAreaState.Planned"/>, for re-expansion (its old
  /// children removed first) or for subdividing a finalized leaf.
  /// </summary>
  /// <param name="id">Id of a live area.</param>
  /// <exception cref="ArgumentException"><paramref name="id"/> names no live area.</exception>
  /// <exception cref="InvalidOperationException">The area has live children.</exception>
  public void ResetArea(int id)
  {
    var area = GetLiveArea(id, nameof(id));
    if (HasLiveChildren(area))
      throw new InvalidOperationException($"Area {id} has live children; remove them before resetting it.");
    area.State = EnAreaState.Planned;
  }

  /// <summary>
  /// Hand a parent's cells to its children by the default fill rule: each child claims boxes, a child
  /// overrides its parent, and where claims overlap the higher <see cref="LilMapArea.Priority"/> wins, ties
  /// going to the lower id.
  /// </summary>
  /// <remarks>
  /// <para>
  /// Every claimed cell goes to the winning claim, whoever owned it before: free void (growth), the parent,
  /// or any other area, whose bounds shrink accordingly. Avoiding other areas' cells is up to the builders
  /// and morphers making the claims. Cells the parent owned that no claim covers become free (owner 0); to
  /// keep a gap owned, give it to a <see cref="EnAreaRole.Reserved"/> child.
  /// </para>
  /// <para>
  /// Every change goes through the same bookkeeping as <see cref="SetOwner"/>, so bounds stay tight. The
  /// result does not depend on the order of <paramref name="claims"/>.
  /// </para>
  /// </remarks>
  /// <param name="parentId">Id of a live area; its cells lie in its own space.</param>
  /// <param name="claims">Boxes claimed by live leaf children of the parent in the parent's space.</param>
  /// <exception cref="ArgumentNullException"><paramref name="claims"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The parent is unknown or removed, its space is removed, or a claim names an area that is unknown,
  /// removed, not a child of the parent or in another space, or has a box that is invalid or outside the limits.
  /// </exception>
  /// <exception cref="InvalidOperationException">A claiming child has live children (only leaves own cells).</exception>
  public void FillChildren(int parentId, IReadOnlyList<LilOwnerClaim> claims)
  {
    var parent = GetLiveArea(parentId, nameof(parentId));
    if (claims is null) throw new ArgumentNullException(nameof(claims));
    var space = GetLiveSpace(parent.SpaceId, nameof(parentId));
    foreach (var claim in claims)
    {
      var child = GetLiveArea(claim.AreaId, nameof(claims));
      if (child.ParentId != parentId)
        throw new ArgumentException($"Area {child.Id} is not a child of area {parentId}.", nameof(claims));
      if (child.SpaceId != parent.SpaceId)
        throw new ArgumentException($"Area {child.Id} lies in space {child.SpaceId}, not in its parent's space {parent.SpaceId}.", nameof(claims));
      if (HasLiveChildren(child))
        throw new InvalidOperationException($"Area {child.Id} has live children; only leaves own cells.");
      CheckBox(claim.Box, nameof(claims));
    }

    // New owner per affected cell. The winner order (priority, then id) is total, so claim order never matters.
    var targets = new Dictionary<LilPoint, int>();
    if (parent.Bounds is { } parentBox)
    {
      space.ForEachOwner(parentBox, (cell, owner) =>
      {
        if (owner == parentId) targets[cell] = 0;
      });
    }

    foreach (var claim in claims)
    {
      var claimant = Map.Areas[claim.AreaId - 1];
      ForEachCellIn(claim.Box, cell =>
      {
        if (targets.TryGetValue(cell, out var best) && best != 0 && !Wins(claimant, Map.Areas[best - 1])) return;
        targets[cell] = claimant.Id;
      });
    }

    // Everything is decided; write in cell order (bookkeeping is order-independent, but this keeps runs identical).
    var cells = new List<LilPoint>(targets.Keys);
    cells.Sort(ChunkAddressing.KeyComparer);
    foreach (var cell in cells) WriteOwnerTracked(space, cell, targets[cell]);
  }

  /// <summary>Whether <paramref name="candidate"/> beats <paramref name="current"/> in the default fill rule.</summary>
  private static bool Wins(LilMapArea candidate, LilMapArea current) =>
    candidate.Priority > current.Priority || (candidate.Priority == current.Priority && candidate.Id < current.Id);

  #endregion

  #region Helpers

  /// <summary>Get a live space by id.</summary>
  /// <exception cref="ArgumentException">No such space, or it is removed.</exception>
  private LilSpace GetLiveSpace(int id, string paramName)
  {
    if (id <= 0 || id > Map.Spaces.Count) throw new ArgumentException($"Space {id} does not exist.", paramName);
    var space = Map.Spaces[id - 1];
    if (space.Removed) throw new ArgumentException($"Space {id} is removed.", paramName);
    return space;
  }

  /// <summary>Get a live area by id.</summary>
  /// <exception cref="ArgumentException">No such area, or it is removed.</exception>
  private LilMapArea GetLiveArea(int id, string paramName)
  {
    if (id <= 0 || id > Map.Areas.Count) throw new ArgumentException($"Area {id} does not exist.", paramName);
    var area = Map.Areas[id - 1];
    if (area.Removed) throw new ArgumentException($"Area {id} is removed.", paramName);
    return area;
  }

  /// <summary>Whether an area has a child that is not removed.</summary>
  private bool HasLiveChildren(LilMapArea area)
  {
    foreach (var childId in area.ChildIds)
    {
      if (!Map.Areas[childId - 1].Removed) return true;
    }
    return false;
  }

  /// <summary>Number of root areas, removed ones included: the index of the next root.</summary>
  private int CountRoots()
  {
    var roots = 0;
    foreach (var area in Map.Areas)
    {
      if (area.ParentId == 0) roots++;
    }
    return roots;
  }

  /// <summary>Intern an optional string; <see langword="null"/> or empty gives 0.</summary>
  private int InternOptional(string? value) => string.IsNullOrEmpty(value) ? 0 : Intern(value!);

  /// <summary>Reject a null tag list, null or empty tags and repeated tags.</summary>
  private static void CheckTags(IReadOnlyList<string>? tags, string paramName)
  {
    if (tags is null) throw new ArgumentException("The tag list must not be null.", paramName);
    var seen = new HashSet<string>(StringComparer.Ordinal);
    foreach (var tag in tags)
    {
      if (string.IsNullOrEmpty(tag)) throw new ArgumentException("Tags must not be null or empty.", paramName);
      if (!seen.Add(tag)) throw new ArgumentException($"Tag \"{tag}\" is repeated.", paramName);
    }
  }

  /// <summary>Copy graph node ids sorted, rejecting a null list, empty ids and repeats.</summary>
  private static List<Guid> SortedNodeIds(IReadOnlyList<Guid>? nodeIds, string paramName)
  {
    if (nodeIds is null) throw new ArgumentException("The graph node id list must not be null.", paramName);
    var sorted = new List<Guid>(nodeIds);
    sorted.Sort();
    for (var index = 0; index < sorted.Count; index++)
    {
      if (sorted[index] == Guid.Empty) throw new ArgumentException("Graph node ids must not be empty.", paramName);
      if (index > 0 && sorted[index] == sorted[index - 1])
        throw new ArgumentException($"Graph node id {sorted[index]} is repeated.", paramName);
    }
    return sorted;
  }

  /// <summary>Fill a key → index dictionary from a table, skipping entry 0; the lowest index wins on duplicate keys.</summary>
  private static void IndexTable<T>(List<T> table, Func<T, int> keyOf, Dictionary<int, ushort> index)
  {
    for (var position = 1; position < table.Count; position++)
    {
      var key = keyOf(table[position]);
      if (key != 0 && !index.ContainsKey(key)) index.Add(key, (ushort)position);
    }
  }

  /// <summary>Reject a missing or empty table key.</summary>
  private static void CheckKey(string? key, string paramName)
  {
    if (key is null) throw new ArgumentNullException(paramName, "The key must not be null.");
    if (key.Length == 0) throw new ArgumentException("The key must not be empty.", paramName);
  }

  /// <summary>Reject adding to a full table.</summary>
  private static void CheckTableRoom(int count, string what)
  {
    if (count >= LilMap.MaxTableCount)
      throw new InvalidOperationException($"The {what} table is full ({LilMap.MaxTableCount} entries).");
  }

  #endregion
}
