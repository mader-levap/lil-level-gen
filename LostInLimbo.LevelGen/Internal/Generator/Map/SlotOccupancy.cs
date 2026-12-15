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
/// <para>
/// Entities on the grid whose types have <see cref="EnOccupancy.Exact"/> form one more such group,
/// <see cref="ExactGroup"/>: they share their slots with each other, and the caller tests each pair box against box
/// (<see cref="FindExactCandidates"/>).
/// </para>
/// <para>Derived data, never stored in the map. Deterministic: every query result is ordered by entity id.</para>
/// </remarks>
internal sealed class SlotOccupancy
{
  /// <summary>Slot → id of its non-reservation holder on the grid.</summary>
  private readonly Dictionary<LilSlotRef, int> _holders = [];

  /// <summary>
  /// Group of the entities on the grid that share slots exactly (<see cref="EnOccupancy.Exact"/>); carried groups are
  /// named by their root's id, which is positive.
  /// </summary>
  public const int ExactGroup = -1;

  /// <summary>
  /// The group an entity's slots belong to: its root's id when carried, <see cref="ExactGroup"/> for an exact entity
  /// on the grid that is not a reservation, else 0 (no group).
  /// </summary>
  /// <param name="kind">Kind of the entity.</param>
  /// <param name="occupancy">Occupancy of its type.</param>
  /// <param name="rootId">Id of its root when carried; 0 on the grid.</param>
  /// <returns>The group.</returns>
  public static int GroupOf(EnEntityKind kind, EnOccupancy occupancy, int rootId) =>
    rootId != 0 ? rootId : kind != EnEntityKind.Reserve && (occupancy & EnOccupancy.Exact) != 0 ? ExactGroup : 0;

  /// <summary>Slot → its grouped holders (carried on one root, or exact) and their group; never an empty set.</summary>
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
  /// cell (in slot order). Holders in the claimant's own group don't conflict (carried on its root: tested exactly by
  /// the caller; exact: see <see cref="FindExactCandidates"/>).
  /// </summary>
  /// <param name="kind">Kind of the claiming entity.</param>
  /// <param name="group">Its group (<see cref="GroupOf"/>); 0 for none.</param>
  /// <param name="slots">Its claimed slots, as <see cref="Api.Map.EntityFootprint"/> lists them.</param>
  /// <returns>Holder id → first shared cell, in ascending holder id order; empty when nothing conflicts.</returns>
  public SortedDictionary<int, LilPoint> FindOverlaps(EnEntityKind kind, int group, IReadOnlyList<LilSlotRef> slots)
  {
    var firstShared = new SortedDictionary<int, LilPoint>();
    var checkReserves = Conflicts(kind, EnEntityKind.Reserve);
    foreach (var slot in slots)
    {
      if (_holders.TryGetValue(slot, out var holder)) AddFirst(firstShared, holder, slot.Cell);
      if (_sharedHolders.TryGetValue(slot, out var shared) && (group == 0 || shared.Group != group))
        foreach (var id in shared.Ids) AddFirst(firstShared, id, slot.Cell);
      if (checkReserves && _reserveHolders.TryGetValue(slot, out var reserves))
        foreach (var reserve in reserves) AddFirst(firstShared, reserve, slot.Cell);
    }
    return firstShared;
  }

  /// <summary>
  /// The exact holders (<see cref="ExactGroup"/>) of any of the slots, each with the first shared cell (in slot order):
  /// the entities an exact claimant must be tested against box against box.
  /// </summary>
  /// <param name="slots">The claimant's slots.</param>
  /// <returns>Holder id → first shared cell, in ascending holder id order.</returns>
  public SortedDictionary<int, LilPoint> FindExactCandidates(IReadOnlyList<LilSlotRef> slots)
  {
    var firstShared = new SortedDictionary<int, LilPoint>();
    foreach (var slot in slots)
    {
      if (_sharedHolders.TryGetValue(slot, out var shared) && shared.Group == ExactGroup)
        foreach (var id in shared.Ids) AddFirst(firstShared, id, slot.Cell);
    }
    return firstShared;
  }

  /// <summary>Whether a non-reservation entity holds a slot: on the grid, or in a group (carried or exact).</summary>
  /// <param name="slot">The slot.</param>
  /// <returns>True when anything but a reservation holds it.</returns>
  public bool HasBlockingHolder(LilSlotRef slot) => _holders.ContainsKey(slot) || _sharedHolders.ContainsKey(slot);

  /// <summary>
  /// Record an entity's slots. A non-reservation slot already held keeps its holders, except that an entity in a group
  /// joins the holders of its own group.
  /// </summary>
  /// <param name="kind">Kind of the entity.</param>
  /// <param name="id">Its id.</param>
  /// <param name="group">Its group (<see cref="GroupOf"/>); 0 for none.</param>
  /// <param name="slots">Its claimed slots.</param>
  public void Hold(EnEntityKind kind, int id, int group, IReadOnlyList<LilSlotRef> slots)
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
      if (group == 0)
      {
        if (!hasShared) _holders.Add(slot, id);
      }
      else if (!hasShared) _sharedHolders.Add(slot, new SharedHolders(group, id));
      else if (shared!.Group == group) shared.Ids.Add(id);
    }
  }

  /// <summary>Forget an entity's slots, only where it is a holder; the other holders of a slot keep it.</summary>
  /// <param name="kind">Kind of the entity.</param>
  /// <param name="id">Its id.</param>
  /// <param name="group">Its group (<see cref="GroupOf"/>); 0 for none.</param>
  /// <param name="slots">Its claimed slots.</param>
  public void Release(EnEntityKind kind, int id, int group, IReadOnlyList<LilSlotRef> slots)
  {
    foreach (var slot in slots)
    {
      if (kind == EnEntityKind.Reserve)
      {
        if (_reserveHolders.TryGetValue(slot, out var reserves) && reserves.Remove(id) && reserves.Count == 0)
          _reserveHolders.Remove(slot);
      }
      else if (group == 0)
      {
        if (_holders.TryGetValue(slot, out var holder) && holder == id) _holders.Remove(slot);
      }
      else if (_sharedHolders.TryGetValue(slot, out var shared) && shared.Group == group && shared.Ids.Remove(id) && shared.Ids.Count == 0)
        _sharedHolders.Remove(slot);
    }
  }

  /// <summary>Add a holder with its cell unless already listed (an earlier slot was shared first).</summary>
  private static void AddFirst(SortedDictionary<int, LilPoint> firstShared, int holder, LilPoint cell)
  {
    if (!firstShared.ContainsKey(holder)) firstShared.Add(holder, cell);
  }

  /// <summary>Grouped holders of one slot, all in the same group (one root, or exact).</summary>
  private sealed class SharedHolders
  {
    /// <summary>Start with one holder.</summary>
    /// <param name="group">The holders' group.</param>
    /// <param name="id">Id of the first holder.</param>
    public SharedHolders(int group, int id)
    {
      Group = group;
      Ids = [id];
    }

    /// <summary>The holders' group: their root's id, or <see cref="ExactGroup"/>.</summary>
    public int Group { get; }

    /// <summary>Ids of the holders, ascending.</summary>
    public SortedSet<int> Ids { get; }
  }
}
