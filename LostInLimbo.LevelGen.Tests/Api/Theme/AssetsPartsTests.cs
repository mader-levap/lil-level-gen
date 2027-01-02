using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelGen.Tests.Api.Theme;

/// <summary>Tests joining the files that the assets of a catalog are split into.</summary>
public sealed class AssetsPartsTests
{
  /// <summary>A file beside the main one.</summary>
  private const string OtherFile = "_assets-other.json";

  /// <summary>Content of the main file: one entry in each table.</summary>
  private const string MainText = """
    {
      "catalogVersion": 1, "id": "test", "description": "All of it.", "meta": { "textureRes": 512 },
      "boundaryTypes": { "wall.thin": { "kind": "Wall", "thickness": 0.1 } },
      "colorSets": { "towel": [{ "color": "#112233", "weight": 2 }] },
      "textureSets": { "label": { "image": [64, 32], "size": [0.1, 0.1], "textures": [{ "rect": [0, 0, 32, 32] }] } },
      "wearSets": { "scuffs": { "textureSize": 8, "repeat": 1, "loss": { "color": "#102030" } } },
      "materials": { "test.wood": { "params": { "color": "#445566" } } },
      "assets": { "test.chair": { "kind": "Entity", "description": "A chair." } }
    }
    """;

  /// <summary>Read both files and join them.</summary>
  private static ThmAssets Join(string main, string other) =>
    AssetsParts.Join([(AssetsParts.MainFile, LevelGenSerializer.DeserializeAssets(main)), (OtherFile, LevelGenSerializer.DeserializeAssets(other))]);

  [Theory]
  [InlineData("_assets.json", true)]
  [InlineData("_assets-home.json", true)]
  [InlineData("_ASSETS-Home.JSON", true)]
  [InlineData("_assets-home.old.json", true)]
  [InlineData("_assets-.json", false)]
  [InlineData("_asset-home.json", false)]
  [InlineData("_assetshome.json", false)]
  [InlineData("_assets_home.json", false)]
  [InlineData("assets-home.json", false)]
  [InlineData("_assets-home.txt", false)]
  [InlineData("_degeneration.json", false)]
  [InlineData("home.json", false)]
  [InlineData("", false)]
  public void IsPart_KnowsTheFilesByName(string file, bool expected)
  {
    // Act/Assert: The name decides.
    Assert.Equal(expected, AssetsParts.IsPart(file));
  }

  [Fact]
  public void Join_OfTwoFiles_IsLikeOneFile()
  {
    // Arrange: The same content in two files, without a version in the second, and in one.
    const string second = """
      {
        "boundaryTypes": { "wall.thick": { "kind": "Wall", "thickness": 0.4 } },
        "colorSets": { "mat": [{ "color": "#778899" }] },
        "textureSets": { "poster": { "image": [8, 8], "size": [1, 1], "textures": [{ "rect": [0, 0, 8, 8] }] } },
        "wearSets": { "rust": { "textureSize": 16, "repeat": 2, "loss": { "color": "#405060" } } },
        "materials": { "test.metal": { "params": { "color": "#AABBCC", "textureSet": "label", "wear": "scuffs" } } },
        "assets": { "test.bench": { "kind": "Entity", "description": "A bench." } }
      }
      """;
    const string whole = """
      {
        "catalogVersion": 1, "id": "test", "description": "All of it.", "meta": { "textureRes": 512 },
        "boundaryTypes": { "wall.thin": { "kind": "Wall", "thickness": 0.1 }, "wall.thick": { "kind": "Wall", "thickness": 0.4 } },
        "colorSets": { "towel": [{ "color": "#112233", "weight": 2 }], "mat": [{ "color": "#778899" }] },
        "textureSets": {
          "label": { "image": [64, 32], "size": [0.1, 0.1], "textures": [{ "rect": [0, 0, 32, 32] }] },
          "poster": { "image": [8, 8], "size": [1, 1], "textures": [{ "rect": [0, 0, 8, 8] }] }
        },
        "wearSets": {
          "scuffs": { "textureSize": 8, "repeat": 1, "loss": { "color": "#102030" } }, "rust": { "textureSize": 16, "repeat": 2, "loss": { "color": "#405060" } }
        },
        "materials": {
          "test.wood": { "params": { "color": "#445566" } }, "test.metal": { "params": { "color": "#AABBCC", "textureSet": "label", "wear": "scuffs" } }
        },
        "assets": { "test.chair": { "kind": "Entity", "description": "A chair." }, "test.bench": { "kind": "Entity", "description": "A bench." } }
      }
      """;
    var expected = LevelGenSerializer.SerializeAssets(LevelGenSerializer.DeserializeAssets(whole));

    // Act: Join them in both orders.
    var joined = Join(MainText, second);
    var reversed = Join(second, MainText);

    // Assert: The same text.
    Assert.Equal(expected, LevelGenSerializer.SerializeAssets(joined));
    Assert.Equal(expected, LevelGenSerializer.SerializeAssets(reversed));
  }

  [Fact]
  public void Join_OfOneFile_ChangesNothing()
  {
    // Arrange: A catalog that isn't split.
    var single = LevelGenSerializer.DeserializeAssets(MainText);

    // Act: Join it with nothing.
    var joined = AssetsParts.Join([(AssetsParts.MainFile, single)]);

    // Assert: The same text.
    Assert.Equal(LevelGenSerializer.SerializeAssets(single), LevelGenSerializer.SerializeAssets(joined));
  }

  [Fact]
  public void Join_ReferenceIntoAnotherFile_IsSpelledAsThere()
  {
    // Arrange: An asset that refers to one of the main file in another spelling, which one file would correct.
    const string second = """{ "assets": { "test.chair.mirrored": { "kind": "Entity", "mirror": "test.CHAIR" } } }""";

    // Act: Join them.
    var joined = Join(MainText, second);

    // Assert: The spelling of the entry itself.
    Assert.Equal("test.chair", joined.Assets["test.chair.mirrored"].Mirror);
  }

  [Theory]
  [InlineData("""{ "boundaryTypes": { "wall.thin": { "kind": "Wall" } } }""", "boundaryTypes/wall.thin")]
  [InlineData("""{ "colorSets": { "towel": [{ "color": "#000000" }] } }""", "colorSets/towel")]
  [InlineData("""{ "textureSets": { "label": {} } }""", "textureSets/label")]
  [InlineData("""{ "wearSets": { "scuffs": {} } }""", "wearSets/scuffs")]
  [InlineData("""{ "materials": { "test.wood": {} } }""", "materials/test.wood")]
  [InlineData("""{ "assets": { "test.chair": { "kind": "Entity" } } }""", "assets/test.chair")]
  [InlineData("""{ "assets": { "test.CHAIR": { "kind": "Entity" } } }""", "assets/test.CHAIR")]
  [InlineData("""{ "id": "test" }""", "id")]
  [InlineData("""{ "description": "More." }""", "description")]
  [InlineData("""{ "meta": { "textureRes": 1024 } }""", "meta")]
  public void Join_SomethingTwice_IsRefusedWithBothFiles(string second, string what)
  {
    // Act: Join files that both have it.
    var exception = Assert.Throws<ArgumentException>(() => Join(MainText, second));

    // Assert: The message names it and the files.
    Assert.StartsWith($"{what} is in {AssetsParts.MainFile} and in {OtherFile}", exception.Message);
  }

  [Fact]
  public void Join_SeveralThingsTwice_NamesAll()
  {
    // Act: Join a file with itself.
    var exception = Assert.Throws<ArgumentException>(() => Join(MainText, MainText));

    // Assert: The message names everything but the version, which every file may have.
    string[] expected = ["id is", "description is", "meta is", "boundaryTypes/wall.thin", "colorSets/towel", "textureSets/label", "wearSets/scuffs", "materials/test.wood",
      "assets/test.chair"];
    Assert.All(expected, what => Assert.Contains(what, exception.Message));
    Assert.DoesNotContain("catalogVersion", exception.Message);
  }

  [Fact]
  public void Join_WrongInput_IsRefused()
  {
    // Arrange: A file made by hand for another version.
    var wrong = new ThmAssets { CatalogVersion = ThmCatalog.CurrentCatalogVersion + 1 };

    // Act/Assert: Each is refused; a wrong file with its name.
    Assert.Throws<ArgumentNullException>(() => AssetsParts.Join(null!));
    Assert.Throws<ArgumentNullException>(() => AssetsParts.IsPart(null!));
    Assert.Throws<ArgumentException>(() => AssetsParts.Join([]));
    Assert.StartsWith(OtherFile, Assert.Throws<ArgumentException>(() => AssetsParts.Join([(OtherFile, null!)])).Message);
    Assert.StartsWith(OtherFile, Assert.Throws<ArgumentException>(() => AssetsParts.Join([(OtherFile, wrong)])).Message);
  }
}
