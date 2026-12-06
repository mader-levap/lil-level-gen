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
/// A slot has at most one non-reservation holder (on a broken map, the first one held keeps it), but any number of
/// <see cref="EnEntityKind.Reserve"/> holders: reservations never conflict with each other, so overlapping
/// reservations add up and everything else must avoid all of them. Derived data, never stored in the map.
/// Deterministic: every query result is ordered by entity id.
/// </remarks>
internal sealed class SlotOccupancy
{
  /// <summary>Slot → id of its non-reservation holder.</summary>
  private readonly Dictionary<LilSlotRef, int> _holders = [];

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
  /// cell (in slot order).
  /// </summary>
  /// <param name="kind">Kind of the claiming entity.</param>
  /// <param name="slots">Its claimed slots, as <see cref="Api.Map.EntityFootprint.Slots"/> lists them.</param>
  /// <returns>Holder id → first shared cell, in ascending holder id order; empty when nothing conflicts.</returns>
  public SortedDictionary<int, LilPoint> FindOverlaps(EnEntityKind kind, IReadOnlyList<LilSlotRef> slots)
  {
    var firstShared = new SortedDictionary<int, LilPoint>();
    var checkReserves = Conflicts(kind, EnEntityKind.Reserve);
    foreach (var slot in slots)
    {
      if (_holders.TryGetValue(slot, out var holder)) AddFirst(firstShared, holder, slot.Cell);
      if (checkReserves && _reserveHolders.TryGetValue(slot, out var reserves))
        foreach (var reserve in reserves) AddFirst(firstShared, reserve, slot.Cell);
    }
    return firstShared;
  }

  /// <summary>Record an entity's slots. A non-reservation slot already held keeps its holder.</summary>
  /// <param name="kind">Kind of the entity.</param>
  /// <param name="id">Its id.</param>
  /// <param name="slots">Its claimed slots.</param>
  public void Hold(EnEntityKind kind, int id, IReadOnlyList<LilSlotRef> slots)
  {
    foreach (var slot in slots)
    {
      if (kind == EnEntityKind.Reserve)
      {
        if (!_reserveHolders.TryGetValue(slot, out var reserves)) _reserveHolders.Add(slot, reserves = []);
        reserves.Add(id);
      }
      else if (!_holders.ContainsKey(slot)) _holders.Add(slot, id);
    }
  }

  /// <summary>Forget an entity's slots, only where it is a holder; other reservations of a slot keep it.</summary>
  /// <param name="kind">Kind of the entity.</param>
  /// <param name="id">Its id.</param>
  /// <param name="slots">Its claimed slots.</param>
  public void Release(EnEntityKind kind, int id, IReadOnlyList<LilSlotRef> slots)
  {
    foreach (var slot in slots)
    {
      if (kind == EnEntityKind.Reserve)
      {
        if (_reserveHolders.TryGetValue(slot, out var reserves) && reserves.Remove(id) && reserves.Count == 0)
          _reserveHolders.Remove(slot);
      }
      else if (_holders.TryGetValue(slot, out var holder) && holder == id) _holders.Remove(slot);
    }
  }

  /// <summary>Add a holder with its cell unless already listed (an earlier slot was shared first).</summary>
  private static void AddFirst(SortedDictionary<int, LilPoint> firstShared, int holder, LilPoint cell)
  {
    if (!firstShared.ContainsKey(holder)) firstShared.Add(holder, cell);
  }
}
