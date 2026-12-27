using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.SeedSweep;
using LostInLimbo.LevelGen.SeedSweep.Data;
using LostInLimbo.LevelGen.Support.Catalogs;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Support.Catalogs;

namespace LostInLimbo.LevelGen.Tests.SeedSweep;

/// <summary>Tests of the harness entry point: dumps and output problems. Each test gets its own temporary output root.</summary>
public sealed class ProgramTests : IDisposable
{
  /// <summary>Output root of this test, removed afterward.</summary>
  private readonly string _root = Directory.CreateTempSubdirectory("lil-sweep-").FullName;

  /// <inheritdoc/>
  public void Dispose() => Directory.Delete(_root, recursive: true);

  /// <summary>Runs the harness without warm-up, writing below the test's root.</summary>
  private int Main(params string[] args) => Program.Main([.. args, "--warmup", "0", "--out", _root]);

  /// <summary>Paths of the written dump files.</summary>
  private string[] Dumps() => Directory.GetFiles(_root, "dump-*.md", SearchOption.AllDirectories);

  [Fact]
  public void Main_DumpLongTextSeed_WritesDumpWithWholeSeed()
  {
    // Arrange: A seed longer than a file name may be.
    var seed = new string('s', 300);

    // Act: Dump the seed.
    var code = Main("dump", "--text-seed", seed, "--difficulty", "0", "--many-themes", "off", "--end-at-phase", "graph");

    // Assert: The dump exists and holds the whole seed.
    Assert.True(code == Program.ExitOk, $"Exit code: {code}.");
    Assert.True(File.ReadAllText(Assert.Single(Dumps())).Contains($"seed `{seed}`"), "The dump lacks the seed.");
  }

  [Fact]
  public void Main_DumpManyIndices_WritesOneDump()
  {
    // Arrange: Enough indices to make a joined name too long.
    var indices = Enumerable.Range(1_000_000_000, 30).Select(index => index.ToString()).ToArray();

    // Act: Dump all of them.
    var code = Main(["dump", .. indices, "--difficulty", "0", "--end-at-phase", "graph"]);

    // Assert: One dump holds every run.
    Assert.True(code == Program.ExitOk, $"Exit code: {code}.");
    var dump = File.ReadAllText(Assert.Single(Dumps()));
    Assert.True(indices.All(index => dump.Contains($"seed `sweep-{index}`")), "The dump lacks a run.");
  }

  [Fact]
  public void Main_DumpIndexWithBlankTextSeed_EndsWithBadArguments()
  {
    // Act: Dump an index together with an empty text seed.
    var code = Main("dump", "5", "--text-seed", "");

    // Assert: Refused before anything is written.
    Assert.True(code == Program.ExitBadArguments, $"Exit code: {code}.");
    Assert.True(!Directory.EnumerateFileSystemEntries(_root).Any(), "Something was written.");
  }

  [Theory]
  [InlineData("--runs", "1")]
  [InlineData("dump", "5")]
  public void Main_OutputRootIsFile_EndsWithOutputError(params string[] args)
  {
    // Arrange: A file where the output folder should be.
    var file = Path.Combine(_root, "taken");
    File.WriteAllText(file, "keep");

    // Act: Run a sweep or a dump into it.
    var code = Program.Main([.. args, "--difficulty", "0", "--end-at-phase", "graph", "--warmup", "0", "--out", file]);

    // Assert: An exit code of its own instead of an exception, and the file is left alone.
    Assert.True(code == Program.ExitOutputError, $"Exit code: {code}.");
    Assert.True(File.ReadAllText(file) == "keep", "The file was changed.");
  }

  [Fact]
  public void Main_BlankOutputRoot_EndsWithBadArguments()
  {
    // Act: Sweep into an output root without a name.
    var code = Program.Main(["--runs", "1", "--warmup", "0", "--out", ""]);

    // Assert: Refused as bad arguments.
    Assert.True(code == Program.ExitBadArguments, $"Exit code: {code}.");
  }

  /// <summary>Make a folder with the files of the debug catalog under another id.</summary>
  private string CatalogWithId(string id)
  {
    var debug = DebugThemeCatalog.Shared;
    var folder = Directory.CreateDirectory(Path.Combine(_root, "catalog")).FullName;
    CatalogFiles.Write(ThmCatalog.Create(debug.Assets with { Id = id }, debug.Degeneration, debug.Themes.Values), folder);
    return folder;
  }

  [Theory]
  [InlineData("--runs", "2")]
  [InlineData("dump", "0", "1")]
  public void Main_Catalog_GeneratesFromIt(params string[] args)
  {
    // Act: A tiny sweep and a dump, with a catalog from files.
    var code = Main([.. args, "--difficulty", "0", "--catalog", CatalogWithId("own")]);

    // Assert: No run had errors.
    Assert.True(code == Program.ExitOk, $"Exit code: {code}.");
  }

  [Theory]
  [InlineData("--runs", "2")]
  [InlineData("dump", "0", "1")]
  public void Main_Start_IsUsed(params string[] args)
  {
    // Arrange: What the harness says about a map without geometry, which only the test builder leaves behind.
    const string emptyMap = "map: no live space";
    bool IsReported() => Directory.GetFiles(_root, "*.md", SearchOption.AllDirectories).Any(file => File.ReadAllText(file).Contains(emptyMap));

    // Act: Generate with each builder.
    int Start(string builder) => Main([.. args, "--difficulty", "0", "--start", builder]);
    var (placeholder, isReportedBefore) = (Start("placeholder"), IsReported());
    var test = Start("test");

    // Assert: Only the test builder's maps are empty.
    Assert.Equal((Program.ExitOk, false), (placeholder, isReportedBefore));
    Assert.Equal((Program.ExitErrors, true), (test, IsReported()));
  }

  [Theory]
  [InlineData("--runs", "2")]
  [InlineData("dump", "0", "1")]
  public void Main_CatalogTheBuilderCantUse_EndsWithErrors(params string[] args)
  {
    // Arrange: A sound catalog without the chair, which the placeholder builder asks for. Were it not used, no run would fail.
    var debug = DebugThemeCatalog.Shared;
    var folder = CatalogWithId("own");
    var assets = debug.Assets.Assets.Where(entry => entry.Key != DebugKeys.Chair).ToDictionary(entry => entry.Key, entry => entry.Value);
    CatalogFiles.Write(ThmCatalog.Create(debug.Assets with { Assets = assets }, debug.Degeneration, debug.Themes.Values), folder);

    // Act: Generate from it.
    var code = Main([.. args, "--difficulty", "0", "--catalog", folder]);

    // Assert: The runs had errors.
    Assert.True(code == Program.ExitErrors, $"Exit code: {code}.");
  }

  [Fact]
  public void Main_BrokenCatalog_EndsWithBadArguments()
  {
    // Arrange: A catalog without its assets.
    var folder = CatalogWithId("own");
    File.Delete(Path.Combine(folder, CatalogFolder.AssetsFile));

    // Act: Sweep with it.
    var code = Main("--runs", "1", "--catalog", folder);

    // Assert: Refused before anything is written.
    Assert.True(code == Program.ExitBadArguments, $"Exit code: {code}.");
    Assert.Equal([folder], Directory.GetFileSystemEntries(_root));
  }
}
