using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Config.Map;

/// <summary>Tests <see cref="CnfMapStart"/>: checks of its shape, its private copy of the tags, equality and JSON.</summary>
public sealed class CnfMapStartTests
{
  /// <summary>A start with every setting.</summary>
  private static CnfMapStart Everything() => new()
  {
    Builder = "test", Size = new LilPoint(6, 5, 3), Theme = "home", Subtheme = "flat", Zone = "bath", Tags = ["f.bathroom", "m.studio", "s.flat"], UseGraph = false,
  };

  /// <summary>Checks of the shape.</summary>
  public sealed class ValidateTests
  {
    [Theory]
    [InlineData(null)]
    [InlineData("test")]
    [InlineData("placeholder")]
    public void Validate_WithNoOrARegisteredBuilder_DoesNotThrow(string? builder)
    {
      // Act: Validate a start that leaves the builder open or names a registered one.
      var exception = Record.Exception(new CnfMapStart { Builder = builder }.Validate);

      // Assert: Accepted.
      Assert.True(exception is null, $"Builder '{builder}' was rejected: {exception?.Message}");
    }

    [Fact]
    public void Validate_OfTheDefaultAndOfEverything_DoesNotThrow()
    {
      // Act/Assert: Nothing set, everything set, and a theme alone; the largest size too.
      CnfMapStart.Default.Validate();
      Everything().Validate();
      new CnfMapStart { Theme = "home" }.Validate();
      new CnfMapStart { Size = new LilPoint(1, 1, 1) }.Validate();
    }

    [Theory]
    [InlineData("")]
    [InlineData("nope")]
    [InlineData("Test")]
    public void Validate_WithAnUnknownBuilder_ThrowsNamingIt(string builder)
    {
      // Act/Assert: Rejected; the names are case-sensitive. The map config checks its start too.
      var start = new CnfMapStart { Builder = builder };
      Assert.Throws<ArgumentException>("Builder", start.Validate);
      Assert.Throws<ArgumentException>("Builder", (CnfMap.Default with { Start = start }).Validate);
    }

    [Theory]
    [InlineData(0, 5, 3)]
    [InlineData(5, -1, 3)]
    [InlineData(5, 5, 0)]
    [InlineData(CoordinateLimits.MaxCoordinate + 1, 5, 3)]
    [InlineData(int.MaxValue, 5, 3)]
    public void Validate_WithASizeOutOfRange_Throws(int x, int y, int z)
    {
      // Act/Assert: Every axis needs at least one cell and must stay within the coordinate limits.
      Assert.Throws<ArgumentOutOfRangeException>("Size", new CnfMapStart { Size = new LilPoint(x, y, z) }.Validate);
    }

    [Fact]
    public void Validate_WithAnEmptyKey_ThrowsNamingIt()
    {
      foreach (var empty in new[] { "", " " })
      {
        // Act/Assert: Leaving it out is the way to leave it open.
        Assert.Throws<ArgumentException>("Theme", new CnfMapStart { Theme = empty }.Validate);
        Assert.Throws<ArgumentException>("Subtheme", new CnfMapStart { Theme = "home", Subtheme = empty }.Validate);
        Assert.Throws<ArgumentException>("Zone", new CnfMapStart { Theme = "home", Zone = empty }.Validate);
      }
    }

    [Fact]
    public void Validate_WithASubthemeOrZoneButNoTheme_Throws()
    {
      // Act/Assert: They belong to a theme, and none is named.
      Assert.Throws<ArgumentException>("Subtheme", new CnfMapStart { Subtheme = "flat" }.Validate);
      Assert.Throws<ArgumentException>("Zone", new CnfMapStart { Zone = "bath" }.Validate);
    }

    [Theory]
    [InlineData("bathroom", "not an area tag")]
    [InlineData("t.table", "not an area tag")]
    [InlineData("g.secret", "not an area tag")]
    [InlineData("", "not an area tag")]
    [InlineData(null, "not an area tag")]
    [InlineData("f.kitchen", "listed twice")]
    public void Validate_WithABadTag_Throws(string? tag, string problem)
    {
      // Arrange: A good tag and that one.
      var start = new CnfMapStart { Tags = ["f.kitchen", tag!] };

      // Act/Assert: The message says why.
      Assert.Contains(problem, Assert.Throws<ArgumentException>("Tags", start.Validate).Message);
    }

    [Fact]
    public void Validate_WithoutATagListOrAStart_Throws()
    {
      // Act/Assert: As JSON can leave them.
      Assert.Throws<ArgumentException>("Tags", new CnfMapStart { Tags = null! }.Validate);
      Assert.Throws<ArgumentException>("Start", (CnfMap.Default with { Start = null! }).Validate);
    }
  }

  /// <summary>Private copy, equality and JSON.</summary>
  public sealed class ValueTests
  {
    [Fact]
    public void Tags_AreCopied()
    {
      // Arrange: A start made with a list.
      var tags = new List<string> { "f.kitchen" };
      var start = new CnfMapStart { Tags = tags };

      // Act: Change the list.
      tags.Add("f.bathroom");

      // Assert: The start keeps its own.
      Assert.Equal(["f.kitchen"], start.Tags);
    }

    /// <summary>Starts that differ from <see cref="Everything"/> in one setting, by its name.</summary>
    private static readonly Dictionary<string, CnfMapStart> Others = new()
    {
      ["Builder"] = Everything() with { Builder = null }, ["Size"] = Everything() with { Size = new LilPoint(6, 5, 4) },
      ["Theme"] = Everything() with { Theme = "yard" }, ["Subtheme"] = Everything() with { Subtheme = "villa" },
      ["Zone"] = Everything() with { Zone = "balcony" }, ["Tags"] = Everything() with { Tags = ["f.bathroom"] },
      ["order of the tags"] = Everything() with { Tags = Everything().Tags.Reverse().ToArray() }, ["UseGraph"] = Everything() with { UseGraph = null },
    };

    [Fact]
    public void Equality_ComparesContent_KeysWithoutRegardToCase()
    {
      // Act/Assert: Two made alike, and one with the keys spelled otherwise.
      var spelled = Everything() with { Theme = "Home", Subtheme = "FLAT", Zone = "Bath" };
      foreach (var equal in new[] { Everything(), spelled })
      {
        Assert.True(Everything() == equal, $"{equal} differs.");
        Assert.Equal(Everything().GetHashCode(), equal.GetHashCode());
      }

      // Act/Assert: Any setting makes a difference.
      Assert.All(Others, other => Assert.True(Everything() != other.Value, $"{other.Key} makes no difference."));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void JsonRoundtrip_KeepsEverySetting(bool isFull)
    {
      // Arrange: A config with a full start or an empty one.
      var config = CnfLevelGeneration.Default with { Map = CnfMap.Default with { Start = isFull ? Everything() : CnfMapStart.Default } };

      // Act: Serialize then deserialize.
      var roundtripped = LevelGenSerializer.DeserializeConfig(LevelGenSerializer.SerializeConfig(config));

      // Assert: The same start.
      Assert.Equal(config.Map.Start, roundtripped.Map.Start);
      Assert.Equal(config, roundtripped);
    }
  }
}
