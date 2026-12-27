using LostInLimbo.LevelGen.Api.Graph;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.SeedSweep.Data;

namespace LostInLimbo.LevelGen.SeedSweep.Runner;

/// <summary>
/// Checks one generated world against its config and fills the metrics of a <see cref="RunRecord"/>.
/// </summary>
/// <remarks>
/// Errors are hard rule violations (broken structure, impossible POIs, unreachable nodes, validator
/// failure, an unfinished or stale map). Metrics are neutral numbers; the report decides which values look suspicious.
/// </remarks>
internal static class RunAnalyzer
{
  /// <summary>Copies the resolved config values the report compares against.</summary>
  /// <param name="record">Record to fill.</param>
  /// <param name="config">Resolved config of the run.</param>
  public static void FillConfig(RunRecord record, CnfLevelGeneration config)
  {
    if (record is null) throw new ArgumentNullException(nameof(record));
    if (config is null) throw new ArgumentNullException(nameof(config));

    var graph = config.Graph;
    record.Size = graph.Size;
    record.Connectivity = graph.Connectivity;
    record.Complexity = graph.Complexity;
    record.Builder = graph.GraphBuilder.Builder.ToString();
    record.SecretAmount = graph.ProcOpts.RelSecrets.Amount;
    record.GoalAmount = graph.ProcOpts.NodeObjectives.GoalAmount;
    record.OptGoalAmount = graph.ProcOpts.NodeObjectives.OptGoalAmount;
    record.GroupCount = graph.ProcOpts.NodeStyle.GroupCount;
    record.RelSizeSteps = graph.ProcOpts.NodeRelSize.Steps;
  }

  /// <summary>
  /// Analyzes the graph of <paramref name="world"/>, then its map (see <see cref="AnalyzeMap"/>). Expects
  /// <see cref="FillConfig"/> to have run.
  /// </summary>
  /// <param name="record">Record to fill with metrics, errors and warnings.</param>
  /// <param name="config">Resolved config of the run (validator options).</param>
  /// <param name="world">Generated world.</param>
  public static void Analyze(RunRecord record, CnfLevelGeneration config, LilWorld world)
  {
    if (record is null) throw new ArgumentNullException(nameof(record));
    if (config is null) throw new ArgumentNullException(nameof(config));
    if (world is null) throw new ArgumentNullException(nameof(world));

    var graph = world.Graph;
    var pois = new PoiSet(graph);
    CheckStructure(record, graph);
    CheckPois(record, graph, pois);
    CheckConditions(record, graph, pois);
    MeasureKeys(record, graph, pois);

    var validation = LevelGraphValidation.Validate(world, config.Graph.ValidatorOpts);
    foreach (var issue in validation.Issues)
    {
      var message = $"validator: {issue.Code}: {issue.Message}";
      if (issue.IsError) record.Error(message);
      else record.Warn(message);
    }

    MeasureReach(record, graph, pois);
    MeasureStyles(record, graph);
    AnalyzeMap(record, config, world);
  }

  #region Map

  /// <summary>
  /// Checks and measures the map of <paramref name="world"/>. Errors: map validator errors; pieces stale after the
  /// realization every stop runs; once the map phase is over, a pending (planned or building) area or no piece at all.
  /// Map validator warnings are warnings.
  /// </summary>
  /// <remarks>
  /// A map without a live space is not measured or checked further. It is an error once the map phase is over; before
  /// that the run just stopped too early to have a map.
  /// </remarks>
  /// <param name="record">Record to fill with metrics, errors and warnings.</param>
  /// <param name="config">Resolved config of the run (validator options).</param>
  /// <param name="world">Generated world.</param>
  internal static void AnalyzeMap(RunRecord record, CnfLevelGeneration config, LilWorld world)
  {
    var map = world.Map;
    var mapPhaseOver = world.Phase is EnPhase.Finalization or EnPhase.Completed;
    if (!map.Spaces.Any(space => !space.Removed))
    {
      if (mapPhaseOver) record.Error("map: no live space");
      return;
    }

    var validation = LevelMapValidation.Validate(world, config.Map.ValidatorOpts);
    foreach (var issue in validation.Issues)
    {
      var message = $"map validator: {issue.Code}: {issue.Message}";
      if (issue.IsError) record.Error(message);
      else record.Warn(message);
    }

    record.MapBuilder = RootBuilderName(map);
    MeasureSpaces(record, map);
    record.MapAreas = map.Areas.Count(area => !area.Removed);
    record.MapEntities = map.Entities.Count(entity => !entity.Removed);
    record.MapPieces = map.Pieces.Count;
    (record.FixturesLeftOut, record.GraphFallbacks, record.PortalFallbacks) =
      (world.Stats.FixturesLeftOut, world.Stats.GraphFallbacks, world.Stats.PortalFallbacks);

    foreach (var space in map.Spaces.Where(space => !space.Removed))
    {
      var stale = space.ChunksChangedSince(map.RealizedRevision);
      if (stale.Count > 0) record.Error($"map: {stale.Count} stale chunks in space {space.Id}");
    }

    if (!mapPhaseOver) return;
    foreach (var area in map.Areas.Where(area => !area.Removed && area.State is EnAreaState.Planned or EnAreaState.Building))
      record.Error($"map: area {area.Id} still {area.State}");
    if (map.Pieces.Count == 0) record.Error("map: no pieces");
  }

  /// <summary>
  /// Name of the builder of the first live root area (no parent), first letter upper case like the graph builders;
  /// <c>none</c> when there is no such area or it names no builder.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <returns>Display name of the root map builder.</returns>
  internal static string RootBuilderName(LilMap map)
  {
    var root = map.Areas.FirstOrDefault(area => !area.Removed && area.ParentId == 0);
    var name = root is null || root.Builder <= 0 || root.Builder >= map.Strings.Count ? "" : map.Strings[root.Builder];
    return name.Length == 0 ? "none" : char.ToUpperInvariant(name[0]) + name.Substring(1);
  }

  /// <summary>
  /// Fills the space metrics: live spaces, the largest bounds size per axis, chunks holding a non-empty or owned cell,
  /// owned cells (read inside each space's bounds, which hold every such cell), and the in-use and surface counts
  /// (see <see cref="MeasureCells"/>).
  /// </summary>
  /// <param name="record">Record to fill.</param>
  /// <param name="map">The map.</param>
  internal static void MeasureSpaces(RunRecord record, LilMap map)
  {
    foreach (var space in map.Spaces.Where(space => !space.Removed))
    {
      record.MapSpaces++;
      if (space.Bounds is not { } bounds) continue;

      record.MapSizeX = Math.Max(record.MapSizeX, bounds.Size.X);
      record.MapSizeY = Math.Max(record.MapSizeY, bounds.Size.Y);
      record.MapSizeZ = Math.Max(record.MapSizeZ, bounds.Size.Z);
      var chunks = new HashSet<LilPoint>();
      space.ForEachOwner(bounds, (cell, owner) =>
      {
        if (owner == 0) return;
        record.MapCellsOwned++;
        chunks.Add(LilSpace.ChunkKeyOf(cell));
      });
      space.ForEachCell(bounds, (cell, value) =>
      {
        if (value != default) chunks.Add(LilSpace.ChunkKeyOf(cell));
      });
      record.MapChunks += chunks.Count;
      MeasureCells(record, map, space, bounds);
    }
  }

  /// <summary>
  /// Fills <see cref="RunRecord.MapCellsInUse"/>, <see cref="RunRecord.MapSurface"/> and
  /// <see cref="RunRecord.MapSurfaceWalkable"/> for one space. Reads the bounds grown by 1 on every side, so the
  /// cells just outside walls and the faces on the outer planes are seen. Entities lie in owned cells, so inside the bounds.
  /// </summary>
  /// <param name="record">Record to add to.</param>
  /// <param name="map">The map.</param>
  /// <param name="space">A live space.</param>
  /// <param name="bounds">Its bounds.</param>
  private static void MeasureCells(RunRecord record, LilMap map, LilSpace space, LilBox bounds)
  {
    var (entityCells, bodyPropCells) = EntityCells(map, space.Id);
    var grown = new LilBox(new LilPoint(bounds.Min.X - 1, bounds.Min.Y - 1, bounds.Min.Z - 1),
      new LilPoint(bounds.Size.X + 2, bounds.Size.Y + 2, bounds.Size.Z + 2));
    foreach (var cell in grown.Cells())
    {
      if (IsSolid(space, cell)) continue;
      if (IsInUse(space, cell, entityCells)) record.MapCellsInUse++;
      if (!HasBlockingFloor(map, space, cell)) continue;
      record.MapSurface++;
      if (IsWalkable(map, space, cell, bodyPropCells)) record.MapSurfaceWalkable++;
    }
  }

  /// <summary>
  /// Footprint cells of the live entities of a space: of every kind but reservations, and of props whose type claims
  /// Body volume. Entities whose type is missing are skipped (the map validator reports them).
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="spaceId">Id of the space.</param>
  /// <returns>Cells of the entities and cells of the Body props.</returns>
  private static (HashSet<LilPoint> Entities, HashSet<LilPoint> BodyProps) EntityCells(LilMap map, int spaceId)
  {
    var entities = new HashSet<LilPoint>();
    var bodyProps = new HashSet<LilPoint>();
    foreach (var entity in map.Entities.Where(entity => !entity.Removed && entity.SpaceId == spaceId && entity.Kind != EnEntityKind.Reserve))
    {
      if (entity.Type == 0 || entity.Type >= map.EntityTypes.Count) continue;
      var type = map.EntityTypes[entity.Type];
      var cells = EntityFootprint.Cells(entity, type).Cells().ToList();
      entities.UnionWith(cells);
      if (entity.Kind == EnEntityKind.Prop && type.Occupancy == EnOccupancy.Body) bodyProps.UnionWith(cells);
    }

    return (entities, bodyProps);
  }

  /// <summary>Whether a cell is solid.</summary>
  private static bool IsSolid(LilSpace space, LilPoint cell) => space.GetCell(cell).Fill == EnCellFill.Solid;

  /// <summary>Whether a non-solid cell is in use: a face that is not open on any side, a feature, or an entity.</summary>
  private static bool IsInUse(LilSpace space, LilPoint cell, HashSet<LilPoint> entityCells)
  {
    if (space.GetCell(cell).Fill == EnCellFill.Feature || entityCells.Contains(cell)) return true;
    foreach (var axis in Axes)
    {
      if (!space.GetFace(new LilFaceRef(cell, axis)).IsEmpty) return true;
      if (!space.GetFace(new LilFaceRef(Step(cell, axis), axis)).IsEmpty) return true;
    }

    return false;
  }

  /// <summary>Whether a cell has a floor: its −Z face blocks movement, or the cell below is solid.</summary>
  private static bool HasBlockingFloor(LilMap map, LilSpace space, LilPoint cell) =>
    LevelMapQueries.BlocksMovement(map, space.Id, new LilFaceRef(cell, EnDimension.Z))
    || IsSolid(space, new LilPoint(cell.X, cell.Y, cell.Z - 1));

  /// <summary>
  /// Whether a player 2 cells high fits on a surface cell: the cell above is not solid, the face between them does
  /// not block movement, and no Body prop lies in either cell.
  /// </summary>
  private static bool IsWalkable(LilMap map, LilSpace space, LilPoint cell, HashSet<LilPoint> bodyPropCells)
  {
    var above = new LilPoint(cell.X, cell.Y, cell.Z + 1);
    return !IsSolid(space, above)
      && !LevelMapQueries.BlocksMovement(map, space.Id, new LilFaceRef(above, EnDimension.Z))
      && !bodyPropCells.Contains(cell) && !bodyPropCells.Contains(above);
  }

  /// <summary>The three axes.</summary>
  private static readonly EnDimension[] Axes = [EnDimension.X, EnDimension.Y, EnDimension.Z];

  /// <summary>The neighbor one cell further along an axis.</summary>
  private static LilPoint Step(LilPoint cell, EnDimension axis) => axis switch
  {
    EnDimension.X => new LilPoint(cell.X + 1, cell.Y, cell.Z),
    EnDimension.Y => new LilPoint(cell.X, cell.Y + 1, cell.Z),
    _ => new LilPoint(cell.X, cell.Y, cell.Z + 1),
  };

  #endregion

  #region Structure

  /// <summary>Node and passage counts, ids, degrees and RelSize.</summary>
  private static void CheckStructure(RunRecord record, LilGraph graph)
  {
    var nodes = graph.Nodes;
    var edges = graph.Edges;
    var degree = new Dictionary<Guid, int>();
    foreach (var node in nodes)
      if (!degree.TryAdd(node.Id, 0)) record.Error("duplicate node id");

    record.Nodes = nodes.Count;
    record.SecretNodes = nodes.Count(n => n.Secret);
    record.Edges = edges.Count;
    record.SecretEdges = edges.Count(e => e.Secret);
    record.OneWayEdges = edges.Count(e => e.Direction == EnPassageDirection.OneWay);
    record.ExtraEdges = (edges.Count - record.SecretEdges) - (record.Size - 1);

    var ordinary = nodes.Count - record.SecretNodes;
    if (ordinary != record.Size) record.Error($"ordinary node count {ordinary} != Size {record.Size}");
    if (edges.Select(e => e.Id).Distinct().Count() != edges.Count) record.Error("duplicate edge id");

    foreach (var edge in edges)
    {
      if (!degree.ContainsKey(edge.From) || !degree.ContainsKey(edge.To))
      {
        record.Error("edge references missing node");
        continue;
      }

      if (edge.From == edge.To) record.Error("self-loop edge");
      degree[edge.From]++;
      degree[edge.To]++;
    }

    foreach (var node in nodes)
    {
      var count = degree[node.Id];
      if (node.MaxEdges >= 0 && count > node.MaxEdges) record.Error($"node degree {count} > MaxEdges {node.MaxEdges}");
      if (count == 0 && nodes.Count > 1) record.Error("isolated node");
      if (node.RelSize < 1) record.Error($"RelSize {node.RelSize} < 1");
    }
  }

  #endregion

  #region POIs

  /// <summary>Start/exit uniqueness, goal and solution placement and amounts.</summary>
  private static void CheckPois(RunRecord record, LilGraph graph, PoiSet pois)
  {
    if (pois.All.Select(x => x.Poi.Id).Distinct().Count() != pois.All.Count) record.Error("duplicate POI id");
    if (pois.Starts.Count != 1) record.Error($"start POIs: {pois.Starts.Count}");
    if (pois.Exits.Count != 1) record.Error($"exit POIs: {pois.Exits.Count}");

    record.Solutions = pois.Solutions.Count;
    record.Goals = pois.Goals.Count;
    record.OptGoals = pois.OptGoals.Count;
    record.SharedStartExit = pois.StartNode is { } start && pois.ExitNode is { } exit && start == exit;

    if (pois.Goals.Any(x => x.Node.Secret)) record.Error("mandatory goal in secret node");
    if (pois.Solutions.Any(x => x.Node.Secret)) record.Error("solution in secret node");
    if (graph.Nodes.Any(n => n.Pois.Count(IsGoal) > 1)) record.Error("node with several goal POIs");
    if (record.Solutions > record.Complexity) record.Error($"solutions {record.Solutions} > Complexity {record.Complexity}");
    if (record.Goals > record.GoalAmount) record.Error($"goals {record.Goals} > GoalAmount {record.GoalAmount}");
    if (record.OptGoals > record.OptGoalAmount) record.Error($"opt goals {record.OptGoals} > OptGoalAmount {record.OptGoalAmount}");

    var startExit = new HashSet<Guid>(pois.Starts.Concat(pois.Exits).Select(x => x.Node.Id));
    record.FreeNodes = graph.Nodes.Count(n => !n.Secret && !n.Pois.Any(IsGoal));
    record.GoalsOnStartExit = pois.Goals.Count(x => startExit.Contains(x.Node.Id));
    record.OptGoalsOnStartExit = pois.OptGoals.Count(x => startExit.Contains(x.Node.Id));
    record.SolutionsInStart = pois.StartNode is { } startNode ? pois.Solutions.Count(x => x.Node.Id == startNode) : 0;
    record.GoalsWithSolution = pois.Goals.Count(x => x.Node.Pois.Any(p => p.Type == EnPoiType.Solution));
  }

  /// <summary>True for mandatory and optional goal POIs.</summary>
  private static bool IsGoal(LilPoi poi) => poi.Type is EnPoiType.Goal or EnPoiType.OptionalGoal;

  #endregion

  #region Conditions

  /// <summary>Condition targets, orphan solutions and condition counts.</summary>
  private static void CheckConditions(RunRecord record, LilGraph graph, PoiSet pois)
  {
    var edges = graph.Edges;
    record.ConditionedEdges = edges.Count(e => e.Conditions.Count > 0);
    record.MaxConditionsPerEdge = edges.Count == 0 ? 0 : edges.Max(e => e.Conditions.Count);
    record.StackedEdges = edges.Count(e => e.Conditions.Count > 1);
    record.ConditionedOneWay = edges.Count(e => e.Conditions.Count > 0 && e.Direction == EnPassageDirection.OneWay);
    record.ConditionedSecret = edges.Count(e => e.Conditions.Count > 0 && e.Secret);
    record.ConditionedOneWayNonSecret = edges.Count(e => e.Conditions.Count > 0 && e.Direction == EnPassageDirection.OneWay && !e.Secret);

    foreach (var edge in edges)
    {
      if (edge.Conditions.Select(c => c.RequiresPoi).Distinct().Count() != edge.Conditions.Count)
        record.Error("edge requires same POI twice");

      foreach (var condition in edge.Conditions)
      {
        if (!pois.TypeById.TryGetValue(condition.RequiresPoi, out var type)) record.Error("condition requires missing POI");
        else if (type != EnPoiType.Solution) record.Error($"condition requires {type} POI");
      }
    }

    var required = new HashSet<Guid>(edges.SelectMany(e => e.Conditions).Select(c => c.RequiresPoi));
    record.OrphanSolutions = pois.SolutionIds.Count(id => !required.Contains(id));
    if (record.OrphanSolutions > 0) record.Error($"{record.OrphanSolutions} solution(s) required by no passage");
  }

  /// <summary>Counts solutions lying right next to a passage they unlock.</summary>
  private static void MeasureKeys(RunRecord record, LilGraph graph, PoiSet pois)
  {
    foreach (var (node, poi) in pois.Solutions)
    {
      var nextToDoor = graph.Edges.Any(e =>
        (e.From == node.Id || e.To == node.Id) && e.Conditions.Any(c => c.RequiresPoi == poi.Id));
      if (!nextToDoor) continue;

      record.KeyNextToDoor++;
      if (node.Id == pois.StartNode) record.KeyAtStartDoor++;
    }
  }

  #endregion

  #region Reach

  /// <summary>Unreachable nodes, open reach, exit openness and bypassed obstacles.</summary>
  private static void MeasureReach(RunRecord record, LilGraph graph, PoiSet pois)
  {
    if (pois.Starts.Count != 1) return;

    var startPoi = pois.Starts[0].Poi.Id;
    var allSolutions = pois.SolutionIds;
    var full = LevelGraphReach.GetReachableNodes(graph, startPoi, allSolutions).ToHashSet();
    var unreachable = graph.Nodes.Where(n => !full.Contains(n.Id)).ToList();
    if (unreachable.Count > 0)
      record.Error($"{unreachable.Count} node(s) unreachable with all solutions ({unreachable.Count(n => n.Secret)} secret)");

    var open = LevelGraphReach.GetReachableNodes(graph, startPoi, []).ToHashSet();
    record.OpenReachShare = graph.Nodes.Count == 0 ? 0 : (double)open.Count / graph.Nodes.Count;
    record.ExitOpen = pois.ExitNode is { } exit && open.Contains(exit);
    record.GoalsOpen = pois.Goals.Count(x => open.Contains(x.Node.Id));

    // Bypassed obstacle: with every other solution held, the same nodes are reachable.
    foreach (var solution in allSolutions)
    {
      var others = allSolutions.Where(id => id != solution).ToList();
      if (LevelGraphReach.GetReachableNodes(graph, startPoi, others).Count == full.Count) record.UselessObstacles++;
    }

    var openOrdinary = ReachOrdinary(graph, pois.StartNode!.Value);
    record.ExitOpenNoSecret = pois.ExitNode is { } exitNode && openOrdinary.Contains(exitNode);
  }

  /// <summary>
  /// Nodes reachable from <paramref name="startNode"/> holding no solution, over ordinary
  /// (non-secret) passages only: what a player who has not found any secret can reach.
  /// </summary>
  /// <param name="graph">Graph to walk.</param>
  /// <param name="startNode">Node to start from.</param>
  /// <returns>Reached node ids including <paramref name="startNode"/>.</returns>
  internal static HashSet<Guid> ReachOrdinary(LilGraph graph, Guid startNode)
  {
    var seen = new HashSet<Guid> { startNode };
    var queue = new Queue<Guid>();
    queue.Enqueue(startNode);
    while (queue.Count > 0)
    {
      var node = queue.Dequeue();
      foreach (var edge in graph.Edges)
      {
        if (edge.Secret || edge.Conditions.Count > 0) continue;

        Guid next;
        if (edge.From == node) next = edge.To;
        else if (edge.To == node && edge.Direction == EnPassageDirection.Bidirectional) next = edge.From;
        else continue;

        if (seen.Add(next)) queue.Enqueue(next);
      }
    }

    return seen;
  }

  #endregion

  #region Styles

  /// <summary>Style groups and RelSize spread.</summary>
  private static void MeasureStyles(RunRecord record, LilGraph graph)
  {
    var nodes = graph.Nodes;
    record.DistinctGroups = nodes.Select(n => n.Style.Group ?? "<null>").Distinct().Count();
    record.NullGroupNodes = nodes.Count(n => n.Style.Group is null);
    if (record.DistinctGroups > record.GroupCount)
      record.Error($"distinct groups {record.DistinctGroups} > GroupCount {record.GroupCount}");

    record.RelSizeMin = nodes.Count == 0 ? 0 : nodes.Min(n => n.RelSize);
    record.RelSizeMax = nodes.Count == 0 ? 0 : nodes.Max(n => n.RelSize);
  }

  #endregion

  /// <summary>POIs of a graph, grouped by type, with their nodes.</summary>
  private sealed class PoiSet
  {
    /// <summary>Collects the POIs of <paramref name="graph"/>.</summary>
    public PoiSet(LilGraph graph)
    {
      All = graph.Nodes.SelectMany(n => n.Pois.Select(p => (Node: n, Poi: p))).ToList();
      Starts = Of(EnPoiType.Start);
      Exits = Of(EnPoiType.Exit);
      Solutions = Of(EnPoiType.Solution);
      Goals = Of(EnPoiType.Goal);
      OptGoals = Of(EnPoiType.OptionalGoal);
      SolutionIds = Solutions.Select(x => x.Poi.Id).ToList();
      TypeById = All.GroupBy(x => x.Poi.Id).ToDictionary(g => g.Key, g => g.First().Poi.Type);
      StartNode = Starts.Count == 1 ? Starts[0].Node.Id : null;
      ExitNode = Exits.Count == 1 ? Exits[0].Node.Id : null;
    }

    /// <summary>Every POI with its node.</summary>
    public List<(LilNode Node, LilPoi Poi)> All { get; }
    /// <summary>Start POIs.</summary>
    public List<(LilNode Node, LilPoi Poi)> Starts { get; }
    /// <summary>Exit POIs.</summary>
    public List<(LilNode Node, LilPoi Poi)> Exits { get; }
    /// <summary>Solution POIs.</summary>
    public List<(LilNode Node, LilPoi Poi)> Solutions { get; }
    /// <summary>Mandatory goal POIs.</summary>
    public List<(LilNode Node, LilPoi Poi)> Goals { get; }
    /// <summary>Optional goal POIs.</summary>
    public List<(LilNode Node, LilPoi Poi)> OptGoals { get; }
    /// <summary>Ids of the solution POIs, in graph order.</summary>
    public List<Guid> SolutionIds { get; }
    /// <summary>POI type by id (first one wins on duplicate ids).</summary>
    public Dictionary<Guid, EnPoiType> TypeById { get; }
    /// <summary>Node of the single start POI; null when there is not exactly one.</summary>
    public Guid? StartNode { get; }
    /// <summary>Node of the single exit POI; null when there is not exactly one.</summary>
    public Guid? ExitNode { get; }

    /// <summary>POIs of one type.</summary>
    private List<(LilNode Node, LilPoi Poi)> Of(EnPoiType type) => All.Where(x => x.Poi.Type == type).ToList();
  }
}
