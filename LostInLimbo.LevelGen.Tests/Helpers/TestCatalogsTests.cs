using System.Collections;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Guards <see cref="TestCatalogs"/>: a field added to the theme data must be set there too.</summary>
public sealed class TestCatalogsTests
{
  /// <summary>Fields that can't have another value, with the reason.</summary>
  private static readonly Dictionary<string, string> Exempt = new()
  {
    ["ThmAssets.CatalogVersion"] = "Only one version is supported.",
    ["ThmDegeneration.CatalogVersion"] = "Only one version is supported.",
    ["ThmTheme.CatalogVersion"] = "Only one version is supported.",
  };

  [Fact]
  public void Data_SetsEveryFieldOfEveryType()
  {
    // Arrange: Every property of every type of theme data.
    var types = typeof(ThmCatalog).Assembly.GetTypes()
      .Where(type => type.IsPublic && TestCatalogs.IsThemeData(type));
    var missing = new SortedSet<string>(
      types.SelectMany(type => TestCatalogs.DataProperties(type).Select(property => $"{type.Name}.{property.Name}")), StringComparer.Ordinal);
    missing.ExceptWith(Exempt.Keys);
    Assert.True(missing.Count > 100, $"Expected over 100 properties, found {missing.Count}.");

    // Act: Take away those that have another value than in a new instance.
    foreach (var root in new object[] { TestCatalogs.Assets(), TestCatalogs.Degeneration(), TestCatalogs.Theme() })
    {
      TestCatalogs.Walk(root, (owner, property, value) =>
      {
        if (owner == null || property == null) return;
        var initial = property.GetValue(Activator.CreateInstance(owner.GetType()));
        var isSet = value is ICollection items ? items.Count > 0 : !Equals(value, initial);
        if (isSet) missing.Remove($"{owner.GetType().Name}.{property.Name}");
      });
    }

    // Assert: None is left.
    Assert.True(missing.Count == 0, "Set in TestCatalogs: " + string.Join(", ", missing));
  }

  [Fact]
  public void RealizerCatalog_IsValid()
  {
    // Arrange: The catalog of the realizer's tests, which is built without checks.
    var parts = new TestCatalogs.Realizer();

    // Act: Check it.
    var result = ThemeCatalogValidation.Validate(parts.Tables, parts.Degeneration, parts.Themes);

    // Assert: No errors, so tests that change nothing use what a consumer could load.
    Assert.True(result.Errors.Count == 0, string.Join("; ", result.Errors));
  }

  [Fact]
  public void Data_HasTwoEntriesInEveryDictionaryField()
  {
    // Arrange: The largest count seen of each dictionary field.
    var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);

    // Act: Count.
    foreach (var root in new object[] { TestCatalogs.Assets(), TestCatalogs.Degeneration(), TestCatalogs.Theme() })
    {
      TestCatalogs.Walk(root, (owner, property, value) =>
      {
        if (owner == null || property == null || value is not IDictionary dictionary) return;
        var key = $"{owner.GetType().Name}.{property.Name}";
        counts[key] = Math.Max(dictionary.Count, counts.GetValueOrDefault(key));
      });
    }

    // Assert: With one entry, a wrong order would go unnoticed.
    var single = counts.Where(entry => entry.Value < 2).Select(entry => entry.Key).ToList();
    Assert.True(single.Count == 0, "Needs two entries in TestCatalogs: " + string.Join(", ", single));
  }
}
