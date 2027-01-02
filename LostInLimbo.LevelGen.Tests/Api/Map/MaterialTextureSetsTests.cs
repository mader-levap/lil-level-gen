using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelGen.Tests.Api.Map;

/// <summary>Tests <see cref="MaterialTextureSets"/>: which picture a material shows on a piece.</summary>
public sealed class MaterialTextureSetsTests
{
  /// <summary>How many numbers a test tries.</summary>
  private const int Tries = 20_000;

  /// <summary>Largest difference between the share of a picture and its weight.</summary>
  private const float ShareTolerance = 0.02f;

  /// <summary>Weights of the pictures in the large sets, and of the colors in the set with the same key.</summary>
  private static readonly float[] Weights = [5f, 3f, 2f];

  /// <summary>Tables with two sets of the same pictures, sets with one picture and with none, and a color set that is called like a texture set.</summary>
  private static readonly ThmAssets Assets = new()
  {
    ColorSets = new Dictionary<string, IReadOnlyList<ThmColor>> { ["label"] = Weights.Select((weight, index) => new ThmColor { Color = $"#{index}", Weight = weight }).ToList() },
    TextureSets = new Dictionary<string, ThmTextureSet> { ["label"] = Set(Weights), ["poster"] = Set(Weights), ["single"] = Set(1f), ["empty"] = Set() },
  };

  /// <summary>A set with one picture per weight, side by side.</summary>
  private static ThmTextureSet Set(params float[] weights) => new()
  {
    Image = new ThmPixelSize(64, 8), Size = Vector2.One,
    Textures = weights.Select((weight, index) => new ThmTexture { Rect = new ThmPixelRect(8 * index, 0, 8, 8), Weight = weight }).ToList(),
  };

  /// <summary>A material that names a set, for its picture and its color.</summary>
  private static ThmMaterial Material(string set) => new()
  {
    Params = new Dictionary<string, string> { [MaterialTextureSets.TextureSetParameter] = set, [MaterialColorSets.ColorParameter] = set },
  };

  /// <summary>Different numbers all over the range, negative ones included; never 0.</summary>
  private static IEnumerable<int> Seeds => Enumerable.Range(1, Tries).Select(index => unchecked(index * (int)0x9E3779B1));

  /// <summary>Number of the picture of a set; null for none.</summary>
  private static int? PictureOf(string set, int seed) => MaterialTextureSets.TextureOf(Assets, Material(set), seed)?.Texture.Rect.Left / 8;

  [Fact]
  public void Pictures_ComeAsOftenAsTheirWeightsSay()
  {
    // Act: Draw many times.
    var counts = Seeds.GroupBy(seed => PictureOf("label", seed)!.Value).ToDictionary(group => group.Key, group => group.Count() / (float)Tries);

    // Assert: Half, three and two tenths.
    Assert.Equal(3, counts.Count);
    for (var index = 0; index < Weights.Length; index++) Assert.Equal(Weights[index] / Weights.Sum(), counts[index], ShareTolerance);
  }

  [Fact]
  public void PictureAndColor_AreDrawnIndependently_EvenIfTheirSetsAreCalledTheSame()
  {
    // Act: How often both are the same entry of their sets.
    var same = Seeds.Count(seed => $"#{PictureOf("label", seed)}" == MaterialColorSets.ColorOf(Assets, Material("label"), seed)) / (float)Tries;

    // Assert: As often as chance makes them: 0.25 + 0.09 + 0.04.
    Assert.Equal(0.38f, same, ShareTolerance);
  }

  [Fact]
  public void TwoSets_DrawIndependently()
  {
    // Act: How often two sets with the same pictures agree.
    var same = Seeds.Count(seed => PictureOf("label", seed) == PictureOf("poster", seed)) / (float)Tries;

    // Assert: As often as chance makes them.
    Assert.Equal(0.38f, same, ShareTolerance);
  }

  [Fact]
  public void SpellingOfTheSet_ChangesNoPicture()
  {
    // Arrange: The same set, found by a name in capitals. A table finds any spelling only after it was copied into a catalog.
    var assets = new ThmAssets { TextureSets = new Dictionary<string, ThmTextureSet>(Assets.TextureSets, StringComparer.OrdinalIgnoreCase) };

    // Act/Assert: Every number gives the same picture.
    Assert.All(Seeds.Take(100), seed =>
      Assert.Equal(MaterialTextureSets.TextureOf(Assets, Material("label"), seed), MaterialTextureSets.TextureOf(assets, Material("LABEL"), seed)));
  }

  [Theory]
  [InlineData("label", 0, 0)] // without a number, the first picture
  [InlineData("single", 5, 0)]
  [InlineData("empty", 5, null)]
  [InlineData("gone", 5, null)]
  [InlineData("", 5, null)]
  public void OtherTexts(string text, int seed, int? picture)
  {
    // Act/Assert: The set the material names, and its picture.
    Assert.Equal(text, MaterialTextureSets.SetOf(Material(text)));
    Assert.Equal(picture, PictureOf(text, seed));
  }

  [Fact]
  public void Picture_ComesWithItsSet()
  {
    // Act/Assert: The set it is from, for the sizes of image and picture.
    Assert.Same(Assets.TextureSets["single"], MaterialTextureSets.TextureOf(Assets, Material("single"), 5)!.Value.Set);
  }

  [Fact]
  public void MaterialWithoutTheParameter_HasNoSetAndNoPicture()
  {
    // Act/Assert: Nothing for both.
    Assert.Null(MaterialTextureSets.SetOf(new ThmMaterial()));
    Assert.Null(MaterialTextureSets.TextureOf(Assets, new ThmMaterial(), 5));
  }

  [Fact]
  public void NullArguments_Throw()
  {
    // Act/Assert: Each is named.
    Assert.Throws<ArgumentNullException>("material", () => MaterialTextureSets.SetOf(null!));
    Assert.Throws<ArgumentNullException>("assets", () => MaterialTextureSets.TextureOf(null!, new ThmMaterial(), 0));
    Assert.Throws<ArgumentNullException>("material", () => MaterialTextureSets.TextureOf(Assets, null!, 0));
  }
}
