using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelGen.Tests.Api.Map;

/// <summary>Tests <see cref="MaterialColorSets"/>: which color a material has on a piece.</summary>
public sealed class MaterialColorSetsTests
{
  /// <summary>How many color seeds a test tries.</summary>
  private const int Tries = 20_000;

  /// <summary>Largest difference between the share of a color and its weight.</summary>
  private const float ShareTolerance = 0.02f;

  /// <summary>Tables with two sets of the same colors, and sets with one color and with none.</summary>
  private static readonly ThmAssets Assets = new()
  {
    ColorSets = new Dictionary<string, IReadOnlyList<ThmColor>>
    {
      ["mat"] = [new ThmColor { Color = "#000001", Weight = 5f }, new ThmColor { Color = "#000002", Weight = 3f }, new ThmColor { Color = "#000003", Weight = 2f }],
      ["towel"] = [new ThmColor { Color = "#000001", Weight = 5f }, new ThmColor { Color = "#000002", Weight = 3f }, new ThmColor { Color = "#000003", Weight = 2f }],
      ["single"] = [new ThmColor { Color = "#000004" }], ["empty"] = [],
    },
  };

  /// <summary>A material with a color, or the name of a set.</summary>
  private static ThmMaterial Material(string color) => new() { Params = new Dictionary<string, string> { [MaterialColorSets.ColorParameter] = color } };

  /// <summary>Different color seeds all over the range of the number, negative ones included; never 0.</summary>
  private static IEnumerable<int> Seeds => Enumerable.Range(1, Tries).Select(index => unchecked(index * (int)0x9E3779B1));

  /// <summary>The color of a set for a seed.</summary>
  private static string? ColorOf(string set, int seed) => MaterialColorSets.ColorOf(Assets, Material(set), seed);

  [Fact]
  public void Colors_ComeAsOftenAsTheirWeightsSay()
  {
    // Act: Draw many times.
    var counts = Seeds.GroupBy(seed => ColorOf("mat", seed)!).ToDictionary(group => group.Key, group => group.Count() / (float)Tries);

    // Assert: Half, three and two tenths.
    Assert.Equal(3, counts.Count);
    Assert.Equal(0.5f, counts["#000001"], ShareTolerance);
    Assert.Equal(0.3f, counts["#000002"], ShareTolerance);
    Assert.Equal(0.2f, counts["#000003"], ShareTolerance);
  }

  [Fact]
  public void TwoSets_DrawIndependently()
  {
    // Act: How often two sets with the same colors agree.
    var same = Seeds.Count(seed => ColorOf("mat", seed) == ColorOf("towel", seed)) / (float)Tries;

    // Assert: As often as chance makes them: 0.25 + 0.09 + 0.04.
    Assert.Equal(0.38f, same, ShareTolerance);
  }

  [Fact]
  public void SpellingOfTheSet_ChangesNoColor()
  {
    // Arrange: The same set, found by a name in capitals. A table finds any spelling only after it was copied into a catalog.
    var assets = new ThmAssets
    {
      ColorSets = new Dictionary<string, IReadOnlyList<ThmColor>>(Assets.ColorSets, StringComparer.OrdinalIgnoreCase),
    };

    // Act/Assert: Every seed gives the same color.
    Assert.All(Seeds.Take(100), seed => Assert.Equal(ColorOf("mat", seed), MaterialColorSets.ColorOf(assets, Material("MAT"), seed)));
  }

  [Theory]
  [InlineData("#A0b0C0", 5, null, "#A0b0C0")] // a color stays as it is written
  [InlineData("#nonsense", 5, null, "#nonsense")] // and isn't checked here
  [InlineData("mat", 0, "mat", "#000001")] // without a number, the first color
  [InlineData("single", 5, "single", "#000004")]
  [InlineData("empty", 5, "empty", null)]
  [InlineData("gone", 5, "gone", null)]
  [InlineData("", 5, "", null)]
  public void OtherTexts(string text, int seed, string? set, string? color)
  {
    // Act/Assert: The set the material names, and its color.
    Assert.Equal(set, MaterialColorSets.SetOf(Material(text)));
    Assert.Equal(color, ColorOf(text, seed));
  }

  [Fact]
  public void MaterialWithoutTheParameter_HasNoSetAndNoColor()
  {
    // Act/Assert: Nothing for both.
    Assert.Null(MaterialColorSets.SetOf(new ThmMaterial()));
    Assert.Null(MaterialColorSets.ColorOf(Assets, new ThmMaterial(), 5));
  }

  [Fact]
  public void NullArguments_Throw()
  {
    // Act/Assert: Each is named.
    Assert.Throws<ArgumentNullException>("material", () => MaterialColorSets.SetOf(null!));
    Assert.Throws<ArgumentNullException>("assets", () => MaterialColorSets.ColorOf(null!, new ThmMaterial(), 0));
    Assert.Throws<ArgumentNullException>("material", () => MaterialColorSets.ColorOf(Assets, null!, 0));
  }
}
