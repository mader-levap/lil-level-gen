using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Style;

namespace LostInLimbo.LevelGen.Tests.Data.Config.Style;

/// <summary>Tests <see cref="CnfStyle"/> and <see cref="CnfStyleTheme"/>: checks of their shape, private copies, equality and JSON.</summary>
public sealed class CnfStyleTests
{
  /// <summary>A style with two themes; the first has everything. Collections come in the given order.</summary>
  private static CnfStyle Style(bool reversed = false)
  {
    var subthemes = new[] { ("flat", 1f), ("Villa", 2.5f) };
    var knobs = new[] { ("era", "old"), ("class", "poor") };
    if (reversed)
    {
      Array.Reverse(subthemes);
      Array.Reverse(knobs);
    }
    return new CnfStyle
    {
      Themes =
      [
        new CnfStyleTheme
        {
          Theme = "home", Weight = 3f, Subthemes = subthemes.ToDictionary(entry => entry.Item1, entry => entry.Item2),
          Knobs = knobs.ToDictionary(entry => entry.Item1, entry => entry.Item2),
        },
        new CnfStyleTheme { Theme = "Attic" },
      ],
    };
  }

  /// <summary>Checks of the shape.</summary>
  public sealed class ValidateTests
  {
    [Fact]
    public void Validate_OfSoundStyles_Passes()
    {
      // Act/Assert: No themes at all, and two.
      CnfStyle.Default.Validate();
      Style().Validate();
    }

    [Fact]
    public void Validate_WithThemeListedInTwoSpellings_Throws()
    {
      // Arrange: One theme, spelled in two ways.
      var style = new CnfStyle { Themes = [new CnfStyleTheme { Theme = "home" }, new CnfStyleTheme { Theme = "Home" }] };

      // Act/Assert: Upper and lower case make no difference.
      Assert.Contains("'Home' is listed twice", Assert.Throws<ArgumentException>("Themes", style.Validate).Message);
    }

    [Fact]
    public void Validate_WithThemeListedTwice_Throws()
    {
      // Arrange: One theme with different knob values.
      var style = new CnfStyle { Themes = [new CnfStyleTheme { Theme = "home" }, new CnfStyleTheme { Theme = "yard" }, new CnfStyleTheme { Theme = "home", Weight = 2f }] };

      // Act/Assert: The message names it.
      Assert.Contains("'home' is listed twice", Assert.Throws<ArgumentException>("Themes", style.Validate).Message);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Validate_WithWeightNotPositive_Throws(float weight)
    {
      // Arrange: The weight of a theme, and that of a subtheme.
      var theme = new CnfStyle { Themes = [new CnfStyleTheme { Theme = "home", Weight = weight }] };
      var subtheme = new CnfStyle { Themes = [new CnfStyleTheme { Theme = "home", Subthemes = new Dictionary<string, float> { ["flat"] = weight } }] };

      // Act/Assert: Both are refused, naming the place, by the whole configuration too.
      Assert.Contains("'home': weight must be", Assert.Throws<ArgumentOutOfRangeException>("Weight", theme.Validate).Message);
      Assert.Contains("'home': weight of subtheme 'flat'", Assert.Throws<ArgumentOutOfRangeException>("Subthemes", subtheme.Validate).Message);
      Assert.Throws<ArgumentOutOfRangeException>("Weight", (CnfLevelGeneration.Default with { Style = theme }).Validate);
    }

    [Fact]
    public void Validate_WithSomethingMissing_Throws()
    {
      // Arrange: Every place that must not be null or empty.
      var home = new CnfStyleTheme { Theme = "home" };
      var broken = new Dictionary<string, CnfStyle>
      {
        ["Themes"] = new() { Themes = null! },
        ["Style theme"] = new() { Themes = [null!] },
        ["Theme"] = new() { Themes = [new CnfStyleTheme()] },
        ["Subthemes"] = new() { Themes = [home with { Subthemes = null! }] },
        ["Knobs"] = new() { Themes = [home with { Knobs = null! }] },
      };

      // Act/Assert: An ArgumentException for the place, never a NullReferenceException.
      foreach (var (name, style) in broken) Assert.Throws<ArgumentException>(name, style.Validate);
      Assert.Throws<ArgumentException>("Theme", new CnfStyle { Themes = [new CnfStyleTheme { Theme = null! }] }.Validate);
      var noValue = new CnfStyle { Themes = [home with { Knobs = new Dictionary<string, string> { ["era"] = null! } }] };
      Assert.Contains("knob 'era'", Assert.Throws<ArgumentException>("Knobs", noValue.Validate).Message);
    }
  }

  /// <summary>Private copies.</summary>
  public sealed class CopyTests
  {
    [Fact]
    public void Collections_AreCopies()
    {
      // Arrange: A style made from collections the caller keeps.
      var subthemes = new Dictionary<string, float> { ["flat"] = 1f };
      var knobs = new Dictionary<string, string> { ["era"] = "old" };
      var themes = new List<CnfStyleTheme> { new() { Theme = "home", Subthemes = subthemes, Knobs = knobs } };
      var style = new CnfStyle { Themes = themes };

      // Act: Change them.
      subthemes["flat"] = 9f;
      knobs["era"] = "modern";
      themes.Clear();

      // Assert: The style stays as it was, and what it gives out can't be changed either.
      var theme = Assert.Single(style.Themes);
      Assert.Equal(1f, theme.Subthemes["flat"]);
      Assert.Equal("old", theme.Knobs["era"]);
      Assert.Throws<NotSupportedException>(() => ((IList<CnfStyleTheme>)style.Themes)[0] = new CnfStyleTheme());
      Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)theme.Knobs)["era"] = "modern");
    }

    [Fact]
    public void Collections_KeepTheOrderOfThemes_AndSortTheRestByKey()
    {
      // Act: A style whose collections are not in key order.
      var style = Style(reversed: true);

      // Assert: Key order within a theme; capitals don't come first.
      Assert.Equal(["home", "Attic"], style.Themes.Select(theme => theme.Theme));
      Assert.Equal(["flat", "Villa"], style.Themes[0].Subthemes.Keys);
      Assert.Equal(["class", "era"], style.Themes[0].Knobs.Keys);
    }
  }

  /// <summary>Upper and lower case in keys.</summary>
  public sealed class SpellingTests
  {
    [Fact]
    public void Keys_AreFoundAndComparedInAnySpelling()
    {
      // Arrange: One entry in two spellings.
      var first = new CnfStyleTheme
      {
        Theme = "home", Subthemes = new Dictionary<string, float> { ["flat"] = 2f }, Knobs = new Dictionary<string, string> { ["era"] = "old" },
      };
      var second = new CnfStyleTheme
      {
        Theme = "Home", Subthemes = new Dictionary<string, float> { ["FLAT"] = 2f }, Knobs = new Dictionary<string, string> { ["Era"] = "Old" },
      };

      // Act/Assert: Equal with equal hashes, and each finds the other's keys.
      Assert.Equal(first, second);
      Assert.Equal(first.GetHashCode(), second.GetHashCode());
      Assert.Equal(2f, second.Subthemes["flat"]);
      Assert.Equal("Old", second.Knobs["era"]);
    }

    [Fact]
    public void TwoKeysThatDifferInCase_AreRefused()
    {
      // Act/Assert: By the entry itself, and when a configuration is read.
      Assert.Contains("'Era'", Assert.Throws<ArgumentException>(() =>
        new CnfStyleTheme { Knobs = new Dictionary<string, string> { ["era"] = "old", ["Era"] = "new" } }).Message);
      Assert.ThrowsAny<ArgumentException>(() => LevelGenSerializer.DeserializeConfig(
        "{ \"style\": { \"themes\": [{ \"theme\": \"home\", \"knobs\": { \"era\": \"old\", \"Era\": \"new\" } }] } }"));
    }
  }

  /// <summary>Equality by content.</summary>
  public sealed class EqualityTests
  {
    [Fact]
    public void Equals_ForTheSameContent_IsTrue()
    {
      // Arrange: Two styles with the same content, given in different orders.
      var (first, second) = (Style(), Style(reversed: true));

      // Act/Assert: Equal with equal hashes, also as part of a configuration.
      Assert.Equal(first, second);
      Assert.Equal(first.GetHashCode(), second.GetHashCode());
      Assert.Equal(CnfLevelGeneration.Default with { Style = first }, CnfLevelGeneration.Default with { Style = second });
      Assert.Equal(CnfStyle.Default, new CnfStyle());
    }

    [Fact]
    public void Equals_ForAnyDifference_IsFalse()
    {
      // Arrange: Variations of one style, each different in one place.
      var style = Style();
      var home = style.Themes[0];
      CnfStyleTheme[] others =
      [
        home with { Theme = "yard" }, home with { Weight = 4f },
        home with { Subthemes = new Dictionary<string, float> { ["flat"] = 1f } },
        home with { Subthemes = new Dictionary<string, float> { ["flat"] = 1f, ["Villa"] = 3f } },
        home with { Knobs = new Dictionary<string, string> { ["era"] = "old", ["wealth"] = "poor" } },
        home with { Knobs = new Dictionary<string, string> { ["era"] = "modern", ["class"] = "poor" } },
        home with { Knobs = null! },
      ];

      // Act/Assert: None equals it, and neither do other lists of themes.
      Assert.All(others, other => Assert.NotEqual(style, style with { Themes = [other, style.Themes[1]] }));
      Assert.NotEqual(style, style with { Themes = [home] });
      Assert.NotEqual(style, style with { Themes = [style.Themes[1], home] });
      Assert.NotEqual(style, style with { Themes = null! });
    }
  }

  /// <summary>JSON.</summary>
  public sealed class JsonTests
  {
    [Fact]
    public void Serialize_RoundTrips_WithTheSameTextForTheSameContent()
    {
      // Arrange: One configuration, its collections given in two orders.
      var config = CnfLevelGeneration.Default with { Style = Style() };
      var other = CnfLevelGeneration.Default with { Style = Style(reversed: true) };

      // Act: Write and read it.
      var json = LevelGenSerializer.SerializeConfig(config);
      var loaded = LevelGenSerializer.DeserializeConfig(json);

      // Assert: Nothing lost, and the text doesn't depend on the order.
      Assert.Equal(config, loaded);
      Assert.Equal(json, LevelGenSerializer.SerializeConfig(other));
    }

    [Theory]
    [InlineData("{ \"style\": { \"themes\": null } }")]
    [InlineData("{ \"style\": { \"themes\": [null] } }")]
    [InlineData("{ \"style\": { \"themes\": [{ \"theme\": \"home\", \"knobs\": null }] } }")]
    [InlineData("{ \"style\": { \"themes\": [{ \"theme\": \"home\" }, { \"theme\": \"home\" }] } }")]
    [InlineData("{ \"style\": { \"themes\": [{ \"theme\": \"home\", \"weight\": 0 }] } }")]
    public void Deserialize_OfBrokenStyle_Throws(string json)
    {
      // Act/Assert: Reading validates the shape.
      Assert.ThrowsAny<ArgumentException>(() => LevelGenSerializer.DeserializeConfig(json));
    }
  }
}
