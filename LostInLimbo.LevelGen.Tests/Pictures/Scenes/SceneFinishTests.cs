using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Tests.Pictures.Scenes;

/// <summary>Tests of <see cref="SceneFinish"/>: custom finish keys <c>debug.fin.custom.#rrggbb</c>.</summary>
public sealed class SceneFinishTests
{
  [Theory]
  [InlineData("#c3cad3")]
  [InlineData("#C3CAD3")]
  [InlineData("#000000")]
  public void Custom_Colour_MakesAKeyThatParsesBack(string colour)
  {
    // Act
    var key = SceneFinish.Custom(colour);

    // Assert: the editor's key form, and the colour read back.
    Assert.True(key == "debug.fin.custom." + colour, key);
    Assert.True(SceneFinish.TryParse(key, out var parsed) && parsed == colour, $"Parsed '{parsed}'.");
  }

  [Theory]
  [InlineData("")]
  [InlineData("#abc")]
  [InlineData("#c3cad3ff")]
  [InlineData("c3cad3")]
  [InlineData("0c3cad3")]
  [InlineData("#g3cad3")]
  [InlineData(" #c3cad3")]
  [InlineData("#+3cad3")]
  public void Custom_NotAColour_Throws(string colour)
  {
    // Act + Assert: the same texts the editor draws magenta.
    Assert.Throws<ArgumentException>(() => SceneFinish.Custom(colour));
    Assert.False(SceneFinish.TryParse(SceneFinish.CustomPrefix + colour, out var parsed), $"'{colour}' parsed as '{parsed}'.");
  }

  [Theory]
  [InlineData("debug.fin.facade")]
  [InlineData("debug.fin.custom#c3cad3")]
  [InlineData("door")]
  public void TryParse_OtherFinish_IsFalse(string finish) =>
    Assert.False(SceneFinish.TryParse(finish, out _), $"'{finish}' isn't a custom finish.");
}
