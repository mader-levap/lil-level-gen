using LostInLimbo.LevelGen.Data.Config;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Tests <see cref="TestConfigs"/>.</summary>
public sealed class TestConfigsTests
{
  [Fact]
  public void WithDebug_ReplacesOnlyDebugSection()
  {
    // Arrange: A non-default debug section.
    var debug = new CnfDebug { FailAtStart = true, PlaceholderSteps = 3 };

    // Act: Build the config.
    var config = TestConfigs.WithDebug(debug);

    // Assert: The debug section is the given one; every other section stays default.
    Assert.Same(debug, config.Debug);
    Assert.Equal(CnfLevelGeneration.Default with { Debug = debug }, config);
  }
}
