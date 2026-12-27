using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Framework;

/// <summary>Tests what the steps of a map generator share (<see cref="MapBuildShared"/>) and how they get it.</summary>
public sealed class MapBuildSharedTests
{
  /// <summary>Builds a root area that takes two steps, and notes what each context gave.</summary>
  private sealed class NotingBuilder : AMapBuilder
  {
    /// <summary>Editor, graph and themes of each context, in call order.</summary>
    public List<(object Editor, MapGraph Graph, ThemeSelector Themes)> Seen { get; } = [];

    /// <inheritdoc/>
    public override string Name => "noting";

    /// <inheritdoc/>
    public override void BuildRoot(MapBuildContext context)
    {
      context.Editor.AddArea(new LilAreaSpec { SpaceId = context.Editor.AddSpace(), Builder = Name });
      Note(context);
    }

    /// <inheritdoc/>
    public override void ExpandArea(MapBuildContext context, LilMapArea area)
    {
      if (area.Stage == 0) context.Editor.AdvanceArea(area.Id);
      else context.Editor.FinalizeArea(area.Id);
      Note(context);
    }

    /// <summary>Note what a context gives.</summary>
    private void Note(MapBuildContext context) => Seen.Add((context.Editor, context.Graph, context.Themes));
  }

  [Fact]
  public void MapGenerator_GivesEveryStepTheSameEditorGraphAndThemes()
  {
    // Arrange: A world with a graph, a config with a style, and a builder that takes three steps.
    var builder = new NotingBuilder();
    var graph = GraphFixtures.Chain();
    var config = CnfLevelGeneration.Default with { Style = TestCatalogs.Styled.Style(TestCatalogs.Styled.Old) };

    // Act: Build the map.
    var run = StandaloneRun.Of(builder, graph: graph, catalog: TestCatalogs.Styled.Shared, config: config);

    // Assert: One of each for all steps: the map's editor, the world's graph, and themes with the style's knob value.
    var (editor, index, themes) = builder.Seen[0];
    Assert.True(builder.Seen.Count == 3 && builder.Seen.All(seen => seen == (editor, index, themes)), "The steps got different parts.");
    Assert.Same(graph.Nodes[0], index.Nodes[0]);
    var path = themes.Resolver.Resolve(new ThmPath(DebugKeys.Theme, null, null));
    Assert.Equal(TestCatalogs.Styled.OldThreshold, path!.Defaults.Seams!.Threshold);
    Assert.Equal(3, run.World.Stats.Steps);
  }

  [Fact]
  public void Context_WithoutSharedParts_HasItsOwn_AndNoGraph()
  {
    // Arrange: Two contexts over one map.
    var map = new LilMap();
    MapBuildContext NewContext() => new(map, CnfLevelGeneration.Default, new LilStats(), 1, DebugThemeCatalog.Shared);
    var (first, second) = (NewContext(), NewContext());

    // Act/Assert: Each keeps its own editor and themes; the graph is empty.
    Assert.Same(first.Editor, first.Editor);
    Assert.Same(map, first.Editor.Map);
    Assert.Same(first.Themes, first.Themes);
    Assert.NotSame(first.Editor, second.Editor);
    Assert.NotSame(first.Themes, second.Themes);
    Assert.True(first.Graph.IsEmpty, "There is no graph, but it has nodes.");
  }

  [Fact]
  public void Context_WithTheSharedPartsOfAnotherMap_Throws()
  {
    // Arrange: The shared parts of one map.
    var (config, catalog) = (CnfLevelGeneration.Default, DebugThemeCatalog.Shared);
    var shared = new MapBuildShared(new LilMap(), config, catalog);

    // Act/Assert: They don't serve another one.
    Assert.Throws<ArgumentException>(() => new MapBuildContext(new LilMap(), config, new LilStats(), 1, catalog, null, shared));
  }

  /// <summary>Asks the catalog for a thing with a tag nothing has, then is done.</summary>
  private sealed class AskingBuilder : AMapBuilder
  {
    /// <inheritdoc/>
    public override string Name => "asking";

    /// <inheritdoc/>
    public override void BuildRoot(MapBuildContext context)
    {
      context.Editor.FinalizeArea(context.Editor.AddArea(new LilAreaSpec { SpaceId = context.Editor.AddSpace() }));
      context.Themes.Pick(
        new ThmQuery { Path = new ThmPath(DebugKeys.Theme, null, null), Kind = EnThmAssetKind.Entity, Require = ["t.nothing"] }, context.Random);
    }

    /// <inheritdoc/>
    public override void ExpandArea(MapBuildContext context, LilMapArea area) { }
  }

  [Fact]
  public void MapGenerator_PassesOnWhatTheCatalogLacks()
  {
    // Act: Run a builder that asks for something nobody has.
    var run = StandaloneRun.Of(new AskingBuilder());

    // Assert: The recorder has heard of it.
    Assert.Equal(["Entity t.nothing"], run.Requests.Gaps);
  }
}
