using System.Numerics;
using System.Text.Json;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api.Serializers;

/// <summary>Tests the JSON of theme catalogs: shared tables, degeneration data and themes.</summary>
public sealed class CatalogSerializationTests
{
  /// <summary>Tests writing.</summary>
  public sealed class SerializeTests
  {
    [Fact]
    public void Roundtrip_OfEveryField_PreservesData()
    {
      // Arrange: A catalog with every field set. Its parts are copies already, as read data is.
      var catalog = TestCatalogs.Catalog();

      // Act/Assert: Each part comes back the same.
      DeepAssert.Equal(catalog.Assets, LevelGenSerializer.DeserializeAssets(LevelGenSerializer.SerializeAssets(catalog.Assets)));
      DeepAssert.Equal(catalog.Degeneration, LevelGenSerializer.DeserializeDegeneration(LevelGenSerializer.SerializeDegeneration(catalog.Degeneration)));
      DeepAssert.Equal(catalog.Themes["test"], LevelGenSerializer.DeserializeTheme(LevelGenSerializer.SerializeTheme(catalog.Themes["test"])));
    }

    [Fact]
    public void Serialize_WithEntriesInOppositeOrder_WritesSameText()
    {
      // Act/Assert: The order of the input's dictionaries doesn't matter.
      Assert.Equal(LevelGenSerializer.SerializeAssets(TestCatalogs.Assets()), LevelGenSerializer.SerializeAssets(TestCatalogs.Assets(reversed: true)));
      Assert.Equal(
        LevelGenSerializer.SerializeDegeneration(TestCatalogs.Degeneration()), LevelGenSerializer.SerializeDegeneration(TestCatalogs.Degeneration(reversed: true)));
      Assert.Equal(LevelGenSerializer.SerializeTheme(TestCatalogs.Theme()), LevelGenSerializer.SerializeTheme(TestCatalogs.Theme(reversed: true)));
    }

    [Fact]
    public void Serialize_LeavesOutNullsAndEmptyCollectionsOnly()
    {
      // Act: Write bare data.
      var json = LevelGenSerializer.SerializeDegeneration(new ThmDegeneration());
      using var document = JsonDocument.Parse(json);

      // Assert: Plain values are there even at their defaults; the null context and the empty lists are not.
      Assert.Equal(
        ["catalogVersion", "startDegeneration", "fullDegeneration", "componentMismatch"],
        document.RootElement.EnumerateObject().Select(property => property.Name));
    }

    [Fact]
    public void Roundtrip_WithZeroWeight_KeepsZero()
    {
      // Arrange: 0 is the type's default, but the field's default is 1.
      var theme = new ThmTheme { Key = "a", Weight = 0f };

      // Act: Write and read.
      var read = LevelGenSerializer.DeserializeTheme(LevelGenSerializer.SerializeTheme(theme));

      // Assert: Not left out, which would read back as 1.
      Assert.True(read.Weight == 0f, $"Expected weight 0, got {read.Weight}.");
    }

    [Fact]
    public void Serialize_WritesVectorsAsArraysAndEnumsAsNames()
    {
      // Act: Write one asset, without white space.
      var json = Compact(LevelGenSerializer.SerializeAssets(TestCatalogs.Assets()));

      // Assert: Three numbers, two numbers, joined flags and enum keys.
      Assert.Contains("\"boxMin\":[-0.5,0.1,0.2]", json);
      Assert.Contains("\"anchor\":[0.5,1]", json);
      Assert.Contains("\"stretch\":\"X,Z\"", json);
      Assert.Contains("\"Window\":[\"Wall\"]", json);
      Assert.Contains("\"clear\":{\"width\":0.8,\"height\":2}", json);
    }

    [Fact]
    public void Serialize_WithNull_ThrowsArgumentNullException()
    {
      // Act/Assert: Each parameter is named.
      Assert.Throws<ArgumentNullException>("assets", () => LevelGenSerializer.SerializeAssets(null!));
      Assert.Throws<ArgumentNullException>("degeneration", () => LevelGenSerializer.SerializeDegeneration(null!));
      Assert.Throws<ArgumentNullException>("theme", () => LevelGenSerializer.SerializeTheme(null!));
    }

    /// <summary>Data that can't be written.</summary>
    public static TheoryData<string, Func<ThmTheme>> UnwritableThemes => new()
    {
      { "null collection", () => new ThmTheme { Assets = null! } },
      { "other version", () => new ThmTheme { CatalogVersion = 2 } },
      { "undefined enum value", () => new ThmTheme { Enclosure = (EnEnclosure)99 } },
      {
        "undefined enum key",
        () => new ThmTheme { Defaults = new ThmDefaults { Finishes = new Dictionary<EnSurfaceRole, string> { [(EnSurfaceRole)99] = "a" } } }
      },
      { "not a number", () => new ThmTheme { Weight = float.NaN } },
    };

    [Theory]
    [MemberData(nameof(UnwritableThemes))]
    public void Serialize_WithUnwritableData_ThrowsNamingParameter(string reason, Func<ThmTheme> theme)
    {
      // Act: Write.
      var exception = Record.Exception(() => LevelGenSerializer.SerializeTheme(theme()));

      // Assert: An argument error about the public parameter.
      Assert.True(exception is ArgumentException { ParamName: "theme" }, $"{reason}: expected an ArgumentException for 'theme', got {exception}");
    }

    [Fact]
    public void Serialize_WithInfiniteVector_ThrowsNamingParameter()
    {
      // Arrange: An asset with an infinite corner.
      var assets = new ThmAssets { Assets = new Dictionary<string, ThmAsset> { ["a"] = new() { BoxMin = new Vector3(0f, float.PositiveInfinity, 0f) } } };

      // Act/Assert: Rejected, since reading would reject it too.
      Assert.Throws<ArgumentException>("assets", () => LevelGenSerializer.SerializeAssets(assets));
    }

    /// <summary>Text without white space.</summary>
    private static string Compact(string json) => string.Concat(json.Where(character => !char.IsWhiteSpace(character)));
  }

  /// <summary>Tests reading hand-written files.</summary>
  public sealed class DeserializeParsingTests
  {
    [Fact]
    public void DeserializeAssets_OfHandWrittenFile_ReadsValues()
    {
      // Arrange: A file as a person would write it.
      const string json = """
        {
          "catalogVersion": 1,
          "boundaryTypes": {
            "wall.partition": { "kind": "Wall", "flags": "BlocksMovement, BlocksSight, Mountable", "thickness": 0.12 }
          },
          "materials": {
            "wallpaper.floral.green": { "tags": ["t.wallpaper", "c.floral", "c.cheap"], "params": { "texture": "wp_floral_green", "tiling": "1" } }
          },
          "assets": {
            "home.tv.crt": {
              "kind": "Entity", "tags": ["o.home", "t.furniture", "t.electronics", "t.tv", "t.tabletop", "c.cheap", "c.old"],
              "boxMin": [-0.3, 0, 0], "boxMax": [0.3, 0.45, 0.5], "occupancy": "Body", "mount": "Floor",
              "materialSlots": [ { "slot": "body", "from": "Fixed", "material": "plastic.beige" } ],
              "variants": [ { "weight": 1, "tags": ["w.worn"], "materials": { "body": "plastic.beige.dirty" } } ],
              "model": "props/home/tv_crt"
            }
          }
        }
        """;

      // Act: Read it.
      var assets = LevelGenSerializer.DeserializeAssets(json);

      // Assert: Values of each table.
      var wall = assets.BoundaryTypes["wall.partition"];
      Assert.Equal(EnBoundaryKind.Wall, wall.Kind);
      Assert.Equal(EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, wall.Flags);
      Assert.Equal(0.12f, wall.Thickness);
      Assert.Equal("wp_floral_green", assets.Materials["wallpaper.floral.green"].Params["texture"]);
      var television = assets.Assets["home.tv.crt"];
      Assert.Equal(EnThmAssetKind.Entity, television.Kind);
      Assert.Equal(new Vector3(-0.3f, 0f, 0f), television.BoxMin);
      Assert.Equal(new Vector3(0.3f, 0.45f, 0.5f), television.BoxMax);
      Assert.Equal(EnOccupancy.Body, television.Occupancy);
      Assert.Equal(EnThmMount.Floor, television.Mount);
      Assert.Equal("plastic.beige", television.MaterialSlots[0].Material);
      Assert.Equal("plastic.beige.dirty", television.Variants[0].Materials["body"]);

      // Assert: What the file doesn't have is absent, not zero.
      Assert.Null(television.Clear);
      Assert.Null(television.Depth);
      Assert.Null(television.Fits);
      Assert.Empty(television.Components);
    }

    [Fact]
    public void DeserializeTheme_OfHandWrittenFile_ReadsValues()
    {
      // Arrange: A file as a person would write it.
      const string json = """
        {
          "catalogVersion": 1, "key": "home", "name": "Home", "structuralRank": 10, "builder": "home.block",
          "subthemes": {
            "block":   { "weight": 3, "builder": "home.block", "context": { "prefer": { "c.cheap": 2, "c.luxury": 0.3 } } },
            "house":   { "rank": 1, "weight": 2, "builder": "home.house", "graph": { "nodesMax": 12 } },
            "mansion": { "rank": 2, "weight": 1, "builder": "home.mansion", "graph": { "nodesMin": 6 }, "context": { "prefer": { "c.luxury": 4, "c.cheap": 0.1 } } }
          },
          "zones": {
            "bathroom": { "rank": 2, "context": { "prefer": { "f.bathroom": 4 } }, "defaults": { "finishes": { "WallInterior": "tile.white.small" } } },
            "balcony":  { "enclosure": "Attached" }
          },
          "assets": [
            { "tags": ["o.home", "t.furniture"] },
            { "keys": ["shared.toilet.basic"], "zones": ["bathroom"] },
            { "tags": ["o.hospital", "t.furniture"], "minDegeneration": 100, "weight": 0.2 }
          ],
          "materials": [
            { "tags": ["t.wallpaper"] }
          ],
          "knobs": {
            "era": {
              "default": "modern",
              "values": {
                "modern": {},
                "soviet": {
                  "weight": 0.5,
                  "context": { "prefer": { "c.soviet": 4, "c.modern": 0.2 } },
                  "defaults": { "finishes": { "WallInterior": "wallpaper.soviet.brown" } }
                }
              }
            }
          }
        }
        """;

      // Act: Read it.
      var theme = LevelGenSerializer.DeserializeTheme(json);

      // Assert: Values at each level.
      Assert.Equal("home", theme.Key);
      Assert.Equal(10, theme.StructuralRank);
      Assert.Equal(["block", "house", "mansion"], theme.Subthemes.Keys);
      Assert.Equal(0.3f, theme.Subthemes["block"].Context!.Prefer["c.luxury"]);
      Assert.Equal(12, theme.Subthemes["house"].Graph!.NodesMax);
      Assert.Equal("tile.white.small", theme.Zones["bathroom"].Defaults!.Finishes[EnSurfaceRole.WallInterior]);
      Assert.Equal(EnEnclosure.Attached, theme.Zones["balcony"].Enclosure);
      Assert.Equal(100f, theme.Assets[2].MinDegeneration);
      Assert.Equal("wallpaper.soviet.brown", theme.Knobs["era"].Values["soviet"].Defaults!.Finishes[EnSurfaceRole.WallInterior]);

      // Assert: Missing properties keep their defaults.
      Assert.Equal(EnEnclosure.Enclosed, theme.Enclosure);
      Assert.Equal(1f, theme.Weight);
      Assert.Equal(1, theme.Subthemes["house"].Graph!.NodesMin);
      Assert.Null(theme.Zones["bathroom"].Enclosure);
      Assert.Equal(1f, theme.Assets[0].Weight);
      Assert.Null(theme.Assets[0].MaxDegeneration);
      Assert.Equal(1f, theme.Knobs["era"].Values["modern"].Weight);
    }

    [Fact]
    public void Deserialize_OfEmptyObject_GivesDefaults()
    {
      // Act/Assert: Same as new data, once copied.
      var bare = ThmCatalog.Create(new ThmAssets(), new ThmDegeneration(), [new ThmTheme()]);
      DeepAssert.Equal(bare.Assets, LevelGenSerializer.DeserializeAssets("{}"));
      DeepAssert.Equal(bare.Degeneration, LevelGenSerializer.DeserializeDegeneration("{}"));
      DeepAssert.Equal(bare.Themes[""], LevelGenSerializer.DeserializeTheme("{}"));
    }
  }

  /// <summary>Tests rejected files.</summary>
  public sealed class DeserializeErrorTests
  {
    [Fact]
    public void Deserialize_WithNull_ThrowsArgumentNullException()
    {
      // Act/Assert: Each method names its parameter.
      Assert.Throws<ArgumentNullException>("json", () => LevelGenSerializer.DeserializeAssets(null!));
      Assert.Throws<ArgumentNullException>("json", () => LevelGenSerializer.DeserializeDegeneration(null!));
      Assert.Throws<ArgumentNullException>("json", () => LevelGenSerializer.DeserializeTheme(null!));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("null")]
    [InlineData("{")]
    public void Deserialize_WithoutObject_ThrowsArgumentException(string json)
    {
      // Act/Assert: Each method rejects it.
      Assert.Throws<ArgumentException>("json", () => LevelGenSerializer.DeserializeAssets(json));
      Assert.Throws<ArgumentException>("json", () => LevelGenSerializer.DeserializeDegeneration(json));
      Assert.Throws<ArgumentException>("json", () => LevelGenSerializer.DeserializeTheme(json));
    }

    [Fact]
    public void Deserialize_WithOtherVersion_ThrowsNamingBothVersions()
    {
      // Arrange: Every method.
      const string json = """{ "catalogVersion": 999 }""";
      var methods = new Func<object>[]
      {
        () => LevelGenSerializer.DeserializeAssets(json),
        () => LevelGenSerializer.DeserializeDegeneration(json),
        () => LevelGenSerializer.DeserializeTheme(json),
      };

      foreach (var method in methods)
      {
        // Act: Read.
        var exception = Assert.Throws<ArgumentException>("json", () => method());

        // Assert: Both versions are in the message.
        Assert.Contains("Catalog version 999", exception.Message);
        Assert.Contains($"supported version {ThmCatalog.CurrentCatalogVersion}", exception.Message);
      }
    }

    [Theory]
    [InlineData("unknown property", """{ "wieght": 1 }""")]
    [InlineData("unknown nested property", """{ "zones": { "a": { "rnak": 1 } } }""")]
    [InlineData("repeated property", """{ "weight": 1, "weight": 2 }""")]
    [InlineData("repeated property in another case", """{ "weight": 1, "Weight": 2 }""")]
    [InlineData("repeated dictionary key", """{ "zones": { "a": {}, "a": {} } }""")]
    [InlineData("repeated enum key", """{ "defaults": { "finishes": { "Floor": "a", "Floor": "b" } } }""")]
    [InlineData("repeated enum key in another case", """{ "defaults": { "finishes": { "Floor": "a", "floor": "b" } } }""")]
    [InlineData("unknown enum name", """{ "enclosure": "Closed" }""")]
    [InlineData("number as an enum", """{ "enclosure": 1 }""")]
    [InlineData("number in quotes as an enum", """{ "enclosure": "1" }""")]
    [InlineData("unknown enum key", """{ "defaults": { "finishes": { "Flor": "a" } } }""")]
    [InlineData("number as an enum key", """{ "defaults": { "finishes": { "2": "a" } } }""")]
    public void DeserializeTheme_WithBadContent_ThrowsWrappingJsonException(string reason, string json)
    {
      // Act: Read.
      var exception = Record.Exception(() => LevelGenSerializer.DeserializeTheme(json));

      // Assert: An argument error with the cause inside.
      Assert.True(
        exception is ArgumentException { ParamName: "json", InnerException: JsonException },
        $"{reason}: expected an ArgumentException wrapping a JsonException, got {exception?.ToString() ?? "no error"}");
    }

    [Theory]
    [InlineData("""{ "zones": null }""", "Zones")]
    [InlineData("""{ "zones": { "a": null } }""", "Zones[a]")]
    [InlineData("""{ "assets": [ { "tags": null } ] }""", "Assets[0].Tags")]
    [InlineData("""{ "key": null }""", "Key")]
    public void DeserializeTheme_WithNullWhereNotAllowed_ThrowsNamingThePlace(string json, string path)
    {
      // Act: Read.
      var exception = Assert.Throws<ArgumentException>("json", () => LevelGenSerializer.DeserializeTheme(json));

      // Assert: The message starts with the path.
      Assert.StartsWith($"{path} must not be null", exception.Message);
    }

    [Theory]
    [InlineData("boxMin", "[1, 2]")]
    [InlineData("boxMin", "[1, 2, 3, 4]")]
    [InlineData("boxMin", "[]")]
    [InlineData("boxMin", "[1, 2, \"3\"]")]
    [InlineData("boxMin", "[1, 2, null]")]
    [InlineData("boxMin", "[1, 2, 1e99]")]
    [InlineData("boxMin", "[1, 2, [3]]")]
    [InlineData("boxMin", "{ \"x\": 1, \"y\": 2, \"z\": 3 }")]
    [InlineData("boxMin", "1")]
    [InlineData("anchor", "[1]")]
    [InlineData("anchor", "[1, 2, 3]")]
    public void DeserializeAssets_WithBadVector_ThrowsWrappingJsonException(string property, string vector)
    {
      // Act: Read an asset with the vector.
      var json = $$"""{ "assets": { "a": { "{{property}}": {{vector}} } } }""";
      var exception = Assert.Throws<ArgumentException>("json", () => LevelGenSerializer.DeserializeAssets(json));

      // Assert: The cause is inside and tells where it is.
      var cause = Assert.IsType<JsonException>(exception.InnerException);
      Assert.Contains(property, cause.Path);
    }
  }
}
