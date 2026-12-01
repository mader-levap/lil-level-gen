using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Serialization;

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

  #region Helpers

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
