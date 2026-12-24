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
        if (definition != typeof(ReadOnlyCollection<>) && definition != typeof(ReadOnlyDictionary<,>)) mutable.Add($"{name} ({type.Name})");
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
          var order = keys[index] is string text ? string.CompareOrdinal((string)keys[index - 1], text) : Comparer.Default.Compare(keys[index - 1], keys[index]);
          if (order >= 0) unsorted.Add(name);
        }
      });

      // Assert: None.
      Assert.True(unsorted.Count == 0, "Not in key order: " + string.Join(", ", unsorted));
    }

    [Fact]
    public void Create_SortsTextsOrdinallyAndEnumsByValue()
    {
      // Act: Read the keys of one dictionary of each sort.
      var catalog = TestCatalogs.Catalog();

      // Assert: Upper case before lower case, and enum values ascending.
      Assert.Equal(["Wall.b", "wall.a"], catalog.Assets.BoundaryTypes.Keys);
      Assert.Equal([EnSurfaceRole.WallInterior, EnSurfaceRole.Mass], catalog.Themes["test"].Defaults!.Finishes.Keys);
      Assert.Equal(["other", "test"], catalog.Themes.Keys);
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
      var catalog = ThmCatalog.Create(new ThmAssets(), new ThmDegeneration(), []);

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
      Assert.Contains("and 3 more", exception.Message);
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
      { "assets", "Assets must", () => With(new ThmAssets { Assets = null! }) },
      { "assets", "Assets[a] must", () => With(AssetOf(null!)) },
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
