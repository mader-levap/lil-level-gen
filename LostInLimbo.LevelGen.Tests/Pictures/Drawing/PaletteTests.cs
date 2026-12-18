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
    Assert.Equal(new Shades("#f0cf8e", "#b98a3c", "#d9ad5f"), Palette.Of(SceneFinish.Slab));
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
