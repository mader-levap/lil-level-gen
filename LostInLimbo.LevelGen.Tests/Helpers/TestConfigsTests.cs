using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Tests <see cref="TestConfigs"/>.</summary>
public sealed class TestConfigsTests
{
  [Fact]
  public void WithDebug_ReplacesDebugSectionAndForcesTestBuilder()
  {
    // Arrange: A non-default debug section.
    var debug = new CnfDebug { FailAtStart = true, TestBuilderSteps = 3 };

    // Act: Build the config.
    var config = TestConfigs.WithDebug(debug);

    // Assert: The debug section is the given one, the test builder is forced; every other section stays default.
    Assert.Same(debug, config.Debug);
    Assert.Equal("test", config.Map.DebugOpts.ForcedBuilder);
    Assert.True(CnfMap.Default with { DebugOpts = config.Map.DebugOpts } == config.Map, "Map section differs beyond the forced builder.");
    Assert.True(CnfLevelGeneration.Default with { Debug = debug, Map = config.Map } == config, "Config differs beyond debug and map sections.");
  }
}
