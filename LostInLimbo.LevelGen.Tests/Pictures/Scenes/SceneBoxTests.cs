using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Tests.Pictures.Scenes;

/// <summary>Tests of <see cref="SceneBox"/>.</summary>
public sealed class SceneBoxTests
{
  /// <summary>A box with a finish of its own per axis and sides of different length.</summary>
  private static readonly SceneBox Box = new(EnBoxKind.Filler, new Vector3(1, 2, -0.2f), new Vector3(1.5f, 4, 0.3333333f), "wall", "door", "slab.top");

  [Fact]
  public void Turned_Once_TakesXToYWithItsFinish()
  {
    // Act: A quarter turn.
    var turned = Box.Turned(1);

    // Assert: (x, y) goes to (−y, x).
    Assert.Equal(new SceneBox(EnBoxKind.Filler, new Vector3(-4, 1, -0.2f), new Vector3(-2, 1.5f, 0.3333333f), "door", "wall", "slab.top"), turned);
  }

  [Theory]
  [InlineData(4, 0)]
  [InlineData(-1, 3)]
  [InlineData(6, 2)]
  public void Turned_WholeTurns_DoNotMatter(int turns, int same) =>
    // Act/Assert: Quarter turns that differ by a multiple of four give the same box.
    Assert.Equal(Box.Turned(same), Box.Turned(turns));

  [Theory]
  [InlineData(EnPieceSides.MinX, EnPieceSides.MinY)]
  [InlineData(EnPieceSides.MaxX, EnPieceSides.MaxY)]
  [InlineData(EnPieceSides.MinY, EnPieceSides.MaxX)]
  [InlineData(EnPieceSides.MaxY, EnPieceSides.MinX)]
  [InlineData(EnPieceSides.MinZ, EnPieceSides.MinZ)]
  [InlineData(EnPieceSides.MaxZ, EnPieceSides.MaxZ)]
  public void Turned_Once_TakesHiddenSidesAlong(EnPieceSides side, EnPieceSides expected)
  {
    // Act: A quarter turn of the box with that side hidden.
    var turned = (Box with { HiddenSides = side }).Turned(1);

    // Assert: The hidden side turned with the box.
    Assert.True(turned.HiddenSides == expected, $"{side} went to {turned.HiddenSides}.");
  }
}
