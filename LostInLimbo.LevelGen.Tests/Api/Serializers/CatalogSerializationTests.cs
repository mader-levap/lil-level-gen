using System.Numerics;
using System.Text.Json;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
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

    [Theory]
    [InlineData("", true)]
    [InlineData(""", "allowPoi": true""", true)]
    [InlineData(""", "allowPoi": false""", false)]
    public void Deserialize_OfASurface_AllowsPoisUnlessItSaysOtherwise(string field, bool expected)
    {
      // Act: An asset with one surface, whose field may be left out.
      var assets = LevelGenSerializer.DeserializeAssets(
        $$"""{ "assets": { "table": { "kind": "Entity", "surfaces": [{ "min": [0, 0, 1], "max": [1, 1, 1]{{field}} }] } } }""");

      // Assert: True is the default.
      Assert.Equal(expected, Assert.Single(assets.Assets["table"].Surfaces).AllowPoi);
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
        ["catalogVersion", "startDegeneration", "fullDegeneration", "componentMismatch", "startCorruption", "fullCorruption"],
        document.RootElement.EnumerateObject().Select(property => property.Name));
    }

    [Fact]
    public void Serialize_WritesIndentedJson_ForEditingByHand()
    {
      // Act: Write each kind of catalog data.
      string[] texts =
      [
        LevelGenSerializer.SerializeAssets(TestCatalogs.Assets()), LevelGenSerializer.SerializeDegeneration(new ThmDegeneration()),
        LevelGenSerializer.SerializeTheme(new ThmTheme { Key = "a" }),
      ];

      // Assert: The version, which all have, is on its own indented line.
      Assert.All(texts, json => Assert.Matches(@"\r?\n +""catalogVersion""", json));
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
      Assert.Contains("\"box\":{\"min\":[-0.5,0.1,0.2],\"max\":[0.5,0.4,2.1]}", json);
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
      var asset = new ThmAsset { Box = new(new Vector3(0f, float.PositiveInfinity, 0f), Vector3.Zero) };
      var assets = new ThmAssets { Assets = new Dictionary<string, ThmAsset> { ["a"] = asset } };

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
      const string json = HandWrittenCatalog.Assets;

      // Act: Read it.
      var assets = LevelGenSerializer.DeserializeAssets(json);

      // Assert: Values of each table.
      var wall = assets.BoundaryTypes["wall.partition"];
      Assert.Equal(EnBoundaryKind.Wall, wall.Kind);
      Assert.Equal(EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, wall.Flags);
      Assert.Equal(0.12f, wall.Thickness);
      Assert.Equal("wp_floral_green", assets.Materials["wallpaper.floral.green"].Params["texture"]);
      Assert.Equal([new ThmColor { Color = "#D9CDB4", Weight = 3f }, new ThmColor { Color = "#4F6480", Weight = 1f }], assets.ColorSets["towel"]);
      Assert.Equal("towel", assets.Materials["terry"].Params["color"]);
      var labels = assets.TextureSets["label"];
      Assert.Equal(new ThmPixelSize(1024, 512), labels.Image);
      Assert.Equal(new Vector2(0.06f, 0.08f), labels.Size);
      Assert.Equal([new ThmTexture { Rect = new ThmPixelRect(8, 16, 240, 320), Weight = 2f, Description = "A lemon" },
        new ThmTexture { Rect = new ThmPixelRect(264, 16, 240, 320) }], labels.Textures);
      var expectedWear = new ThmWearSet
      {
        Description = "Torn patches", TextureSize = 512, Repeat = 0.25f, Loss = new ThmWearLoss { Start = 0.3f, Share = 0.4f, Depth = 0.0003f, Color = "#CBBB99" },
        Deposit = new ThmWearDeposit { Share = 0.6f, Softness = 0.3f, Opacity = 0.5f, Color = "#000000", Roughness = 1f },
      };
      Assert.Equal(expectedWear, assets.WearSets["paper"]);
      var television = assets.Assets["home.tv.crt"];
      Assert.Equal(EnThmAssetKind.Entity, television.Kind);
      Assert.Equal(new LilLocalBox(new Vector3(-0.3f, 0f, 0f), new Vector3(0.3f, 0.45f, 0.5f)), television.Box);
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
      const string json = HandWrittenCatalog.Home;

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
    public void DeserializeAssets_WithDescriptions_ReadsThem()
    {
      // Arrange: Descriptions of the whole file, a material and an asset: given, empty and missing.
      const string json = """
        {
          "catalogVersion": 1, "id": "test", "description": "Low poly.",
          "materials": { "a": { "description": "Oak." }, "b": { "description": "" }, "c": {} },
          "assets": { "a": { "description": "A chair, see https://example.com/chair" }, "b": { "description": "" }, "c": {} }
        }
        """;

      // Act: Read it.
      var assets = LevelGenSerializer.DeserializeAssets(json);

      // Assert: Given and empty ones as they are, missing ones null.
      Assert.Equal("Low poly.", assets.Description);
      Assert.Equal(["Oak.", "", null], assets.Materials.Values.Select(material => material.Description));
      Assert.Equal(["A chair, see https://example.com/chair", "", null], assets.Assets.Values.Select(asset => asset.Description));
      Assert.Null(LevelGenSerializer.DeserializeAssets("{}").Description);

      // Assert: Missing ones aren't written, and the general one stands near the top.
      using var document = JsonDocument.Parse(LevelGenSerializer.SerializeAssets(assets));
      Assert.Equal(["catalogVersion", "id", "description"], document.RootElement.EnumerateObject().Take(3).Select(property => property.Name));
      Assert.False(document.RootElement.GetProperty("assets").GetProperty("c").TryGetProperty("description", out _));
    }

    [Fact]
    public void DeserializeAssets_WithMeta_ReadsAndWritesIt()
    {
      // Arrange/Act: Technical facts of the catalog, all of one asset's, some of another's, empty ones and none.
      var assets = LevelGenSerializer.DeserializeAssets(
        """
        {
          "id": "test", "description": "Low poly.",
          "meta": { "textureRes": 128, "triangleBudget": { "t.lamp": 300, "t.door": 1000 } },
          "assets": { "a": { "meta": { "triangles": 500, "textureSize": 512 } }, "b": { "meta": { "textureSize": [64, 32] } }, "c": { "meta": {} }, "d": {} }
        }
        """);

      // Assert: Read; what is missing is null.
      Assert.Equal((128, 300, 1000), (assets.Meta!.TextureRes, assets.Meta.TriangleBudget["t.lamp"], assets.Meta.TriangleBudget["t.door"]));
      Assert.Equal([new ThmAssetMeta { Triangles = 500, TextureSize = new ThmPixelSize(512, 512) }, new ThmAssetMeta { TextureSize = new ThmPixelSize(64, 32) }, new ThmAssetMeta(), null],
        assets.Assets.Values.Select(asset => asset.Meta));

      // Assert: Written below the description, and only what is there. A square is one number again.
      using var document = JsonDocument.Parse(LevelGenSerializer.SerializeAssets(assets));
      Assert.Equal(["description", "meta"], document.RootElement.EnumerateObject().Skip(2).Take(2).Select(property => property.Name));
      Assert.Equal(1000, document.RootElement.GetProperty("meta").GetProperty("triangleBudget").GetProperty("t.door").GetInt32());
      var written = document.RootElement.GetProperty("assets");
      Assert.Equal(512, written.GetProperty("a").GetProperty("meta").GetProperty("textureSize").GetInt32());
      Assert.Equal([64, 32], written.GetProperty("b").GetProperty("meta").GetProperty("textureSize").EnumerateArray().Select(side => side.GetInt32()));
      Assert.False(written.GetProperty("b").GetProperty("meta").TryGetProperty("triangles", out _), "A missing number is written.");
      Assert.False(written.GetProperty("d").TryGetProperty("meta", out _), "Missing facts are written.");
    }

    [Theory]
    [InlineData("[128, 128]", "128")]
    [InlineData("128", "128")]
    [InlineData("[128, 64]", "[128,64]")]
    [InlineData("[64, 128]", "[64,128]")]
    public void TextureSize_IsWrittenAsShortAsPossible(string size, string expected)
    {
      // Act: Read and write it.
      var written = LevelGenSerializer.SerializeAssets(LevelGenSerializer.DeserializeAssets($$"""{ "assets": { "a": { "meta": { "textureSize": {{size}} } } } }"""));

      // Assert: One number is a square.
      using var document = JsonDocument.Parse(written);
      var value = document.RootElement.GetProperty("assets").GetProperty("a").GetProperty("meta").GetProperty("textureSize");
      Assert.Equal(expected, JsonSerializer.Serialize(value));
    }

    [Theory]
    [InlineData("\"128\"")]
    [InlineData("\"128x64\"")]
    [InlineData("128.5")]
    [InlineData("[]")]
    [InlineData("[128]")]
    [InlineData("[128, 64, 1]")]
    [InlineData("[128, 64.5]")]
    [InlineData("{ \"width\": 128, \"height\": 64 }")]
    public void TextureSize_OfAnotherForm_IsRefused(string size)
    {
      // Act/Assert: Only a whole number or two of them in an array.
      Assert.ThrowsAny<ArgumentException>(() => LevelGenSerializer.DeserializeAssets($$"""{ "assets": { "a": { "meta": { "textureSize": {{size}} } } } }"""));
    }

    [Fact]
    public void ImageOfTextureSet_AsOneNumber_IsRefused()
    {
      // Act/Assert: The short form is only for the size of an asset's images.
      Assert.ThrowsAny<ArgumentException>(() => LevelGenSerializer.DeserializeAssets("""{ "textureSets": { "label": { "image": 1024, "size": [1, 1] } } }"""));
    }

    [Theory]
    [InlineData("""{ "meta": { "textureSize": 128 } }""")]
    [InlineData("""{ "assets": { "a": { "meta": { "textureRes": 128 } } } }""")]
    public void DeserializeAssets_WithMetaOfTheOther_IsRefused(string json)
    {
      // Act/Assert: A resolution is only for the catalog, a size only for an asset.
      Assert.ThrowsAny<ArgumentException>(() => LevelGenSerializer.DeserializeAssets(json));
    }

    [Theory]
    [InlineData("{}", false)]
    [InlineData("""{ "meta": {} }""", true)]
    [InlineData("""{ "meta": { "textureRes": 128 } }""", true)]
    public void DeserializeAssets_WithLittleMeta_IsFine(string json, bool hasMeta)
    {
      // Act: Read it.
      var assets = LevelGenSerializer.DeserializeAssets(json);

      // Assert: Everything is optional.
      Assert.Equal(hasMeta, assets.Meta is not null);
      Assert.Empty(assets.Meta?.TriangleBudget ?? new Dictionary<string, int>());
    }

    [Fact]
    public void DeserializeAssets_WithAShapeFromAbove_ReadsAndWritesIt()
    {
      // Arrange/Act: One asset with a shape, one without.
      var assets = LevelGenSerializer.DeserializeAssets("""{ "assets": { "a": { "topDown": "rect 0 0 1 1" }, "b": {} } }""");

      // Assert: Read, and written only where there is one.
      Assert.Equal(["rect 0 0 1 1", null], assets.Assets.Values.Select(asset => asset.TopDown));
      using var document = JsonDocument.Parse(LevelGenSerializer.SerializeAssets(assets));
      var written = document.RootElement.GetProperty("assets");
      Assert.Equal("rect 0 0 1 1", written.GetProperty("a").GetProperty("topDown").GetString());
      Assert.False(written.GetProperty("b").TryGetProperty("topDown", out _), "A missing shape is written.");
    }

    [Fact]
    public void DeserializeAssets_WithId_ReadsAndWritesItBelowTheVersion()
    {
      // Act: Read a file with an id and one without.
      var assets = LevelGenSerializer.DeserializeAssets("{ \"catalogVersion\": 1, \"id\": \"home.Real\", \"description\": \"Low poly.\" }");
      var without = LevelGenSerializer.DeserializeAssets("{ \"catalogVersion\": 1 }");

      // Assert: As written; a missing one is empty, which the catalog checks report.
      Assert.Equal("home.Real", assets.Id);
      Assert.Equal("", without.Id);

      // Assert: People find it near the top.
      using var document = JsonDocument.Parse(LevelGenSerializer.SerializeAssets(assets));
      Assert.Equal(["catalogVersion", "id", "description"], document.RootElement.EnumerateObject().Take(3).Select(property => property.Name));
    }

    [Fact]
    public void Deserialize_OfEmptyObject_GivesDefaults()
    {
      // Act/Assert: Same as new data, once copied.
      var bare = ThmCatalog.CreateUnchecked(new ThmAssets(), new ThmDegeneration(), [new ThmTheme()]);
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
    [InlineData("image", "[1]")]
    [InlineData("image", "[1, 2, 3]")]
    [InlineData("image", "[1, 2.5]")]
    [InlineData("image", "[1, 99999999999]")]
    [InlineData("image", "[1, \"2\"]")]
    [InlineData("image", "{ \"width\": 1, \"height\": 2 }")]
    [InlineData("rect", "[1, 2, 3]")]
    [InlineData("rect", "[1, 2, 3, 4, 5]")]
    public void DeserializeAssets_WithBadPixels_ThrowsWrappingJsonException(string property, string pixels)
    {
      // Act: Read a texture set with them.
      var content = $"\"{property}\": {pixels}";
      if (property == "rect") content = $$""" "textures": [{ {{content}} }] """;
      var json = $$"""{ "textureSets": { "a": { {{content}} } } }""";
      var exception = Assert.Throws<ArgumentException>("json", () => LevelGenSerializer.DeserializeAssets(json));

      // Assert: The cause is inside and tells where it is.
      var cause = Assert.IsType<JsonException>(exception.InnerException);
      Assert.Contains(property, cause.Path);
    }

    [Theory]
    [InlineData("min", "[1, 2]")]
    [InlineData("min", "[1, 2, 3, 4]")]
    [InlineData("min", "[]")]
    [InlineData("min", "[1, 2, \"3\"]")]
    [InlineData("min", "[1, 2, null]")]
    [InlineData("min", "[1, 2, 1e99]")]
    [InlineData("min", "[1, 2, [3]]")]
    [InlineData("min", "{ \"x\": 1, \"y\": 2, \"z\": 3 }")]
    [InlineData("min", "1")]
    [InlineData("anchor", "[1]")]
    [InlineData("anchor", "[1, 2, 3]")]
    public void DeserializeAssets_WithBadVector_ThrowsWrappingJsonException(string property, string vector)
    {
      // Act: Read an asset with the vector.
      var asset = $"\"{property}\": {vector}";
      if (property == "min") asset = $$""" "box": { {{asset}}, "max": [1, 1, 1] } """;
      var json = $$"""{ "assets": { "a": { {{asset}} } } }""";
      var exception = Assert.Throws<ArgumentException>("json", () => LevelGenSerializer.DeserializeAssets(json));

      // Assert: The cause is inside and tells where it is.
      var cause = Assert.IsType<JsonException>(exception.InnerException);
      Assert.Contains(property, cause.Path);
    }

    [Theory]
    [InlineData("""{ "box": { "max": [1, 1, 1] } }""", "min")]
    [InlineData("""{ "box": { "min": [0, 0, 0] } }""", "max")]
    [InlineData("""{ "innerBox": { "min": [0, 0, 0] } }""", "max")]
    [InlineData("""{ "clearance": [{ "box": { "max": [1, 1, 1] } }] }""", "min")]
    [InlineData("""{ "clearance": [{ "occupancy": "Surface" }] }""", "box")]
    [InlineData("""{ "mapCollisions": [{ "max": [1, 1, 1] }] }""", "min")]
    [InlineData("""{ "mapCollisions": [{ "min": [0, 0, 0] }] }""", "max")]
    [InlineData("""{ "boxMin": [0, 0, 0], "boxMax": [1, 1, 1] }""", "boxMin")]
    [InlineData("""{ "mapCollisionMax": [1, 1, 1] }""", "mapCollisionMax")]
    public void DeserializeAssets_WithACornerMissing_OrAnOldName_ThrowsNamingIt(string asset, string name)
    {
      // Act: Read an asset whose box lacks a corner, whose clearance lacks its box, or that still has fields of the old format.
      var exception = Assert.Throws<ArgumentException>("json", () => LevelGenSerializer.DeserializeAssets($$"""{ "assets": { "a": {{asset}} } }"""));

      // Assert: Never silently a corner at zero.
      var cause = Assert.IsType<JsonException>(exception.InnerException);
      Assert.Contains($"'{name}'", cause.Message);
    }

    [Fact]
    public void DeserializeAssets_MapCollisions_AreSolidUnlessSaidOtherwise()
    {
      // Act: Read an asset with a box that doesn't say, and a clear one.
      var assets = LevelGenSerializer.DeserializeAssets("""
        { "assets": { "a": { "mapCollisions": [{ "min": [0, 0, 0], "max": [1, 1, 1] }, { "min": [0, 1, 0], "max": [1, 2, 1], "clear": true }] } } }
        """);

      // Assert: In the order of the file.
      Assert.Equal([false, true], assets.Assets["a"].MapCollisions.Select(box => box.Clear));
    }

    [Theory]
    [InlineData("""{ "clearance": [{ "box": null }] }""", "Clearance[0].Box")]
    [InlineData("""{ "mapCollisions": [null] }""", "MapCollisions[0]")]
    [InlineData("""{ "mapCollisions": null }""", "MapCollisions")]
    [InlineData("""{ "movingParts": null }""", "MovingParts")]
    [InlineData("""{ "holds": null }""", "Holds")]
    [InlineData("""{ "holds": [null] }""", "Holds[0]")]
    [InlineData("""{ "holds": [{ "takes": null }] }""", "Holds[0].Takes")]
    [InlineData("""{ "movingParts": [null] }""", "MovingParts[0]")]
    [InlineData("""{ "movingParts": [{ "asset": null }] }""", "MovingParts[0].Asset")]
    public void DeserializeAssets_WithNullForABoxOrPart_ThrowsNamingThePlace(string asset, string path)
    {
      // Act: Read it.
      var exception = Assert.Throws<ArgumentException>("json", () => LevelGenSerializer.DeserializeAssets($$"""{ "assets": { "a": {{asset}} } }"""));

      // Assert: The message starts with the path.
      Assert.StartsWith($"Assets[a].{path} must not be null", exception.Message);
    }
  }
}
