using System.Collections;
using System.Collections.ObjectModel;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Data.Theme;

/// <summary>Tests <see cref="ThmCatalog"/>: it can't be changed, its order is fixed, and nulls are rejected.</summary>
public sealed class ThmCatalogTests
{
  /// <summary>Text of a whole catalog, to compare its content and order.</summary>
  private static string TextOf(ThmCatalog catalog) => string.Join("\n",
    catalog.Themes.Values.Select(LevelGenSerializer.SerializeTheme)
      .Prepend(LevelGenSerializer.SerializeDegeneration(catalog.Degeneration))
      .Prepend(LevelGenSerializer.SerializeAssets(catalog.Assets)));

  /// <summary>Visits every collection of a catalog.</summary>
  private static void VisitCollections(ThmCatalog catalog, Action<string, IEnumerable> visit)
  {
    visit("Themes", catalog.Themes);
    foreach (var root in new object[] { catalog.Assets, catalog.Degeneration, catalog.Themes })
    {
      TestCatalogs.Walk(root, (owner, property, value) =>
      {
        if (value is IEnumerable items and not string) visit(owner == null ? "(nested)" : $"{owner.GetType().Name}.{property!.Name}", items);
      });
    }
  }

  /// <summary>Tests that a catalog can't be changed.</summary>
  public sealed class IsolationTests
  {
    [Fact]
    public void Create_WhenSourceCollectionsChangeAfterwards_KeepsItsData()
    {
      // Arrange: A catalog, its text, and every filled collection it was made from.
      var assets = TestCatalogs.Assets();
      var degeneration = TestCatalogs.Degeneration();
      var themes = new List<ThmTheme> { TestCatalogs.Theme() };
      var catalog = ThmCatalog.CreateUnchecked(assets, degeneration, themes);
      var before = TextOf(catalog);
      var sources = new List<object> { themes };
      foreach (var root in new object[] { assets, degeneration, themes })
      {
        TestCatalogs.Walk(root, (_, _, value) =>
        {
          if (value is ICollection { Count: > 0 }) sources.Add(value);
        });
      }

      // Act: Empty all of them.
      foreach (var source in sources)
      {
        if (source is IDictionary dictionary) dictionary.Clear();
        else ((IList)source).Clear();
      }

      // Assert: The sources did change, the catalog didn't.
      Assert.True(assets.Assets.Count == 0 && themes.Count == 0, "The sources should be empty now.");
      Assert.True(before == TextOf(catalog), "Changing the source changed the catalog.");
    }

    [Fact]
    public void Create_ReturnsOnlyReadOnlyCollections()
    {
      // Arrange: A catalog with everything filled, plus empty collections in its bare entries.
      var catalog = TestCatalogs.Catalog();

      // Act: Find collections a caller could cast back and change.
      var mutable = new SortedSet<string>(StringComparer.Ordinal);
      VisitCollections(catalog, (name, items) =>
      {
        var type = items.GetType();
        var definition = type.IsGenericType ? type.GetGenericTypeDefinition() : null;
        if (definition != typeof(ReadOnlyCollection<>) && definition != typeof(ReadOnlyDictionary<,>) && definition != typeof(KeyTable<>)) mutable.Add($"{name} ({type.Name})");
      });

      // Assert: None.
      Assert.True(mutable.Count == 0, "Not copied: " + string.Join(", ", mutable));
    }
  }

  /// <summary>Tests the order of entries.</summary>
  public sealed class OrderTests
  {
    [Fact]
    public void Create_WithEntriesInOppositeOrder_GivesSameCatalog()
    {
      // Act: Make the same data in both orders.
      var forward = TestCatalogs.Catalog();
      var backward = TestCatalogs.Catalog(reversed: true);

      // Assert: Same data and same order.
      DeepAssert.Equal(forward, backward);
      Assert.True(TextOf(forward) == TextOf(backward), "The order of entries depends on the input.");
    }

    [Fact]
    public void Create_SortsEveryDictionaryByKey()
    {
      // Act: Find dictionaries that don't enumerate in ascending key order.
      var unsorted = new SortedSet<string>(StringComparer.Ordinal);
      VisitCollections(TestCatalogs.Catalog(reversed: true), (name, items) =>
      {
        if (items is not IDictionary dictionary) return;
        var keys = dictionary.Keys.Cast<object>().ToList();
        for (var index = 1; index < keys.Count; index++)
        {
          var order = keys[index] is string text ? CatalogKeys.Comparer.Compare((string)keys[index - 1], text) : Comparer.Default.Compare(keys[index - 1], keys[index]);
          if (order >= 0) unsorted.Add(name);
        }
      });

      // Assert: None.
      Assert.True(unsorted.Count == 0, "Not in key order: " + string.Join(", ", unsorted));
    }

    [Fact]
    public void Create_SortsKeysWhateverTheirCaseAndEnumsByValue()
    {
      // Act: Read the keys of one dictionary of each sort.
      var catalog = TestCatalogs.Catalog();

      // Assert: Capitals don't come first but stay, and enum values ascending.
      Assert.Equal(["wall.a", "Wall.b"], catalog.Assets.BoundaryTypes.Keys);
      Assert.Equal([EnSurfaceRole.WallInterior, EnSurfaceRole.Mass], catalog.Themes["test"].Defaults!.Finishes.Keys);
      Assert.Equal(["other", "test"], catalog.Themes.Keys);
    }
  }

  /// <summary>Tests that upper and lower case make no difference in keys.</summary>
  public sealed class SpellingTests
  {
    [Fact]
    public void Tables_FindEntriesByAnySpelling_AndKeepTheirOwn()
    {
      // Arrange: A catalog with a key in mixed case.
      var parts = new TestCatalogs.Valid();
      parts.Assets["home.sideTable"] = parts.Assets["sofa.old"];

      // Act: Build it, and write and read its assets.
      var catalog = parts.Create();
      var loaded = LevelGenSerializer.DeserializeAssets(LevelGenSerializer.SerializeAssets(catalog.Assets));

      // Assert: Found by other spellings; listed and written as it was given.
      Assert.True(catalog.Assets.Assets.ContainsKey("home.sidetable") && catalog.Assets.Assets.ContainsKey("HOME.SideTable"), "Another spelling wasn't found.");
      Assert.True(catalog.Themes.ContainsKey("HOME") && catalog.Themes["home"].Zones.ContainsKey("Bath"), "Another spelling of a theme or zone wasn't found.");
      Assert.Contains("home.sideTable", catalog.Assets.Assets.Keys);
      Assert.Contains("home.sideTable", loaded.Assets.Keys);
    }

    [Fact]
    public void References_GetTheSpellingOfTheEntryTheyName()
    {
      // Arrange: A sound catalog, once as it is and once with every entry's key in capitals but not where others refer to it.
      var plain = TestCatalogs.Styled.Shared;

      // Act: Build the second one, with its checks.
      var respelled = TestCatalogs.Respelled(plain, out var keys);

      // Assert: No other spelling is left anywhere, and apart from that it is the same catalog.
      var text = TextOf(respelled);
      Assert.True(keys.Count > 40, $"Only {keys.Count} keys were changed.");
      var left = keys.Where(key => text.Contains($"\"{key}\"", StringComparison.Ordinal)).ToList();
      Assert.True(left.Count == 0, "Still in the old spelling: " + string.Join(", ", left));
      Assert.Equal(TextOf(plain).ToLowerInvariant(), text.ToLowerInvariant());
    }

    [Fact]
    public void References_OfPanelsAndDegeneration_GetTheSpellingOfTheirEntry()
    {
      // Arrange: Panels for a boundary type and degeneration content for a theme, both named in capitals.
      var parts = new TestCatalogs.Valid();
      var byType = new Dictionary<string, ThmPanelSet> { ["WALL.Glass"] = new() { TwoSided = "pane" } };
      parts.HomeDefaults = parts.HomeDefaults with { Panels = parts.HomeDefaults.Panels! with { ByType = byType } };
      parts.Degeneration = parts.Degeneration with { Assets = [parts.Degeneration.Assets[0] with { Themes = ["HOME"] }] };

      // Act: Build the catalog, with its checks.
      var catalog = parts.Create();

      // Assert: Both are spelled like the entries they name.
      Assert.Equal(["wall.glass"], catalog.Themes["home"].Defaults!.Panels!.ByType.Keys);
      Assert.Equal(["home"], catalog.Degeneration.Assets[0].Themes);
    }

    [Fact]
    public void ColorOfAMaterial_GetsTheSpellingOfItsSet_AndACodeStays()
    {
      // Arrange: A material that names its set in capitals, and one with a code.
      var parts = new TestCatalogs.Valid();
      parts.Materials["terry"] = Colored("TOWELS");
      parts.Materials["wood"] = Colored("#aaBBcc");

      // Act: Build the catalog, with its checks.
      var materials = parts.Create().Assets.Materials;

      // Assert: Spelled like the set; the code as it was. Other parameters stay.
      Assert.Equal("towels", materials["terry"].Params["color"]);
      Assert.Equal("#aaBBcc", materials["wood"].Params["color"]);
      Assert.Equal("TOWELS", materials["terry"].Params["texture"]);

      static ThmMaterial Colored(string color) => new() { Params = new Dictionary<string, string> { ["color"] = color, ["texture"] = "TOWELS" } };
    }

    [Fact]
    public void TextureAndWearSetOfAMaterial_GetTheSpellingOfTheirSets()
    {
      // Arrange: A material that names its texture set and its wear set in capitals, with a color set of the same key.
      var parts = new TestCatalogs.Valid();
      parts.ColorSets["label"] = parts.ColorSets["towels"];
      parts.Materials["paper"] = new ThmMaterial { Params = new Dictionary<string, string> { ["color"] = "LABEL", ["textureSet"] = "LABEL", ["wear"] = "THREADbare" } };

      // Act: Build the catalog, with its checks.
      var parameters = parts.Create().Assets.Materials["paper"].Params;

      // Assert: All are spelled like their sets.
      Assert.Equal("threadbare", parameters["wear"]);
      Assert.Equal("label", parameters["textureSet"]);
      Assert.Equal("label", parameters["color"]);
    }

    [Fact]
    public void Tags_StillMatchExactly()
    {
      // Arrange: A tag in capitals.
      var parts = new TestCatalogs.Valid();
      parts.Asset("sofa", asset => asset with { Tags = ["t.Seat"] });

      // Act/Assert: Refused.
      Assert.Contains($"{EnIssueCode.CatalogTagInvalid}: assets/sofa:", Assert.Throws<ArgumentException>(() => parts.Create()).Message);
    }

    [Fact]
    public void Create_WithTwoKeysThatDifferInCase_ThrowsNamingThePlace()
    {
      // Arrange: Two assets, and two zones of a theme.
      var assets = new TestCatalogs.Valid();
      assets.Assets["Sofa"] = assets.Assets["sofa"];
      var zones = new TestCatalogs.Valid();
      zones.Home = zones.Home with { Zones = TestCatalogs.Valid.With(zones.Home.Zones, "Bath", new ThmZone()) };

      // Act/Assert: Refused with and without checks, naming the place.
      Assert.StartsWith("Assets[Sofa] is there twice", Assert.Throws<ArgumentException>("assets", () => assets.Create()).Message);
      Assert.StartsWith("[0].Zones[Bath] is there twice", Assert.Throws<ArgumentException>("themes", () => zones.Create()).Message);
      Assert.Throws<ArgumentException>("assets", () => ThmCatalog.CreateUnchecked(assets.Tables, assets.Degeneration, assets.Themes));
    }
  }

  /// <summary>Tests rejected input.</summary>
  public sealed class RejectionTests
  {
    [Fact]
    public void Create_WithNullArgument_ThrowsArgumentNullException()
    {
      // Act/Assert: Each argument is named.
      Assert.Throws<ArgumentNullException>("assets", () => ThmCatalog.Create(null!, new ThmDegeneration(), []));
      Assert.Throws<ArgumentNullException>("degeneration", () => ThmCatalog.Create(new ThmAssets(), null!, []));
      Assert.Throws<ArgumentNullException>("themes", () => ThmCatalog.Create(new ThmAssets(), new ThmDegeneration(), null!));
    }

    [Fact]
    public void Create_WithNoThemes_IsEmpty()
    {
      // Act: Create from bare data.
      var catalog = ThmCatalog.Create(new ThmAssets { Id = "bare" }, new ThmDegeneration(), []);

      // Assert: Empty, not null.
      Assert.True(catalog.Themes.Count == 0 && catalog.Assets.Assets.Count == 0, "Expected an empty catalog.");
    }

    [Fact]
    public void Create_WithTwoThemesOfSameKey_ThrowsNamingTheKey()
    {
      // Arrange: Two themes, one key.
      var parts = new TestCatalogs.Valid();
      parts.Themes.Add(parts.Home with { Name = "Other" });

      // Act: Create the catalog, with and without checks.
      var isChecked = Assert.Throws<ArgumentException>(() => parts.Create());
      var isUnchecked = Assert.Throws<ArgumentException>("themes", () => ThmCatalog.CreateUnchecked(parts.Tables, parts.Degeneration, parts.Themes));

      // Assert: The key is in both messages; the checked one has it as an ordinary error.
      Assert.Contains($"{EnIssueCode.CatalogThemeKeyDuplicate}: home:", isChecked.Message);
      Assert.Contains("'home'", isUnchecked.Message);
    }

    [Fact]
    public void Create_WithErrors_ThrowsNamingEachWithItsCode()
    {
      // Arrange: Two errors in different places.
      var parts = new TestCatalogs.Valid();
      parts.Asset("sofa", asset => asset with { Tags = ["seat"] });
      parts.Home = parts.Home with { Builder = "" };

      // Act: Create the catalog.
      var exception = Assert.Throws<ArgumentException>(() => parts.Create());

      // Assert: Both are listed.
      Assert.Contains("2 error(s)", exception.Message);
      Assert.Contains($"{EnIssueCode.CatalogTagInvalid}: assets/sofa:", exception.Message);
      Assert.Contains($"{EnIssueCode.CatalogBuilderMissing}: home:", exception.Message);
    }

    [Fact]
    public void Create_WithManyErrors_ListsTheFirstTwentyAndCountsTheRest()
    {
      // Arrange: 23 materials with a bad tag each.
      var parts = new TestCatalogs.Valid();
      for (var index = 0; index < 23; index++) parts.Materials[$"bad{index}"] = new ThmMaterial { Tags = ["bad"] };

      // Act: Create the catalog.
      var exception = Assert.Throws<ArgumentException>(() => parts.Create());

      // Assert: 20 lines and the rest as a number.
      Assert.Equal(20, exception.Message.Split(nameof(EnIssueCode.CatalogTagInvalid)).Length - 1);
      Assert.EndsWith("and 3 more.", exception.Message);
    }

    [Fact]
    public void Create_WithTwentyErrors_ListsAllAndCountsNone()
    {
      // Arrange: As many errors as are listed.
      var parts = new TestCatalogs.Valid();
      for (var index = 0; index < 20; index++) parts.Materials[$"bad{index}"] = new ThmMaterial { Tags = ["bad"] };

      // Act: Create the catalog.
      var exception = Assert.Throws<ArgumentException>(() => parts.Create());

      // Assert: 20 lines, and no rest of 0.
      Assert.Equal(20, exception.Message.Split(nameof(EnIssueCode.CatalogTagInvalid)).Length - 1);
      Assert.DoesNotContain(" more.", exception.Message);
    }

    [Fact]
    public void Create_WithWarningsOnly_Succeeds()
    {
      // Arrange: No theme can be drawn, which is only a warning.
      var parts = new TestCatalogs.Valid();
      parts.Home = parts.Home with { Weight = 0f };

      // Act/Assert: Created all the same.
      Assert.True(parts.Validate().HasWarnings, "Expected a warning.");
      Assert.Equal(["home", "yard"], parts.Create().Themes.Keys);
    }

    [Fact]
    public void Create_WithUndefinedEnumKey_ThrowsNamingThePlace()
    {
      // Arrange: A finish for a surface role that doesn't exist.
      var defaults = new ThmDefaults { Finishes = new Dictionary<EnSurfaceRole, string> { [(EnSurfaceRole)99] = "a" } };

      // Act: Create the catalog.
      var exception = Assert.Throws<ArgumentException>("themes", () => With(theme: () => new ThmTheme { Defaults = defaults }));

      // Assert: The place and the key are in the message.
      Assert.StartsWith("[0].Defaults.Finishes has the undefined key 99", exception.Message);
    }

    /// <summary>Data with a null in one place, the parameter it comes in through and the path to report.</summary>
    public static TheoryData<string, string, Func<ThmCatalog>> NullPlaces => new()
    {
      { "assets", "Id must", () => With(new ThmAssets { Id = null! }) },
      { "assets", "Assets must", () => With(new ThmAssets { Assets = null! }) },
      { "assets", "BoundaryTypes must", () => With(new ThmAssets { BoundaryTypes = null! }) },
      { "assets", "ColorSets must", () => With(new ThmAssets { ColorSets = null! }) },
      { "assets", "ColorSets[a] must", () => With(new ThmAssets { ColorSets = new Dictionary<string, IReadOnlyList<ThmColor>> { ["a"] = null! } }) },
      {
        "assets", "ColorSets[a][0].Color must",
        () => With(new ThmAssets { ColorSets = new Dictionary<string, IReadOnlyList<ThmColor>> { ["a"] = [new ThmColor { Color = null! }] } })
      },
      { "assets", "TextureSets must", () => With(new ThmAssets { TextureSets = null! }) },
      { "assets", "TextureSets[a] must", () => With(new ThmAssets { TextureSets = new Dictionary<string, ThmTextureSet> { ["a"] = null! } }) },
      {
        "assets", "TextureSets[a].Textures must",
        () => With(new ThmAssets { TextureSets = new Dictionary<string, ThmTextureSet> { ["a"] = new() { Textures = null! } } })
      },
      {
        "assets", "TextureSets[a].Textures[0] must",
        () => With(new ThmAssets { TextureSets = new Dictionary<string, ThmTextureSet> { ["a"] = new() { Textures = [null!] } } })
      },
      { "assets", "WearSets must", () => With(new ThmAssets { WearSets = null! }) },
      { "assets", "WearSets[a] must", () => With(new ThmAssets { WearSets = new Dictionary<string, ThmWearSet> { ["a"] = null! } }) },
      {
        "assets", "WearSets[a].Loss.Color must",
        () => With(new ThmAssets { WearSets = new Dictionary<string, ThmWearSet> { ["a"] = new() { Loss = new ThmWearLoss { Color = null! } } } })
      },
      {
        "assets", "WearSets[a].Deposit.Color must",
        () => With(new ThmAssets { WearSets = new Dictionary<string, ThmWearSet> { ["a"] = new() { Deposit = new ThmWearDeposit { Color = null! } } } })
      },
      {
        "assets", "WearSets[a].Age.Color must",
        () => With(new ThmAssets { WearSets = new Dictionary<string, ThmWearSet> { ["a"] = new() { Age = new ThmWearAge { Color = null! } } } })
      },
      { "assets", "Meta.TriangleBudget must", () => With(new ThmAssets { Meta = new ThmCatalogMeta { TriangleBudget = null! } }) },
      { "assets", "Materials must", () => With(new ThmAssets { Materials = null! }) },
      { "assets", "Assets[a] must", () => With(AssetOf(null!)) },
      { "assets", "Assets[a].MaterialSlots[0].Slot must", () => With(AssetOf(new ThmAsset { MaterialSlots = [new ThmMaterialSlot { Slot = null! }] })) },
      { "assets", "Assets[a].Light.Color must", () => With(AssetOf(new ThmAsset { Light = new ThmLight { Color = null! } })) },
      { "assets", "Assets[a].Light.Profile must", () => With(AssetOf(new ThmAsset { Light = new ThmLight { Profile = null! } })) },
      { "assets", "Assets[a].Tags must", () => With(AssetOf(new ThmAsset { Tags = null! })) },
      { "assets", "Assets[a].Tags[1] must", () => With(AssetOf(new ThmAsset { Tags = ["t.a", null!] })) },
      { "assets", "Assets[a].Components[0].Asset must", () => With(AssetOf(new ThmAsset { Components = [new ThmOpeningComponent { Asset = null! }] })) },
      {
        "assets", "Assets[a].Fits.Openings[Window] must",
        () => With(AssetOf(new ThmAsset
        {
          Fits = new ThmFits { Openings = new Dictionary<EnOpeningKind, IReadOnlyList<EnBoundaryKind>> { [EnOpeningKind.Window] = null! } },
        }))
      },
      { "degeneration", "Context.Prefer must", () => With(degeneration: new ThmDegeneration { Context = new ThmContext { Prefer = null! } }) },
      { "degeneration", "Assets[0].Themes must", () => With(degeneration: new ThmDegeneration { Assets = [new ThmDegenerationInclude { Themes = null! }] }) },
      { "themes", "[0] must", () => With(theme: () => null!) },
      { "themes", "[0].Key must", () => With(theme: () => new ThmTheme { Key = null! }) },
      { "themes", "[0].Subthemes must", () => With(theme: () => new ThmTheme { Subthemes = null! }) },
      { "themes", "[0].Zones must", () => With(theme: () => new ThmTheme { Zones = null! }) },
      {
        "themes", "[0].Knobs[era].Values must",
        () => With(theme: () => new ThmTheme { Knobs = new Dictionary<string, ThmKnob> { ["era"] = new() { Values = null! } } })
      },
      {
        "themes", "[0].Zones[hall].Graph.PoiKinds must",
        () => With(theme: () => new ThmTheme
        {
          Zones = new Dictionary<string, ThmZone> { ["hall"] = new() { Graph = new ThmZoneGraph { PoiKinds = null! } } },
        })
      },
    };

    [Theory]
    [MemberData(nameof(NullPlaces))]
    public void Create_WithNullInside_ThrowsNamingThePlace(string paramName, string path, Func<ThmCatalog> create)
    {
      // Act: Create the catalog.
      var exception = Assert.Throws<ArgumentException>(paramName, () => create());

      // Assert: The message starts with the whole path.
      Assert.StartsWith(path, exception.Message);
    }

    /// <summary>Tables with one asset, <c>a</c>.</summary>
    private static ThmAssets AssetOf(ThmAsset asset) => new() { Assets = new Dictionary<string, ThmAsset> { ["a"] = asset } };

    /// <summary>A catalog of the given parts; the others are bare.</summary>
    private static ThmCatalog With(ThmAssets? assets = null, ThmDegeneration? degeneration = null, Func<ThmTheme>? theme = null) =>
      ThmCatalog.Create(assets ?? new ThmAssets(), degeneration ?? new ThmDegeneration(), theme == null ? [] : [theme()]);
  }
}
