using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realization;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.SeedSweep.Data;
using LostInLimbo.LevelGen.SeedSweep.Runner;
using static LostInLimbo.LevelGen.Tests.Generator.Graph.GraphTestCreate;

namespace LostInLimbo.LevelGen.Tests.SeedSweep.Runner;

/// <summary>
/// Tests <see cref="RunAnalyzer"/> on hand-made graphs and maps: one error class or metric per test.
/// </summary>
/// <remarks>
/// Base graph: <c>N1[Start] -- N2[k20] -- needs k20 -- N3[Exit]</c>. Size 3, Complexity 1.
/// </remarks>
public sealed class RunAnalyzerTests
{
  private const int StartPoi = 10;
  private const int ExitPoi = 11;
  private const int KeyPoi = 20;

  #region Clean graph

  public sealed class CleanGraphTests
  {
    [Fact]
    public void Analyze_CleanGraph_ReportsNoErrors()
    {
      // Arrange: Base graph and matching config values.
      var record = CreateRecord();

      // Act: Analyze.
      RunAnalyzer.Analyze(record, CnfLevelGeneration.Default, World(BaseNodes(), BaseEdges()));

      // Assert: No errors, counts match the graph.
      Assert.Empty(record.Issues);
      Assert.Equal(3, record.Nodes);
      Assert.Equal(1, record.Solutions);
      Assert.Equal(1, record.ConditionedEdges);
      Assert.Equal(0, record.ExtraEdges);
    }

    [Fact]
    public void Analyze_CleanGraph_ExitIsLockedAndObstacleIsUseful()
    {
      // Arrange: Base graph.
      var record = CreateRecord();

      // Act: Analyze.
      RunAnalyzer.Analyze(record, CnfLevelGeneration.Default, World(BaseNodes(), BaseEdges()));

      // Assert: Exit needs the key, the key matters, it lies next to its door but not at start.
      Assert.False(record.ExitOpen, "Exit should not be open.");
      Assert.False(record.ExitOpenNoSecret, "Exit should not be open without secrets.");
      Assert.Equal(0, record.UselessObstacles);
      Assert.Equal(1, record.KeyNextToDoor);
      Assert.Equal(0, record.KeyAtStartDoor);
      Assert.Equal(2.0 / 3.0, record.OpenReachShare, 6);
    }
  }

  #endregion

  #region Errors

  public sealed class ErrorTests
  {
    [Fact]
    public void Analyze_TwoStartPois_ReportsError()
    {
      // Arrange: Second start POI in N3.
      var nodes = BaseNodes();
      nodes[2] = Node(3, Poi(ExitPoi, EnPoiType.Exit), Poi(12, EnPoiType.Start));
      var record = CreateRecord();

      // Act: Analyze.
      RunAnalyzer.Analyze(record, CnfLevelGeneration.Default, World(nodes, BaseEdges()));

      // Assert: Start count reported.
      Assert.Contains("start POIs: 2", record.Issues);
    }

    [Fact]
    public void Analyze_ConditionOnMissingPoi_ReportsError()
    {
      // Arrange: Second lock needs a POI that does not exist.
      var edges = BaseEdges();
      edges.Add(Edge(3, 1, 3, conditions: [Condition(99)]));
      var record = CreateRecord();

      // Act: Analyze.
      RunAnalyzer.Analyze(record, CnfLevelGeneration.Default, World(BaseNodes(), edges));

      // Assert: Missing target reported.
      Assert.Contains("condition requires missing POI", record.Issues);
    }

    [Fact]
    public void Analyze_SolutionInSecretNode_ReportsError()
    {
      // Arrange: Key node marked secret.
      var nodes = BaseNodes();
      nodes[1] = nodes[1] with { Secret = true };
      var record = CreateRecord();

      // Act: Analyze.
      RunAnalyzer.Analyze(record, CnfLevelGeneration.Default, World(nodes, BaseEdges()));

      // Assert: Secret solution reported.
      Assert.Contains("solution in secret node", record.Issues);
    }

    [Fact]
    public void Analyze_OrphanSolution_ReportsError()
    {
      // Arrange: Lock removed, key stays.
      var edges = BaseEdges();
      edges[1] = Edge(2, 2, 3);
      var record = CreateRecord();

      // Act: Analyze.
      RunAnalyzer.Analyze(record, CnfLevelGeneration.Default, World(BaseNodes(), edges));

      // Assert: Orphan counted and reported.
      Assert.Equal(1, record.OrphanSolutions);
      Assert.Contains("1 solution(s) required by no passage", record.Issues);
    }

    [Fact]
    public void Analyze_DegreeOverMaxEdges_ReportsError()
    {
      // Arrange: N2 has two passages but allows one.
      var nodes = BaseNodes();
      nodes[1] = Node(2, 1, Poi(KeyPoi, EnPoiType.Solution));
      var record = CreateRecord();

      // Act: Analyze.
      RunAnalyzer.Analyze(record, CnfLevelGeneration.Default, World(nodes, BaseEdges()));

      // Assert: Degree overflow reported.
      Assert.Contains("node degree 2 > MaxEdges 1", record.Issues);
    }

    [Fact]
    public void Analyze_UnreachableNode_ReportsError()
    {
      // Arrange: N4 only has a one-way passage out of it, so nobody gets in.
      var nodes = BaseNodes();
      nodes.Add(Node(4));
      var edges = BaseEdges();
      edges.Add(Edge(3, 4, 1, EnPassageDirection.OneWay));
      var record = CreateRecord(size: 4);

      // Act: Analyze.
      RunAnalyzer.Analyze(record, CnfLevelGeneration.Default, World(nodes, edges));

      // Assert: Unreachable node reported.
      Assert.Contains("1 node(s) unreachable with all solutions (0 secret)", record.Issues);
    }

    [Fact]
    public void Analyze_OrdinaryNodeCountDiffersFromSize_ReportsError()
    {
      // Arrange: Config says 5 nodes, graph has 3.
      var record = CreateRecord(size: 5);

      // Act: Analyze.
      RunAnalyzer.Analyze(record, CnfLevelGeneration.Default, World(BaseNodes(), BaseEdges()));

      // Assert: Size mismatch reported.
      Assert.Contains("ordinary node count 3 != Size 5", record.Issues);
    }
  }

  #endregion

  #region Metrics

  public sealed class MetricTests
  {
    [Fact]
    public void Analyze_KeyInStartNodeNextToDoor_CountsKeyAtStartDoor()
    {
      // Arrange: Key in N1, lock on N1 -- N2.
      List<LilNode> nodes =
      [
        Node(1, Poi(StartPoi, EnPoiType.Start), Poi(KeyPoi, EnPoiType.Solution)),
        Node(2),
        Node(3, Poi(ExitPoi, EnPoiType.Exit)),
      ];
      List<LilEdge> edges = [Edge(1, 1, 2, conditions: [Condition(KeyPoi)]), Edge(2, 2, 3)];
      var record = CreateRecord();

      // Act: Analyze.
      RunAnalyzer.Analyze(record, CnfLevelGeneration.Default, World(nodes, edges));

      // Assert: Both key metrics count it; it is also a solution in the start node.
      Assert.Equal(1, record.KeyNextToDoor);
      Assert.Equal(1, record.KeyAtStartDoor);
      Assert.Equal(1, record.SolutionsInStart);
    }

    [Fact]
    public void Analyze_OpenBypassAroundLock_CountsUselessObstacleAndOpenExit()
    {
      // Arrange: Open passage N1 -- N3 around the lock.
      var edges = BaseEdges();
      edges.Add(Edge(3, 1, 3));
      var record = CreateRecord();

      // Act: Analyze.
      RunAnalyzer.Analyze(record, CnfLevelGeneration.Default, World(BaseNodes(), edges));

      // Assert: The lock guards nothing; exit is open with and without secrets.
      Assert.Equal(1, record.UselessObstacles);
      Assert.True(record.ExitOpen, "Exit should be open.");
      Assert.True(record.ExitOpenNoSecret, "Exit should be open without secrets.");
      Assert.Equal(1, record.ExtraEdges);
    }

    [Fact]
    public void Analyze_SecretBypassAroundLock_ExitOpenOnlyThroughSecret()
    {
      // Arrange: Secret passage N1 -- N3 around the lock.
      var edges = BaseEdges();
      edges.Add(Edge(3, 1, 3, secret: true));
      var record = CreateRecord();

      // Act: Analyze.
      RunAnalyzer.Analyze(record, CnfLevelGeneration.Default, World(BaseNodes(), edges));

      // Assert: Exit open via the secret only; secret passages are not extra edges.
      Assert.True(record.ExitOpen, "Exit should be open.");
      Assert.False(record.ExitOpenNoSecret, "Exit should need a secret passage.");
      Assert.Equal(0, record.ExtraEdges);
      Assert.Equal(1, record.SecretEdges);
    }

    [Fact]
    public void FillConfig_DefaultConfig_CopiesGraphValues()
    {
      // Arrange: Default config.
      var config = CnfLevelGeneration.Default;
      var record = new RunRecord();

      // Act: Fill.
      RunAnalyzer.FillConfig(record, config);

      // Assert: Values copied.
      Assert.Equal(config.Graph.Size, record.Size);
      Assert.Equal(config.Graph.Complexity, record.Complexity);
      Assert.Equal(config.Graph.GraphBuilder.Builder.ToString(), record.Builder);
      Assert.Equal(config.Graph.ProcOpts.NodeRelSize.Steps, record.RelSizeSteps);
    }
  }

  #endregion

  #region Map

  public sealed class MapTests
  {
    /// <summary>Boundary type index of the wall in <see cref="MapWorld"/>.</summary>
    private const ushort Wall = 1;

    /// <summary>
    /// The base graph plus a map: one space, root area 1 owning (0..1, 0..1, 0) and finalized, a wall on plane X = 0
    /// over Y 0..1, Z 0; realized; in the given phase.
    /// </summary>
    private static (LilWorld World, LevelMapEditor Editor) MapWorld(EnPhase phase = EnPhase.Completed)
    {
      var world = World(BaseNodes(), BaseEdges());
      world.Phase = phase;
      var editor = new LevelMapEditor(world.Map, 1);
      editor.AddSpace();
      var root = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["room"] });
      editor.FillOwners(1, new LilBox(new LilPoint(0, 0, 0), new LilPoint(2, 2, 1)), root);
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.1f });
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 0, 0, 0, 2, 1), new LilFace(Wall, 0, 0, 0));
      editor.FinalizeArea(root);
      RealizerPlaceholder.Realize(editor);
      return (world, editor);
    }

    /// <summary>Map config with validation on.</summary>
    private static readonly CnfLevelGeneration ValidatingConfig = CnfLevelGeneration.Default with
    {
      Map = CnfLevelGeneration.Default.Map with { ValidatorOpts = CnfValidMapOpt.DefEnabled },
    };

    [Fact]
    public void AnalyzeMap_FinishedRealizedMap_NoIssuesAndCountsMetrics()
    {
      // Arrange: The finished map.
      var record = CreateRecord();
      var (world, _) = MapWorld();

      // Act: Analyze the map.
      RunAnalyzer.AnalyzeMap(record, ValidatingConfig, world);

      // Assert: No errors or warnings; one area, no entities, two wall pieces.
      Assert.True(record.Issues.Count == 0 && record.Warnings.Count == 0, $"Issues: {string.Join("; ", record.Issues.Concat(record.Warnings))}.");
      Assert.True((record.MapAreas, record.MapEntities, record.MapPieces) == (1, 0, 2),
        $"Metrics: {record.MapAreas}, {record.MapEntities}, {record.MapPieces}.");
    }

    [Fact]
    public void AnalyzeMap_NoLiveSpace_IsSkipped()
    {
      // Arrange: A graph-only world (stopped after the graph).
      var record = CreateRecord();
      var world = World(BaseNodes(), BaseEdges());
      world.Phase = EnPhase.Map;

      // Act: Analyze the map.
      RunAnalyzer.AnalyzeMap(record, ValidatingConfig, world);

      // Assert: Nothing reported or measured.
      Assert.True(record.Issues.Count == 0 && record.MapAreas == 0, $"Issues: {string.Join("; ", record.Issues)}; areas {record.MapAreas}.");
    }

    [Fact]
    public void AnalyzeMap_StalePieces_IsError()
    {
      // Arrange: The finished map, then a wall changed after realization.
      var record = CreateRecord();
      var (world, editor) = MapWorld();
      editor.SetFace(1, new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.X), default);

      // Act: Analyze the map.
      RunAnalyzer.AnalyzeMap(record, ValidatingConfig, world);

      // Assert: The stale chunk is an error.
      Assert.Contains(record.Issues, issue => issue.StartsWith("map: 1 stale chunks in space 1", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(EnPhase.Completed, true)]
    [InlineData(EnPhase.Finalization, true)]
    [InlineData(EnPhase.Map, false)]
    public void AnalyzeMap_PendingArea_IsErrorOnlyAfterMapPhase(EnPhase phase, bool expectError)
    {
      // Arrange: The map with a planned child area added under a new root, in the given phase.
      var record = CreateRecord();
      var (world, editor) = MapWorld(phase);
      var root = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["other"] });
      editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = root, Tags = ["child"] });

      // Act: Analyze the map.
      RunAnalyzer.AnalyzeMap(record, ValidatingConfig, world);

      // Assert: Reported only once the map phase is over.
      var reported = record.Issues.Any(issue => issue == "map: area 3 still Planned");
      Assert.True(reported == expectError, $"{phase}: issues {string.Join("; ", record.Issues)}.");
    }

    [Fact]
    public void AnalyzeMap_NoPiecesAfterMapPhase_IsError()
    {
      // Arrange: The finished map with its pieces cleared and re-marked realized.
      var record = CreateRecord();
      var (world, editor) = MapWorld();
      editor.ClearPieces();
      editor.MarkRealized();

      // Act: Analyze the map.
      RunAnalyzer.AnalyzeMap(record, ValidatingConfig, world);

      // Assert: No pieces is an error.
      Assert.Contains("map: no pieces", record.Issues);
    }

    [Fact]
    public void AnalyzeMap_ValidatorWarning_IsWarningNotError()
    {
      // Arrange: The finished map plus a reservation whose type claims nothing (a validator warning), realized.
      var record = CreateRecord();
      var (world, editor) = MapWorld();
      var type = editor.AddEntityType(new LilEntityTypeSpec { Key = "reserve.nothing" });
      editor.AddEntity(new LilEntitySpec { Kind = EnEntityKind.Reserve, Type = type, SpaceId = 1, Anchor = new LilPoint(1, 1, 0), Position = new Vector3(1.5f, 1.5f, 0) });
      RealizerPlaceholder.Realize(editor);

      // Act: Analyze the map.
      RunAnalyzer.AnalyzeMap(record, ValidatingConfig, world);

      // Assert: A map validator warning, no error.
      Assert.True(record.Issues.Count == 0, $"Issues: {string.Join("; ", record.Issues)}.");
      Assert.Contains(record.Warnings, warning => warning.StartsWith("map validator: MapEntityReserveClaimsNothing", StringComparison.Ordinal));
    }

    [Fact]
    public void Analyze_RunsMapAnalysisAfterGraph()
    {
      // Arrange: The finished map over the base graph.
      var record = CreateRecord();
      var (world, _) = MapWorld();

      // Act: The whole analysis.
      RunAnalyzer.Analyze(record, ValidatingConfig, world);

      // Assert: Map metrics are filled.
      Assert.True(record.MapAreas == 1 && record.MapPieces == 2, $"Metrics: {record.MapAreas}, {record.MapPieces}.");
    }
  }

  #endregion

  #region Helpers

  /// <summary>Record with config values matching the base graph.</summary>
  private static RunRecord CreateRecord(int size = 3) => new()
  {
    Size = size,
    Complexity = 1,
    GoalAmount = 0,
    OptGoalAmount = 0,
    GroupCount = 1,
  };

  /// <summary>Nodes of the base graph.</summary>
  private static List<LilNode> BaseNodes() =>
  [
    Node(1, Poi(StartPoi, EnPoiType.Start)),
    Node(2, Poi(KeyPoi, EnPoiType.Solution)),
    Node(3, Poi(ExitPoi, EnPoiType.Exit)),
  ];

  /// <summary>Passages of the base graph.</summary>
  private static List<LilEdge> BaseEdges() => [Edge(1, 1, 2), Edge(2, 2, 3, conditions: [Condition(KeyPoi)])];

  /// <summary>World holding the given graph.</summary>
  private static LilWorld World(List<LilNode> nodes, List<LilEdge> edges) =>
    new() { Graph = new LilGraph { Nodes = nodes, Edges = edges } };

  #endregion
}
