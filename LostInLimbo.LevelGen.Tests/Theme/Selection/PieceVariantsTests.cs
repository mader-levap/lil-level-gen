using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Tests.Theme.Selection;

/// <summary>Tests which look areas, pieces and components draw.</summary>
public sealed class PieceVariantsTests
{
  /// <summary>How many seeds, pieces or openings a test tries.</summary>
  private const int Tries = 200;

  /// <summary>Degeneration at which everything has decayed.</summary>
  private const float Full = 100f;

  /// <summary>Degeneration data that prefers worn looks and lets components differ.</summary>
  private static readonly ThmDegeneration Decay = new()
  {
    FullDegeneration = Full, ComponentMismatch = 0.6f, Context = new ThmContext { Prefer = new Dictionary<string, float> { ["w.worn"] = 20f } },
  };

  /// <summary>A theme path without preferences.</summary>
  private static readonly ResolvedPath Path =
    new ThemeResolver(ThmCatalog.CreateUnchecked(new ThmAssets(), Decay, [new ThmTheme { Key = "home" }])).Resolve(new ThmPath("home"))!;

  /// <summary>An asset with four looks, the last one worn.</summary>
  private static readonly ThmAsset Sofa = new() { Variants = [new ThmVariant(), new ThmVariant(), new ThmVariant { Tags = ["w.worn"] }] };

  /// <summary>The same without a worn look, so degeneration doesn't change its weights.</summary>
  private static readonly ThmAsset Leaf = new() { Variants = [new ThmVariant(), new ThmVariant(), new ThmVariant()] };

  /// <summary>An area; its id and seed are the same number.</summary>
  private static LookScope Area(int id, float degeneration = 0) => new(id, id, degeneration, Path);

  [Fact]
  public void AssetPerArea_LooksTheSameThroughoutTheArea_InAnyOrder()
  {
    // Arrange: Looks drawn area by area.
    var variants = new PieceVariants(Decay);
    var looks = Enumerable.Range(1, Tries).Select(id => variants.Of("sofa", Sofa, Area(id), 1)).ToArray();

    // Act: Draw them the other way round, for another piece, and each a second time.
    var other = new PieceVariants(Decay);
    for (var id = Tries; id >= 1; id--)
    {
      // Assert: The same look.
      Assert.True(other.Of("sofa", Sofa, Area(id), 7) == looks[id - 1], $"Area {id} should keep look {looks[id - 1]}.");
      Assert.True(other.Of("sofa", Sofa, Area(id), 8) == looks[id - 1], $"Area {id} should remember look {looks[id - 1]}.");
    }

    // Assert: Areas differ, and every look occurs.
    Assert.Equal(Sofa.Variants.Count + 1, looks.Distinct().Count());
  }

  [Fact]
  public void SpellingOfTheKey_ChangesNoLook()
  {
    // Arrange/Act: The looks of one asset under two spellings of its key.
    int[] LooksOf(string key) => Enumerable.Range(1, Tries).Select(id => new PieceVariants(Decay).Of(key, Sofa, Area(id), 1)).ToArray();

    // Assert: The same.
    Assert.Equal(LooksOf("home.sidetable"), LooksOf("home.sideTable"));
  }

  [Fact]
  public void AssetsOfOneArea_DrawIndependently()
  {
    // Arrange/Act: Two assets with the same looks in many areas.
    var variants = new PieceVariants(Decay);
    var same = Enumerable.Range(1, Tries).Count(id => variants.Of("sofa", Leaf, Area(id), 1) == variants.Of("chair", Leaf, Area(id), 1));

    // Assert: About one in four agree, not all.
    Assert.True(same is > Tries / 8 and < Tries / 2, $"{same} of {Tries} areas have the same look for both.");
  }

  [Fact]
  public void AssetPerPiece_VariesWithinAnArea_AndBetweenAreas()
  {
    // Arrange: An asset that draws its look piece by piece.
    var book = Sofa with { VariantScope = EnVariantScope.Piece };
    int[] LooksIn(int area) => Enumerable.Range(1, Tries).Select(piece => new PieceVariants(Decay).Of("book", book, Area(area), piece)).ToArray();

    // Act: Draw those of two areas, one of them twice.
    var (first, again, second) = (LooksIn(1), LooksIn(1), LooksIn(2));

    // Assert: Every look occurs; the same piece differs from area to area.
    Assert.Equal(Sofa.Variants.Count + 1, first.Distinct().Count());
    Assert.Equal(first, again);
    Assert.NotEqual(first, second);
  }

  [Fact]
  public void RisingDegeneration_OnlyMovesTowardTheWornLook()
  {
    // Arrange: Areas at rising degeneration.
    var changed = 0;
    for (var id = 1; id <= Tries; id++)
    {
      var before = 0;
      foreach (var degeneration in new[] { 0f, 25f, 50f, 75f, Full })
      {
        // Act: Draw.
        var look = new PieceVariants(Decay).Of("sofa", Sofa, Area(id, degeneration), 1);

        // Assert: The worn look is the last, so a look never goes back.
        Assert.True(degeneration == 0 || look >= before, $"Area {id}: look {before} became {look} at {degeneration}.");
        if (degeneration > 0 && look != before) changed++;
        before = look;
      }
    }
    Assert.True(changed > Tries / 4, $"Only {changed} changes.");
  }

  [Fact]
  public void Component_MatchesItsOpening_UntilDegenerationMakesSomeDiffer()
  {
    // Arrange: Openings with a look of their own each.
    var differing = new int[3];
    for (var opening = 1; opening <= Tries; opening++)
    {
      var look = opening % (Leaf.Variants.Count + 1);
      var differs = false;
      var step = 0;
      foreach (var degeneration in new[] { 0f, Full / 2, Full })
      {
        // Act: The look of its leaf.
        var differsNow = new PieceVariants(Decay).OfComponent(Leaf, look, Area(1, degeneration), opening, 0) != look;

        // Assert: One that differs keeps differing.
        Assert.True(!differs || differsNow, $"Opening {opening}: matches again at {degeneration}.");
        if (differsNow) differing[step]++;
        (differs, step) = (differsNow, step + 1);
      }
    }

    // Assert: None at first; then more and more, at most the share set (a quarter of those that draw match by chance).
    Assert.True(differing[0] == 0 && differing[1] > 0 && differing[2] > differing[1] && differing[2] < Tries * 0.6f,
      $"{string.Join(", ", differing)} of {Tries} differ.");
  }

  [Fact]
  public void Components_DifferOneByOne()
  {
    // Arrange: Full mismatch, so every component draws its own look.
    var variants = new PieceVariants(Decay with { ComponentMismatch = 1f });
    var area = Area(1, Full);
    int[] Looks(int index, LookScope scope) => Enumerable.Range(1, Tries).Select(opening => variants.OfComponent(Leaf, 0, scope, opening, index)).ToArray();

    // Act/Assert: The second component differs from the first, and both from those of another area.
    Assert.NotEqual(Looks(0, area), Looks(1, area));
    Assert.NotEqual(Looks(0, area), Looks(0, Area(2, Full)));
    Assert.Equal(Leaf.Variants.Count + 1, Looks(0, area).Distinct().Count());
  }

  [Fact]
  public void LookAnAssetLacks_IsTheBaseLook()
  {
    // Arrange: A component with one look beside the base look, and one with none.
    var variants = new PieceVariants(Decay);
    var plain = new ThmAsset();
    var two = new ThmAsset { Variants = [new ThmVariant()] };

    // Act/Assert: Numbers it has are kept; others, negative ones included, are the base look.
    Assert.Equal([0, 1, 0, 0], new[] { 0, 1, 2, -1 }.Select(look => PieceVariants.Shared(two, look)));
    Assert.Equal(1, variants.OfComponent(two, 1, Area(1), 1, 0));
    Assert.Equal(0, variants.OfComponent(two, 3, Area(1), 1, 0));
    Assert.Equal(0, variants.OfComponent(plain, 1, Area(1, Full), 1, 0));
    Assert.Equal(0, variants.Of("plain", plain, Area(1), 1));
  }
}
