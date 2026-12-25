using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Tests.Pictures.Scenes;

/// <summary>Tests of <see cref="SceneFinish"/>: custom finish keys <c>debug.fin.custom.#rrggbb</c>.</summary>
public sealed class SceneFinishTests
{
  [Theory]
  [InlineData("#c3cad3", "debug.fin.custom.#c3cad3")]
  [InlineData("#C3CAD3", "debug.fin.custom.#c3cad3")]
  [InlineData("#000000", "debug.fin.custom.#000000")]
  public void Custom_Color_MakesAKeyThatParsesBack(string color, string expected)
  {
    // Act: Make the key.
    var key = SceneFinish.Custom(color);

    // Assert: A key a material can have, and the color read back in lower case.
    Assert.True(key == expected, key);
    Assert.True(SceneFinish.TryParse(key, out var parsed) && parsed == color.ToLowerInvariant(), $"Parsed '{parsed}'.");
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
  public void Custom_NotAColor_Throws(string color) =>
    // Act/Assert: Only #rrggbb is a color.
    Assert.Throws<ArgumentException>(() => SceneFinish.Custom(color));

  [Theory]
  [InlineData("debug.fin.facade")]
  [InlineData("debug.fin.custom#c3cad3")]
  [InlineData("debug.fin.custom.")]
  [InlineData("debug.fin.custom.#abc")]
  [InlineData("debug.fin.custom.#c3cad3ff")]
  [InlineData("debug.fin.custom.#g3cad3")]
  [InlineData("debug.fin.custom.c3cad3")]
  [InlineData("door")]
  public void TryParse_OtherFinish_IsFalse(string finish) =>
    // Act/Assert: Keys without the exact custom prefix, or without exactly a color after it.
    Assert.False(SceneFinish.TryParse(finish, out _), $"'{finish}' isn't a custom finish.");

  [Fact]
  public void TryParse_IgnoresTheCaseOfTheKey() =>
    // Act/Assert: As everywhere in keys; the color comes in lower case.
    Assert.True(SceneFinish.TryParse("Debug.fin.Custom.#C3CAD3", out var color) && color == "#c3cad3", $"Parsed '{color}'.");
}
