using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// Occupancy index of entity collision: which live entities hold which slots. Shared by the map editor and the
/// validator. Reservations (<see cref="EnEntityKind.Reserve"/>) conflict with everything else by slot
/// (<see cref="FindReservationConflicts"/>), except the exact ones (<see cref="EnOccupancy.Exact"/>), which
/// <see cref="ReservationRules"/> tests by their box; everything else is found here only as a candidate
/// (<see cref="FindCandidates"/>) and tested by its drawn box (<see cref="DrawnOverlapRules"/>).
/// </summary>
/// <remarks>
/// A slot may have any number of holders of either sort: reservations never conflict with each other, and entities
/// that are not reservations share slots as long as their drawn boxes don't overlap. Derived data, never stored in the
/// map. Deterministic: every query result is ordered by entity id.
/// </remarks>
internal sealed class SlotOccupancy
{
  /// <summary>The seven slots of a cell: its volume, then its faces in <see cref="EnMount"/> order.</summary>
  private static readonly EnMount[] CellSlots =
    [EnMount.None, EnMount.Floor, EnMount.Ceiling, EnMount.XMinus, EnMount.XPlus, EnMount.YMinus, EnMount.YPlus];

  /// <summary>Slot → ids of its holders that are not reservations, ascending; never an empty set.</summary>
  private readonly Dictionary<LilSlotRef, SortedSet<int>> _holders = [];

  /// <summary>Slot → ids of its reservation holders that keep whole cells, ascending; never an empty set.</summary>
  private readonly Dictionary<LilSlotRef, SortedSet<int>> _reserveHolders = [];

  /// <summary>Slot → ids of its reservation holders that keep only their box, ascending; never an empty set.</summary>
  private readonly Dictionary<LilSlotRef, SortedSet<int>> _exactHolders = [];

  /// <summary>
  /// The live entities that conflict by slot with an entity of a kind claiming slots: for a reservation, the holders
  /// that are not reservations; for anything else, the reservation holders. Each with the first shared cell, in slot
  /// order. Nothing for an exact reservation, and none of those among the holders.
  /// </summary>
  /// <param name="kind">Kind of the claiming entity.</param>
  /// <param name="occupancy">Occupancy of its type.</param>
  /// <param name="slots">Its claimed slots, as <see cref="Api.Map.EntityFootprint"/> lists them.</param>
  /// <returns>Holder id → first shared cell, in ascending holder id order; empty when nothing conflicts.</returns>
  public SortedDictionary<int, LilPoint> FindReservationConflicts(EnEntityKind kind, EnOccupancy occupancy, IReadOnlyList<LilSlotRef> slots)
  {
    var index = kind == EnEntityKind.Reserve ? _holders : _reserveHolders;
    var firstShared = new SortedDictionary<int, LilPoint>();
    if (IsExact(kind, occupancy)) return firstShared;
    foreach (var slot in slots)
    {
      if (!index.TryGetValue(slot, out var holders)) continue;
      foreach (var holder in holders)
        if (!firstShared.ContainsKey(holder)) firstShared.Add(holder, slot.Cell);
    }
    return firstShared;
  }

  /// <summary>The holders that are not reservations of any slot (volume or face) of a box of cells.</summary>
  /// <param name="spaceId">Id of the space.</param>
  /// <param name="cells">The cells; those outside the coordinate limits hold nothing.</param>
  /// <returns>Their ids, ascending.</returns>
  public SortedSet<int> FindCandidates(int spaceId, LilBox cells) => Collect(_holders, spaceId, cells);

  /// <summary>The reservation holders of any slot (volume or face) of a box of cells.</summary>
  /// <param name="spaceId">Id of the space.</param>
  /// <param name="cells">The cells; those outside the coordinate limits hold nothing.</param>
  /// <param name="onlyExact">Whether to leave out those that keep whole cells.</param>
  /// <returns>Their ids, ascending.</returns>
  public SortedSet<int> FindReservationHolders(int spaceId, LilBox cells, bool onlyExact = false)
  {
    var result = Collect(_exactHolders, spaceId, cells);
    if (!onlyExact) result.UnionWith(Collect(_reserveHolders, spaceId, cells));
    return result;
  }

  /// <summary>The holders in one index of every slot of a box of cells, ascending.</summary>
  private static SortedSet<int> Collect(Dictionary<LilSlotRef, SortedSet<int>> index, int spaceId, LilBox cells)
  {
    var result = new SortedSet<int>();
    if (index.Count == 0) return result;
    foreach (var cell in cells.Cells())
    {
      foreach (var slot in CellSlots)
        if (index.TryGetValue(new LilSlotRef(spaceId, cell, slot), out var holders)) result.UnionWith(holders);
    }
    return result;
  }

  /// <summary>Whether an entity that is not a reservation holds a slot.</summary>
  /// <param name="slot">The slot.</param>
  /// <returns>True when anything but a reservation holds it.</returns>
  public bool HasBlockingHolder(LilSlotRef slot) => _holders.ContainsKey(slot);

  /// <summary>Whether an entity is a reservation that keeps only its box clear.</summary>
  private static bool IsExact(EnEntityKind kind, EnOccupancy occupancy) => kind == EnEntityKind.Reserve && (occupancy & EnOccupancy.Exact) != 0;

  /// <summary>The index an entity belongs to.</summary>
  private Dictionary<LilSlotRef, SortedSet<int>> IndexOf(EnEntityKind kind, EnOccupancy occupancy) =>
    kind != EnEntityKind.Reserve ? _holders : IsExact(kind, occupancy) ? _exactHolders : _reserveHolders;

  /// <summary>Record an entity's slots.</summary>
  /// <param name="kind">Kind of the entity.</param>
  /// <param name="occupancy">Occupancy of its type.</param>
  /// <param name="id">Its id.</param>
  /// <param name="slots">Its claimed slots.</param>
  public void Hold(EnEntityKind kind, EnOccupancy occupancy, int id, IReadOnlyList<LilSlotRef> slots)
  {
    var index = IndexOf(kind, occupancy);
    foreach (var slot in slots)
    {
      if (!index.TryGetValue(slot, out var holders)) index.Add(slot, holders = []);
      holders.Add(id);
    }
  }

  /// <summary>Forget an entity's slots; the other holders of a slot keep it.</summary>
  /// <param name="kind">Kind of the entity.</param>
  /// <param name="occupancy">Occupancy of its type.</param>
  /// <param name="id">Its id.</param>
  /// <param name="slots">Its claimed slots.</param>
  public void Release(EnEntityKind kind, EnOccupancy occupancy, int id, IReadOnlyList<LilSlotRef> slots)
  {
    var index = IndexOf(kind, occupancy);
    foreach (var slot in slots)
    {
      if (index.TryGetValue(slot, out var holders) && holders.Remove(id) && holders.Count == 0) index.Remove(slot);
    }
  }
}
