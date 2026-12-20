using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Tests.Pictures.Drawing;

/// <summary>Tests of <see cref="Palette"/>: shades by finish.</summary>
public sealed class PaletteTests
{
  [Fact]
  public void Of_SceneFinishes_KeepTheirPickedShades()
  {
    // Assert: the top shade is the finish's own colour, the sides as picked by hand.
    Assert.Equal(new Shades("#c3cad3", "#8f99a6", "#aab3bf"), Palette.Of(SceneFinish.Wall));
    Assert.Equal(new Shades("#f0cf8e", "#b98a3c", "#d9ad5f"), Palette.Of(SceneFinish.Floor));
    Assert.Equal(new Shades("#f3eee2", "#b8b09d", "#d8d0bd"), Palette.Of(SceneFinish.Ceiling));
    Assert.Equal(new Shades("#a33b2b", "#6e2419", "#8a3022"), Palette.Of(SceneFinish.Roof));
    Assert.Equal(new Shades("#3f8f7f", "#2b6358", "#367a6c"), Palette.Of(SceneFinish.Fundament));
  }

  [Fact]
  public void Of_EverySceneFinish_HasItsOwnTopShade()
  {
    // Assert: each finish a scene gives faces is drawn in a colour of its own.
    var tops = SceneFinish.All.Select(finish => Palette.Of(finish).Top).ToList();
    Assert.True(tops.Distinct().Count() == SceneFinish.All.Count, $"Top shades: {string.Join(", ", tops)}.");
  }

  [Fact]
  public void Of_OtherCustomFinish_DarkensItsSides()
  {
    // Act: 200 × 0.73 = 146 (92), 200 × 0.87 = 174 (ae); 100 × 0.73 = 73 (49), 100 × 0.87 = 87 (57).
    var shades = Palette.Of(SceneFinish.Custom("#C8C864"));

    // Assert
    Assert.Equal(new Shades("#c8c864", "#929249", "#aeae57"), shades);
  }

  [Theory]
  [InlineData("debug.fin.facade")]
  [InlineData("debug.fin.custom.#abc")]
  public void Of_UnknownFinish_Throws(string finish) =>
    Assert.Contains("no colour", Assert.Throws<ArgumentException>(() => Palette.Of(finish)).Message);
}
