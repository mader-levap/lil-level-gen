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
    occupancy.Hold(EnEntityKind.Reserve, 4, [Volume]);
    occupancy.Hold(EnEntityKind.Reserve, 2, [Volume]);
    occupancy.Hold(EnEntityKind.Prop, 3, [Floor]);

    // Act: What a prop and a reservation claiming both slots would overlap.
    var forProp = occupancy.FindOverlaps(EnEntityKind.Prop, [Volume, Floor]);
    var forReserve = occupancy.FindOverlaps(EnEntityKind.Reserve, [Volume, Floor]);

    // Assert: The prop overlaps everyone, ascending; the reservation only the prop.
    Assert.Equal([2, 3, 4], forProp.Keys);
    Assert.Equal([3], forReserve.Keys);
  }

  [Fact]
  public void Release_OneReservation_KeepsTheOther()
  {
    // Arrange: Two reservations of the volume.
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Reserve, 1, [Volume]);
    occupancy.Hold(EnEntityKind.Reserve, 2, [Volume]);

    // Act: Release the first.
    occupancy.Release(EnEntityKind.Reserve, 1, [Volume]);

    // Assert: Only the second is left; after releasing it, nothing.
    Assert.Equal([2], occupancy.FindOverlaps(EnEntityKind.Prop, [Volume]).Keys);
    occupancy.Release(EnEntityKind.Reserve, 2, [Volume]);
    Assert.Empty(occupancy.FindOverlaps(EnEntityKind.Prop, [Volume]));
  }

  [Fact]
  public void Hold_SecondNonReservation_FirstKeepsSlotAndReleaseOfOtherIsIgnored()
  {
    // Arrange: Props 1 and 2 on the same slot (a broken map).
    var occupancy = new SlotOccupancy();
    occupancy.Hold(EnEntityKind.Prop, 1, [Volume]);
    occupancy.Hold(EnEntityKind.Prop, 2, [Volume]);

    // Act: Release prop 2.
    occupancy.Release(EnEntityKind.Prop, 2, [Volume]);

    // Assert: Prop 1 still holds the slot.
    Assert.Equal([1], occupancy.FindOverlaps(EnEntityKind.Prop, [Volume]).Keys);
  }
}
