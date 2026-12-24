using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Tests.Pictures.Scenes;

/// <summary>Tests of <see cref="SceneFinish"/>: custom finish keys <c>debug.fin.custom.#rrggbb</c>.</summary>
public sealed class SceneFinishTests
{
  [Theory]
  [InlineData("#c3cad3")]
  [InlineData("#C3CAD3")]
  [InlineData("#000000")]
  public void Custom_Color_MakesAKeyThatParsesBack(string color)
  {
    // Act: Make the key.
    var key = SceneFinish.Custom(color);

    // Assert: The editor's key form, and the color read back.
    Assert.True(key == "debug.fin.custom." + color, key);
    Assert.True(SceneFinish.TryParse(key, out var parsed) && parsed == color, $"Parsed '{parsed}'.");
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
  public void Custom_NotAColor_Throws(string color)
  {
    // Act/Assert: The same texts the editor draws magenta.
    Assert.Throws<ArgumentException>(() => SceneFinish.Custom(color));
    Assert.False(SceneFinish.TryParse(SceneFinish.CustomPrefix + color, out var parsed), $"'{color}' parsed as '{parsed}'.");
  }

  [Theory]
  [InlineData("debug.fin.facade")]
  [InlineData("debug.fin.custom#c3cad3")]
  [InlineData("door")]
  public void TryParse_OtherFinish_IsFalse(string finish) =>
    // Act/Assert: Keys without the exact custom prefix.
    Assert.False(SceneFinish.TryParse(finish, out _), $"'{finish}' isn't a custom finish.");
}
