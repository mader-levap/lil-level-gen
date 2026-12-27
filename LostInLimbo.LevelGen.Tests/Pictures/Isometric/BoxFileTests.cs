using System.Numerics;
using LostInLimbo.LevelGen.Pictures.Isometric;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Tests.Pictures.Isometric;

/// <summary>Tests of <see cref="BoxFile"/>: boxes written as text and read back.</summary>
public sealed class BoxFileTests
{
  /// <summary>A valid line; the cases of bad lines change one field of it.</summary>
  private const string ValidLine = "house Panel 0 0 -0.2 1 1 0 a b c";

  [Fact]
  public void Read_WhatWriteReturned_GivesTheSameBoxes()
  {
    // Arrange: Two scenes, a fraction without a short decimal form, and every kind.
    var scenes = new Dictionary<string, IReadOnlyList<SceneBox>>
    {
      ["second"] = [new SceneBox(EnBoxKind.Filler, new Vector3(1 / 3f, -2, 0), new Vector3(1, 2, 3), "x", "y", "z")],
      ["first"] =
      [
        new SceneBox(EnBoxKind.Panel, Vector3.Zero, Vector3.One, "x", "x", "x"),
        new SceneBox(EnBoxKind.Opening, Vector3.One, new Vector3(2), "door", "door", "door"),
      ],
    };

    // Act: Write the scenes and read them back.
    var text = BoxFile.Write(scenes);
    var read = BoxFile.Read(text);

    // Assert: The same scenes with the same boxes, written in alphabetical order.
    Assert.StartsWith("first ", text);
    Assert.True(read.Count == scenes.Count, $"Expected {scenes.Count} scenes, got {read.Count}.");
    foreach (var (name, boxes) in scenes) Assert.True(boxes.SequenceEqual(read[name]), $"Scene '{name}' changed: {string.Join("; ", read[name])}.");
  }

  [Theory]
  [InlineData("a field is missing", "house Panel 0 0 -0.2 1 1 0 a b")]
  [InlineData("unknown kind", "house Roof 0 0 -0.2 1 1 0 a b c")]
  [InlineData("number instead of a kind", "house 7 0 0 -0.2 1 1 0 a b c")]
  [InlineData("number of a known kind", "house 0 0 0 -0.2 1 1 0 a b c")]
  [InlineData("not a number", "house Panel zero 0 -0.2 1 1 0 a b c")]
  [InlineData("NaN", "house Panel NaN 0 -0.2 1 1 0 a b c")]
  [InlineData("infinite", "house Panel 0 0 -0.2 1 1 Infinity a b c")]
  public void Read_LineThatIsNoBox_ThrowsWithItsNumber(string what, string line)
  {
    // Act: Read a good line and then the bad one.
    var exception = Record.Exception(() => BoxFile.Read($"{ValidLine}\n{line}\n"));

    // Assert: The error names line 2.
    Assert.True(exception is FormatException && exception.Message.StartsWith("Line 2 ", StringComparison.Ordinal),
      $"{what}: {exception?.Message ?? "accepted"}");
  }
}
