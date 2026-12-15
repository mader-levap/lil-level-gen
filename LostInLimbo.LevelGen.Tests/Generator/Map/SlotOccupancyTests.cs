using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>Tests of <see cref="SlotOccupancy"/>: the overlap rule and holding/releasing slots by kind.</summary>
public sealed class SlotOccupancyTests
{
  /// <summary>The volume slot of cell (1, 2, 0) in space 1.</summary>
  private static readonly LilSlotRef Volume = new(1, new LilPoint(1, 2, 0), EnMount.None);

  /// <summary>The floor slot of the same cell.</summary>
  private static readonly LilSlotRef Floor = new(1, new LilPoint(1, 2, 0), EnMount.Floor);

  [Theory]
  [InlineData(EnEntityKind.Reserve, EnEntityKind.Reserve, false)]
  [InlineData(EnEntityKind.Reserve, EnEntityKind.Prop, true)]
  [InlineData(EnEntityKind.Prop, EnEntityKind.Reserve, true)]
  [InlineData(EnEntityKind.Prop, EnEntityKind.Spawn, true)]
  public void Conflicts_OnlyTwoReservationsShare(EnEntityKind first, EnEntityKind second, bool expected)
  {
    // Act/Assert: Everything conflicts except two reservations.
    Assert.True(SlotOccupancy.Conflicts(first, second) == expected, $"{first} vs {second} should {(expected ? "" : "not ")}conflict.");
  }

  [Fact]
  public void FindOverlaps_ReservationAndProp_ListsHoldersByKind()
  {
    // Arrange: Reservations 4 and 2 on the volume, prop 3 on the floor.
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Reserve, 4, 0, [Volume]);
    occupancy.Hold(EnEntityKind.Reserve, 2, 0, [Volume]);
    occupancy.Hold(EnEntityKind.Prop, 3, 0, [Floor]);

    // Act: What a prop and a reservation claiming both slots would overlap.
    var forProp = occupancy.FindOverlaps(EnEntityKind.Prop, 0, [Volume, Floor]);
    var forReserve = occupancy.FindOverlaps(EnEntityKind.Reserve, 0, [Volume, Floor]);

    // Assert: The prop overlaps everyone, ascending; the reservation only the prop.
    Assert.Equal([2, 3, 4], forProp.Keys);
    Assert.Equal([3], forReserve.Keys);
  }

  [Fact]
  public void Release_OneReservation_KeepsTheOther()
  {
    // Arrange: Two reservations of the volume.
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Reserve, 1, 0, [Volume]);
    occupancy.Hold(EnEntityKind.Reserve, 2, 0, [Volume]);

    // Act: Release the first.
    occupancy.Release(EnEntityKind.Reserve, 1, 0, [Volume]);

    // Assert: Only the second is left; after releasing it, nothing.
    Assert.Equal([2], occupancy.FindOverlaps(EnEntityKind.Prop, 0, [Volume]).Keys);
    occupancy.Release(EnEntityKind.Reserve, 2, 0, [Volume]);
    Assert.Empty(occupancy.FindOverlaps(EnEntityKind.Prop, 0, [Volume]));
  }

  [Fact]
  public void Hold_SecondNonReservation_FirstKeepsSlotAndReleaseOfOtherIsIgnored()
  {
    // Arrange: Props 1 and 2 on the same slot (a broken map).
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Prop, 1, 0, [Volume]);
    occupancy.Hold(EnEntityKind.Prop, 2, 0, [Volume]);

    // Act: Release prop 2.
    occupancy.Release(EnEntityKind.Prop, 2, 0, [Volume]);

    // Assert: Prop 1 still holds the slot.
    Assert.Equal([1], occupancy.FindOverlaps(EnEntityKind.Prop, 0, [Volume]).Keys);
  }

  #region Shared slots of carried entities

  [Fact]
  public void Hold_CarriedOnSameRoot_ShareTheSlotWithoutOverlap()
  {
    // Arrange: Items 5 and 6, both on root 1, hold the volume.
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Prop, 5, 1, [Volume]);
    occupancy.Hold(EnEntityKind.Prop, 6, 1, [Volume]);

    // Act: What another item on root 1, an item on root 2 and an entity on the grid would overlap.
    var sameRoot = occupancy.FindOverlaps(EnEntityKind.Prop, 1, [Volume]);
    var otherRoot = occupancy.FindOverlaps(EnEntityKind.Prop, 2, [Volume]);
    var onGrid = occupancy.FindOverlaps(EnEntityKind.Prop, 0, [Volume]);

    // Assert: Same root shares; everything else conflicts with every holder.
    Assert.True(sameRoot.Count == 0, "Items on one root share the slot.");
    Assert.True(otherRoot.Keys.SequenceEqual([5, 6]), "An item on another root overlaps both holders.");
    Assert.True(onGrid.Keys.SequenceEqual([5, 6]), "An entity on the grid overlaps both holders.");
  }

  [Fact]
  public void Release_OneCarriedHolder_KeepsTheSlotForTheOther()
  {
    // Arrange: Items 5 and 6 on root 1 share the volume.
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Prop, 5, 1, [Volume]);
    occupancy.Hold(EnEntityKind.Prop, 6, 1, [Volume]);

    // Act: Release item 5.
    occupancy.Release(EnEntityKind.Prop, 5, 1, [Volume]);

    // Assert: Item 6 still holds it; after releasing it too, nothing does.
    Assert.True(occupancy.FindOverlaps(EnEntityKind.Prop, 0, [Volume]).Keys.SequenceEqual([6]), "Item 6 keeps the slot.");
    occupancy.Release(EnEntityKind.Prop, 6, 1, [Volume]);
    Assert.True(occupancy.FindOverlaps(EnEntityKind.Prop, 0, [Volume]).Count == 0, "The slot is free after both are released.");
  }

  [Fact]
  public void Hold_ConflictingHolders_FirstKeepsTheSlot()
  {
    // Arrange: A broken map: prop 1 on the grid first, then item 2 on root 3; on another slot item 4 on root 3 first,
    // then item 5 on root 6 and prop 7 on the grid.
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Prop, 1, 0, [Volume]);
    occupancy.Hold(EnEntityKind.Prop, 2, 3, [Volume]);
    occupancy.Hold(EnEntityKind.Prop, 4, 3, [Floor]);
    occupancy.Hold(EnEntityKind.Prop, 5, 6, [Floor]);
    occupancy.Hold(EnEntityKind.Prop, 7, 0, [Floor]);

    // Act: What an entity on the grid claiming each slot would overlap.
    var volume = occupancy.FindOverlaps(EnEntityKind.Prop, 0, [Volume]);
    var floor = occupancy.FindOverlaps(EnEntityKind.Prop, 0, [Floor]);

    // Assert: The first holder of each slot keeps it alone.
    Assert.True(volume.Keys.SequenceEqual([1]), "Prop 1 keeps the volume.");
    Assert.True(floor.Keys.SequenceEqual([4]), "Item 4 keeps the floor.");
  }

  #endregion

  #region Exact group

  [Theory]
  [InlineData(EnEntityKind.Prop, EnOccupancy.Surface | EnOccupancy.Exact, 0, SlotOccupancy.ExactGroup)]
  [InlineData(EnEntityKind.Prop, EnOccupancy.Body, 0, 0)]
  [InlineData(EnEntityKind.Reserve, EnOccupancy.Body | EnOccupancy.Exact, 0, 0)]
  [InlineData(EnEntityKind.Prop, EnOccupancy.Body | EnOccupancy.Exact, 7, 7)]
  public void GroupOf_ExactOnTheGrid_IsTheExactGroup_ReservationsAndCarriedAreNot(EnEntityKind kind, EnOccupancy occupancy, int root, int expected)
  {
    // Act/Assert: Exact only for a non-reservation on the grid; a carried entity keeps its root.
    Assert.True(SlotOccupancy.GroupOf(kind, occupancy, root) == expected, $"{kind} {occupancy} on root {root}: expected group {expected}.");
  }

  [Fact]
  public void ExactHolders_ShareTheSlot_AndAreCandidates_OthersConflict()
  {
    // Arrange: Exact entities 3 and 5 on the volume.
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Prop, 3, SlotOccupancy.ExactGroup, [Volume]);
    occupancy.Hold(EnEntityKind.Prop, 5, SlotOccupancy.ExactGroup, [Volume]);

    // Act: What another exact entity, a plain one and a carried one would overlap; the exact candidates.
    var exact = occupancy.FindOverlaps(EnEntityKind.Prop, SlotOccupancy.ExactGroup, [Volume, Floor]);
    var plain = occupancy.FindOverlaps(EnEntityKind.Prop, 0, [Volume]);
    var carried = occupancy.FindOverlaps(EnEntityKind.Prop, 2, [Volume]);
    var candidates = occupancy.FindExactCandidates([Floor, Volume]);

    // Assert: Exact shares the slot but must be tested against both; everything else conflicts with both.
    Assert.True(exact.Count == 0, "Exact entities share the slot.");
    Assert.True(plain.Keys.SequenceEqual([3, 5]) && carried.Keys.SequenceEqual([3, 5]), "Others overlap both holders.");
    Assert.True(candidates.Keys.SequenceEqual([3, 5]) && candidates[3] == Volume.Cell, "Both are candidates, at the volume's cell.");
  }

  [Fact]
  public void Release_OneExactHolder_KeepsTheOtherAsCandidate()
  {
    // Arrange: Exact entities 3 and 5 on the volume.
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Prop, 3, SlotOccupancy.ExactGroup, [Volume]);
    occupancy.Hold(EnEntityKind.Prop, 5, SlotOccupancy.ExactGroup, [Volume]);

    // Act: Release 3.
    occupancy.Release(EnEntityKind.Prop, 3, SlotOccupancy.ExactGroup, [Volume]);

    // Assert: 5 alone is left.
    Assert.True(occupancy.FindExactCandidates([Volume]).Keys.SequenceEqual([5]), "Entity 5 keeps the slot.");
    Assert.True(occupancy.HasBlockingHolder(Volume), "The volume is still held.");
  }

  #endregion
}
