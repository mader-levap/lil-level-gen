using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using Xunit.Sdk;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Tests <see cref="MapRunHelpers"/>.</summary>
public sealed class MapRunHelpersTests
{
  /// <summary>A generator over a fresh world using the test builder, complete after <paramref name="steps"/> steps.</summary>
  private static MapGenerator TestBuilderGenerator(int steps)
  {
    var config = TestConfigs.WithDebug(new CnfDebug { TestBuilderSteps = steps });
    return new MapGenerator(config, MapRunHelpers.NewWorld(), MapBuilderRegistry.RootBuilder(config.Map.DebugOpts),
      name => MapBuilderRegistry.TryGet(name, out var builder) ? builder : null);
  }

  [Fact]
  public void RunToCompletion_CompletingGenerator_ReturnsStepCount()
  {
    // Arrange/Act: A generator complete after 3 steps.
    var steps = MapRunHelpers.RunToCompletion(TestBuilderGenerator(3));

    // Assert: 3 steps run.
    Assert.True(steps == 3, $"Steps: {steps}.");
  }

  [Fact]
  public void RunToCompletion_GeneratorNeverCompletingInTime_FailsInsteadOfLooping()
  {
    // Arrange: A generator needing more steps than allowed.
    var generator = TestBuilderGenerator(10);

    // Act/Assert: The cap fails the assertion.
    var exception = Assert.ThrowsAny<XunitException>(() => MapRunHelpers.RunToCompletion(generator, maxSteps: 5));
    Assert.Contains("after 5 steps", exception.Message);
  }
}
