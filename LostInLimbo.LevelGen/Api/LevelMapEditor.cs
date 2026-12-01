using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Serialization;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Api;

/// <summary>
/// The only writer of one <see cref="LilMap"/>: interns strings, creates objects and table entries, and
/// keeps ids, links and bookkeeping consistent. Used by the generator and the editor app alike.
/// </summary>
/// <remarks>
/// <para>
/// Construction checks the fundamentals and references the editor indexes with (see
/// <see cref="LevelMapValidation"/>), then rebuilds all bookkeeping from the map: the string interner,
/// the table key dictionaries and the portal index. An editor constructed on the same map continues with
/// the same ids and strings, so generation can pause and resume deterministically.
/// </para>
/// <para>
/// Every method validates its input first and throws <see cref="ArgumentException"/> (or
/// <see cref="ArgumentOutOfRangeException"/>) for bad input, or <see cref="InvalidOperationException"/>
/// for a write that would break a rule the editor owns; a rejected call changes nothing. Deterministic.
/// Not thread-safe: one editor per map at a time. Changing the map behind its back (lists by hand, a
/// second editor) makes it stale; construct a new one.
/// </para>
/// </remarks>
public sealed class LevelMapEditor
{
  #region State

  /// <summary>String → id, kept in step with <see cref="LilMap.Strings"/>.</summary>
  private readonly Dictionary<string, int> _stringIds;

  /// <summary>Key (string id) → index in <see cref="LilMap.BoundaryTypes"/>; entry 0 not included.</summary>
  private readonly Dictionary<int, ushort> _boundaryTypesByKey = [];

  /// <summary>Key (string id) → index in <see cref="LilMap.Finishes"/>; entry 0 not included.</summary>
  private readonly Dictionary<int, ushort> _finishesByKey = [];

  #endregion

  /// <summary>Wrap a map for editing, rebuilding all bookkeeping from it.</summary>
  /// <param name="map">Map to edit; usually a private copy (e.g. a session's world).</param>
  /// <param name="worldSeed">World seed (<c>CnfGeneral.Seed</c>), from which root area seeds derive.</param>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The map fails a fundamental or reference check (null lists, non-dense ids, a dangling or removed
  /// reference, an index out of range); the message names the first issue. Run
  /// <see cref="LevelMapValidation.Validate"/> to list them all.
  /// </exception>
  public LevelMapEditor(LilMap map, long worldSeed)
  {
    if (map is null) throw new ArgumentNullException(nameof(map));
    MapIntegrity.ThrowIfBroken(map, nameof(map));

    Map = map;
    WorldSeed = worldSeed;
    _stringIds = new Dictionary<string, int>(LevelMapQueries.GetStringIds(map), StringComparer.Ordinal);
    IndexTable(map.BoundaryTypes, entry => entry.Key, _boundaryTypesByKey);
    IndexTable(map.Finishes, entry => entry.Key, _finishesByKey);
    PortalIndex = new Dictionary<LilFaceSideRef, LilPortalEndRef>(LevelMapQueries.GetPortalIndex(map));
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
