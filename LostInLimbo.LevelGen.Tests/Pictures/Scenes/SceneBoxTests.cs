using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Tests.Pictures.Scenes;

/// <summary>Tests of <see cref="SceneBox"/> and <see cref="BoxFile"/>.</summary>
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

  [Fact]
  public void BoxFile_ReadsBackWhatItWrote()
  {
    // Arrange: Two scenes, not in alphabetical order.
    var scenes = new Dictionary<string, IReadOnlyList<SceneBox>> { ["b"] = [Box, Box.Turned(1)], ["a"] = [Box.WithFinish("window")] };

    // Act: Write them and read them back.
    var text = BoxFile.Write(scenes);
    var read = BoxFile.Read(text);

    // Assert: The same boxes, with the scenes written in alphabetical order.
    Assert.True(read.Count == 2, "Both scenes are there.");
    foreach (var (name, boxes) in scenes) Assert.True(boxes.SequenceEqual(read[name]), $"Scene {name} came back changed.");
    Assert.StartsWith("a ", text);
  }

  [Theory]
  [InlineData("a Panel 1 2 3")]
  [InlineData("a Nothing 1 2 3 4 5 6 wall wall wall")]
  [InlineData("a Panel 1 2 x 4 5 6 wall wall wall")]
  public void BoxFile_BadLine_ThrowsWithItsNumber(string line)
  {
    // Arrange: One good line before the bad one.
    var good = BoxFile.Write(new Dictionary<string, IReadOnlyList<SceneBox>> { ["a"] = [Box] });

    // Act/Assert: The error names line 2.
    Assert.Contains("Line 2", Assert.Throws<FormatException>(() => BoxFile.Read(good + line)).Message);
  }
}
