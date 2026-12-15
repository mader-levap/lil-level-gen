using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// Occupancy index of entity collision: which live entities hold which slots. Shared by the map editor and the
/// validator, so both apply the same overlap rule (<see cref="Conflicts"/>).
/// </summary>
/// <remarks>
/// <para>
/// A slot has at most one non-reservation holder (on a broken map, the first one held keeps it), but any number of
/// <see cref="EnEntityKind.Reserve"/> holders: reservations never conflict with each other, so overlapping
/// reservations add up and everything else must avoid all of them.
/// </para>
/// <para>
/// The exception are carried entities (<see cref="LilEntity.Support"/>): those on the same root (the entity on the
/// grid at the bottom of their chain) share their slots, since they are tested against each other exactly. Such a
/// slot keeps its root and the set of its holders; anything else conflicts with every one of them.
/// </para>
/// <para>Derived data, never stored in the map. Deterministic: every query result is ordered by entity id.</para>
/// </remarks>
internal sealed class SlotOccupancy
{
  /// <summary>Slot → id of its non-reservation holder on the grid.</summary>
  private readonly Dictionary<LilSlotRef, int> _holders = [];

  /// <summary>Slot → its carried holders and their common root; never an empty set.</summary>
  private readonly Dictionary<LilSlotRef, SharedHolders> _sharedHolders = [];

  /// <summary>Slot → ids of its reservation holders, ascending; never an empty set.</summary>
  private readonly Dictionary<LilSlotRef, SortedSet<int>> _reserveHolders = [];

  /// <summary>Whether entities of two kinds conflict when they claim the same slot: always, unless both are reservations.</summary>
  /// <param name="first">Kind of one entity.</param>
  /// <param name="second">Kind of the other.</param>
  /// <returns>Whether a shared slot is an overlap.</returns>
  public static bool Conflicts(EnEntityKind first, EnEntityKind second) =>
    first != EnEntityKind.Reserve || second != EnEntityKind.Reserve;

  /// <summary>
  /// Find the live entities that would conflict with an entity of a kind claiming slots, each with the first shared
  /// cell (in slot order). Carried holders on the claimant's own root don't conflict.
  /// </summary>
  /// <param name="kind">Kind of the claiming entity.</param>
  /// <param name="root">Id of its root when it is carried; 0 when it stands on the grid.</param>
  /// <param name="slots">Its claimed slots, as <see cref="Api.Map.EntityFootprint"/> lists them.</param>
  /// <returns>Holder id → first shared cell, in ascending holder id order; empty when nothing conflicts.</returns>
  public SortedDictionary<int, LilPoint> FindOverlaps(EnEntityKind kind, int root, IReadOnlyList<LilSlotRef> slots)
  {
    var firstShared = new SortedDictionary<int, LilPoint>();
    var checkReserves = Conflicts(kind, EnEntityKind.Reserve);
    foreach (var slot in slots)
    {
      if (_holders.TryGetValue(slot, out var holder)) AddFirst(firstShared, holder, slot.Cell);
      if (_sharedHolders.TryGetValue(slot, out var shared) && (root == 0 || shared.Root != root))
        foreach (var id in shared.Ids) AddFirst(firstShared, id, slot.Cell);
      if (checkReserves && _reserveHolders.TryGetValue(slot, out var reserves))
        foreach (var reserve in reserves) AddFirst(firstShared, reserve, slot.Cell);
    }
    return firstShared;
  }

  /// <summary>Whether a non-reservation entity holds a slot: on the grid, or carried.</summary>
  /// <param name="slot">The slot.</param>
  /// <returns>True when anything but a reservation holds it.</returns>
  public bool HasBlockingHolder(LilSlotRef slot) => _holders.ContainsKey(slot) || _sharedHolders.ContainsKey(slot);

  /// <summary>
  /// Record an entity's slots. A non-reservation slot already held keeps its holders, except that a carried entity
  /// joins the holders of its own root.
  /// </summary>
  /// <param name="kind">Kind of the entity.</param>
  /// <param name="id">Its id.</param>
  /// <param name="root">Id of its root when it is carried; 0 when it stands on the grid.</param>
  /// <param name="slots">Its claimed slots.</param>
  public void Hold(EnEntityKind kind, int id, int root, IReadOnlyList<LilSlotRef> slots)
  {
    foreach (var slot in slots)
    {
      if (kind == EnEntityKind.Reserve)
      {
        if (!_reserveHolders.TryGetValue(slot, out var reserves)) _reserveHolders.Add(slot, reserves = []);
        reserves.Add(id);
        continue;
      }

      if (_holders.ContainsKey(slot)) continue;
      var hasShared = _sharedHolders.TryGetValue(slot, out var shared);
      if (root == 0)
      {
        if (!hasShared) _holders.Add(slot, id);
      }
      else if (!hasShared) _sharedHolders.Add(slot, new SharedHolders(root, id));
      else if (shared!.Root == root) shared.Ids.Add(id);
    }
  }

  /// <summary>Forget an entity's slots, only where it is a holder; the other holders of a slot keep it.</summary>
  /// <param name="kind">Kind of the entity.</param>
  /// <param name="id">Its id.</param>
  /// <param name="root">Id of its root when it is carried; 0 when it stands on the grid.</param>
  /// <param name="slots">Its claimed slots.</param>
  public void Release(EnEntityKind kind, int id, int root, IReadOnlyList<LilSlotRef> slots)
  {
    foreach (var slot in slots)
    {
      if (kind == EnEntityKind.Reserve)
      {
        if (_reserveHolders.TryGetValue(slot, out var reserves) && reserves.Remove(id) && reserves.Count == 0)
          _reserveHolders.Remove(slot);
      }
      else if (root == 0)
      {
        if (_holders.TryGetValue(slot, out var holder) && holder == id) _holders.Remove(slot);
      }
      else if (_sharedHolders.TryGetValue(slot, out var shared) && shared.Root == root && shared.Ids.Remove(id) && shared.Ids.Count == 0)
        _sharedHolders.Remove(slot);
    }
  }

  /// <summary>Add a holder with its cell unless already listed (an earlier slot was shared first).</summary>
  private static void AddFirst(SortedDictionary<int, LilPoint> firstShared, int holder, LilPoint cell)
  {
    if (!firstShared.ContainsKey(holder)) firstShared.Add(holder, cell);
  }

  /// <summary>Carried holders of one slot, all on the same root.</summary>
  private sealed class SharedHolders
  {
    /// <summary>Start with one holder.</summary>
    /// <param name="root">Id of the holders' root.</param>
    /// <param name="id">Id of the first holder.</param>
    public SharedHolders(int root, int id)
    {
      Root = root;
      Ids = [id];
    }

    /// <summary>Id of the holders' root.</summary>
    public int Root { get; }

    /// <summary>Ids of the holders, ascending.</summary>
    public SortedSet<int> Ids { get; }
  }
}
