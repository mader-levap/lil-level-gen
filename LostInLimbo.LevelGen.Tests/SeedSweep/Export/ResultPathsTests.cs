using LostInLimbo.LevelGen.SeedSweep.Data;
using LostInLimbo.LevelGen.SeedSweep.Export;

namespace LostInLimbo.LevelGen.Tests.SeedSweep.Export;

/// <summary>Tests <see cref="ResultPaths"/>: file names of dumps. Each test gets its own temporary folder.</summary>
public sealed class ResultPathsTests : IDisposable
{
  /// <summary>Folder of this test, removed afterward.</summary>
  private readonly string _folder = Directory.CreateTempSubdirectory("lil-sweep-").FullName;

  /// <inheritdoc/>
  public void Dispose() => Directory.Delete(_folder, recursive: true);

  /// <summary>Checks the name of a dump and that a file with it can be created.</summary>
  private void AssertName(string expected, SweepOptions options)
  {
    // Act: Name the dump.
    var name = ResultPaths.DumpFileName(options with { Command = EnSweepCommand.Dump });

    // Assert: The expected name, and a file that keeps it.
    Assert.True(name == expected, $"Name: {name}, expected {expected}.");
    File.WriteAllText(Path.Combine(_folder, name), "");
    Assert.True(Directory.GetFiles(_folder).Select(Path.GetFileName).SequenceEqual([expected]), "The file has another name.");
  }

  [Theory]
  [InlineData("148", "148")]
  [InlineData("Poznań 日本語", "Poznań 日本語")]
  [InlineData("a/b", "a_b")]
  public void DumpFileName_ShortSeed_IsKept(string seed, string expected) =>
    // Act/Assert: Only characters that a file name can't have are replaced.
    AssertName($"dump-seed-{expected}.md", new SweepOptions { DumpTextSeed = seed });

  [Fact]
  public void DumpFileName_SeedAtLimit_IsKept()
  {
    // Arrange: Exactly as long as allowed.
    var seed = new string('s', ResultPaths.MaxDumpNameLength);

    // Act/Assert: The whole seed.
    AssertName($"dump-seed-{seed}.md", new SweepOptions { DumpTextSeed = seed });
  }

  [Theory]
  [InlineData(61)]
  [InlineData(300)]
  public void DumpFileName_LongSeed_IsCut(int length) =>
    // Act/Assert: Cut at the limit, and marked as cut; the shortest case is one character over it.
    AssertName($"dump-seed-{new string('s', ResultPaths.MaxDumpNameLength)}-cut.md", new SweepOptions { DumpTextSeed = new string('s', length) });

  [Fact]
  public void DumpFileName_CutInsideSurrogatePair_DropsWholePair()
  {
    // Arrange: The last allowed character is the first half of an emoji.
    var start = new string('s', ResultPaths.MaxDumpNameLength - 1);

    // Act/Assert: No half of the emoji is left.
    AssertName($"dump-seed-{start}-cut.md", new SweepOptions { DumpTextSeed = start + "\U0001F600 and more" });
  }

  [Fact]
  public void DumpFileName_FewIndices_ListsThem() =>
    // Act/Assert: Every index is in the name.
    AssertName("dump-924-967.md", new SweepOptions { DumpIndices = [924, 967] });

  [Fact]
  public void DumpFileName_ManyIndices_NamesFirstAndCount() =>
    // Act/Assert: The first of 100 indices, and how many follow.
    AssertName("dump-1000-and-99-more.md", new SweepOptions { DumpIndices = Enumerable.Range(1000, 100).ToArray() });
}
