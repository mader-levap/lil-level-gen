using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Internal.Generator;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Support.DebugCatalog;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Builds a whole map with one builder as the root and nothing else of the library's pipeline.</summary>
/// <param name="World">The finished world; not realized.</param>
/// <param name="Requests">The catalog queries that found nothing.</param>
/// <param name="Progress">Estimated progress before the first step and after each.</param>
internal sealed record StandaloneRun(LilWorld World, CatalogRequestRecorder Requests, IReadOnlyList<float> Progress)
{
  /// <summary>
  /// Run a builder until the map is complete. Every step must succeed and leave only areas that known builders can go on with.
  /// </summary>
  /// <param name="root">Builder of the root.</param>
  /// <param name="others">Builders it may hand areas to; it finds itself and these, but none of the registry.</param>
  /// <param name="graph">The graph; none: an empty one.</param>
  /// <param name="catalog">The theme catalog; none: the debug catalog.</param>
  /// <param name="config">The config; none: the default one.</param>
  /// <param name="maxSteps">Most steps to run; a map that takes more fails the test.</param>
  /// <returns>The run.</returns>
  public static StandaloneRun Of(
    AMapBuilder root, IReadOnlyList<AMapBuilder>? others = null, LilGraph? graph = null, ThmCatalog? catalog = null, CnfLevelGeneration? config = null,
    int maxSteps = MapRunHelpers.DefaultMaxSteps)
  {
    var world = new LilWorld { Meta = new LilWorldMeta { Catalog = catalog ?? DebugThemeCatalog.Shared }, Graph = graph ?? new LilGraph() };
    var requests = new CatalogRequestRecorder();
    var generator = new MapGenerator(config ?? CnfLevelGeneration.Default, world, root, Find, requests.Record);
    var progress = new List<float> { generator.EstimateProgress() };
    while (!generator.IsComplete())
    {
      Assert.True(progress.Count <= maxSteps, $"The map is not complete after {maxSteps} steps.");
      var result = generator.ExecuteStep();
      Assert.True(result.Outcome == EnGenerationOutcome.Success, $"Step {progress.Count}: {result.Outcome}. {result.Result.Summary()}");
      BuilderInvariants.AssertStep(world.Map, Find);
      progress.Add(generator.EstimateProgress());
    }
    return new StandaloneRun(world, requests, progress);

    AMapBuilder? Find(string name) => (others ?? []).Prepend(root).FirstOrDefault(builder => builder.Name == name);
  }
}
