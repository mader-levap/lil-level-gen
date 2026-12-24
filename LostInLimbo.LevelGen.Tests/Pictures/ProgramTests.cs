using LostInLimbo.LevelGen.Pictures;

namespace LostInLimbo.LevelGen.Tests.Pictures;

/// <summary>Tests of <see cref="Program"/>: which files a command writes. Each test gets its own temporary folder.</summary>
public sealed class ProgramTests : IDisposable
{
  /// <summary>Folder of this test, removed afterward.</summary>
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
    // Arrange: A command with an output name that has no extension.
    string[] args = [command, "small-annex", "--out", Path.Combine(_folder, "annex")];

    // Act: Run the command.
    var code = Program.Main(option is null ? args : [.. args, option]);

    // Assert: One file, named after the command's format.
    Assert.True(code == Program.ExitOk, $"Exit code: {code}.");
    Assert.True(Written() == expected, $"Written: {Written()}.");
  }

  [Theory]
  [InlineData("draw", "--no-png", false)]
  [InlineData("boxes", null, true)]
  [InlineData("map", null, true)]
  public void Main_OldPngBesideTheOutput_StaysOnlyWhereNoPictureIsDrawn(string command, string? option, bool isKept)
  {
    // Arrange: The PNG of an earlier run.
    var png = Path.Combine(_folder, "annex.png");
    File.WriteAllText(png, "old");
    string[] args = [command, "small-annex", "--out", Path.Combine(_folder, "annex")];

    // Act: Run the command.
    var code = Program.Main(option is null ? args : [.. args, option]);

    // Assert: A new SVG has no older PNG beside it; other commands leave it alone.
    Assert.True(code == Program.ExitOk, $"Exit code: {code}.");
    Assert.True(File.Exists(png) == isKept, $"Written: {Written()}.");
  }

  [Fact]
  public void Main_OldPngCannotBeDeleted_EndsWithAnErrorAndKeepsTheOldSvg()
  {
    // Arrange: A folder in the PNG's place can't be deleted as a file, on any system.
    var svg = Path.Combine(_folder, "annex.svg");
    File.WriteAllText(svg, "old");
    Directory.CreateDirectory(Path.Combine(_folder, "annex.png"));

    // Act: Draw over the old SVG.
    var code = Program.Main(["draw", "small-annex", "--out", Path.Combine(_folder, "annex"), "--no-png"]);

    // Assert: The old SVG still belongs to what is beside it.
    Assert.True(code == Program.ExitErrors, $"Exit code: {code}.");
    Assert.True(File.ReadAllText(svg) == "old", "The SVG was replaced.");
  }

  [Fact]
  public void Main_OutWithPngExtension_WritesNothing()
  {
    // Act: The name would make the SVG and its PNG the same file.
    var code = Program.Main(["draw", "small-annex", "--out", Path.Combine(_folder, "x.png"), "--no-png"]);

    // Assert: Refused before anything is written.
    Assert.True(code == Program.ExitErrors, $"Exit code: {code}.");
    Assert.True(Written().Length == 0, $"Written: {Written()}.");
  }
}
