using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Tests.Theme;

/// <summary>Tests <see cref="CatalogKeys"/>.</summary>
public sealed class CatalogKeysTests
{
  [Theory]
  [InlineData("home.sideTable", "Home.SIDETABLE", true)]
  [InlineData("paint.#C3CAD3", "paint.#c3cad3", true)]
  [InlineData("a", "ab", false)]
  [InlineData("a@", "a`", false)] // differ by the same bit as upper and lower case do
  [InlineData("\u00C9", "\u00E9", false)]
  [InlineData("K", "\u212A", false)] // the Kelvin sign
  [InlineData(null, null, true)]
  [InlineData(null, "", false)]
  public void Equality_IgnoresTheCaseOfAsciiLettersOnly(string? first, string? second, bool areEqual)
  {
    // Act/Assert: Equality, order and hash agree.
    var comparer = CatalogKeys.Comparer;
    Assert.True(CatalogKeys.AreEqual(first, second) == areEqual, $"'{first}' and '{second}' should be equal: {areEqual}.");
    Assert.True(comparer.Compare(first, second) == 0 == areEqual, "The order disagrees with the equality.");
    if (areEqual) Assert.Equal(comparer.GetHashCode(first), comparer.GetHashCode(second));
  }

  [Fact]
  public void Compare_SortsLikeTheLowerCaseForms()
  {
    // Arrange: Keys whose order differs between their upper and lower case forms, because of the underscore.
    string[] keys = ["a_b", "aB", "A", "a.b", "Z", "a#", "b", "a1"];

    // Act: Sort them.
    var sorted = keys.OrderBy(key => key, CatalogKeys.Comparer);

    // Assert: The ordinal order of the lower case forms, so keys without capitals sort as they always did.
    Assert.Equal(keys.OrderBy(key => key.ToLowerInvariant(), StringComparer.Ordinal), sorted);
    Assert.True(CatalogKeys.Comparer.Compare(null, "a") < 0 && CatalogKeys.Comparer.Compare("a", null) > 0, "Null should come first.");
  }

  [Fact]
  public void Normalize_LowersAsciiLettersOnly()
  {
    // Act/Assert: Everything else stays.
    Assert.Equal("home.sidetable_2.#c3\u00C9", CatalogKeys.Normalize("Home.sideTable_2.#C3\u00C9"));
  }
}
