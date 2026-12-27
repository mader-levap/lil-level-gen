using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>
/// Tests the defaults of <see cref="LilMap"/> and its records, and the <see cref="MapObjects"/> helpers.
/// </summary>
public sealed class LilMapTests
{
  [Fact]
  public void NewMap_HoldsEntryZeroOfEachTableAndEmptyObjectLists()
  {
    // Arrange: A fresh map.
    var map = new LilMap();

    // Act/Assert: Tables hold only their fixed "none" entry; object lists are empty.
    Assert.Equal([""], map.Strings);
    var boundary = Assert.Single(map.BoundaryTypes);
    Assert.Equal(new LilBoundaryType { Id = 0, Kind = EnBoundaryKind.None, Flags = EnBoundaryFlags.None, Key = 0 }, boundary);
    Assert.Equal(new LilFinish(), Assert.Single(map.Finishes));
    Assert.Equal(new LilEntityType { Id = 0, Key = 0, BoxMin = Vector3.Zero, BoxMax = Vector3.Zero, Occupancy = EnOccupancy.None },
      Assert.Single(map.EntityTypes));
    Assert.Empty(map.Spaces);
    Assert.Empty(map.Areas);
    Assert.Empty(map.Openings);
    Assert.Empty(map.Features);
    Assert.Empty(map.Passages);
    Assert.Empty(map.Portals);
    Assert.Empty(map.Entities);
    Assert.Empty(map.ObjectLinks);
    Assert.Empty(map.Pieces);
  }

  [Fact]
  public void NewMaps_DoNotShareTables()
  {
    // Arrange: Two fresh maps.
    var first = new LilMap();
    var second = new LilMap();

    // Act: Append to the first map's string table.
    first.Strings.Add("wall");

    // Assert: The second map is unaffected.
    Assert.Single(second.Strings);
  }

  [Fact]
  public void Records_HaveUsableDefaults()
  {
    // Act/Assert: Identity rotations, unit scale, non-null empty lists, planned areas and passages.
    Assert.Equal(Quaternion.Identity, new LilEntity().Rotation);
    Assert.Equal(Quaternion.Identity, new LilPiece().Rotation);
    Assert.Equal(Vector3.One, new LilPiece().Scale);
    var area = new LilMapArea();
    Assert.Empty(area.Tags);
    Assert.Empty(area.GraphNodeIds);
    Assert.Empty(area.PoiIds);
    Assert.Empty(area.Facades);
    Assert.Empty(new LilFacade().Bays);
    Assert.Empty(area.ChildIds);
    Assert.Empty(new LilOpening().Locks);
    var passage = new LilPassage();
    Assert.Empty(passage.OpeningIds);
    Assert.Empty(passage.FeatureIds);
    Assert.Empty(passage.PortalIds);
    Assert.Equal(EnAreaState.Planned, area.State);
    Assert.Equal(EnPassageState.Planned, passage.State);
  }

  /// <summary>Five areas; 2 and 4 are removed.</summary>
  private static List<LilMapArea> AreasWithTombstones() =>
  [
    new() { Id = 1 }, new() { Id = 2, Removed = true }, new() { Id = 3 }, new() { Id = 4, Removed = true }, new() { Id = 5 },
  ];

  [Fact]
  public void Live_SkipsRemovedObjectsAndKeepsOrder()
  {
    // Arrange: Areas with tombstones in between.
    var areas = AreasWithTombstones();

    // Act: Enumerate live areas.
    var live = areas.Live().Select(area => area.Id);

    // Assert: Removed ones are skipped, order is kept.
    Assert.Equal([1, 3, 5], live);
  }

  [Fact]
  public void Live_Null_ThrowsArgumentNullException()
  {
    // Act/Assert: The list is validated.
    Assert.Throws<ArgumentNullException>(() => MapObjects.Live<LilSpace>(null!));
  }

  [Fact]
  public void LiveByIds_SkipsRemovedAndKeepsIdListOrder()
  {
    // Arrange: Areas with tombstones.
    var areas = AreasWithTombstones();

    // Act: Look up ids out of list order.
    var live = areas.LiveByIds([5, 2, 1, 4]).Select(area => area.Id);

    // Assert: Removed ones are skipped, id-list order is kept.
    Assert.Equal([5, 1], live);
  }

  [Fact]
  public void LiveByIds_EmptyIds_YieldsNothing()
  {
    // Act/Assert: No ids, no objects.
    Assert.Empty(AreasWithTombstones().LiveByIds([]));
  }

  [Fact]
  public void LiveByIds_Null_ThrowsArgumentNullExceptionAtCall()
  {
    // Act/Assert: Both arguments are validated before enumeration starts.
    Assert.Throws<ArgumentNullException>("objects", () => MapObjects.LiveByIds<LilSpace>(null!, [1]));
    Assert.Throws<ArgumentNullException>("ids", () => AreasWithTombstones().LiveByIds(null!));
  }

  [Theory]
  [InlineData(new[] { 2, 4, 5 }, true)]
  [InlineData(new[] { 1 }, true)]
  [InlineData(new[] { 2, 4 }, false)]
  [InlineData(new int[0], false)]
  public void AnyLive_ReportsWhetherAnyNamedObjectIsLive(int[] ids, bool expected)
  {
    // Act: Ask about the ids.
    var any = AreasWithTombstones().AnyLive(ids);

    // Assert: True exactly when a named area is not removed.
    Assert.True(any == expected, $"AnyLive([{string.Join(", ", ids)}]) = {any}, expected {expected}.");
  }

  [Fact]
  public void AnyLive_Null_ThrowsArgumentNullException()
  {
    // Act/Assert: Both arguments are validated.
    Assert.Throws<ArgumentNullException>("objects", () => MapObjects.AnyLive<LilSpace>(null!, [1]));
    Assert.Throws<ArgumentNullException>("ids", () => AreasWithTombstones().AnyLive(null!));
  }
}
