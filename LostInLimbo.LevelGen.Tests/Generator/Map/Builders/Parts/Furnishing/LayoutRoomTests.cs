using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Tests <see cref="LayoutRoom"/>.</summary>
public sealed class LayoutRoomTests
{
  /// <summary>A row of cells along X with walls around it and one across it.</summary>
  /// <param name="length">Cells of the row.</param>
  /// <param name="wallAfter">The cell with the wall on its high side; -1 for none.</param>
  /// <param name="entries">X of the entries.</param>
  private static LayoutRoom Row(int length, int wallAfter, params int[] entries) => new(Enumerable.Range(0, length).Select(At).ToArray(),
    (cell, side) => side is EnMount.YMinus or EnMount.YPlus || (side == EnMount.XMinus && (cell.X == 0 || cell.X == wallAfter + 1))
      || (side == EnMount.XPlus && (cell.X == length - 1 || cell.X == wallAfter)) ? 0.1f : null, entries.Select(At).ToArray());

  /// <summary>A cell of the row.</summary>
  private static LilPoint At(int x) => new(x, 0, 0);

  [Fact]
  public void Reach_CountsSteps_AndStopsAtWallsAndHeldCells()
  {
    // Act: A free row, one with a wall across, one with a held cell, and one with a cell held for this question only.
    var (free, walled, held) = (Row(5, -1, 1), Row(5, 2, 1), Row(5, -1, 1));
    held.Held.Add(At(3));

    // Assert: Steps from the entry, and nothing beyond.
    Assert.Equal([(0, 1), (1, 0), (2, 1), (3, 2), (4, 3)], free.Reach().Select(pair => (pair.Key.X, pair.Value)).Order());
    Assert.Equal([0, 1, 2], walled.Reach().Keys.Select(cell => cell.X).Order());
    Assert.Equal([0, 1, 2], held.Reach().Keys.Select(cell => cell.X).Order());
    Assert.Equal([1, 2, 3, 4], free.Reach(cell => cell == At(0)).Keys.Select(cell => cell.X).Order());
  }

  [Fact]
  public void Reach_WithoutAFreeEntry_IsEmpty_WithoutAnyEntry_BeginsAnywhere()
  {
    // Act/Assert: The only entry held; no entry at all.
    Assert.Empty(Row(3, -1, 0).Reach(cell => cell == At(0)));
    Assert.Equal(2, Row(3, -1).Reach(cell => cell == At(0)).Count);
  }

  [Fact]
  public void KeepsAccess_NeedsEveryEntryAndOneCellOfEveryGroup()
  {
    // Arrange: Doors at both ends, and a thing used from either of two cells.
    var room = Row(5, -1, 0, 4);
    room.Reachable.Add([At(2), At(3)]);

    // Act/Assert: Either end of the group will do, but nothing may stand between the doors.
    Assert.True(room.KeepsAccess(room.Reach()));
    Assert.False(room.KeepsAccess(room.Reach(cell => cell == At(1))));
    var oneDoor = Row(5, -1, 0);
    oneDoor.Reachable.Add([At(2), At(3)]);
    Assert.True(oneDoor.KeepsAccess(oneDoor.Reach(cell => cell == At(3))));
    Assert.False(oneDoor.KeepsAccess(oneDoor.Reach(cell => cell == At(2))));
  }

  [Fact]
  public void ForgetUnreachable_GivesUpOnlyWhatIsCutOffAlready()
  {
    // Arrange: A wall between the doors, and a thing on either side of it.
    var room = Row(6, 2, 0, 5);
    room.Reachable.Add([At(2)]);
    room.Reachable.Add([At(4)]);
    Assert.False(room.KeepsAccess(room.Reach()));

    // Act: Forget what lies beyond the wall.
    room.ForgetUnreachable();

    // Assert: The rest still counts.
    Assert.True(room.KeepsAccess(room.Reach()));
    Assert.Equal([At(2)], Assert.Single(room.Reachable));
    Assert.False(room.KeepsAccess(room.Reach(cell => cell == At(1))));
  }
}
