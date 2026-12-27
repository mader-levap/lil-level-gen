using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>
/// Tests of <see cref="SlotOccupancy"/>: reservation conflicts by slot, candidates for the drawn-box test, and
/// holding/releasing slots by kind.
/// </summary>
public sealed class SlotOccupancyTests
{
  /// <summary>The volume slot of cell (1, 2, 0) in space 1.</summary>
  private static readonly LilSlotRef Volume = new(1, new LilPoint(1, 2, 0), EnMount.None);

  /// <summary>The floor slot of the same cell.</summary>
  private static readonly LilSlotRef Floor = new(1, new LilPoint(1, 2, 0), EnMount.Floor);

  /// <summary>The cell of <see cref="Volume"/> as a box.</summary>
  private static readonly LilBox Cell = new(new LilPoint(1, 2, 0), new LilPoint(1, 1, 1));

  #region Reservations

  [Fact]
  public void FindReservationConflicts_ReservationAndProp_EachMeetsOnlyTheOtherSort()
  {
    // Arrange: Reservations 4 and 2 on the volume, prop 3 on the floor.
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Reserve, EnOccupancy.Body, 4, [Volume]);
    occupancy.Hold(EnEntityKind.Reserve, EnOccupancy.Body, 2, [Volume]);
    occupancy.Hold(EnEntityKind.Prop, EnOccupancy.Body, 3, [Floor]);

    // Act: What a prop and a reservation claiming both slots conflict with by slot.
    var forProp = occupancy.FindReservationConflicts(EnEntityKind.Prop, EnOccupancy.Body, [Volume, Floor]);
    var forReserve = occupancy.FindReservationConflicts(EnEntityKind.Reserve, EnOccupancy.Body, [Volume, Floor]);

    // Assert: The prop meets both reservations, ascending; the reservation only the prop, at the floor's cell.
    Assert.True(forProp.Keys.SequenceEqual([2, 4]), $"Prop conflicts: {string.Join(", ", forProp.Keys)}.");
    Assert.True(forReserve.Keys.SequenceEqual([3]) && forReserve[3] == Floor.Cell, $"Reservation conflicts: {string.Join(", ", forReserve.Keys)}.");
  }

  [Fact]
  public void FindReservationConflicts_TwoProps_NeverConflictBySlot()
  {
    // Arrange: Prop 1 on the volume.
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Prop, EnOccupancy.Body, 1, [Volume]);

    // Act: Another prop claims the volume.
    var conflicts = occupancy.FindReservationConflicts(EnEntityKind.Prop, EnOccupancy.Body, [Volume]);

    // Assert: Left to the drawn-box test.
    Assert.True(conflicts.Count == 0, "Props don't conflict by slot.");
  }

  [Fact]
  public void Release_OneReservation_KeepsTheOther()
  {
    // Arrange: Two reservations of the volume.
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Reserve, EnOccupancy.Body, 1, [Volume]);
    occupancy.Hold(EnEntityKind.Reserve, EnOccupancy.Body, 2, [Volume]);

    // Act: Release the first.
    occupancy.Release(EnEntityKind.Reserve, EnOccupancy.Body, 1, [Volume]);

    // Assert: Only the second is left; after releasing it, nothing.
    Assert.True(occupancy.FindReservationConflicts(EnEntityKind.Prop, EnOccupancy.Body, [Volume]).Keys.SequenceEqual([2]), "Reservation 2 is left.");
    occupancy.Release(EnEntityKind.Reserve, EnOccupancy.Body, 2, [Volume]);
    Assert.True(occupancy.FindReservationConflicts(EnEntityKind.Prop, EnOccupancy.Body, [Volume]).Count == 0, "No reservation is left.");
  }

  #endregion

  #region Candidates

  [Fact]
  public void FindCandidates_EverySlotOfTheCells_NonReservationsAscending()
  {
    // Arrange: Props 5 and 3 share the volume, prop 7 the floor, reservation 1 the volume; prop 9 in another cell.
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Prop, EnOccupancy.Body, 5, [Volume]);
    occupancy.Hold(EnEntityKind.Prop, EnOccupancy.Body, 3, [Volume]);
    occupancy.Hold(EnEntityKind.Prop, EnOccupancy.Body, 7, [Floor]);
    occupancy.Hold(EnEntityKind.Reserve, EnOccupancy.Body, 1, [Volume]);
    occupancy.Hold(EnEntityKind.Prop, EnOccupancy.Body, 9, [new LilSlotRef(1, new LilPoint(4, 4, 0), EnMount.None)]);

    // Act: List the candidates of the cell in space 1, and in space 2.
    var candidates = occupancy.FindCandidates(1, Cell);
    var otherSpace = occupancy.FindCandidates(2, Cell);

    // Assert: Volume and face holders of the cell, not the reservation nor the far prop; nothing in another space.
    Assert.True(candidates.SequenceEqual([3, 5, 7]), $"Candidates: {string.Join(", ", candidates)}.");
    Assert.True(otherSpace.Count == 0, "Another space holds nothing.");
  }

  [Fact]
  public void FindReservationHolders_EverySlotOfTheCells_ReservationsAscending()
  {
    // Arrange: Reservations 6 and 2 share the volume, reservation 4 the floor and the volume, prop 3 the volume;
    // reservation 8 in another cell.
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Reserve, EnOccupancy.Body, 6, [Volume]);
    occupancy.Hold(EnEntityKind.Reserve, EnOccupancy.Body, 2, [Volume]);
    occupancy.Hold(EnEntityKind.Reserve, EnOccupancy.Body, 4, [Floor, Volume]);
    occupancy.Hold(EnEntityKind.Prop, EnOccupancy.Body, 3, [Volume]);
    occupancy.Hold(EnEntityKind.Reserve, EnOccupancy.Body, 8, [new LilSlotRef(1, new LilPoint(4, 4, 0), EnMount.None)]);

    // Act: List the reservations of the cell in space 1, and in space 2.
    var holders = occupancy.FindReservationHolders(1, Cell);
    var otherSpace = occupancy.FindReservationHolders(2, Cell);

    // Assert: Each reservation of the cell once, in ascending order; not the prop nor the far reservation.
    Assert.True(holders.SequenceEqual([2, 4, 6]), $"Holders: {string.Join(", ", holders)}.");
    Assert.True(otherSpace.Count == 0, "Another space holds nothing.");
  }

  [Fact]
  public void Release_OneOfTwoHolders_KeepsTheOther()
  {
    // Arrange: Props 1 and 2 hold the volume.
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Prop, EnOccupancy.Body, 1, [Volume]);
    occupancy.Hold(EnEntityKind.Prop, EnOccupancy.Body, 2, [Volume]);

    // Act: Release prop 2.
    occupancy.Release(EnEntityKind.Prop, EnOccupancy.Body, 2, [Volume]);

    // Assert: Prop 1 still holds the volume; after releasing it too, nothing does.
    Assert.True(occupancy.FindCandidates(1, Cell).SequenceEqual([1]), "Prop 1 keeps the volume.");
    Assert.True(occupancy.HasBlockingHolder(Volume), "The volume is still held.");
    occupancy.Release(EnEntityKind.Prop, EnOccupancy.Body, 1, [Volume]);
    Assert.False(occupancy.HasBlockingHolder(Volume), "The volume is free after both are released.");
  }

  [Fact]
  public void HasBlockingHolder_OnlyReservations_IsFalse()
  {
    // Arrange: A reservation holds the volume.
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Reserve, EnOccupancy.Body, 1, [Volume]);

    // Act/Assert: Reservations don't block.
    Assert.False(occupancy.HasBlockingHolder(Volume), "A reservation is not a blocking holder.");
  }

  #endregion
}
