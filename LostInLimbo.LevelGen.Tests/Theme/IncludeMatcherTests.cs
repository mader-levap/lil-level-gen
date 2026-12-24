using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Tests.Theme;

/// <summary>Tests which entries of a table an include admits.</summary>
public sealed class IncludeMatcherTests
{
  /// <summary>A table of tags by key, in key order.</summary>
  private static readonly SortedDictionary<string, string[]> Table = new(StringComparer.Ordinal)
  {
    ["bench"] = ["t.seat", "t.wood"],
    ["chair"] = ["t.seat", "t.wood", "c.old"],
    ["sofa"] = ["t.seat"],
    ["vase"] = [],
  };

  [Theory]
  [InlineData("", "t.seat", "", "bench chair sofa")]
  [InlineData("", "t.seat t.wood", "", "bench chair")]
  [InlineData("", "t.seat", "c.old", "bench sofa")]
  [InlineData("", "t.seat", "c.old t.wood", "sofa")]
  [InlineData("vase bench", "", "", "bench vase")]
  [InlineData("vase chair", "t.seat", "c.old", "bench chair sofa vase")]
  [InlineData("gone", "", "", "")]
  [InlineData("", "", "", "")]
  [InlineData("", "t.gone", "", "")]
  public void Match_AdmitsNamedEntriesAndThoseWithAllTagsAndNoExcludedOne(string keys, string tags, string exclude, string expected)
  {
    // Act: Match the include; lists are written with spaces.
    var result = IncludeMatcher.Match<string[]>(Table, own => own, Split(keys), Split(tags), Split(exclude));

    // Assert: The expected keys, in the order of the table and each once.
    Assert.Equal(Split(expected), result);
  }

  [Theory]
  [InlineData("a b", "b c", true)]
  [InlineData("a b", "c", false)]
  [InlineData("a", "", false)]
  [InlineData("", "a", false)]
  public void HasAny_IsTrueForOneSharedTag(string own, string tags, bool expected)
  {
    // Act/Assert: One in common is enough.
    Assert.Equal(expected, IncludeMatcher.HasAny(Split(own), Split(tags)));
  }

  /// <summary>Words of a text.</summary>
  private static string[] Split(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
