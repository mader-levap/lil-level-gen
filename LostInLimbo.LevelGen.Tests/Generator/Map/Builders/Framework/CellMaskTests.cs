using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Framework;

/// <summary>Tests <see cref="CellMask"/>.</summary>
public sealed class CellMaskTests
{
  [Fact]
  public void Cells_AreThoseAdded_InOrder()
  {
    // Arrange: A box off the origin, longer in each axis than in the one before.
    var mask = new CellMask(new LilBox(new LilPoint(-1, 2, 5), new LilPoint(2, 3, 4)));
    LilPoint[] cells = [new(0, 2, 5), new(-1, 4, 5), new(0, 4, 6), new(-1, 2, 8)];

    // Act: Add them in another order, one of them twice.
    foreach (var cell in cells.Reverse().Append(cells[1])) mask.Add(cell);

    // Assert: Each once, by Z, Y, X.
    Assert.True(mask.Cells().SequenceEqual(cells), string.Join(" ", mask.Cells()));
    Assert.Equal(4, mask.Count);
    Assert.True(cells.All(mask.Contains), "A cell is missing.");
    Assert.False(mask.Contains(new LilPoint(-1, 2, 5)), "It has a cell nobody added.");
    Assert.False(mask.Contains(new LilPoint(1, 2, 5)), "It has a cell outside its box.");
  }

  [Fact]
  public void WithoutABox_StaysEmpty()
  {
    // Act/Assert: Nothing in it, and asking is no error.
    var mask = new CellMask(null);
    Assert.Empty(mask.Cells());
    Assert.False(mask.Contains(default), "It has a cell.");
  }
}
