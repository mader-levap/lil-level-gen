using LostInLimbo.LevelGen.Pictures.Drawing;

namespace LostInLimbo.LevelGen.Tests.Pictures.Drawing;

/// <summary>
/// Tests of <see cref="BrowserPng"/> without a browser: its environment variable names a file that doesn't exist, so none
/// is ever started. No other test makes a PNG, so changing the variable disturbs none.
/// </summary>
public sealed class BrowserPngTests : IDisposable
{
  /// <summary>Folder of this test, removed afterward.</summary>
  private readonly string _folder = Directory.CreateTempSubdirectory("lil-pictures-").FullName;

  /// <summary>The variable's value before the test, restored afterward.</summary>
  private readonly string? _browserBefore = Environment.GetEnvironmentVariable(BrowserPng.BrowserVariable);

  /// <inheritdoc/>
  public void Dispose()
  {
    Environment.SetEnvironmentVariable(BrowserPng.BrowserVariable, _browserBefore);
    Directory.Delete(_folder, recursive: true);
  }

  [Fact]
  public void TryRender_ChosenBrowserMissing_NamesItAndLeavesNoOldPng()
  {
    // Arrange: A PNG of an earlier run, and a browser path that leads nowhere.
    var browser = Path.Combine(_folder, "no-browser.exe");
    var (svg, png) = (Path.Combine(_folder, "x.svg"), Path.Combine(_folder, "x.png"));
    File.WriteAllText(png, "old");
    Environment.SetEnvironmentVariable(BrowserPng.BrowserVariable, browser);

    // Act: Try to make the PNG.
    var problem = BrowserPng.TryRender(svg, png, 10, 10);

    // Assert: The message says what is wrong, and the old PNG can't pass for the new one.
    Assert.True(problem is not null && problem.Contains(browser) && problem.Contains(BrowserPng.BrowserVariable), $"Problem: {problem ?? "none"}.");
    Assert.False(File.Exists(png), "The old PNG is still there.");
  }
}
