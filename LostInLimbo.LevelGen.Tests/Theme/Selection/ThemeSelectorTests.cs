using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Tests.Theme.Selection;

/// <summary>Tests which assets and materials answer a query, and the draw between them.</summary>
public sealed class ThemeSelectorTests
{
  #region Helpers

  /// <summary>Parts of a small catalog with one theme <c>home</c>; tests fill in what they need.</summary>
  private sealed class Scene
  {
    /// <summary>Assets by key.</summary>
    public Dictionary<string, ThmAsset> Assets { get; init; } = [];

    /// <summary>Materials by key.</summary>
    public Dictionary<string, ThmMaterial> Materials { get; init; } = [];

    /// <summary>The theme.</summary>
    public ThmTheme Home { get; init; } = new();

    /// <summary>Degeneration data.</summary>
    public ThmDegeneration Degeneration { get; init; } = new();

    /// <summary>Chosen knob values of the theme.</summary>
    public Dictionary<string, string> Knobs { get; init; } = [];

    /// <summary>The selector; a second theme <c>other</c> includes nothing.</summary>
    public ThemeSelector Selector() => new(new ThemeResolver(
      ThmCatalog.CreateUnchecked(new ThmAssets { Assets = Assets, Materials = Materials }, Degeneration, [Home with { Key = "home" }, new ThmTheme { Key = "other" }]),
      new Dictionary<string, IReadOnlyDictionary<string, string>> { ["home"] = Knobs }));
  }

  /// <summary>An entity asset 1 × 0.5 × 2 m with tags.</summary>
  private static ThmAsset Item(params string[] tags) => new()
  {
    Kind = EnThmAssetKind.Entity, Tags = tags, Box = new(new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0.5f, 2f)),
  };

  /// <summary>A query for entities in the theme <c>home</c>.</summary>
  private static ThmQuery Query(string? subtheme = null, string? zone = null, float degeneration = 0f, string theme = "home") => new()
  {
    Path = new ThmPath(theme, subtheme, zone), Kind = EnThmAssetKind.Entity, Degeneration = degeneration,
  };

  /// <summary>The candidates as text, e.g. <c>chair:100 sofa:200</c>.</summary>
  private static string Text<T>(IEnumerable<ThmCandidate<T>> candidates) where T : notnull =>
    string.Join(" ", candidates.Select(candidate => $"{candidate.Key}:{candidate.Weight}"));

  /// <summary>A theme with the subtheme <c>flat</c> and the zone <c>bath</c>, and these includes.</summary>
  private static ThmTheme Home(params ThmInclude[] includes) => new()
  {
    Assets = includes, Subthemes = new Dictionary<string, ThmSubtheme> { ["flat"] = new(), ["villa"] = new() },
    Zones = new Dictionary<string, ThmZone> { ["bath"] = new(), ["hall"] = new() },
  };

  /// <summary>A theme with a knob <c>era</c> whose value <c>old</c>, the default, excludes tags.</summary>
  private static ThmTheme WithExclusions(ThmTheme theme, params string[] exclude) => theme with
  {
    Knobs = new Dictionary<string, ThmKnob>
    {
      ["era"] = new() { Default = "old", Values = new Dictionary<string, ThmKnobValue> { ["old"] = new() { Exclude = exclude }, ["new"] = new() } },
    },
  };

  #endregion

  #region Includes

  [Fact]
  public void Candidates_AreWhatTheIncludesAdmit_InKeyOrder()
  {
    // Arrange: Keys whose order differs from their listed one; the capital doesn't come first.
    var scene = new Scene
    {
      Assets = new() { ["b"] = Item("t.seat"), ["a.z"] = Item("t.seat"), ["a"] = Item("t.table"), ["Z"] = Item("t.seat"), ["old"] = Item("t.seat", "c.old") },
      Home = Home(new ThmInclude { Tags = ["t.seat"], Exclude = ["c.old"] }, new ThmInclude { Keys = ["a"], Weight = 2f }),
    };

    // Act/Assert: Named and tagged ones, the excluded one left out.
    Assert.Equal("a:200 a.z:100 b:100 Z:100", Text(scene.Selector().Candidates(Query())));
  }

  [Theory]
  [InlineData(null, null, "all")]
  [InlineData("flat", null, "all flat")]
  [InlineData("villa", "hall", "all")]
  [InlineData(null, "bath", "all bath")]
  [InlineData("flat", "bath", "all bath both flat")]
  [InlineData("gone", "bath", "all bath")]
  public void Candidates_OfALimitedInclude_NeedItsSubthemeAndZone(string? subtheme, string? zone, string expected)
  {
    // Arrange: One asset per limit.
    var scene = new Scene
    {
      Assets = new[] { "all", "flat", "bath", "both" }.ToDictionary(key => key, _ => Item()),
      Home = Home(new ThmInclude { Keys = ["all"] }, new ThmInclude { Keys = ["flat"], Subthemes = ["flat"] }, new ThmInclude { Keys = ["bath"], Zones = ["bath"] },
        new ThmInclude { Keys = ["both"], Subthemes = ["flat"], Zones = ["bath"] }),
    };

    // Act/Assert: A limit isn't met where the level is unset or unknown.
    Assert.Equal(expected, string.Join(" ", scene.Selector().Candidates(Query(subtheme, zone)).Select(candidate => candidate.Key)));
  }

  [Theory]
  [InlineData(0f, "")]
  [InlineData(79.9f, "")]
  [InlineData(80f, "open range")]
  [InlineData(120f, "open range")]
  [InlineData(120.1f, "open")]
  [InlineData(5000f, "open")]
  public void Candidates_OfADegenerationRange_IncludeBothEnds(float degeneration, string expected)
  {
    // Arrange: A range with an end and one without.
    var scene = new Scene
    {
      Assets = new() { ["range"] = Item(), ["open"] = Item() },
      Home = Home(new ThmInclude { Keys = ["range"], MinDegeneration = 80f, MaxDegeneration = 120f }, new ThmInclude { Keys = ["open"], MinDegeneration = 80f }),
    };

    // Act/Assert: Ranges are in configuration units.
    Assert.Equal(expected, string.Join(" ", scene.Selector().Candidates(Query(degeneration: degeneration)).Select(candidate => candidate.Key)));
  }

  [Fact]
  public void Candidates_AdmittedTwice_TakeTheHighestActiveWeight()
  {
    // Arrange: Three includes for one asset; the heaviest applies only to a zone.
    var scene = new Scene
    {
      Assets = new() { ["toy"] = Item("t.toy") },
      Home = Home(new ThmInclude { Tags = ["t.toy"], Weight = 0.5f }, new ThmInclude { Keys = ["toy"], Weight = 2f }, new ThmInclude { Keys = ["toy"], Weight = 7f, Zones = ["bath"] }),
    };

    // Act/Assert: Not a sum, and the zone's weight only there.
    var selector = scene.Selector();
    Assert.Equal("toy:200", Text(selector.Candidates(Query())));
    Assert.Equal("toy:700", Text(selector.Candidates(Query(zone: "bath"))));
  }

  [Fact]
  public void Candidates_OfAZoneInclude_AddWhatABroaderOneExcludes()
  {
    // Arrange: Toys are left out everywhere but in the bath.
    var scene = new Scene
    {
      Assets = new() { ["duck"] = Item("t.prop", "t.toy"), ["vase"] = Item("t.prop") },
      Home = Home(new ThmInclude { Tags = ["t.prop"], Exclude = ["t.toy"] }, new ThmInclude { Tags = ["t.toy"], Zones = ["bath"] }),
    };

    // Act/Assert: The duck comes back in the bath.
    var selector = scene.Selector();
    Assert.Equal("vase:100", Text(selector.Candidates(Query())));
    Assert.Equal("duck:100 vase:100", Text(selector.Candidates(Query(zone: "bath"))));
  }

  [Fact]
  public void Candidates_OfDegenerationIncludes_JoinTheThemesTheyName()
  {
    // Arrange: One intrusion for every theme and one for home; home's knob value forbids both.
    var scene = new Scene
    {
      Assets = new() { ["rubble"] = Item("t.rubble"), ["phone"] = Item("t.phone") },
      Home = WithExclusions(Home(), "t.rubble", "t.phone"),
      Degeneration = new ThmDegeneration
      {
        Assets = [new ThmDegenerationInclude { Tags = ["t.rubble"], MinDegeneration = 50f }, new ThmDegenerationInclude { Keys = ["phone"], MinDegeneration = 50f, Themes = ["home"], Weight = 3f }],
      },
    };

    // Act/Assert: Exempt from the knob, only from their degeneration on, only in their themes.
    var selector = scene.Selector();
    Assert.Equal("", Text(selector.Candidates(Query(degeneration: 49f))));
    Assert.Equal("phone:300 rubble:100", Text(selector.Candidates(Query(degeneration: 50f))));
    Assert.Equal("rubble:100", Text(selector.Candidates(Query(degeneration: 50f, theme: "other"))));
  }

  #endregion

  #region Knobs and preferences

  [Fact]
  public void Candidates_ExcludedByAKnob_AreGoneAtEveryDegenerationButAsIntrusions()
  {
    // Arrange: A television in normal content, a phone only as an intrusion, a radio as both, with different weights.
    var scene = new Scene
    {
      Assets = new() { ["phone"] = Item("c.modern"), ["radio"] = Item("c.modern"), ["tv"] = Item("c.modern"), ["vase"] = Item() },
      Home = WithExclusions(Home(new ThmInclude { Keys = ["tv", "radio", "vase"], Weight = 5f }, new ThmInclude { Keys = ["phone", "radio"], MinDegeneration = 100f }), "c.modern"),
    };

    // Act/Assert: The television never comes back; the radio comes with its intrusion's weight.
    var selector = scene.Selector();
    Assert.Equal("vase:500", Text(selector.Candidates(Query())));
    Assert.Equal("phone:100 radio:100 vase:500", Text(selector.Candidates(Query(degeneration: 1000f))));
  }

  [Fact]
  public void Candidates_WithAnotherKnobValue_AreNotExcluded()
  {
    // Arrange: The same knob, set to the value without exclusions.
    var scene = new Scene
    {
      Assets = new() { ["tv"] = Item("c.modern") }, Home = WithExclusions(Home(new ThmInclude { Keys = ["tv"] }), "c.modern"), Knobs = new() { ["era"] = "new" },
    };

    // Act/Assert: The television is back.
    Assert.Equal("tv:100", Text(scene.Selector().Candidates(Query())));
  }

  [Fact]
  public void Candidates_AreWeighedByThemeAndAreaTags_UntilDegenerationFlattensThem()
  {
    // Arrange: The theme prefers cheap things, degeneration worn ones.
    var scene = new Scene
    {
      Assets = new() { ["cheap"] = Item("c.cheap"), ["stove"] = Item("f.kitchen"), ["worn"] = Item("w.worn") },
      Home = Home(new ThmInclude { Keys = ["cheap", "stove", "worn"] }) with { Context = new ThmContext { Prefer = new Dictionary<string, float> { ["c.cheap"] = 3f } } },
      Degeneration = new ThmDegeneration { FullDegeneration = 100f, Context = new ThmContext { Prefer = new Dictionary<string, float> { ["w.worn"] = 4f } } },
    };

    // Act/Assert: Pristine, halfway and fully degenerated kitchens.
    var selector = scene.Selector();
    Assert.Equal("cheap:300 stove:200 worn:100", Text(selector.Candidates(Query() with { AreaTags = ["s.room", "f.kitchen"] })));
    Assert.Equal("cheap:200 stove:150 worn:250", Text(selector.Candidates(Query(degeneration: 50f) with { AreaTags = ["f.kitchen"] })));
    Assert.Equal("cheap:100 stove:100 worn:400", Text(selector.Candidates(Query(degeneration: 100f) with { AreaTags = ["f.kitchen"] })));
  }

  #endregion

  #region Filters

  [Fact]
  public void Candidates_NeedEveryRequiredTag_AndNoExcludedOne()
  {
    // Arrange: Assets with one or both of two tags, and one with a third.
    var scene = new Scene
    {
      Assets = new() { ["one"] = Item("t.seat"), ["two"] = Item("t.seat", "c.soft"), ["three"] = Item("t.seat", "c.soft", "c.old") },
      Home = Home(new ThmInclude { Tags = ["t.seat"] }),
    };

    // Act/Assert: All required, none excluded; the query's rules hold at any degeneration.
    var query = Query(degeneration: 1000f) with { Require = ["t.seat", "c.soft"], Exclude = ["c.gone", "c.old"] };
    Assert.Equal("two:100", Text(scene.Selector().Candidates(query)));
  }

  [Theory]
  [InlineData(1f, 0.5f, 2f, true)]
  [InlineData(0.9995f, 0.5f, 2f, true)] // within the tolerance
  [InlineData(0.99f, 0.5f, 2f, false)]
  [InlineData(1f, 0.49f, 2f, false)]
  [InlineData(1f, 0.5f, 1.9f, false)]
  [InlineData(0.5f, 1f, 2f, false)] // not turned to fit
  public void Candidates_NeedToFitTheBox(float x, float y, float z, bool fits)
  {
    // Arrange: One asset of 1 × 0.5 × 2 m.
    var scene = new Scene { Assets = new() { ["shelf"] = Item() }, Home = Home(new ThmInclude { Keys = ["shelf"] }) };

    // Act/Assert: Each axis on its own.
    Assert.Equal(fits, scene.Selector().Candidates(Query() with { MaxBox = new Vector3(x, y, z) }).Count == 1);
  }

  [Fact]
  public void Candidates_OfOpenings_NeedToFitTheSlot()
  {
    // Arrange: A narrow and a wide door.
    var door = new ThmAsset
    {
      Kind = EnThmAssetKind.Opening, Clear = new ThmClear(0.8f, 1.8f), Frame = new LilInset(0.1f, 0f, 0.1f, 0.1f), Depth = 0.1f,
      Fits = new ThmFits { Openings = new Dictionary<EnOpeningKind, IReadOnlyList<EnBoundaryKind>> { [EnOpeningKind.Doorway] = [EnBoundaryKind.Wall] } },
    };
    var scene = new Scene
    {
      Assets = new() { ["door"] = door, ["door.wide"] = door with { Clear = new ThmClear(1.6f, 1.8f) } }, Home = Home(new ThmInclude { Keys = ["door", "door.wide"] }),
    };

    // Act/Assert: Both without a slot, one in a slot 1 m wide.
    var query = Query() with { Kind = EnThmAssetKind.Opening };
    var selector = scene.Selector();
    Assert.Equal("door:100 door.wide:100", Text(selector.Candidates(query)));
    var slot = new OpeningSlot(EnOpeningKind.Doorway, EnBoundaryKind.Wall, 0.15f, 1, 2, default);
    Assert.Equal("door:100", Text(selector.Candidates(query with { OpeningSlot = slot })));
  }

  [Fact]
  public void Candidates_OfDressings_NeedToDressTheOpening()
  {
    // Arrange: A curtain and a sign, included next to an entity.
    static ThmAsset Dressing(EnOpeningKind kind) => new() { Kind = EnThmAssetKind.Dressing, Fits = new ThmFits { Dresses = [kind] } };
    var scene = new Scene
    {
      Assets = new() { ["curtain"] = Dressing(EnOpeningKind.Window), ["sign"] = Dressing(EnOpeningKind.Doorway), ["vase"] = Item() },
      Home = Home(new ThmInclude { Keys = ["curtain", "sign", "vase"] }),
    };

    // Act/Assert: Any dressing, and one for windows; the kind filters the entity.
    var query = Query() with { Kind = EnThmAssetKind.Dressing };
    Assert.Equal("curtain:100 sign:100", Text(scene.Selector().Candidates(query)));
    Assert.Equal("curtain:100", Text(scene.Selector().Candidates(query with { Dresses = EnOpeningKind.Window })));
  }

  [Fact]
  public void Candidates_NeverHoldPartsAndMirroredTwins()
  {
    // Arrange: Every way to name another asset, all openings included.
    static ThmAsset Opening(string? mirror = null, ThmOpeningParts? parts = null) => new() { Kind = EnThmAssetKind.Opening, Tags = ["t.opening"], Mirror = mirror, Parts = parts };
    var scene = new Scene
    {
      Assets = new()
      {
        ["single"] = Opening("single.twin"), ["single.twin"] = Opening(),
        ["pair.b"] = Opening("pair.a"), ["pair.a"] = Opening("pair.b"), // name each other: the first key stays
        ["self"] = Opening("self"),
        ["window"] = Opening(parts: new ThmOpeningParts { Left = "window.left", Middle = "window", Right = "window.right" }),
        ["window.left"] = Opening("window.right"), ["window.right"] = Opening("window.left"), // parts, so neither stays
      },
      Home = Home(new ThmInclude { Tags = ["t.opening"] }),
    };

    // Act/Assert: Only assets that stand for themselves.
    Assert.Equal("pair.a:100 self:100 single:100 window:100", Text(scene.Selector().Candidates(Query() with { Kind = EnThmAssetKind.Opening })));
  }

  [Fact]
  public void Candidates_NeverHoldVersionsForWalls()
  {
    // Arrange: A tub with a version, both included by tag, and the version by its key as well.
    var scene = new Scene
    {
      Assets = new() { ["tub"] = Item("t.tub"), ["tub.back"] = Item("t.tub") with { VersionOf = "tub", NeedsWalls = EnThmSides.YMinus } },
      Home = Home(new ThmInclude { Tags = ["t.tub"] }, new ThmInclude { Keys = ["tub.back"] }),
    };

    // Act/Assert: Only the tub itself, as likely as without its version. The selector knows the version.
    var selector = scene.Selector();
    Assert.Equal("tub:100", Text(selector.Candidates(Query() with { Require = ["t.tub"] })));
    Assert.Equal("tub.back", selector.Versions.For("tub", EnThmSides.YMinus));
  }

  [Fact]
  public void Candidates_WithoutAKnownTheme_AreEmpty()
  {
    // Act/Assert: Free void, and a theme the catalog lacks.
    var selector = new Scene { Assets = new() { ["vase"] = Item() }, Home = Home(new ThmInclude { Keys = ["vase"] }) }.Selector();
    Assert.Empty(selector.Candidates(Query() with { Path = null }));
    Assert.Empty(selector.Candidates(Query(theme: "gone")));
    Assert.Empty(selector.MaterialCandidates(Query(theme: "gone")));
  }

  [Fact]
  public void Candidates_WhenThereAreNone_AreReported()
  {
    // Arrange: A selector that reports, over a catalog with one vase and one material.
    var scene = new Scene
    {
      Assets = new() { ["vase"] = Item("t.vase") }, Materials = new() { ["wood"] = new() { Tags = ["t.wood"] } },
      Home = Home(new ThmInclude { Keys = ["vase"] }) with { Materials = [new ThmInclude { Keys = ["wood"] }] },
    };
    var reported = new List<(ThmQuery, bool)>();
    var selector = new ThemeSelector(scene.Selector().Resolver, (query, isMaterial) => reported.Add((query, isMaterial)));
    var (lamp, tile) = (Query() with { Require = ["t.lamp"] }, new ThmQuery { Path = Query().Path, Require = ["t.tile"] });

    // Act: Ask for things that are there, and for some that aren't, in all four ways.
    _ = selector.Candidates(Query() with { Require = ["t.vase"] });
    _ = selector.MaterialCandidates(new ThmQuery { Path = Query().Path, Require = ["t.wood"] });
    _ = selector.Candidates(lamp);
    _ = selector.Pick(lamp, new SeededRandom(1));
    _ = selector.MaterialCandidates(tile);
    _ = selector.PickMaterial(tile, new SeededRandom(1));

    // Assert: Only the empty ones, each time, and whether they asked for materials.
    Assert.Equal([(lamp, false), (lamp, false), (tile, true), (tile, true)], reported);
  }

  [Fact]
  public void Candidates_OfAnInvalidQuery_Throw()
  {
    // Arrange: Queries for kinds never picked, and with a field of another kind.
    var selector = new Scene().Selector();
    var slot = new OpeningSlot(EnOpeningKind.Doorway, EnBoundaryKind.Wall, 0.15f, 1, 2, default);
    ThmQuery[] queries =
    [
      Query() with { Kind = EnThmAssetKind.None }, Query() with { Kind = EnThmAssetKind.OpeningPart }, Query() with { Kind = EnThmAssetKind.EntityPart }, Query() with { Kind = (EnThmAssetKind)99 },
      Query() with { Kind = EnThmAssetKind.Opening, MaxBox = Vector3.One }, Query() with { OpeningSlot = slot }, Query() with { Dresses = EnOpeningKind.Window },
    ];

    // Act/Assert: Each is refused, also in free void.
    foreach (var query in queries) Assert.Throws<ArgumentException>("query", () => selector.Candidates(query with { Path = null }));
    Assert.Throws<ArgumentOutOfRangeException>("degeneration", () => selector.Candidates(Query(degeneration: -1f)));
  }

  #endregion

  #region Materials

  [Fact]
  public void MaterialCandidates_ComeFromTheThemesMaterialIncludes()
  {
    // Arrange: Paints with a preferred tag, one excluded by the knob value, and one from degeneration.
    var scene = new Scene
    {
      Materials = new()
      {
        ["neon"] = new() { Tags = ["t.paint", "c.modern"] }, ["blood"] = new() { Tags = ["t.stain"] }, ["red"] = new() { Tags = ["t.paint", "c.warm"] },
        ["white"] = new() { Tags = ["t.paint"] },
      },
      Home = WithExclusions(Home() with
      {
        Materials = [new ThmInclude { Tags = ["t.paint"] }], Context = new ThmContext { Prefer = new Dictionary<string, float> { ["c.warm"] = 2f } },
      }, "c.modern"),
      Degeneration = new ThmDegeneration { Materials = [new ThmDegenerationInclude { Tags = ["t.stain"], MinDegeneration = 200f }] },
    };

    // Act/Assert: The same rules as for assets; fields about assets are ignored.
    var selector = scene.Selector();
    Assert.Equal("red:200 white:100", Text(selector.MaterialCandidates(Query() with { MaxBox = Vector3.Zero })));
    Assert.Equal("blood:100 red:100 white:100", Text(selector.MaterialCandidates(Query(degeneration: 200f))));
    Assert.Equal("white", selector.PickMaterial(Query() with { Exclude = ["c.warm"] }, new SeededRandom(1))?.Key);
  }

  #endregion

  #region Pick

  [Fact]
  public void Pick_WithNoneOrOneCandidate_DrawsNothing()
  {
    // Arrange: One vase and no lamp.
    var selector = new Scene { Assets = new() { ["vase"] = Item("t.vase") }, Home = Home(new ThmInclude { Keys = ["vase"] }) }.Selector();
    var random = new SeededRandom(5);

    // Act: Pick the vase, and a lamp.
    var vase = selector.Pick(Query(), random);
    var lamp = selector.Pick(Query() with { Require = ["t.lamp"] }, random);

    // Assert: The only one and null, with the random sequence untouched.
    Assert.Equal("vase", vase?.Key);
    Assert.True(lamp is null, "Without candidates there is no pick.");
    Assert.Equal(new SeededRandom(5).NextULong(), random.NextULong());
  }

  [Fact]
  public void Pick_FollowsTheWeights_AndTheSeed()
  {
    // Arrange: Weights 1 : 2 : 7.
    var scene = new Scene
    {
      Assets = new() { ["a"] = Item(), ["b"] = Item(), ["c"] = Item() },
      Home = Home(new ThmInclude { Keys = ["a"] }, new ThmInclude { Keys = ["b"], Weight = 2f }, new ThmInclude { Keys = ["c"], Weight = 7f }),
    };
    const int count = 20_000;

    // Act: Two runs of one seed, on selectors of their own.
    var runs = Enumerable.Range(0, 2).Select(_ =>
    {
      var (selector, random) = (scene.Selector(), new SeededRandom(11));
      return Enumerable.Range(0, count).Select(_ => selector.Pick(Query(), random)!.Value.Key).ToArray();
    }).ToArray();

    // Assert: The same picks, in about the asked proportions.
    Assert.Equal(runs[0], runs[1]);
    foreach (var (key, share) in new[] { ("a", 0.1), ("b", 0.2), ("c", 0.7) })
      Assert.InRange(runs[0].Count(pick => pick == key) / (double)count, share - 0.02, share + 0.02);
  }

  #endregion
}
