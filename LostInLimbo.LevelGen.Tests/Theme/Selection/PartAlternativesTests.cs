using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Tests.Theme.Selection;

/// <summary>Tests which of its alternatives a component of an opening is.</summary>
public sealed class PartAlternativesTests
{
  /// <summary>How many openings or units a test tries.</summary>
  private const int Tries = 2000;

  /// <summary>Degeneration at which everything has decayed.</summary>
  private const float Full = 100f;

  /// <summary>Degeneration data that prefers worn parts and lets components differ.</summary>
  private static readonly ThmDegeneration Decay = new()
  {
    FullDegeneration = Full, ComponentMismatch = 0.6f, Context = new ThmContext { Prefer = new Dictionary<string, float> { ["w.worn"] = 20f } },
  };

  /// <summary>Parts by key.</summary>
  private static readonly Dictionary<string, ThmAsset> Parts = new()
  {
    ["plain"] = new(), ["glass"] = new(), ["old"] = new() { Tags = ["c.old"] }, ["worn"] = new() { Tags = ["w.worn"] },
    ["plain.mirrored"] = new(), ["glass.mirrored"] = new(),
  };

  /// <summary>A theme path; its theme prefers and excludes some tags.</summary>
  private static ResolvedPath Path(float? preferOld = null, string? exclude = null)
  {
    var theme = new ThmTheme
    {
      Key = "home",
      Context = preferOld is { } factor ? new ThmContext { Prefer = new Dictionary<string, float> { ["c.old"] = factor } } : null,
      Knobs = exclude is null ? new Dictionary<string, ThmKnob>() : new Dictionary<string, ThmKnob>
      {
        ["era"] = new() { Default = "new", Values = new Dictionary<string, ThmKnobValue> { ["new"] = new() { Exclude = [exclude] } } },
      },
    };
    return new ThemeResolver(ThmCatalog.CreateUnchecked(new ThmAssets(), Decay, [theme])).Resolve(new ThmPath("home"))!;
  }

  /// <summary>An area; its id and seed are the same number.</summary>
  private static LookScope Area(int id, float degeneration = 0, ResolvedPath? path = null) => new(id, id, degeneration, path ?? Path());

  /// <summary>A component with an alternative.</summary>
  private static ThmOpeningComponent Component(string asset, string other, float weight = 1f, EnAlternativeScope scope = EnAlternativeScope.Opening) =>
    new() { Asset = asset, Alternatives = [new ThmAlternative { Asset = other, Weight = weight }], AlternativeScope = scope };

  /// <summary>What draws.</summary>
  private static PartAlternatives Create() => new(Parts, new PieceVariants(Decay), Decay);

  /// <summary>What a component is in many openings of one area.</summary>
  private static string[] Draw(ThmOpeningComponent component, LookScope area, LookScope? unit = null, int index = 0)
  {
    var alternatives = Create();
    return Enumerable.Range(1, Tries).Select(opening => alternatives.KeyOf(component, index, opening, area, unit ?? area)).ToArray();
  }

  /// <summary>Share of a key.</summary>
  private static double Share(string[] keys, string key) => keys.Count(drawn => drawn == key) / (double)keys.Length;

  [Fact]
  public void WithoutAlternatives_IsTheComponentsOwnAsset() =>
    // Act/Assert: Nothing to draw.
    Assert.All(Draw(new ThmOpeningComponent { Asset = "plain" }, Area(1, Full)), key => Assert.Equal("plain", key));

  [Theory]
  [InlineData(0.5f, 1 / 3d)]
  [InlineData(1f, 1 / 2d)]
  [InlineData(3f, 3 / 4d)]
  public void Weight_SaysHowOftenAnAlternativeIsDrawn(float weight, double expected)
  {
    // Act: Many doors of one room.
    var share = Share(Draw(Component("plain", "glass", weight), Area(1)), "glass");

    // Assert: About as often as its weight says, against 1 for the own asset.
    Assert.InRange(share, expected - 0.05, expected + 0.05);
  }

  [Fact]
  public void SameOpening_DrawsTheSame_ButAreasAndComponentsDiffer()
  {
    // Arrange: One component.
    var leaf = Component("plain", "glass");

    // Act/Assert: Repeated, the same; in another area, or as another component, something else.
    Assert.Equal(Draw(leaf, Area(1)), Draw(leaf, Area(1)));
    Assert.NotEqual(Draw(leaf, Area(1)), Draw(leaf, Area(2)));
    Assert.NotEqual(Draw(leaf, Area(1)), Draw(leaf, Area(1), index: 1));
  }

  [Theory]
  [InlineData(EnAlternativeScope.Opening)]
  [InlineData(EnAlternativeScope.Unit)]
  public void MirroredTwin_DrawsTheTwinOfTheSamePart(EnAlternativeScope scope)
  {
    // Act: The same openings with a component and with that of the mirrored door, in decayed rooms.
    var (plain, mirrored) = (Draw(Component("plain", "glass", 0.5f, scope), Area(1, Full), Area(9)),
      Draw(Component("plain.mirrored", "glass.mirrored", 0.5f, scope), Area(1, Full), Area(9)));

    // Assert: The same choice.
    Assert.Equal(plain.Select(key => key + ".mirrored"), mirrored);
  }

  [Fact]
  public void PreferredTag_ChangesTheWeight()
  {
    // Act: A theme without a preference, and one that prefers old parts.
    double ShareOfOld(float? prefer) => Share(Draw(Component("plain", "old"), Area(1, path: Path(prefer))), "old");

    // Assert: Even odds become three to one.
    Assert.InRange(ShareOfOld(null), 0.45, 0.55);
    Assert.InRange(ShareOfOld(3f), 0.70, 0.80);
  }

  [Fact]
  public void ExcludedTag_RulesAnAlternativeOut_ButNeverTheOwnAsset()
  {
    // Arrange: A knob value that excludes old parts.
    var area = Area(1, path: Path(exclude: "c.old"));

    // Act/Assert: An old alternative never comes; an old own asset still does.
    Assert.Equal(0, Share(Draw(Component("plain", "old"), area), "old"));
    Assert.InRange(Share(Draw(Component("old", "plain"), area), "old"), 0.45, 0.55);
  }

  [Fact]
  public void Unit_DrawsTheSameInAllItsRooms()
  {
    // Arrange: A handle that a unit shares.
    var handle = Component("plain", "glass", scope: EnAlternativeScope.Unit);

    // Act: The doors of two rooms in each of many units.
    var alternatives = Create();
    var units = Enumerable.Range(1, Tries).Select(unit => new[] { 1, 2, 3, 4 }
      .Select(opening => alternatives.KeyOf(handle, 0, opening, Area(opening % 2 + 1), Area(unit))).Distinct().ToArray()).ToArray();

    // Assert: One handle in each; about half of the units have either.
    Assert.All(units, keys => Assert.Single(keys));
    Assert.InRange(Share(units.Select(keys => keys[0]).ToArray(), "glass"), 0.45, 0.55);
  }

  [Fact]
  public void DegenerationOfTheRoom_MakesSomePartsOfAUnitDiffer()
  {
    // Arrange: A handle that a unit shares, in rooms at rising degeneration.
    var handle = Component("plain", "glass", scope: EnAlternativeScope.Unit);
    var shared = Draw(handle, Area(1), Area(9))[0];

    // Act: How many differ.
    var differing = new[] { 0f, Full / 2, Full }.Select(degeneration => Draw(handle, Area(1, degeneration), Area(9)).Count(key => key != shared)).ToArray();

    // Assert: None at first, then more and more; half of the 60 % that draw for themselves get the same by chance.
    Assert.Equal(0, differing[0]);
    Assert.True(differing[1] > 0 && differing[2] > differing[1], string.Join(", ", differing));
    Assert.InRange(differing[2] / (double)Tries, 0.25, 0.35);
  }

  [Fact]
  public void Degeneration_FavorsWornParts()
  {
    // Act: The same doors pristine and decayed.
    var (pristine, decayed) = (Draw(Component("plain", "worn", 0.1f), Area(1)), Draw(Component("plain", "worn", 0.1f), Area(1, Full)));

    // Assert: Many more worn ones, and none that is replaced by a new one.
    Assert.True(Share(decayed, "worn") > 4 * Share(pristine, "worn"), $"{Share(pristine, "worn")} became {Share(decayed, "worn")}.");
    Assert.DoesNotContain(pristine.Zip(decayed), pair => pair is ("worn", "plain"));
  }

  [Fact]
  public void AlternativeTheCatalogLacks_CountsWithItsWeight()
  {
    // Act/Assert: It has no tags to weigh; the realizer shows a stand-in for it, as for any missing part.
    Assert.InRange(Share(Draw(Component("plain", "gone"), Area(1)), "gone"), 0.45, 0.55);
  }
}
