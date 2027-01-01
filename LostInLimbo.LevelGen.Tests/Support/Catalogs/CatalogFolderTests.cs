using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Support.Catalogs;
using LostInLimbo.LevelGen.Support.DebugCatalog;

namespace LostInLimbo.LevelGen.Tests.Support.Catalogs;

/// <summary>Tests <see cref="CatalogFolder"/>. Each test gets its own temporary folder with the files of the debug catalog.</summary>
public sealed class CatalogFolderTests : IDisposable
{
  /// <summary>File of the debug catalog's only theme.</summary>
  private const string ThemeFile = "debug.json";

  /// <summary>A second file with assets.</summary>
  private const string PartFile = "_assets-materials.json";

  /// <summary>The folder, removed afterward.</summary>
  private readonly string _folder = Directory.CreateTempSubdirectory("lil-catalog-").FullName;

  /// <summary>Write the files.</summary>
  public CatalogFolderTests() => CatalogFiles.Write(DebugThemeCatalog.Shared, _folder);

  /// <inheritdoc/>
  public void Dispose() => Directory.Delete(_folder, recursive: true);

  /// <summary>Path of a file in the folder.</summary>
  private string PathOf(string file) => Path.Combine(_folder, file);

  /// <summary>Message of the refused folder.</summary>
  private string Problem() => Assert.Throws<InvalidDataException>(() => CatalogFolder.Load(_folder)).Message;

  [Fact]
  public void Load_GoodFiles_GivesTheCatalog()
  {
    // Arrange: Beside the catalog something that doesn't belong to it.
    File.WriteAllText(PathOf("notes.txt"), "Not a part.");

    // Act: Read the folder.
    var loaded = CatalogFolder.Load(_folder);

    // Assert: The same content.
    var expected = DebugThemeCatalog.Shared;
    Assert.Equal(LevelGenSerializer.SerializeAssets(expected.Assets), LevelGenSerializer.SerializeAssets(loaded.Assets));
    Assert.Equal(LevelGenSerializer.SerializeDegeneration(expected.Degeneration), LevelGenSerializer.SerializeDegeneration(loaded.Degeneration));
    Assert.Equal(expected.Themes.Values.Select(LevelGenSerializer.SerializeTheme), loaded.Themes.Values.Select(LevelGenSerializer.SerializeTheme));
  }

  /// <summary>Move the materials to a file of their own.</summary>
  /// <param name="file">Its name.</param>
  private void SplitMaterials(string file)
  {
    var assets = DebugThemeCatalog.Shared.Assets;
    File.WriteAllText(PathOf(file), LevelGenSerializer.SerializeAssets(new ThmAssets { Materials = assets.Materials }));
    File.WriteAllText(PathOf(CatalogFolder.AssetsFile), LevelGenSerializer.SerializeAssets(assets with { Materials = new Dictionary<string, ThmMaterial>() }));
  }

  [Fact]
  public void Load_AssetsInTwoFiles_GivesTheSameCatalog()
  {
    // Arrange: The materials in a second file.
    SplitMaterials(PartFile);

    // Act: Read the folder.
    var loaded = CatalogFolder.Load(_folder);

    // Assert: The same content.
    Assert.Equal(LevelGenSerializer.SerializeAssets(DebugThemeCatalog.Shared.Assets), LevelGenSerializer.SerializeAssets(loaded.Assets));
  }

  [Fact]
  public void Load_EntryInTwoFiles_IsRefused()
  {
    // Arrange: A copy of the main file beside it.
    File.Copy(PathOf(CatalogFolder.AssetsFile), PathOf(PartFile));

    // Act: Read the folder.
    var problem = Problem();

    // Assert: The message names an entry and both files.
    Assert.Contains($"materials/debug.fin.ceiling is in {CatalogFolder.AssetsFile} and in {PartFile}", problem);
  }

  [Fact]
  public void Load_OnlyTheMainFileMissing_NamesIt()
  {
    // Arrange: Another file has everything.
    File.Move(PathOf(CatalogFolder.AssetsFile), PathOf(PartFile));

    // Act/Assert: The message names the missing one.
    Assert.Equal($"{CatalogFolder.AssetsFile}: The file is missing.", Problem());
  }

  [Fact]
  public void Load_PartWithMisspelledName_IsRefused()
  {
    // Arrange: A name that is nearly right.
    SplitMaterials("_asset-materials.json");

    // Act/Assert: The message names it instead of everything that is missing now.
    Assert.StartsWith("_asset-materials.json: Unknown file.", Problem());
  }

  [Fact]
  public void Load_NoFolder_NamesIt()
  {
    // Act: Read a folder that isn't there.
    var folder = PathOf("nowhere");
    var exception = Assert.Throws<InvalidDataException>(() => CatalogFolder.Load(folder));

    // Assert: The message names it.
    Assert.Contains(folder, exception.Message);
  }

  [Theory]
  [InlineData(CatalogFolder.AssetsFile)]
  [InlineData(CatalogFolder.DegenerationFile)]
  public void Load_FileMissing_NamesIt(string file)
  {
    // Arrange: One of the shared files is gone.
    File.Delete(PathOf(file));

    // Act/Assert: The message names it.
    Assert.Equal($"{file}: The file is missing.", Problem());
  }

  [Theory]
  [InlineData(CatalogFolder.AssetsFile)]
  [InlineData(PartFile)]
  [InlineData(ThemeFile)]
  public void Load_BrokenJson_NamesTheFile(string file)
  {
    // Arrange: One file is no JSON.
    File.WriteAllText(PathOf(file), "{ oops");

    // Act/Assert: The message begins with it.
    Assert.StartsWith($"{file}: ", Problem());
  }

  [Fact]
  public void Load_NoTheme_IsRefused()
  {
    // Arrange: Only the shared files.
    File.Delete(PathOf(ThemeFile));

    // Act/Assert: The message says so.
    Assert.Contains("no file of a theme", Problem());
  }

  [Theory]
  [InlineData("home.json", "\"debug\"")]
  [InlineData("_debug.json", "Unknown file")]
  public void Load_ThemeInAnotherFile_IsRefused(string file, string reason)
  {
    // Arrange: The theme in a file with another name.
    File.Move(PathOf(ThemeFile), PathOf(file));

    // Act: Read the folder.
    var problem = Problem();

    // Assert: The message names the file and the reason.
    Assert.StartsWith($"{file}: ", problem);
    Assert.Contains(reason, problem);
  }

  [Fact]
  public void Load_CatalogWithErrors_NamesTheEntry()
  {
    // Arrange: A finish that isn't there.
    File.WriteAllText(PathOf(ThemeFile), File.ReadAllText(PathOf(ThemeFile)).Replace("\"debug.fin.ceiling\"", "\"debug.fin.nothing\""));

    // Act/Assert: The message names it.
    Assert.Contains("debug.fin.nothing", Problem());
  }
}
