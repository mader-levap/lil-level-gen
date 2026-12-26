using System;
using System.Collections.Generic;
using System.Threading;
using LostInLimbo.LevelGen.Data.Config.Graph.Validator;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Internal.Generator.Graph.Meta;
using LostInLimbo.LevelGen.Internal.Generator.Validation;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Graph.Validator;

/// <summary>
/// Verifies that a level graph is beatable - an abstract simulation of a player who starts
/// at the start POI, walks through passages, collects solutions, fulfills objectives and
/// reaches the exit without ever getting softlocked.
/// </summary>
/// <remarks>
/// <para>
/// The check is a deterministic fixpoint flood-fill. Every node containing a start POI is
/// flooded first and its POIs are collected. Then, over and over, a passage becomes passable
/// once every one of its conditions references a collected POI; a passable passage floods the
/// node on its other end (respecting <see cref="EnPassageDirection"/>), which may collect more
/// solutions and unlock further passages. The loop stops when nothing new floods.
/// </para>
/// <para>
/// Checks run in gated stages. Every check of a stage runs and reports every problem it finds
/// (see <see cref="LilResult.Issues"/>); when a stage reported an error, the later stages are
/// skipped, because they rely on what the earlier ones verified. Warnings never gate. Stages,
/// in order:
/// </para>
/// <list type="number">
/// <item>Fundamentals: null or empty graph.</item>
/// <item>Indexes: empty or duplicate node and POI identifiers, missing Start or Exit POIs.</item>
/// <item>Structure: a Goal POI inside a secret node, edge identity and dangling references,
/// conditions pointing at missing or non-Solution POIs, nodes over their
/// <see cref="LilNode.MaxEdges"/> hard cap.</item>
/// <item>Reachability: conditioned passages the player can reach but never satisfy (softlocks);
/// mandatory objectives trapped behind or stranded by one-way passages, and keys a player may
/// leave behind before crossing one; unreachable exits, starts that cannot reach an exit and
/// leftover unreachable nodes. All three checks run, so one root cause may be reported by
/// several of them. The one-way checks are skipped entirely when no exit is reachable at all,
/// since then they have nothing to measure.</item>
/// </list>
/// <para>
/// A conditioned edge wholly inside an unreachable branch is never a softlock - the player
/// cannot stand at it - so it is covered by the unreachable-region issues instead. Issues are
/// reported in list order of nodes, POIs and edges, never in hash-set order, so the issue list
/// is deterministic.
/// </para>
/// <para>
/// Instances hold per-call state that is reset at the start of every validation, so one
/// instance may validate repeatedly, but must not be shared across concurrent calls.
/// Safe to call in bulk seed loops.
/// </para>
/// <para>
/// Optimizations will be done later. Main issues:
/// </para>
/// <list type="bullet">
/// <item><b>CheckTraversals()</b>: O(N·E). Condition-aware fixpoint rescans all edges each iteration; a long chain
/// floods one node/iteration → O(N²) edge scans.</item>
/// <item><b>CheckGoalBeatability()</b>: O(K·((V+E) + N·E)). Per reachable one-way edge: a now-linear structural flood
/// (adjacency list, see <see cref="FloodStructural"/>) plus a full condition-aware excluding flood that still rescans
/// all edges per iteration; chained one-ways → quadratic in edges. The stranded-key check adds one condition-aware
/// flood per node holding a referenced solution, plus one from the far side.</item>
/// </list>
/// </remarks>
/// <param name="graph">Graph to verify.</param>
/// <param name="options">Validator options.</param>
internal sealed class GraphValidator(LilGraph? graph, CnfValidGraphOpt options)
{
  #region State

  /// <summary>Graph to verify.</summary>
  private readonly LilGraph? _graph = graph;
  /// <summary>Validator options.</summary>
  private readonly CnfValidGraphOpt _options = options;

  /// <summary>Issues of the current call; replaced at the start of every validation.</summary>
  private IssueCollector _issues = new();

  /// <summary>All nodes mapped by id.</summary>
  private Dictionary<Guid, LilNode>? _nodesById;
  /// <summary>All nodes holding a <see cref="EnPoiType.Start"/> POI.</summary>
  private readonly HashSet<Guid> _startNodeIds = [];
  /// <summary>All nodes holding an <see cref="EnPoiType.Exit"/> POI.</summary>
  private readonly HashSet<Guid> _exitNodeIds = [];
  /// <summary>All nodes holding a mandatory <see cref="EnPoiType.Goal"/> POI.</summary>
  private readonly HashSet<Guid> _goalNodeIds = [];
  /// <summary>All POI types mapped by POI id.</summary>
  private readonly Dictionary<Guid, EnPoiType> _poiTypes = [];
  /// <summary>Nodes reached by the main flood of <see cref="CheckTraversals"/>.</summary>
  private readonly HashSet<Guid> _flooded = [];
  /// <summary>POIs collected by the main flood of <see cref="CheckTraversals"/>.</summary>
  private HashSet<Guid> _collectedPois = [];

  /// <summary>Structural neighbors of each node, built once from the edge list so
  /// <see cref="FloodStructural"/> is O(V+E) instead of O(V·E) per call.</summary>
  private Dictionary<Guid, List<Guid>>? _adjacency;

  #endregion

  #region Entry point

  /// <summary>
  /// Validates the given level graph for beatability.
  /// </summary>
  /// <returns>
  /// A result with every issue found by the stages that ran (see type remarks); its
  /// <see cref="LilResult.Success"/> is <see langword="true"/> when no error was found (the graph is
  /// beatable). Deterministic for the same graph. Always validates; whether the generator runs it at
  /// all is decided by the caller (<see cref="CnfValidGraphOpt.Enabled"/>).
  /// </returns>
  /// <param name="cancellationToken">Token checked between checks and inside the quadratic ones.</param>
  /// <exception cref="OperationCanceledException">The token was canceled.</exception>
  public LilResult Validate(CancellationToken cancellationToken = default)
  {
    ResetState();

    // Each check is a checkpoint; the two quadratic ones also check inside their loops.
    Action[][] stages =
    [
      [CheckFundamental],
      [Setup],
      [CheckGoalSecrets, CheckEdges, CheckMaxEdges],
      [
        () => CheckTraversals(cancellationToken),
        () => CheckGoalBeatability(cancellationToken),
        CheckExits,
      ],
    ];
    foreach (var stage in stages)
    {
      foreach (var check in stage)
      {
        cancellationToken.ThrowIfCancellationRequested();
        check();
      }

      // Later stages rely on what this one verified.
      if (_issues.HasErrors) break;
    }

    return _issues.ToResult();
  }

  #endregion

  #region Checks

  /// <summary>
  /// Checks fundamentals: the graph exists and has nodes.
  /// </summary>
  private void CheckFundamental()
  {
    if (_graph is null) _issues.Error(EnIssueCode.GraphNull, "Graph is null.");
    else if (_graph.Nodes.Count == 0) _issues.Error(EnIssueCode.GraphEmpty, "Graph has no nodes.");
  }

  /// <summary>
  /// Sets up internal data: builds the node and POI indexes, reporting every empty or
  /// duplicate node/POI identifier (the first occurrence of an id wins the index), records
  /// which nodes carry a mandatory Goal POI, and requires at least one Start and one Exit POI.
  /// </summary>
  private void Setup()
  {
    _nodesById = new Dictionary<Guid, LilNode>(_graph!.Nodes.Count);
    foreach (var node in _graph.Nodes)
    {
      if (node.Id == Guid.Empty)
        _issues.Error(EnIssueCode.NodeIdEmpty, $"Node {node.Id} has an empty id.", LilIssueSubject.Node(node.Id));
      else if (!_nodesById.TryAdd(node.Id, node))
        _issues.Error(EnIssueCode.NodeIdDuplicate, $"Duplicate node id {node.Id}.", LilIssueSubject.Node(node.Id));
    }

    foreach (var node in _graph.Nodes)
    {
      foreach (var poi in node.Pois)
      {
        if (poi.Id == Guid.Empty)
        {
          _issues.Error(EnIssueCode.PoiIdEmpty, $"POI {poi.Id} has an empty id.", LilIssueSubject.Poi(poi.Id), LilIssueSubject.Node(node.Id));
          continue;
        }

        if (!_poiTypes.TryAdd(poi.Id, poi.Type))
        {
          _issues.Error(EnIssueCode.PoiIdDuplicate, $"Duplicate POI id {poi.Id}.", LilIssueSubject.Poi(poi.Id), LilIssueSubject.Node(node.Id));
          continue;
        }

        if (poi.Type == EnPoiType.Start) _startNodeIds.Add(node.Id);
        else if (poi.Type == EnPoiType.Exit) _exitNodeIds.Add(node.Id);
        else if (poi.Type == EnPoiType.Goal) _goalNodeIds.Add(node.Id);
      }
    }

    if (_startNodeIds.Count == 0) _issues.Error(EnIssueCode.StartPoiMissing, "Graph has no Start POI.");
    if (_exitNodeIds.Count == 0) _issues.Error(EnIssueCode.ExitPoiMissing, "Graph has no Exit POI.");
  }

  /// <summary>
  /// Checks that no secret node hosts a <see cref="EnPoiType.Goal"/> POI - a mandatory
  /// objective must stay findable without knowing about the hidden passage. An
  /// <see cref="EnPoiType.OptionalGoal"/> POI is allowed in a secret node, and multiple
  /// goals in one (non-secret) node are fine. Reports every such Goal POI.
  /// </summary>
  /// <remarks>Runs after <see cref="Setup"/>, so all POIs are known to be unique.</remarks>
  private void CheckGoalSecrets()
  {
    foreach (var node in _graph!.Nodes)
    {
      if (!node.Secret) continue;

      foreach (var poi in node.Pois)
      {
        if (poi.Type != EnPoiType.Goal) continue;
        _issues.Error(EnIssueCode.GoalInSecretNode, $"Goal POI {poi.Id} is in secret node {node.Id}.",
          LilIssueSubject.Poi(poi.Id), LilIssueSubject.Node(node.Id));
      }
    }
  }

  /// <summary>
  /// Checks edge identity (non-empty, unique) and reference integrity: both endpoints must
  /// exist and differ, and every condition must carry a non-empty <see cref="LilCondition.RequiresPoi"/>
  /// that references an existing POI of type <see cref="EnPoiType.Solution"/>. Reports every
  /// problem of every edge; the self-loop check is skipped for an edge with a missing endpoint.
  /// </summary>
  /// <remarks>Runs after <see cref="Setup"/>, so every node and POI identifier is known to be
  /// non-empty and unique.</remarks>
  private void CheckEdges()
  {
    var edgeIds = new HashSet<Guid>();
    foreach (var edge in _graph!.Edges)
    {
      var edgeSubject = LilIssueSubject.Edge(edge.Id);

      if (edge.Id == Guid.Empty)
        _issues.Error(EnIssueCode.EdgeIdEmpty, $"Edge {edge.Id} has an empty id.", edgeSubject);
      else if (!edgeIds.Add(edge.Id))
        _issues.Error(EnIssueCode.EdgeIdDuplicate, $"Duplicate edge id {edge.Id}.", edgeSubject);

      var fromExists = _nodesById!.ContainsKey(edge.From);
      var toExists = _nodesById!.ContainsKey(edge.To);
      if (!fromExists)
        _issues.Error(EnIssueCode.EdgeMissingNode, $"Edge {edge.Id} references missing node {edge.From}.", edgeSubject);
      if (!toExists)
        _issues.Error(EnIssueCode.EdgeMissingNode, $"Edge {edge.Id} references missing node {edge.To}.", edgeSubject);

      if (fromExists && toExists && edge.From == edge.To)
        _issues.Error(EnIssueCode.EdgeSelfLoop, $"Edge {edge.Id} connects node to itself.",
          edgeSubject, LilIssueSubject.Node(edge.From));

      CheckConditions(edge, edgeSubject);
    }
  }

  /// <summary>Checks every condition of one edge; see <see cref="CheckEdges"/>.</summary>
  /// <param name="edge">Edge whose conditions are checked.</param>
  /// <param name="edgeSubject">Subject of the edge, shared by all its issues.</param>
  private void CheckConditions(LilEdge edge, LilIssueSubject edgeSubject)
  {
    foreach (var condition in edge.Conditions)
    {
      if (condition.RequiresPoi == Guid.Empty)
      {
        _issues.Error(EnIssueCode.ConditionPoiEmpty, $"Condition on edge {edge.Id} has an empty RequiresPoi.", edgeSubject);
        continue;
      }

      var poiSubject = LilIssueSubject.Poi(condition.RequiresPoi);
      if (!_poiTypes.TryGetValue(condition.RequiresPoi, out var poiType))
      {
        _issues.Error(EnIssueCode.ConditionPoiMissing,
          $"Condition on edge {edge.Id} references missing POI {condition.RequiresPoi}.", edgeSubject, poiSubject);
        continue;
      }

      if (condition.Type == EnConditionType.ReqSolution && poiType != EnPoiType.Solution)
        _issues.Error(EnIssueCode.ConditionPoiNotSolution,
          $"Condition on edge {edge.Id} references non-Solution POI {condition.RequiresPoi} (type {poiType}).",
          edgeSubject, poiSubject);
    }
  }

  /// <summary>
  /// Checks that no node exceeds its <see cref="LilNode.MaxEdges"/> hard cap; a negative
  /// cap means no limit. Counts every relationship touching the node, from either end; an
  /// endpoint that does not exist is not counted (it is reported by <see cref="CheckEdges"/>).
  /// Reports every node over its cap.
  /// </summary>
  /// <remarks>Runs after <see cref="Setup"/>, so every node identifier is known to be unique.</remarks>
  private void CheckMaxEdges()
  {
    var graph = _graph!;
    var degrees = GraphIndex.CountDegreesById(graph);
    foreach (var node in graph.Nodes)
    {
      if (!node.HasEdgeCapacity(degrees[node.Id]))
        _issues.Error(EnIssueCode.NodeOverMaxEdges,
          Invariant($"Node {node.Id} has {degrees[node.Id]} relationships, over its MaxEdges cap of {node.MaxEdges}."),
          LilIssueSubject.Node(node.Id));
    }
  }

  /// <summary>
  /// Traversal pass: flood from every start node until no new node becomes reachable, then
  /// report every conditioned passage the player can reach but can never satisfy.
  /// </summary>
  /// <param name="cancellationToken">Token checked on every fixpoint iteration.</param>
  private void CheckTraversals(CancellationToken cancellationToken)
  {
    var collectedPois = FloodKeyDoor(_flooded, excluded: null, cancellationToken);
    _collectedPois = collectedPois;

    // Outcome pass: every gate the player can stand at but never open.
    foreach (var edge in _graph!.Edges)
    {
      if (edge.Conditions.Count == 0 || edge.IsOpenWith(collectedPois)) continue;

      // Only a gate the player can actually stand at is a softlock. A conditioned edge with
      // both sides outside the flooded region lives inside an unreachable branch - there the
      // unreachable-region issues of CheckExits describe the problem, not the gate.
      if (!IsAtReachableFrontier(edge)) continue;

      _issues.Error(EnIssueCode.ConditionUnsatisfiable, $"Conditioned edge {edge.Id} can never be satisfied.",
        LilIssueSubject.Edge(edge.Id));
    }
  }

  /// <summary>
  /// Checks that crossing a reachable one-way passage can never softlock the player. For
  /// every reachable one-way passage the level must stay beatable in at least one of two
  /// ways: the whole level can still be won without ever crossing it (a voluntary dead
  /// end, legal only while <see cref="CnfValidGraphOpt.AllowOneWayDeadEnds"/> is on), or the
  /// far side alone still holds everything a winning playthrough needs - every mandatory
  /// <see cref="EnPoiType.Goal"/> POI and an <see cref="EnPoiType.Exit"/> POI. A forced
  /// crossing whose far side never reaches an exit is reported as a trapped mandatory POI; a
  /// forced crossing that leaves reachable mandatory goals on the near side reports each of
  /// them as stranded. Visiting a goal node does not complete its objective - the player may
  /// walk through without doing it - so crossing the point of no return can leave an
  /// incomplete mandatory objective out of reach while the exit refuses to work.
  /// Keys are treated the same way: whoever crosses holds only the solutions lying on every
  /// route to the passage, so the far side must reach an exit and its mandatory goals with
  /// those and whatever it holds itself; every solution it still lacks is reported as stranded
  /// (see <see cref="CheckStrandedSolutions"/>).
  /// An <see cref="EnPoiType.OptionalGoal"/> POI never forces a crossing (only non-optional
  /// objectives gate the exit), so one-ways into exit-less dead ends holding only optional
  /// content are allowed. Every reachable one-way passage is checked.
  /// </summary>
  /// <remarks>
  /// Runs after <see cref="CheckTraversals"/>, so the flooded set holds every
  /// start-reachable node. The whole check is skipped when no exit is reachable at all:
  /// "can the player still win after crossing" has no meaning then, and
  /// <see cref="CheckExits"/> reports the unreachable exit. Conditions are respected while
  /// deciding whether the level is winnable without the far side (an openable door matters
  /// to a player who stays behind) but ignored when mapping the far side itself - a gate
  /// inside the point of no return only opens more routes, and a gate that can never be
  /// satisfied is already reported by <see cref="CheckTraversals"/>. That
  /// winnable-without-crossing shortfall is only blamed on the passage when the missed exit
  /// or goal is reachable in the main flood but not without the far side; content
  /// unreachable either way belongs to the <see cref="CheckExits"/> issues. Edges, nodes
  /// and POIs are scanned in list order, so the issue list is deterministic. The cost is
  /// linear in the number of reachable one-way passages, so bulk seed loops stay cheap.
  /// </remarks>
  /// <param name="cancellationToken">Token checked for every reachable one-way passage.</param>
  private void CheckGoalBeatability(CancellationToken cancellationToken)
  {
    // Without a reachable exit there is no winning playthrough to protect.
    if (!ContainsAnyExit(_flooded)) return;

    // POIs any passage condition points at; only those count as must-collect content.
    // Built lazily on the first reachable one-way edge; graphs without one skip this work.
    HashSet<Guid>? referencedSolutions = null;

    // Build the structural adjacency list once so every FloodStructural call below is
    // O(V+E) instead of O(V·E). Edge endpoints were validated by CheckEdges, so every
    // edge references a known node here.
    _adjacency = GraphIndex.BuildNeighbors(_graph!);

    foreach (var edge in _graph!.Edges)
    {
      if (edge.Direction != EnPassageDirection.OneWay) continue;
      if (!_flooded.Contains(edge.From)) continue;

      // Two floods per reachable one-way passage.
      cancellationToken.ThrowIfCancellationRequested();
      referencedSolutions ??= _graph.CollectRequiredPois();
      CheckOneWay(edge, referencedSolutions, cancellationToken);
    }
  }

  /// <summary>Checks one reachable one-way passage; see <see cref="CheckGoalBeatability"/>.</summary>
  /// <param name="edge">Reachable one-way passage.</param>
  /// <param name="referencedSolutions">Ids of all POIs referenced by passage conditions.</param>
  /// <param name="cancellationToken">Token checked inside the condition-aware flood.</param>
  private void CheckOneWay(LilEdge edge, HashSet<Guid> referencedSolutions, CancellationToken cancellationToken)
  {
    // Flood the far side structurally to see what a player crossing the point of no
    // return could still reach.
    var farSide = new HashSet<Guid>();
    FloodStructural(farSide, edge.To);
    bool containsAnyExit = ContainsAnyExit(farSide);

    // When one-way dead ends are disallowed, entering a one-way whose far side cannot
    // reach the Exit is always a softlock - even when the dead end holds no important
    // POI and the level stays winnable without crossing it.
    if (!_options.AllowOneWayDeadEnds && !containsAnyExit)
    {
      ReportTrapped(edge, farSide, referencedSolutions);
      return;
    }

    // Likewise, without voluntary dead ends a crossing made before fetching a key the far
    // side needs is a softlock, even when the level stays winnable without crossing.
    if (!_options.AllowOneWayDeadEnds && CheckStrandedSolutions(edge, farSide, referencedSolutions, cancellationToken))
      return;

    // What stays winnable without ever crossing: condition-aware, with the far side off
    // limits for both standing around and picking anything up.
    var canWin = new HashSet<Guid>();
    FloodKeyDoor(canWin, farSide, cancellationToken);

    // The level stays winnable without crossing: a voluntary dead end is legal.
    if (IsWinning(canWin)) return;

    // The shortfall must come from far-side content the main flood could only get by
    // crossing; anything unreachable either way is CheckExits' issue, not this passage's.
    if (!IsShortfallFromFarSide(canWin)) return;

    if (!containsAnyExit)
    {
      ReportTrapped(edge, farSide, referencedSolutions);
      return;
    }

    // The far side holds the exit, so crossing it is forced to finish the level: every
    // mandatory goal the player can currently reach must stay reachable from there.
    foreach (var node in _graph!.Nodes)
    {
      if (farSide.Contains(node.Id)) continue;
      // A goal unreachable either way is an unreachable region, not a stranded one.
      if (!_flooded.Contains(node.Id)) continue;

      foreach (var poi in node.Pois)
      {
        if (poi.Type != EnPoiType.Goal) continue;
        _issues.Error(EnIssueCode.GoalStranded, $"Goal POI {poi.Id} is stranded behind one-way passage {edge.Id}.",
          LilIssueSubject.Poi(poi.Id), LilIssueSubject.Edge(edge.Id));
      }
    }

    // Keys may be left behind as well; without dead ends allowed they were checked above.
    if (_options.AllowOneWayDeadEnds) CheckStrandedSolutions(edge, farSide, referencedSolutions, cancellationToken);
  }

  /// <summary>
  /// Checks that a player crossing a one-way passage with only the solutions they are forced
  /// to hold can still finish on the far side: reach an exit and every mandatory goal node of
  /// the far side that the main flood reaches - or walk back to where they crossed, which
  /// leaves nothing behind. Otherwise reports every solution that a blocked door at the edge of
  /// that far-side flood needs, the far side lacks and the main flood collects - once per
  /// solution, in edge list order. A door that needs only uncollectable solutions is left to
  /// <see cref="CheckTraversals"/>.
  /// </summary>
  /// <remarks>
  /// Held when crossing are the POIs of <see cref="LilEdge.From"/> and of every node nobody
  /// can cross without visiting (see <see cref="CollectForcedPois"/>). Conservative: when every
  /// route passes one of several key rooms but no single one, none of their keys counts as held.
  /// </remarks>
  /// <param name="edge">Reachable one-way passage.</param>
  /// <param name="farSide">Node ids structurally reachable beyond the passage.</param>
  /// <param name="referencedSolutions">Ids of all POIs referenced by passage conditions.</param>
  /// <param name="cancellationToken">Token checked inside the condition-aware floods.</param>
  /// <returns>True when at least one solution was reported.</returns>
  private bool CheckStrandedSolutions(
    LilEdge edge,
    HashSet<Guid> farSide,
    HashSet<Guid> referencedSolutions,
    CancellationToken cancellationToken)
  {
    var held = CollectForcedPois(edge, referencedSolutions, cancellationToken);
    var farReached = new HashSet<Guid>();
    var farHeld = FloodKeyDoor(farReached, excluded: null, cancellationToken, origins: [edge.To], initialHeld: held);
    if (FinishesOnFarSide(farReached, farSide)) return false;
    // The player can walk back with everything they held, so crossing leaves nothing behind.
    if (farReached.Contains(edge.From)) return false;

    var reported = new HashSet<Guid>();
    foreach (var door in _graph!.Edges)
    {
      if (door.Conditions.Count == 0 || door.IsOpenWith(farHeld)) continue;

      // Only a door the far-side player stands at, with its other side still out of reach.
      Guid beyond;
      if (farReached.Contains(door.From)) beyond = door.To;
      else if (door.Direction == EnPassageDirection.Bidirectional && farReached.Contains(door.To)) beyond = door.From;
      else continue;
      if (farReached.Contains(beyond)) continue;

      foreach (var condition in door.Conditions)
      {
        var poiId = condition.RequiresPoi;
        if (farHeld.Contains(poiId) || !_collectedPois.Contains(poiId) || !reported.Add(poiId)) continue;
        _issues.Error(EnIssueCode.SolutionStranded,
          $"Solution POI {poiId} can be left behind one-way passage {edge.Id}; the far side needs it to finish.",
          LilIssueSubject.Poi(poiId), LilIssueSubject.Edge(edge.Id));
      }
    }

    return reported.Count > 0;
  }

  /// <summary>
  /// Checks exits: every exit is reachable from a start, every start can reach an exit, and
  /// no node is left unreachable. Reports each unreachable exit node and each stuck start node
  /// separately, plus one issue listing all unreachable nodes.
  /// </summary>
  private void CheckExits()
  {
    // Every start must be able to reach at least one exit. Walk backward from the
    // exits along the passages: a node can reach an exit when it can step (forward
    // along any passage, or backward along a bidirectional one) into a node already
    // known to reach an exit.
    var canReachExit = new HashSet<Guid>();
    FloodBackwardFromExits(canReachExit);

    // Node list order, not hash-set order, keeps the issue list deterministic.
    foreach (var node in _graph!.Nodes)
    {
      if (_exitNodeIds.Contains(node.Id) && !_flooded.Contains(node.Id))
        _issues.Error(EnIssueCode.ExitUnreachable,
          $"Exit POI in node {node.Id} is not reachable from any start POI.", LilIssueSubject.Node(node.Id));
    }

    foreach (var node in _graph.Nodes)
    {
      if (_startNodeIds.Contains(node.Id) && !canReachExit.Contains(node.Id))
        _issues.Error(EnIssueCode.StartCannotReachExit,
          $"Start POI in node {node.Id} cannot reach any exit POI.", LilIssueSubject.Node(node.Id));
    }

    var unreachable = new List<LilIssueSubject>();
    foreach (var node in _graph.Nodes)
    {
      if (!_flooded.Contains(node.Id)) unreachable.Add(LilIssueSubject.Node(node.Id));
    }

    if (unreachable.Count > 0)
      _issues.Error(EnIssueCode.NodesUnreachable, Invariant($"{unreachable.Count} node(s) unreachable from start POI."),
        unreachable.ToArray());
  }

  #endregion

  #region Helpers

  /// <summary>
  /// Clears all per-call state, so a repeated <see cref="Validate"/> on the same instance
  /// starts from scratch instead of seeing indexes and flood results of the previous call.
  /// </summary>
  private void ResetState()
  {
    _issues = new IssueCollector();
    _nodesById = null;
    _adjacency = null;
    _startNodeIds.Clear();
    _exitNodeIds.Clear();
    _goalNodeIds.Clear();
    _poiTypes.Clear();
    _flooded.Clear();
    _collectedPois = [];
  }

  /// <summary>Floods a node and everything structurally reachable from it: bidirectional
  /// passages both ways, one-way passages forward only, conditions ignored and no POIs
  /// collected. Used by the goal-beatability check to model the region beyond a point of no
  /// return.</summary>
  /// <param name="reached">Set of ids of reached nodes.</param>
  /// <param name="startNodeId">Node to flood from.</param>
  private void FloodStructural(HashSet<Guid> reached, Guid startNodeId)
  {
    var pending = new Stack<Guid>();
    pending.Push(startNodeId);

    while (pending.Count > 0)
    {
      var nodeId = pending.Pop();
      if (!reached.Add(nodeId)) continue;

      foreach (var neighbor in _adjacency![nodeId]) pending.Push(neighbor);
    }
  }

  /// <summary>
  /// Key-door flood from every start node (or the given origins) until no new node becomes
  /// reachable: open passages are walked forward, bidirectional ones also backward, and every
  /// flooded node's POIs are collected on arrival. With <paramref name="excluded"/> the flood
  /// models a playthrough that stays on the near side of a point of no return: excluded nodes
  /// are never entered, so their POIs are never collected.
  /// </summary>
  /// <param name="reached">Receives the ids of the reached nodes.</param>
  /// <param name="excluded">Node ids the flood must never enter, e.g. the far side of a one-way; <see langword="null"/> excludes nothing.</param>
  /// <param name="cancellationToken">Token checked on every fixpoint iteration.</param>
  /// <param name="origins">Nodes to flood from; <see langword="null"/> floods from every start node.</param>
  /// <param name="initialHeld">POIs held before the flood starts; they are part of the result.</param>
  /// <returns>
  /// Ids of the collected POIs. Deterministic: edges are scanned in list order and the reached
  /// set does not depend on hash-set iteration order. <paramref name="reached"/> stays empty
  /// when every start node is excluded.
  /// </returns>
  private HashSet<Guid> FloodKeyDoor(
    HashSet<Guid> reached,
    HashSet<Guid>? excluded,
    CancellationToken cancellationToken,
    IEnumerable<Guid>? origins = null,
    IEnumerable<Guid>? initialHeld = null)
  {
    var collectedPois = initialHeld is null ? new HashSet<Guid>() : new HashSet<Guid>(initialHeld);

    foreach (var nodeId in origins ?? _startNodeIds)
    {
      if (excluded?.Contains(nodeId) == true) continue;
      FloodNode(reached, collectedPois, nodeId);
    }

    var changed = true;
    while (changed)
    {
      // Up to one iteration per node, each scanning all edges.
      cancellationToken.ThrowIfCancellationRequested();
      changed = false;
      foreach (var edge in _graph!.Edges)
      {
        if (!edge.IsOpenWith(collectedPois)) continue;

        // Forward direction: From -> To, valid for both passage directions.
        if (reached.Contains(edge.From) && excluded?.Contains(edge.To) != true
            && FloodNode(reached, collectedPois, edge.To))
          changed = true;

        // Backward direction: only bidirectional passages can be walked against their From -> To sense.
        if (edge.Direction == EnPassageDirection.Bidirectional
            && reached.Contains(edge.To)
            && excluded?.Contains(edge.From) != true
            && FloodNode(reached, collectedPois, edge.From))
          changed = true;
      }
    }

    return collectedPois;
  }

  /// <summary>
  /// Collects the POIs a player surely holds when crossing a one-way passage: those of the node
  /// it leaves and of every main-flood node holding a referenced solution that must be visited
  /// first. A node must be visited when a condition-aware flood from the starts that never enters
  /// it can't cross: it doesn't reach the passage, or lacks a key the passage needs. So a node
  /// whose key opens the only way in counts, as does one whose key opens the passage itself.
  /// </summary>
  /// <param name="edge">Crossed one-way passage; its <see cref="LilEdge.From"/> is reached by the main flood.</param>
  /// <param name="referencedSolutions">Ids of all POIs referenced by passage conditions.</param>
  /// <param name="cancellationToken">Token checked inside the condition-aware floods.</param>
  /// <returns>Ids of the surely held POIs.</returns>
  private HashSet<Guid> CollectForcedPois(LilEdge edge, HashSet<Guid> referencedSolutions, CancellationToken cancellationToken)
  {
    var held = new HashSet<Guid>();
    foreach (var node in _graph!.Nodes)
    {
      if (!_flooded.Contains(node.Id)) continue;
      if (node.Id != edge.From)
      {
        if (!HoldsAnyOf(node, referencedSolutions)) continue;

        var avoiding = new HashSet<Guid>();
        var avoidingHeld = FloodKeyDoor(avoiding, excluded: [node.Id], cancellationToken);
        if (avoiding.Contains(edge.From) && edge.IsOpenWith(avoidingHeld)) continue; // Can cross without this node.
      }

      foreach (var poi in node.Pois) held.Add(poi.Id);
    }

    return held;
  }

  /// <summary>Checks whether a node holds any of the given POIs.</summary>
  /// <param name="node">Node to inspect.</param>
  /// <param name="poiIds">POI ids to look for.</param>
  /// <returns>True when at least one POI of the node is in <paramref name="poiIds"/>.</returns>
  private static bool HoldsAnyOf(LilNode node, HashSet<Guid> poiIds)
  {
    foreach (var poi in node.Pois)
    {
      if (poiIds.Contains(poi.Id)) return true;
    }

    return false;
  }

  /// <summary>Checks whether a flood beyond a one-way passage can finish the level: it reached
  /// an exit and every mandatory goal node of the far side that the main flood reaches.</summary>
  /// <param name="farReached">Node ids reached by the far-side flood.</param>
  /// <param name="farSide">Node ids structurally reachable beyond the passage.</param>
  /// <returns>True when the far side alone can finish.</returns>
  private bool FinishesOnFarSide(HashSet<Guid> farReached, HashSet<Guid> farSide)
  {
    if (!ContainsAnyExit(farReached)) return false;

    foreach (var nodeId in _goalNodeIds)
    {
      if (farSide.Contains(nodeId) && _flooded.Contains(nodeId) && !farReached.Contains(nodeId)) return false;
    }

    return true;
  }

  /// <summary>Checks whether a flood state wins the level: at least one exit node was
  /// reached and every mandatory goal node is inside the state.</summary>
  /// <param name="reached">Node ids reached by a flood.</param>
  /// <returns>True when the state can finish the level.</returns>
  private bool IsWinning(HashSet<Guid> reached)
  {
    if (!ContainsAnyExit(reached)) return false;

    foreach (var nodeId in _goalNodeIds)
    {
      if (!reached.Contains(nodeId)) return false;
    }

    return true;
  }

  /// <summary>
  /// Checks whether a flood that excludes the far side falls short because of the far
  /// side: the missed exit or mandatory goal is reachable in the main flood - the main
  /// traversal could only get it by crossing the one-way - yet unreachable without the far
  /// side. Content unreachable in both floods belongs to the unreachable-region reasons of
  /// <see cref="CheckExits"/> and must not be blamed on the passage.
  /// </summary>
  /// <param name="excludedReached">Node ids reached while excluding the far side.</param>
  /// <returns>True when the far side is load-bearing for a winning playthrough.</returns>
  private bool IsShortfallFromFarSide(HashSet<Guid> excludedReached)
  {
    foreach (var nodeId in _exitNodeIds)
    {
      if (_flooded.Contains(nodeId) && !excludedReached.Contains(nodeId)) return true;
    }

    foreach (var nodeId in _goalNodeIds)
    {
      if (_flooded.Contains(nodeId) && !excludedReached.Contains(nodeId)) return true;
    }

    return false;
  }

  /// <summary>Reports the trapped-POI error for a point of no return whose far side
  /// never reaches an exit: names the first mandatory goal inside the far side in node
  /// list order, else the first condition-referenced solution inside it - the shortfall
  /// attribution guarantees the far side holds at least one of the two - else the passage
  /// alone for degenerate shapes such as a start node sitting beyond the one-way. One issue
  /// per passage, so a large far side does not flood the result.</summary>
  /// <param name="edge">One-way passage that traps the player.</param>
  /// <param name="farSide">Node ids structurally reachable beyond the passage.</param>
  /// <param name="referencedSolutions">Ids of all POIs referenced by passage conditions.</param>
  private void ReportTrapped(
    LilEdge edge,
    HashSet<Guid> farSide,
    HashSet<Guid> referencedSolutions)
  {
    var edgeSubject = LilIssueSubject.Edge(edge.Id);
    foreach (var node in _graph!.Nodes)
    {
      if (!farSide.Contains(node.Id)) continue;

      var goal = node.FindPoi(EnPoiType.Goal);
      if (goal != null)
      {
        _issues.Error(EnIssueCode.GoalTrapped,
          $"Goal POI {goal.Id} is trapped behind one-way passage {edge.Id} (far side cannot reach the Exit).",
          LilIssueSubject.Poi(goal.Id), edgeSubject);
        return;
      }
    }

    foreach (var node in _graph.Nodes)
    {
      if (!farSide.Contains(node.Id)) continue;

      foreach (var poi in node.Pois)
      {
        if (poi.Type == EnPoiType.Solution && referencedSolutions.Contains(poi.Id))
        {
          _issues.Error(EnIssueCode.SolutionTrapped,
            $"Solution POI {poi.Id} is trapped behind one-way passage {edge.Id} (far side cannot reach the Exit).",
            LilIssueSubject.Poi(poi.Id), edgeSubject);
          return;
        }
      }
    }

    _issues.Error(EnIssueCode.OneWayPointOfNoReturn,
      $"One-way passage {edge.Id} is a point of no return: the far side cannot reach the Exit.", edgeSubject);
  }


  /// <summary>Checks whether any node holding an <see cref="EnPoiType.Exit"/> POI is
  /// contained in the given node id set.</summary>
  /// <param name="nodeIds">Node ids to test.</param>
  /// <returns>True when at least one exit node is present.</returns>
  private bool ContainsAnyExit(HashSet<Guid> nodeIds)
  {
    foreach (var exitId in _exitNodeIds)
    {
      if (nodeIds.Contains(exitId)) return true;
    }

    return false;
  }

  /// <summary>
  /// Fills <paramref name="reached"/> with every node that can reach at least one exit,
  /// walking backward along the passages from the exit nodes. A node can reach an exit
  /// when it can step forward along any passage, or backward along a bidirectional
  /// passage, into a node already known to reach an exit. Mirrors the traversal rules of
  /// the forward flood, so one-way passages only carry reachability in their forward
  /// sense. Deterministic: edges are scanned in list order.
  /// </summary>
  /// <param name="reached">Node ids that can reach an exit.</param>
  private void FloodBackwardFromExits(HashSet<Guid> reached)
  {
    foreach (var exitId in _exitNodeIds)
      reached.Add(exitId);

    var changed = true;
    while (changed)
    {
      changed = false;
      foreach (var edge in _graph!.Edges)
      {
        // A passage From -> To lets From reach whatever To reaches.
        if (reached.Contains(edge.To) && reached.Add(edge.From)) changed = true;

        // A bidirectional passage lets To step back to From.
        if (edge.Direction == EnPassageDirection.Bidirectional
            && reached.Contains(edge.From)
            && reached.Add(edge.To))
          changed = true;
      }
    }
  }

  /// <summary>Floods a node (marks it reachable) and collects its POIs; returns false when the node
  /// was already flooded. Collecting on flood models the player picking up everything
  /// inside a place as soon as the place becomes accessible.</summary>
  /// <param name="flooded">Set of ids of flooded nodes.</param>
  /// <param name="collectedPois">Set of ids of found POIs.</param>
  /// <param name="nodeId">Node identifier.</param>
  /// <returns>True when the node was newly flooded, false when it already was.</returns>
  private bool FloodNode(HashSet<Guid> flooded, HashSet<Guid> collectedPois, Guid nodeId)
  {
    if (!flooded.Add(nodeId)) return false;

    foreach (var poi in _nodesById![nodeId].Pois)
      collectedPois.Add(poi.Id);

    return true;
  }

  /// <summary>
  /// Checks whether the player can reach an entrance of the given passage, mirroring the
  /// traversal rules of the flood pass: the source node always counts, and only a
  /// bidirectional passage can also be encountered from its destination side.
  /// </summary>
  /// <param name="edge">Passage to check.</param>
  /// <returns>True when at least one reachable side of the passage was flooded.</returns>
  private bool IsAtReachableFrontier(LilEdge edge) =>
    _flooded.Contains(edge.From)
    || (edge.Direction == EnPassageDirection.Bidirectional && _flooded.Contains(edge.To));


  #endregion
}
