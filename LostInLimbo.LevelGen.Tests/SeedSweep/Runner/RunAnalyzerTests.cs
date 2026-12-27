using System.Numerics;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.SeedSweep.Data;
using LostInLimbo.LevelGen.SeedSweep.Runner;
using LostInLimbo.LevelGen.Tests.Helpers;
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
  /// <summary>POI number of the start.</summary>
  private const int StartPoi = 10;

  /// <summary>POI number of the exit.</summary>
  private const int ExitPoi = 11;

  /// <summary>POI number of the key (solution) the lock before the exit needs.</summary>
  private const int KeyPoi = 20;

  #region Clean graph

  /// <summary>The base graph: no errors, and its metrics.</summary>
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

  /// <summary>Graphs with one defect each, and the error it gives.</summary>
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

  /// <summary>Key, obstacle, exit and secret metrics, and the values copied from the config.</summary>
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

  /// <summary>Map metrics, and map errors and warnings.</summary>
  public sealed class MapTests
  {
    /// <summary>Error of a map without a live space once the map phase is over.</summary>
    private const string NoSpaceError = "map: no live space";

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
      var root = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.room"] });
      editor.FillOwners(1, new LilBox(new LilPoint(0, 0, 0), new LilPoint(2, 2, 1)), root);
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.1f });
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 0, 0, 0, 2, 1), new LilFace(Wall, 0, 0, 0));
      editor.FinalizeArea(root);
      RealizerMaps.Realize(editor);
      return (world, editor);
    }

    /// <summary>Pieces of the map's wall: two panels, each with a strip per side of the wall on its three free rims.</summary>
    private const int WallPieces = 2 + 2 * 3 * 2;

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
      (world.Stats.FixturesLeftOut, world.Stats.GraphFallbacks, world.Stats.PortalFallbacks) = (2, 3, 4);

      // Act: Analyze the map.
      RunAnalyzer.AnalyzeMap(record, ValidatingConfig, world);

      // Assert: No errors or warnings; one area, no entities, the wall's pieces, and what the builders counted.
      Assert.Equal((2L, 3L, 4L), (record.FixturesLeftOut, record.GraphFallbacks, record.PortalFallbacks));
      Assert.True(record.Issues.Count == 0 && record.Warnings.Count == 0, $"Issues: {string.Join("; ", record.Issues.Concat(record.Warnings))}.");
      Assert.True((record.MapAreas, record.MapEntities, record.MapPieces) == (1, 0, WallPieces),
        $"Metrics: {record.MapAreas}, {record.MapEntities}, {record.MapPieces}.");
    }

    [Fact]
    public void AnalyzeMap_FinishedMap_MeasuresSpaces()
    {
      // Arrange: The finished map: one space, a 2 × 2 × 1 owned box in one chunk.
      var record = CreateRecord();
      var (world, _) = MapWorld();

      // Act: Analyze the map.
      RunAnalyzer.AnalyzeMap(record, ValidatingConfig, world);

      // Assert: One space of size 2 × 2 × 1, one chunk, four owned cells.
      Assert.True((record.MapSizeX, record.MapSizeY, record.MapSizeZ) == (2, 2, 1),
        $"Size: {record.MapSizeX} × {record.MapSizeY} × {record.MapSizeZ}.");
      Assert.True((record.MapSpaces, record.MapChunks, record.MapCellsOwned) == (1, 1, 4),
        $"Spaces {record.MapSpaces}, chunks {record.MapChunks}, cells {record.MapCellsOwned}.");
    }

    [Fact]
    public void MeasureSpaces_SolidCellInNextChunkAndRemovedSpace_CountsChunkButNotCellOrSpace()
    {
      // Arrange: The finished map plus an unowned solid cell at X = 20 (the next chunk along X), and a second
      // space, added and removed (the editor removes only empty spaces).
      var record = CreateRecord();
      var (world, editor) = MapWorld();
      editor.FillCells(1, LilBox.FromCell(new LilPoint(20, 0, 0)), LilCell.Solid());
      var removed = editor.AddSpace();
      editor.RemoveSpace(removed);

      // Act: Measure the spaces.
      RunAnalyzer.MeasureSpaces(record, world.Map);

      // Assert: One live space, now 21 cells long; the solid cell adds a chunk but no owned cell.
      Assert.True((record.MapSizeX, record.MapSizeY, record.MapSizeZ) == (21, 2, 1),
        $"Size: {record.MapSizeX} × {record.MapSizeY} × {record.MapSizeZ}.");
      Assert.True((record.MapSpaces, record.MapChunks, record.MapCellsOwned) == (1, 2, 4),
        $"Spaces {record.MapSpaces}, chunks {record.MapChunks}, cells {record.MapCellsOwned}.");
    }

    [Theory]
    [InlineData(null, "none")]
    [InlineData("placeholder", "Placeholder")]
    public void AnalyzeMap_RootAreaBuilder_IsMapBuilder(string? builder, string expected)
    {
      // Arrange: A map whose only (root) area names the given builder, or none.
      var record = CreateRecord();
      var world = World(BaseNodes(), BaseEdges());
      var editor = new LevelMapEditor(world.Map, 1);
      editor.AddSpace();
      editor.AddArea(new LilAreaSpec { SpaceId = 1, Builder = builder, Tags = ["s.room"] });

      // Act: Analyze the map.
      RunAnalyzer.AnalyzeMap(record, CnfLevelGeneration.Default, world);

      // Assert: The root's builder, first letter upper case; "none" without one.
      Assert.True(record.MapBuilder == expected, $"Map builder: '{record.MapBuilder}'.");
    }

    [Theory]
    [InlineData(EnPhase.Map, false)] // Stopped after the graph: no map yet.
    [InlineData(EnPhase.Finalization, true)]
    [InlineData(EnPhase.Completed, true)]
    public void AnalyzeMap_NoLiveSpace_IsErrorOnlyAfterMapPhase(EnPhase phase, bool expectError)
    {
      // Arrange: A world with a graph and an empty map, in the given phase.
      var record = CreateRecord();
      var world = World(BaseNodes(), BaseEdges());
      world.Phase = phase;

      // Act: Analyze the map.
      RunAnalyzer.AnalyzeMap(record, ValidatingConfig, world);

      // Assert: One error once the map phase is over, else none; nothing is measured.
      Assert.Equal(expectError ? [NoSpaceError] : [], record.Issues);
      Assert.True((record.MapSpaces, record.MapAreas, record.MapBuilder) == (0, 0, ""),
        $"Measured: spaces {record.MapSpaces}, areas {record.MapAreas}, builder '{record.MapBuilder}'.");
    }

    [Fact]
    public void AnalyzeMap_OnlySpaceRemoved_IsError()
    {
      // Arrange: A completed map whose only space was removed again.
      var record = CreateRecord();
      var world = World(BaseNodes(), BaseEdges());
      world.Phase = EnPhase.Completed;
      var editor = new LevelMapEditor(world.Map, 1);
      editor.RemoveSpace(editor.AddSpace());

      // Act: Analyze the map.
      RunAnalyzer.AnalyzeMap(record, ValidatingConfig, world);

      // Assert: A removed space doesn't count.
      Assert.Equal([NoSpaceError], record.Issues);
    }

    [Fact]
    public void Analyze_FinishedRunOfBuilderThatBuildsNothing_ReportsError()
    {
      // Arrange: A real run with the library's test builder, which finishes with an empty map.
      var config = LevelGenConfig.Execute(new RunSpec(0, 5, false, "sweep-0").ToProps(), DebugThemeCatalog.Shared);
      config = config with { Map = config.Map with { Start = new CnfMapStart { Builder = "test" } } };
      var outcome = SweepRunner.Generate(config, TimeSpan.FromSeconds(SweepOptions.DefaultTimeoutSeconds));
      Assert.True(outcome is { Status.Result: EnGenResult.Finished, World: not null }, $"The run ended {outcome.Status.Result}.");
      var record = new RunRecord();
      RunAnalyzer.FillConfig(record, config);

      // Act: Analyze the whole world.
      RunAnalyzer.Analyze(record, config, outcome.World);

      // Assert: The empty map is the only error.
      Assert.Equal([NoSpaceError], record.Issues);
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
      var root = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.other"] });
      editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = root, Tags = ["s.child"] });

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
      editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Reserve, Type = type, SpaceId = 1, Anchor = new LilPoint(1, 1, 0), Position = new Vector3(1.5f, 1.5f, 0),
      });
      RealizerMaps.Realize(editor);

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
      Assert.True(record.MapAreas == 1 && record.MapPieces == WallPieces, $"Metrics: {record.MapAreas}, {record.MapPieces}.");
    }
  }

  #endregion

  #region Cells and surfaces

  /// <summary>
  /// Cell and surface metrics on a hand-built room: space 1, area owning the 3 × 3 × 2 box (0..2, 0..2, 0..1), slab
  /// floor (plane Z 0) and ceiling (plane Z 2), walls on planes X 0, X 3, Y 0 and Y 3.
  /// </summary>
  /// <remarks>
  /// Base counts. In use: the 18 room cells, plus the shell of void cells touching a face from outside: 9 below the
  /// floor, 9 above the ceiling and 6 behind each of the four walls, 60 in all. Surface: the 9 floor cells and the 9
  /// cells on the roof (the ceiling slab is their floor), 18; all walkable.
  /// </remarks>
  public sealed class CellAndSurfaceTests
  {
    /// <summary>Cells in use in the unchanged room.</summary>
    private const int BaseInUse = 60;

    /// <summary>Surface cells of the unchanged room, all walkable.</summary>
    private const int BaseSurface = 18;

    /// <summary>The room; returns the world and its editor.</summary>
    private static (LilWorld World, LevelMapEditor Editor) Room()
    {
      var world = World(BaseNodes(), BaseEdges());
      var editor = new LevelMapEditor(world.Map, 1);
      editor.AddSpace();
      var root = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.room"] });
      editor.FillOwners(1, new LilBox(new LilPoint(0, 0, 0), new LilPoint(3, 3, 2)), root);
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.1f,
      });
      var slab = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "slab", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.1f,
      });
      foreach (var plane in new[] { 0, 2 }) editor.FillFaces(1, new LilFaceRect(EnDimension.Z, plane, 0, 0, 3, 3), new LilFace(slab, 0, 0, 0));
      foreach (var axis in new[] { EnDimension.X, EnDimension.Y })
        foreach (var plane in new[] { 0, 3 }) editor.FillFaces(1, new LilFaceRect(axis, plane, 0, 0, 3, 2), new LilFace(wall, 0, 0, 0));
      return (world, editor);
    }

    /// <summary>Measures the spaces of a world into a new record.</summary>
    private static RunRecord Measure(LilWorld world)
    {
      var record = CreateRecord();
      RunAnalyzer.MeasureSpaces(record, world.Map);
      return record;
    }

    /// <summary>The four counts as text, for messages.</summary>
    private static string Counts(RunRecord record) =>
      $"owned {record.MapCellsOwned}, in use {record.MapCellsInUse}, surface {record.MapSurface}, walkable {record.MapSurfaceWalkable}";

    [Fact]
    public void MeasureSpaces_Room_CountsInteriorShellFloorAndRoof()
    {
      // Arrange: The room.
      var (world, _) = Room();

      // Act: Measure.
      var record = Measure(world);

      // Assert: See the class remarks.
      Assert.True((record.MapCellsOwned, record.MapCellsInUse, record.MapSurface, record.MapSurfaceWalkable) == (18, BaseInUse, BaseSurface, BaseSurface),
        Counts(record));
    }

    [Fact]
    public void MeasureSpaces_SolidGround_CellsAboveAreSurfaceSolidCountsNowhere()
    {
      // Arrange: Only a 3 × 3 × 1 solid layer, no faces.
      var world = World(BaseNodes(), BaseEdges());
      var editor = new LevelMapEditor(world.Map, 1);
      editor.AddSpace();
      editor.FillCells(1, new LilBox(new LilPoint(0, 0, 0), new LilPoint(3, 3, 1)), LilCell.Solid());

      // Act: Measure.
      var record = Measure(world);

      // Assert: The 9 cells on the layer are walkable surface; nothing is in use (solid cells never are).
      Assert.True((record.MapCellsInUse, record.MapSurface, record.MapSurfaceWalkable) == (0, 9, 9), Counts(record));
    }

    [Fact]
    public void MeasureSpaces_SlabAtHeightOne_LowersHeadroomButAddsSurface()
    {
      // Arrange: The room with a slab on plane Z 1 over cell (0, 0).
      var (world, editor) = Room();
      editor.SetFace(1, new LilFaceRef(new LilPoint(0, 0, 1), EnDimension.Z), new LilFace(2, 0, 0, 0));

      // Act: Measure.
      var record = Measure(world);

      // Assert: (0, 0, 0) is no longer walkable; (0, 0, 1) is surface but hits the ceiling, so not walkable either.
      Assert.True((record.MapCellsInUse, record.MapSurface, record.MapSurfaceWalkable) == (BaseInUse, BaseSurface + 1, BaseSurface - 1), Counts(record));
    }

    [Fact]
    public void MeasureSpaces_SolidCellAtHeightOne_LowersHeadroom()
    {
      // Arrange: The room with a solid cell at (0, 0, 1).
      var (world, editor) = Room();
      editor.SetCell(1, new LilPoint(0, 0, 1), LilCell.Solid());

      // Act: Measure.
      var record = Measure(world);

      // Assert: (0, 0, 0) stays surface but is not walkable; the solid cell leaves the in-use count.
      Assert.True((record.MapCellsInUse, record.MapSurface, record.MapSurfaceWalkable) == (BaseInUse - 1, BaseSurface, BaseSurface - 1), Counts(record));
    }

    [Fact]
    public void MeasureSpaces_HatchInFloor_CellIsNoSurface()
    {
      // Arrange: The room with a hatch (passes movement) cut into the floor under (1, 1, 0).
      var (world, editor) = Room();
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.Z, 0, 1, 1, 1, 1), Kind = EnOpeningKind.Hatch });

      // Act: Measure.
      var record = Measure(world);

      // Assert: One surface cell fewer; the slab face itself still makes its cells in use.
      Assert.True((record.MapCellsInUse, record.MapSurface, record.MapSurfaceWalkable) == (BaseInUse, BaseSurface - 1, BaseSurface - 1), Counts(record));
    }

    [Fact]
    public void MeasureSpaces_Entities_OnlyBodyPropsBlockAndReservationsAreNotInUse()
    {
      // Arrange: The room with a Body prop on (0, 0, 0) and one at (1, 0, 1); a carpet (surface occupancy) on
      // (2, 2, 0), a spawn on (2, 0, 0) and a reservation on (0, 2, 0); outside the shell, a spawn at (-1, -1, 0)
      // (touching no face) and a reservation at (6, 6, 0), both cells owned by a second root area (entities need owners).
      var (world, editor) = Room();
      var other = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.other"] });
      editor.FillOwners(1, LilBox.FromCell(new LilPoint(-1, -1, 0)), other);
      editor.FillOwners(1, LilBox.FromCell(new LilPoint(6, 6, 0)), other);
      var body = TestMaps.EntityType(editor, "prop.crate");
      var carpet = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "prop.carpet", BoxMin = new Vector3(-0.4f, -0.4f, 0), BoxMax = new Vector3(0.4f, 0.4f, 0.02f), Occupancy = EnOccupancy.Surface,
      });
      var reserve = TestMaps.EntityType(editor, "reserve.clear");
      void Add(EnEntityKind kind, ushort type, int x, int y, int z, EnMount mount = EnMount.None) =>
        editor.AddEntity(new LilEntitySpec
        {
          Kind = kind, Type = type, SpaceId = 1, Anchor = new LilPoint(x, y, z), Position = new Vector3(x + 0.5f, y + 0.5f, z), Mount = mount,
        });
      Add(EnEntityKind.Prop, body, 0, 0, 0);
      Add(EnEntityKind.Prop, body, 1, 0, 1);
      Add(EnEntityKind.Prop, carpet, 2, 2, 0, EnMount.Floor);
      Add(EnEntityKind.Spawn, body, 2, 0, 0);
      Add(EnEntityKind.Reserve, reserve, 0, 2, 0);
      Add(EnEntityKind.Spawn, body, -1, -1, 0);
      Add(EnEntityKind.Reserve, reserve, 6, 6, 0);

      // Act: Measure.
      var record = Measure(world);

      // Assert: The two Body props take (0, 0, 0) and (1, 0, 0) off walkable; the outer spawn adds one cell in use, the
      // outer reservation none.
      Assert.True((record.MapCellsInUse, record.MapSurface, record.MapSurfaceWalkable) == (BaseInUse + 1, BaseSurface, BaseSurface - 2), Counts(record));
    }

    [Fact]
    public void MeasureSpaces_Features_AreInUseAndPassable()
    {
      // Arrange: The room with a 2-cell ladder on (2, 2) and a 1-cell ladder in the void at (-1, -1, -1), touching no face.
      var (world, editor) = Room();
      editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(2, 2, 0), new LilPoint(1, 1, 2)) });
      editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(-1, -1, -1), new LilPoint(1, 1, 1)) });

      // Act: Measure.
      var record = Measure(world);

      // Assert: The void ladder adds one cell in use; the room ladder keeps its floor cell walkable.
      Assert.True((record.MapCellsInUse, record.MapSurface, record.MapSurfaceWalkable) == (BaseInUse + 1, BaseSurface, BaseSurface), Counts(record));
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
