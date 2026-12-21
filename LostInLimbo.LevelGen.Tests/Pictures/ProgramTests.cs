using LostInLimbo.LevelGen.Pictures;

namespace LostInLimbo.LevelGen.Tests.Pictures;

/// <summary>Tests of <see cref="Program"/>: which files a command writes. Each test gets its own temporary folder.</summary>
public sealed class ProgramTests : IDisposable
{
  /// <summary>Folder of this test, removed afterwards.</summary>
  private readonly string _folder = Directory.CreateTempSubdirectory("lil-pictures-").FullName;

  /// <inheritdoc/>
  public void Dispose() => Directory.Delete(_folder, recursive: true);

  /// <summary>Names of the files in the test's folder.</summary>
  private string Written() => string.Join(", ", Directory.GetFiles(_folder).Select(Path.GetFileName));

  [Theory]
  [InlineData("draw", "--no-png", "annex.svg")]
  [InlineData("boxes", null, "annex.boxes.txt")]
  [InlineData("map", null, "annex.lilmap")]
  public void Main_WithOut_AddsExtensionOfCommand(string command, string? option, string expected)
  {
    // Arrange
    string[] args = [command, "small-annex", "--out", Path.Combine(_folder, "annex")];

    // Act
    var code = Program.Main(option is null ? args : [.. args, option]);

    // Assert: one file, named after the command's format.
    Assert.True(code == Program.ExitOk, $"Exit code: {code}.");
    Assert.True(Written() == expected, $"Written: {Written()}.");
  }

  [Fact]
  public void Main_OutWithPngExtension_WritesNothing()
  {
    // Act: the name would make the SVG and its PNG the same file.
    var code = Program.Main(["draw", "small-annex", "--out", Path.Combine(_folder, "x.png"), "--no-png"]);

    // Assert: refused before anything is written.
    Assert.True(code == Program.ExitErrors, $"Exit code: {code}.");
    Assert.True(Written().Length == 0, $"Written: {Written()}.");
  }
}
