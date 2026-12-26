using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Internal.Generator;
using LostInLimbo.LevelGen.Internal.Prop;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Graph;

/// <summary>Tests the pipeline helpers of <see cref="GraphTestSupport"/>.</summary>
public sealed class GraphTestSupportTests
{
  /// <summary>Property dataset shared by the tests.</summary>
  private static PropMain Props() => new() { TextSeed = "mordor", Difficulty = 8, ManyThemes = true };

  [Fact]
  public void Resolve_WithSeed_MatchesConfigGenerator()
  {
    // Act: Resolve through the helper and directly.
    var resolved = GraphTestSupport.Resolve(Props(), seed: 7);
    var expected = new ConfigGenerator(Props(), DebugThemeCatalog.Shared, 7).Execute();

    // Assert: Same config.
    DeepAssert.Equal(expected, resolved);
  }

  [Fact]
  public void Resolve_WithoutSeed_MatchesLevelGenConfig()
  {
    // Act: Resolve through the helper and through the public API.
    var resolved = GraphTestSupport.Resolve(Props());
    var expected = LevelGenConfig.Execute(Props(), DebugThemeCatalog.Shared);

    // Assert: Same config.
    DeepAssert.Equal(expected, resolved);
  }

  [Fact]
  public void Generate_FillsGraphDeterministically()
  {
    // Arrange: One config, two empty worlds.
    var config = GraphTestSupport.Resolve(Props(), seed: 7);
    var first = new LilWorld();
    var second = new LilWorld();

    // Act: Generate into both.
    var result = GraphTestSupport.Generate(config, first);
    GraphTestSupport.Generate(config, second);

    // Assert: The run succeeded, filled the graph, and repeats exactly.
    Assert.Equal(EnGenerationOutcome.Success, result.Outcome);
    IssueAssert.Success(result.Result);
    Assert.NotEmpty(first.Graph.Nodes);
    DeepAssert.Equal(first.Graph, second.Graph);
  }
}
