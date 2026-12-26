using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Internal.Generator;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Support.DebugCatalog;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Runs map generators in tests without risking an endless loop.</summary>
internal static class MapRunHelpers
{
  /// <summary>Most steps <see cref="RunToCompletion"/> runs by default; far above what the test builders need.</summary>
  public const int DefaultMaxSteps = 100;

  /// <summary>An empty world a map can be generated in: one with the debug theme catalog.</summary>
  /// <returns>The world.</returns>
  public static LilWorld NewWorld() => new() { Meta = new LilWorldMeta { Catalog = DebugThemeCatalog.Shared } };

  /// <summary>
  /// Runs steps until the generator reports completion. Every step must succeed; a generator still incomplete after
  /// <paramref name="maxSteps"/> steps fails the test instead of looping forever.
  /// </summary>
  /// <param name="generator">The map generator.</param>
  /// <param name="maxSteps">Most steps to run.</param>
  /// <returns>Number of steps run.</returns>
  public static int RunToCompletion(MapGenerator generator, int maxSteps = DefaultMaxSteps)
  {
    var steps = 0;
    while (!generator.IsComplete())
    {
      Assert.True(steps < maxSteps, $"The map is not complete after {maxSteps} steps.");
      var result = generator.ExecuteStep();
      Assert.True(result.Outcome == EnGenerationOutcome.Success, $"Step {steps + 1}: {result.Outcome}.");
      steps++;
    }
    return steps;
  }
}
