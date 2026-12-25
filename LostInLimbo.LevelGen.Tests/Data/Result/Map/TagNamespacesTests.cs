using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>Tests <see cref="TagNamespaces"/>: the tag grammar, the closed set of namespaces and which ones areas may carry.</summary>
public sealed class TagNamespacesTests
{
  #region IsValid

  [Theory]
  [InlineData("f.kitchen")]
  [InlineData("m.salon")]
  [InlineData("s.outside.rest")]
  [InlineData("t.tabletop")]
  [InlineData("c.soviet")]
  [InlineData("w.worn")]
  [InlineData("g.poi.start")]
  [InlineData("o.home")]
  [InlineData("t.tv_crt")]
  [InlineData("m.floor2")]
  public void IsValid_KnownNamespaceAndLowercaseDottedName_IsTrue(string tag)
  {
    // Act/Assert: Every namespace with a well-formed name is a tag.
    Assert.True(TagNamespaces.IsValid(tag), $"'{tag}' should be a valid tag.");
  }

  [Theory]
  [InlineData("", "empty")]
  [InlineData("kitchen", "no namespace")]
  [InlineData("x.kitchen", "unknown namespace")]
  [InlineData("F.kitchen", "upper-case namespace")]
  [InlineData("f.Kitchen", "upper-case name")]
  [InlineData("f.", "empty name")]
  [InlineData("f", "letter only")]
  [InlineData("fm.kitchen", "two letters")]
  [InlineData(".kitchen", "no letter")]
  [InlineData("f.kitchen.", "trailing dot")]
  [InlineData("f..kitchen", "empty first segment")]
  [InlineData("s.outside..rest", "empty inner segment")]
  [InlineData("f.kit chen", "space")]
  [InlineData("f.kitchen-1", "dash")]
  [InlineData("t.#c3cad3", "hash, which only keys may hold")]
  [InlineData("f.küche", "non-ASCII letter")]
  public void IsValid_MalformedOrUnknown_IsFalse(string tag, string why)
  {
    // Act/Assert: Malformed tags and unknown namespaces are rejected.
    Assert.False(TagNamespaces.IsValid(tag), $"'{tag}' ({why}) should not be a valid tag.");
  }

  [Fact]
  public void IsValid_Null_IsFalse()
  {
    // Act/Assert: A null tag is not a tag.
    Assert.False(TagNamespaces.IsValid(null), "A null tag should not be valid.");
  }

  #endregion

  #region NamespaceOf

  [Theory]
  [InlineData("f.kitchen", TagNamespaces.Function)]
  [InlineData("m.salon", TagNamespaces.Modifier)]
  [InlineData("s.outside.rest", TagNamespaces.Structural)]
  [InlineData("t.table", TagNamespaces.Type)]
  [InlineData("c.cheap", TagNamespaces.Character)]
  [InlineData("w.broken", TagNamespaces.Wear)]
  [InlineData("g.lock", TagNamespaces.Game)]
  [InlineData("o.home", TagNamespaces.Origin)]
  public void NamespaceOf_ValidTag_IsItsLetter(string tag, char expected)
  {
    // Act/Assert: The namespace is the letter before the dot.
    Assert.Equal(expected, TagNamespaces.NamespaceOf(tag));
  }

  [Theory]
  [InlineData("kitchen")]
  [InlineData("x.kitchen")]
  public void NamespaceOf_InvalidTag_ThrowsArgumentException(string tag)
  {
    // Act/Assert: Only a valid tag has a namespace.
    var error = Assert.Throws<ArgumentException>(() => TagNamespaces.NamespaceOf(tag));
    Assert.Equal("tag", error.ParamName);
  }

  #endregion

  #region IsAreaTag

  [Theory]
  [InlineData("f.kitchen", true)]
  [InlineData("m.salon", true)]
  [InlineData("s.storey", true)]
  [InlineData("t.table", false)]
  [InlineData("c.cheap", false)]
  [InlineData("w.worn", false)]
  [InlineData("g.secret", false)]
  [InlineData("o.home", false)]
  [InlineData("kitchen", false)]
  [InlineData("x.kitchen", false)]
  public void IsAreaTag_OnlyFunctionModifierAndStructural(string tag, bool expected)
  {
    // Act/Assert: Areas carry function, modifier and structural tags only.
    Assert.True(expected == TagNamespaces.IsAreaTag(tag), $"IsAreaTag('{tag}') should be {expected}.");
  }

  #endregion
}
