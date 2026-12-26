using System;
using System.Collections.Generic;
using System.Threading;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Config.Graph.Builder;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using LostInLimbo.LevelGen.Internal.Utils.Evals;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Graph.Builders;

/// <summary>
/// <para>Builds a linear graph: a chain of nodes where the first node holds the start POI, the
/// last node holds the exit POI, and every node between links to both its previous and next
/// node.</para>
/// </summary>
/// <remarks>
/// <para>Rules:</para>
/// <list type="bullet">
/// <item>Node count follows <c>CnfGraph.Size</c>.</item>
/// <item><c>CnfGraph.Connectivity</c> is the number of relationships above the minimum
/// (the spanning structure). That allows multiple passages from the previous node to the next node
/// and/or shortcuts (a passage that skips one or more nodes in the chain - must respect required
/// obstacles).
/// The builder can ignore excess Connectivity if it cannot make more relationships.</item>
/// <item><c>CnfGraph.Complexity</c> is the largest number of obstacles. Like Connectivity, it is a
/// soft constraint: obstacles that find no room are dropped.</item>
/// </list>
/// <para>Even this simple shape allows different scenarios:</para>
/// <list type="bullet">
/// <item>Every node holding a solution for the conditional passage to the next node.</item>
/// <item>Some passages are open, others require a solution that may be found earlier.</item>
/// <item>Every passage but the last one is unconditional with the last one requiring all solutions.</item>
/// </list>
/// <para>The graph is built in five passes:</para>
/// <list type="bullet">
/// <item>Create a linearly connected skeleton.</item>
/// <item>Add POIs. Start and exit are at the ends of the linear graph.</item>
/// <item>Extra relationships between nodes up to connectivity, <see cref="CnfGraphBuilderLinear.MaxExtraDegree"/>
/// and the node <see cref="LilNode.MaxEdges"/> hard cap.</item>
/// <item>Create obstacles for relationships up to complexity and
/// <see cref="CnfGraphBuilderLinear.MaxConditionPerRel"/>: one shared solution condition on every
/// relationship crossing the cut in front of a chosen node, skips over it included except for rare
/// bypasses by <see cref="CnfGraphBuilderLinear.ChanceObstacleBypass"/>. The node after the start is
/// chosen only as a last resort. The solution lies most likely near its guarded passage, within
/// <see cref="CnfGraphBuilderLinear.MaxConditionDistance"/>.</item>
/// <item>Processors: secret nodes, objective POIs, node relative size and grouping.</item>
/// </list>
/// </remarks>
/// <param name="cnfGraphBuilder">Configuration for graph builders.</param>
internal sealed class GraphBuilderLinear(CnfGraphBuilder cnfGraphBuilder) : AGraphBuilder
{
  #region Configuration and constants

  /// <summary>Builder configuration; defaults to <see cref="CnfGraphBuilderLinear.Default"/>.</summary>
  private readonly CnfGraphBuilderLinear _config = cnfGraphBuilder.CnfLinear ?? CnfGraphBuilderLinear.Default;

  /// <summary>Passage ordinal of the skeleton edge between a node pair.</summary>
  private const int SkeletonPassage = 0;
  /// <summary>Passage ordinal of the extra edge between a node pair; one per pair at most.</summary>
  private const int ExtraPassage = 1;

  /// <summary>
  /// Largest node index and passage ordinal the 8-bit edge-id packing of
  /// <see cref="DeriveEdgeId"/> can hold without collisions; covers <see cref="CnfGraph.MaxSize"/>.
  /// Widening the packing would change every Linear edge identifier.
  /// </summary>
  private const int MaxPackedEdgeComponent = byte.MaxValue;

  /// <summary>Salt for solution POI identifiers; one sub-channel per obstacle.</summary>
  private const long SaltSolutionPoi = 0x736F6C7574696F6E; // "solution"

  #endregion

  #region Build

  /// <inheritdoc/>
  protected override LilResult Build(CancellationToken cancellationToken)
  {
    var size = Config.Graph.Size;
    var connectivity = Config.Graph.Connectivity;
    var complexity = Config.Graph.Complexity;
    var degrees = new int[size];
    var extraOutDegrees = new int[size];
    var extraInDegrees = new int[size];
    var extraPairs = new bool[size, size];

    var nodeIds = CreateNodes(size, _config.MaxEdges); // Index order is chain order.
    cancellationToken.ThrowIfCancellationRequested();
    CreateSkeleton(size, nodeIds, degrees);
    cancellationToken.ThrowIfCancellationRequested();
    PlacePois();
    cancellationToken.ThrowIfCancellationRequested();
    AddExtraRelationships(connectivity, nodeIds, degrees, extraOutDegrees, extraInDegrees, extraPairs);
    cancellationToken.ThrowIfCancellationRequested();
    AddObstacles(complexity, nodeIds);
    RunProcessors(cancellationToken);

    // Soft constraints only; there is no configuration this builder cannot satisfy.
    return LilResult.Succeed();
  }

  #endregion

  #region Skeleton pass

  /// <summary>
  /// Creates the linear skeleton: every node links to its next node, from the first up to the
  /// last one. Uses exactly <c>size - 1</c> relationships - the minimum for a connected graph.
  /// Nodes join in index order, so the <see cref="LilNode.BuildOrder"/> set by
  /// <see cref="AGraphBuilder.CreateNodes"/> holds.
  /// </summary>
  /// <param name="size">Total number of nodes, from <c>CnfGraph.Size</c>.</param>
  /// <param name="nodeIds">Node identifiers in chain order.</param>
  /// <param name="degrees">Per-node relationship count, updated in place.</param>
  private void CreateSkeleton(int size, Guid[] nodeIds, int[] degrees)
  {
    for (var i = 0; i + 1 < size; i++)
      AddEdge(i, i + 1, nodeIds, degrees, SkeletonPassage);
  }

  #endregion

  #region POI pass

  /// <summary>
  /// Places the start POI into the first node and the exit POI into the last node; both land
  /// on the single node when the graph has size one.
  /// </summary>
  private void PlacePois()
  {
    // Nodes were added in chain order by CreateNodes, so index lookup is exact.
    PlaceStartAndExit(0, Graph.Nodes.Count - 1);
  }

  #endregion

  #region Extra relationship pass

  /// <summary>
  /// Adds extra relationships on top of the skeleton until connectivity is spent or no
  /// eligible node pair remains under the constraints of <see cref="CnfGraphBuilderLinear.MaxExtraDegree"/>,
  /// <see cref="CnfGraphBuilderLinear.MaxSkipDistance"/> and the <see cref="LilNode.MaxEdges"/> hard cap.
  /// </summary>
  /// <remarks>
  /// <para>One relationship is added per iteration:</para>
  /// <list type="number">
  /// <item>The source (node A) is picked uniformly among all nodes that are not the last node,
  /// still have out-capacity under <see cref="CnfGraphBuilderLinear.MaxExtraDegree"/>, still have total capacity
  /// under <see cref="LilNode.MaxEdges"/> and can actually place a relationship forward - so a source
  /// without any eligible target never blocks the pass.</item>
  /// <item>The target (node B) is picked among nodes after A within <see cref="CnfGraphBuilderLinear.MaxSkipDistance"/>
  /// skipped nodes, with in-capacity under <see cref="CnfGraphBuilderLinear.MaxExtraDegree"/>, total capacity under
  /// <see cref="LilNode.MaxEdges"/> and no extra relationship yet on the (A, B) pair. Targets are
  /// weighted linearly by remaining skips (adjacent most likely, see <see cref="PickTarget"/>).</item>
  /// </list>
  /// <para>When no eligible source (and therefore no eligible pair) remains, the pass ends
  /// silently - connectivity is a soft constraint. At most one extra relationship per node
  /// pair, so an adjacent pair holds at most two passages (skeleton plus extra) and a
  /// skipping pair at most one. No self-loops by construction.</para>
  /// <para>When the next relationship would use a slot that a requested secret node needs
  /// (<see cref="KeepsSecretHosts"/>), one roll with <see cref="CnfGraphBuilderLinear.ChanceReserveSecretSlots"/>
  /// decides: the pass ends here and the secrets processor finds hosts, or reservation is dropped
  /// for this graph and extras fill the slots. Graphs that never run short draw no roll.</para>
  /// </remarks>
  /// <param name="connectivity">Requested number of extra relationships, from <c>CnfGraph.Connectivity</c>.</param>
  /// <param name="nodeIds">Node identifiers in chain order.</param>
  /// <param name="degrees">Total relationships per node (skeleton plus extra), updated in place.</param>
  /// <param name="extraOutDegrees">Extra relationships per source node, updated in place.</param>
  /// <param name="extraInDegrees">Extra relationships per target node, updated in place.</param>
  /// <param name="extraPairs">Flags pairs that already carry an extra relationship, updated in place (both directions).</param>
  private void AddExtraRelationships(
    int connectivity,
    Guid[] nodeIds,
    int[] degrees,
    int[] extraOutDegrees,
    int[] extraInDegrees,
    bool[,] extraPairs)
  {
    if (connectivity <= 0) return;

    var size = extraOutDegrees.Length;
    var secretHosts = Config.Graph.ProcOpts.RelSecrets.Amount;
    var reservationDecided = false;
    var added = 0;
    while (added < connectivity)
    {
      // Find all sources that are not full and have somewhere to link to.
      var sources = new List<int>();
      for (var from = 0; from < size - 1; from++)
      {
        if (IsEligibleSource(from, degrees, extraOutDegrees, extraInDegrees, extraPairs, size)) sources.Add(from);
      }

      // No source with an eligible target remains; excess connectivity is ignored.
      if (sources.Count == 0) break;

      // Slots run short: roll once whether the rest is kept for secrets (pass ends) or not.
      if (!reservationDecided && !KeepsSecretHosts(CountFreeSlots(degrees), secretHosts))
      {
        reservationDecided = true;
        if (Random.NextBool(_config.ChanceReserveSecretSlots)) break;
      }

      var source = Random.Pick(sources);
      var target = PickTarget(source, degrees, extraInDegrees, extraPairs, size);

      AddEdge(source, target, nodeIds, degrees, ExtraPassage);
      extraOutDegrees[source]++;
      extraInDegrees[target]++;
      extraPairs[source, target] = true;
      extraPairs[target, source] = true;
      added++;
    }
  }

  /// <summary>
  /// Checks whether a node may be the source of the next extra relationship: it is under
  /// <see cref="CnfGraphBuilderLinear.MaxExtraDegree"/> out, under <see cref="CnfGraphBuilderLinear.MaxEdges"/>
  /// in total and has at least one eligible target. The cheap capacity checks run first.
  /// </summary>
  /// <param name="from">Index of the candidate source; never the last node.</param>
  /// <param name="degrees">Total relationships per node.</param>
  /// <param name="extraOutDegrees">Extra relationships per source node.</param>
  /// <param name="extraInDegrees">Extra relationships per target node.</param>
  /// <param name="extraPairs">Pairs that already carry an extra relationship.</param>
  /// <param name="size">Total number of nodes.</param>
  /// <returns>True when the node can place an extra relationship forward.</returns>
  private bool IsEligibleSource(int from, int[] degrees, int[] extraOutDegrees, int[] extraInDegrees, bool[,] extraPairs, int size)
  {
    if (extraOutDegrees[from] >= _config.MaxExtraDegree) return false;
    if (degrees[from] >= _config.MaxEdges) return false;
    return HasEligibleTarget(from, degrees, extraInDegrees, extraPairs, size);
  }

  /// <summary>
  /// Checks whether a source can place at least one extra relationship forward.
  /// </summary>
  /// <param name="from">Index of the source node; never the last node.</param>
  /// <param name="degrees">Total relationships per node.</param>
  /// <param name="extraInDegrees">Extra relationships per target node.</param>
  /// <param name="extraPairs">Pairs that already carry an extra relationship.</param>
  /// <param name="size">Total number of nodes.</param>
  /// <returns>True when at least one target within the skip window is eligible.</returns>
  private bool HasEligibleTarget(int from, int[] degrees, int[] extraInDegrees, bool[,] extraPairs, int size)
  {
    var lastTarget = LastTarget(from, size);
    for (var to = from + 1; to <= lastTarget; to++)
    {
      if (IsEligibleTarget(from, to, degrees, extraInDegrees, extraPairs)) return true;
    }

    return false;
  }

  /// <summary>
  /// Finds the end of the skip window of a source: the farthest node an extra relationship from
  /// it may reach, skipping at most <see cref="CnfGraphBuilderLinear.MaxSkipDistance"/> nodes.
  /// </summary>
  /// <param name="from">Index of the source node.</param>
  /// <param name="size">Total number of nodes.</param>
  /// <returns>Index of the last target, inclusive; clamped to the last node.</returns>
  private int LastTarget(int from, int size)
  {
    return Math.Min(from + _config.MaxSkipDistance + 1, size - 1);
  }

  /// <summary>
  /// Checks whether a node inside the source's skip window may take an extra relationship from
  /// it: the pair carries no extra yet, and the target is under
  /// <see cref="CnfGraphBuilderLinear.MaxExtraDegree"/> in and under <see cref="CnfGraphBuilderLinear.MaxEdges"/> in total.
  /// </summary>
  /// <param name="from">Index of the source node.</param>
  /// <param name="to">Index of the candidate target; after <paramref name="from"/>, within the skip window.</param>
  /// <param name="degrees">Total relationships per node.</param>
  /// <param name="extraInDegrees">Extra relationships per target node.</param>
  /// <param name="extraPairs">Pairs that already carry an extra relationship.</param>
  /// <returns>True when the target is eligible.</returns>
  private bool IsEligibleTarget(int from, int to, int[] degrees, int[] extraInDegrees, bool[,] extraPairs)
  {
    if (extraPairs[from, to]) return false;
    if (extraInDegrees[to] >= _config.MaxExtraDegree) return false;
    return degrees[to] < _config.MaxEdges;
  }

  /// <summary>
  /// Sums the free relationship slots under the <see cref="LilNode.MaxEdges"/> hard cap over all
  /// nodes: the room left for the secret nodes added later by <c>ProcRelSecrets</c>.
  /// </summary>
  /// <param name="degrees">Total relationships per node; never above the cap.</param>
  /// <returns>Number of free slots.</returns>
  private long CountFreeSlots(int[] degrees)
  {
    var free = 0L; // The cap has no upper bound, so an int sum could overflow.
    foreach (var degree in degrees) free += Math.Max(0, _config.MaxEdges - degree);
    return free;
  }

  /// <summary>Slots one relationship uses: one on each endpoint.</summary>
  private const int SlotsPerRelationship = 2;

  /// <summary>
  /// Checks that one more extra relationship leaves a free slot for every secret node requested
  /// from <c>ProcRelSecrets</c>; each secret needs one slot on its host.
  /// </summary>
  /// <remarks>
  /// An extra relationship uses one slot on each endpoint. Without reservation, excessive
  /// Connectivity fills every node to its cap and the secrets pass finds no host. Slots, not
  /// nodes, are counted: a node with two free slots can host two secrets. With 0 secrets it
  /// always holds.
  /// </remarks>
  /// <param name="freeSlots">Free slots of all nodes now.</param>
  /// <param name="secretHosts">Requested number of secret nodes; 0 reserves nothing.</param>
  /// <returns>True when the relationship keeps enough free slots.</returns>
  private static bool KeepsSecretHosts(long freeSlots, int secretHosts)
  {
    return freeSlots - SlotsPerRelationship >= secretHosts;
  }

  /// <summary>
  /// Picks a target for the given source among its eligible targets, weighted linearly by
  /// remaining skips: the adjacent node counts <see cref="CnfGraphBuilderLinear.MaxSkipDistance"/> + 1, one node
  /// skipped counts <see cref="CnfGraphBuilderLinear.MaxSkipDistance"/>, and so on down to 1 for the farthest skip
  /// (see <see cref="FalloffWeight"/>). So the adjacent node is the most likely pick and likelihood falls with distance.
  /// </summary>
  /// <remarks>Deterministic for the same generator state; candidates are enumerated in
  /// chain order.</remarks>
  /// <param name="from">Index of the source node; must have at least one eligible target.</param>
  /// <param name="degrees">Total relationships per node.</param>
  /// <param name="extraInDegrees">Extra relationships per target node.</param>
  /// <param name="extraPairs">Pairs that already carry an extra relationship.</param>
  /// <param name="size">Total number of nodes.</param>
  /// <returns>Index of the chosen target node.</returns>
  /// <exception cref="InvalidOperationException">No eligible target remains; unreachable while
  /// <see cref="HasEligibleTarget"/> agreed that one exists.</exception>
  private int PickTarget(int from, int[] degrees, int[] extraInDegrees, bool[,] extraPairs, int size)
  {
    var lastTarget = LastTarget(from, size);
    var targets = new List<int>();
    var weights = new List<int>();
    for (var to = from + 1; to <= lastTarget; to++)
    {
      if (!IsEligibleTarget(from, to, degrees, extraInDegrees, extraPairs)) continue;
      targets.Add(to);
      weights.Add(FalloffWeight(_config.MaxSkipDistance, to - from - 1)); // Distance = skipped nodes.
    }

    if (targets.Count == 0)
      throw new InvalidOperationException("Extra relationship source has no eligible target.");

    return EvalWeights.Pick(Random, targets, weights);
  }

  /// <summary>
  /// Adds one bidirectional edge between the two nodes in chain order and updates the
  /// degree bookkeeping. It is always a chokepoint.
  /// </summary>
  /// <param name="from">Index of the source node; must be earlier in the chain than <paramref name="to"/>.</param>
  /// <param name="to">Index of the target node; must differ from <paramref name="from"/>.</param>
  /// <param name="nodeIds">Node identifiers in chain order.</param>
  /// <param name="degrees">Per-node relationship count, updated in place.</param>
  /// <param name="passage">Passage ordinal for the node pair; keeps parallel passages unique.</param>
  private void AddEdge(int from, int to, Guid[] nodeIds, int[] degrees, int passage)
  {
    degrees[from]++;
    degrees[to]++;

    Graph.Edges.Add(new LilEdge
    {
      Id = DeriveEdgeId(from, to, passage),
      From = nodeIds[from],
      To = nodeIds[to],
      Chokepoint = true, // all relationships in linear builders are chokepoints
    });
  }

  /// <summary>
  /// Derives an edge identifier from the ordered endpoint indices and the passage ordinal,
  /// so it is unique per node pair and passage - including the parallel passage of an
  /// adjacent pair that already carries a skeleton edge.
  /// </summary>
  /// <param name="fromIndex">Index of one endpoint node.</param>
  /// <param name="toIndex">Index of the other endpoint node.</param>
  /// <param name="passage">Passage ordinal for the node pair.</param>
  /// <returns>Identifier unique per node pair and passage. Not <see cref="Guid.Empty"/>.</returns>
  /// <exception cref="InvalidOperationException">
  /// A node index or the passage ordinal exceeds <see cref="MaxPackedEdgeComponent"/>, so the
  /// packed sub-channel could collide; unreachable for validated configs.
  /// </exception>
  private Guid DeriveEdgeId(int fromIndex, int toIndex, int passage)
  {
    var low = Math.Min(fromIndex, toIndex);
    var high = Math.Max(fromIndex, toIndex);
    if (high > MaxPackedEdgeComponent || passage > MaxPackedEdgeComponent)
      throw new InvalidOperationException(
        Invariant($"Edge ({low}, {high}) passage {passage} exceeds the {MaxPackedEdgeComponent} limit of edge-id packing."));

    // Pack pair and passage into one sub-channel, 8 bits each.
    var pairAndPassage = (uint)low | ((long)(uint)high << 8) | ((long)(uint)passage << 16);
    return IdDerivation.Derive(PrepData.SeedGraph, SaltEdge, pairAndPassage);
  }

  #endregion

  #region Obstacle pass

  /// <summary>
  /// Obstacle pass: guards cuts of the chain with solution-locked passages until complexity
  /// is spent or every cut is saturated.
  /// </summary>
  /// <remarks>
  /// <para>An obstacle at target node T guards the cut between chain positions T-1 and T: every
  /// relationship from a node before T to a node at or after T. Guarding only the passages into
  /// T would leak twice - a skip over T jumps past it, and since passages are bidirectional, a
  /// player behind T walks back into T through its unguarded outgoing passages.</para>
  /// <para>One obstacle per iteration, up to <paramref name="complexity"/> iterations:</para>
  /// <list type="number">
  /// <item>Among all nodes but the first whose cut still has capacity (see
  /// <see cref="FindObstacleTargets"/>), one target is picked uniformly. The node right after
  /// the start is a last resort (<see cref="DropNodeAfterStartUnlessLast"/>).</item>
  /// <item>A new solution POI is created and placed by <see cref="PickSolutionNode"/>, so it
  /// is most likely right before the guarded passage and falls off with distance up to
  /// <see cref="CnfGraphBuilderLinear.MaxConditionDistance"/>.</item>
  /// <item>Every relationship crossing the cut gains the same new condition
  /// (<see cref="EnConditionType.ReqSolution"/> pointing at that POI). Direct entries from
  /// the chain predecessor always do; each skip relationship stays unguarded with
  /// <see cref="CnfGraphBuilderLinear.ChanceObstacleBypass"/>, a rare deliberate bypass.</item>
  /// </list>
  /// <para>A skip relationship crossing several guarded cuts collects several conditions (a
  /// door with several locks). Once no cut with capacity remains, excess complexity is
  /// discarded silently - complexity is a soft constraint, just like connectivity. Guaranteed
  /// solvable: a solution always lands at or before the chain predecessor of its guarded node,
  /// and the solutions of earlier cuts land earlier still, so the chain reaches each solution
  /// before its guarded passages are needed.</para>
  /// </remarks>
  /// <param name="complexity">Requested number of obstacles, from <c>CnfGraph.Complexity</c>.</param>
  /// <param name="nodeIds">Node identifiers in chain order.</param>
  private void AddObstacles(int complexity, Guid[] nodeIds)
  {
    var size = nodeIds.Length;
    var chainIndices = new Dictionary<Guid, int>(size);
    for (var index = 0; index < size; index++) chainIndices[nodeIds[index]] = index;

    var added = 0;
    while (added < complexity)
    {
      var targets = FindObstacleTargets(size, chainIndices);
      if (targets.Count == 0) break;
      DropNodeAfterStartUnlessLast(targets);

      var target = Random.Pick(targets);

      // One new solution per obstacle, placed at or before the guarded node's chain predecessor.
      var solutionPoi = new LilPoi
      {
        Id = IdDerivation.Derive(PrepData.SeedGraph, SaltSolutionPoi, added), // Unique per obstacle.
        Type = EnPoiType.Solution,
      };
      Graph.Nodes[PickSolutionNode(target - 1)].Pois.Add(solutionPoi);

      // Every relationship crossing the cut gets the same condition, except for rare bypasses.
      var condition = new LilCondition
      {
        Type = EnConditionType.ReqSolution,
        RequiresPoi = solutionPoi.Id,
      };
      foreach (var edge in Graph.Edges)
      {
        var from = chainIndices[edge.From];
        var to = chainIndices[edge.To];
        if (!CrossesCut(from, to, target)) continue;

        // Roll only for skips, so graphs without them keep their random stream.
        var bypass = !IsAdjacentEntry(from, to, target) && Random.NextBool(_config.ChanceObstacleBypass);
        if (!bypass) edge.Conditions.Add(condition);
      }

      added++;
    }
  }

  /// <summary>Chain index of the node right after the start node.</summary>
  private const int NodeAfterStart = 1;

  /// <summary>
  /// Removes the node right after the start from the targets while any other target is left.
  /// </summary>
  /// <remarks>
  /// Its cut leaves only the start node in front of the guarded passage, so the solution would
  /// always lie in the start node next to its own door - a lock without a search. It stays
  /// available as the last resort, so Complexity is not wasted on tiny chains.
  /// </remarks>
  /// <param name="targets">Target chain indices in ascending order; not empty. Changed in place.</param>
  private static void DropNodeAfterStartUnlessLast(List<int> targets)
  {
    if (targets.Count > 1 && targets[0] == NodeAfterStart) targets.RemoveAt(0);
  }

  /// <summary>
  /// Collects all nodes but the first whose cut still has room for one more condition: no
  /// relationship crossing it has reached <see cref="CnfGraphBuilderLinear.MaxConditionPerRel"/>.
  /// </summary>
  /// <remarks>A single full relationship saturates the whole cut, so the hard cap holds even
  /// for skip relationships that collect conditions from several cuts.</remarks>
  /// <param name="size">Total number of nodes.</param>
  /// <param name="chainIndices">Chain index of every builder node, by identifier.</param>
  /// <returns>Target node indices in ascending chain order; empty when everything is saturated.</returns>
  private List<int> FindObstacleTargets(int size, Dictionary<Guid, int> chainIndices)
  {
    var targets = new List<int>(size - 1);
    for (var target = 1; target < size; target++)
    {
      var eligible = true;
      foreach (var edge in Graph.Edges)
      {
        if (!CrossesCut(chainIndices[edge.From], chainIndices[edge.To], target)) continue;
        if (edge.Conditions.Count >= _config.MaxConditionPerRel)
        {
          eligible = false;
          break;
        }
      }

      if (eligible) targets.Add(target);
    }

    return targets;
  }

  /// <summary>
  /// Checks whether a relationship crosses the cut in front of the target, i.e. links a node
  /// before the target to the target or a node after it.
  /// </summary>
  /// <param name="from">Chain index of the earlier endpoint; Linear relationships always point forward.</param>
  /// <param name="to">Chain index of the later endpoint.</param>
  /// <param name="target">Chain index of the guarded node.</param>
  /// <returns>True when the relationship crosses the cut.</returns>
  private static bool CrossesCut(int from, int to, int target)
  {
    return from < target && to >= target;
  }

  /// <summary>
  /// Checks whether a relationship is a direct entry into the target from its chain
  /// predecessor - the skeleton passage or its parallel extra.
  /// </summary>
  /// <param name="from">Chain index of the earlier endpoint.</param>
  /// <param name="to">Chain index of the later endpoint.</param>
  /// <param name="target">Chain index of the guarded node.</param>
  /// <returns>True for a direct entry; false for a skip relationship.</returns>
  private static bool IsAdjacentEntry(int from, int to, int target)
  {
    return from == target - 1 && to == target;
  }

  /// <summary>
  /// Picks the node holding the solution for a passage guarded at the given source node,
  /// weighted linearly by distance: the source node itself counts
  /// <see cref="CnfGraphBuilderLinear.MaxConditionDistance"/> + 1, each node further back one less, so the node
  /// facing the guarded passage is the most likely and likelihood falls with distance. See
  /// <see cref="FalloffWeight"/>.
  /// </summary>
  /// <remarks>Deterministic for the same generator state; candidates are enumerated backward
  /// in chain order. The walk stops at the first node, so small chains simply lose the far
  /// candidates.</remarks>
  /// <param name="nearestSource">Index of the guarded passage's chain predecessor.</param>
  /// <returns>Index of the chosen solution node.</returns>
  private int PickSolutionNode(int nearestSource)
  {
    var nodes = new List<int>();
    var weights = new List<int>();
    for (var distance = 0; nearestSource - distance >= 0 && distance <= _config.MaxConditionDistance; distance++)
    {
      nodes.Add(nearestSource - distance);
      weights.Add(FalloffWeight(_config.MaxConditionDistance, distance));
    }

    return EvalWeights.Pick(Random, nodes, weights);
  }

  /// <summary>
  /// Linear falloff weight shared by the target and solution pickers: distance 0 weighs
  /// <paramref name="maxDistance"/> + 1, each step further one less, down to 1 at
  /// <paramref name="maxDistance"/>.
  /// </summary>
  /// <param name="maxDistance">Largest allowed distance; not negative.</param>
  /// <param name="distance">Distance of the candidate, from 0 to <paramref name="maxDistance"/>.</param>
  /// <returns>Positive pick weight.</returns>
  private static int FalloffWeight(int maxDistance, int distance)
  {
    return maxDistance + 1 - distance;
  }

  #endregion
}
