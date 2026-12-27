namespace LostInLimbo.LevelGen.SeedSweep.Data;

/// <summary>
/// Everything measured for one run: props, resolved config values, timing, graph and map metrics, errors and warnings.
/// </summary>
/// <remarks>
/// Mutable so the runner and analyzer can fill it step by step. Every settable public property
/// becomes one CSV column, in declaration order; <see cref="Issues"/> and <see cref="Warnings"/>
/// follow as the last two columns.
/// </remarks>
internal sealed class RunRecord
{
  #region Props and config

  /// <summary>Absolute run index; -1 for an explicit text seed.</summary>
  public int Index { get; set; }
  /// <summary>Difficulty prop.</summary>
  public int Difficulty { get; set; }
  /// <summary>Many-themes prop.</summary>
  public bool ManyThemes { get; set; }
  /// <summary>Text seed prop.</summary>
  public string Seed { get; set; } = "";
  /// <summary>Resolved number of ordinary nodes.</summary>
  public int Size { get; set; }
  /// <summary>Resolved number of extra (non-tree) passages.</summary>
  public int Connectivity { get; set; }
  /// <summary>Resolved number of obstacles.</summary>
  public int Complexity { get; set; }
  /// <summary>Graph builder name.</summary>
  public string Builder { get; set; } = "";
  /// <summary>
  /// Map builder of the root area, first letter upper case (e.g. <c>Placeholder</c>); empty when the map was not
  /// analyzed, <c>none</c> when the root area names no builder.
  /// </summary>
  public string MapBuilder { get; set; } = "";
  /// <summary>Requested secret node amount.</summary>
  public int SecretAmount { get; set; }
  /// <summary>Requested mandatory goal amount.</summary>
  public int GoalAmount { get; set; }
  /// <summary>Requested optional goal amount.</summary>
  public int OptGoalAmount { get; set; }
  /// <summary>Requested style group count.</summary>
  public int GroupCount { get; set; }
  /// <summary>Number of distinct RelSize steps the config allows; 1 means a single size by design.</summary>
  public int RelSizeSteps { get; set; }

  #endregion

  #region Run

  /// <summary>
  /// Final generation status: name of the library's <c>EnGenResult</c>, <c>Timeout</c> when the harness gave up, or
  /// <c>Exception</c> when the run threw before the library reported a result.
  /// </summary>
  public string Status { get; set; } = "";
  /// <summary>
  /// Generation time reported by the library (<c>GenerationStatus.Elapsed</c>), in milliseconds.
  /// Exact, without polling delay; the time of the first generation only (not the determinism rerun).
  /// Cumulative over all executions of a step-by-step run; excludes the library's world publish copies.
  /// </summary>
  public double GenerationMs { get; set; }
  /// <summary>
  /// Wall time of the whole generation as the harness sees it, in milliseconds: status polling and every copy the
  /// library or <c>World()</c> makes included. Close to generation time for fast runs (the loop spins at first); runs
  /// longer than the spin phase pick up a sleep delay of usually 1-2 ms, more when the CPU is busy. After a timeout it
  /// includes the wait for the canceled run to stop. Kept for comparison.
  /// </summary>
  public double WallMs { get; set; }
  /// <summary>
  /// Position of this run among all runs (warm-up included) executed on its harness thread in
  /// this process; 1 = the thread's first run.
  /// </summary>
  public int ThreadRunOrdinal { get; set; }
  /// <summary>
  /// Methods the JIT compiled while this run was generated. Process-wide: in parallel sweeps it
  /// may include compilation triggered by concurrent runs.
  /// </summary>
  public long JitMethods { get; set; }
  /// <summary>
  /// Highest garbage-collection generation collected while this run was generated; -1 when none.
  /// Process-wide, like <see cref="JitMethods"/>.
  /// </summary>
  public int GcGeneration { get; set; } = -1;
  /// <summary>
  /// Kilobytes (1024 bytes) allocated while this run was generated (see <see cref="GenerationOutcome.AllocatedBytes"/>).
  /// Process-wide, like <see cref="JitMethods"/>: exact only with <c>--parallel 1</c>.
  /// </summary>
  public double AllocatedKb { get; set; }
  /// <summary>
  /// Generator executions of this run (see <see cref="GenerationOutcome.Executions"/>): 1 for the <c>all</c> run kind,
  /// one per <c>Start</c> or <c>Resume</c> for <c>area</c> and <c>step</c>.
  /// </summary>
  public int Executions { get; set; }

  #endregion

  #region Graph metrics

  /// <summary>All nodes, including secret ones.</summary>
  public int Nodes { get; set; }
  /// <summary>Secret nodes.</summary>
  public int SecretNodes { get; set; }
  /// <summary>All passages.</summary>
  public int Edges { get; set; }
  /// <summary>Secret passages.</summary>
  public int SecretEdges { get; set; }
  /// <summary>One-way passages.</summary>
  public int OneWayEdges { get; set; }
  /// <summary>Ordinary passages beyond a spanning tree: <c>(Edges - SecretEdges) - (Size - 1)</c>.</summary>
  public int ExtraEdges { get; set; }
  /// <summary>Solution POIs (one per obstacle).</summary>
  public int Solutions { get; set; }
  /// <summary>Mandatory goal POIs.</summary>
  public int Goals { get; set; }
  /// <summary>Optional goal POIs.</summary>
  public int OptGoals { get; set; }
  /// <summary>Ordinary nodes without any goal POI, after placement.</summary>
  public int FreeNodes { get; set; }
  /// <summary>Mandatory goals on the start or exit node.</summary>
  public int GoalsOnStartExit { get; set; }
  /// <summary>Optional goals on the start or exit node.</summary>
  public int OptGoalsOnStartExit { get; set; }
  /// <summary>Solutions in the start node.</summary>
  public int SolutionsInStart { get; set; }
  /// <summary>Mandatory goals whose node also holds a solution.</summary>
  public int GoalsWithSolution { get; set; }
  /// <summary>Start and exit are in the same node.</summary>
  public bool SharedStartExit { get; set; }
  /// <summary>Exit is reachable holding no solution (secret passages count).</summary>
  public bool ExitOpen { get; set; }
  /// <summary>Exit is reachable holding no solution over ordinary passages only.</summary>
  public bool ExitOpenNoSecret { get; set; }
  /// <summary>Mandatory goals reachable holding no solution.</summary>
  public int GoalsOpen { get; set; }
  /// <summary>Share of nodes reachable holding no solution.</summary>
  public double OpenReachShare { get; set; }
  /// <summary>Conditioned one-way passages that are not secret.</summary>
  public int ConditionedOneWayNonSecret { get; set; }
  /// <summary>Solutions whose node is an endpoint of a passage they unlock.</summary>
  public int KeyNextToDoor { get; set; }
  /// <summary>Like <see cref="KeyNextToDoor"/>, with the solution in the start node.</summary>
  public int KeyAtStartDoor { get; set; }
  /// <summary>Passages with at least one condition.</summary>
  public int ConditionedEdges { get; set; }
  /// <summary>Highest condition count on one passage.</summary>
  public int MaxConditionsPerEdge { get; set; }
  /// <summary>Passages with more than one condition.</summary>
  public int StackedEdges { get; set; }
  /// <summary>Conditioned one-way passages.</summary>
  public int ConditionedOneWay { get; set; }
  /// <summary>Conditioned secret passages.</summary>
  public int ConditionedSecret { get; set; }
  /// <summary>Solutions no passage requires.</summary>
  public int OrphanSolutions { get; set; }
  /// <summary>Solutions whose absence (holding all others) changes no reach: bypassed locks.</summary>
  public int UselessObstacles { get; set; }
  /// <summary>Distinct style groups, a missing group counted as one.</summary>
  public int DistinctGroups { get; set; }
  /// <summary>Nodes without a style group.</summary>
  public int NullGroupNodes { get; set; }
  /// <summary>Smallest node RelSize.</summary>
  public int RelSizeMin { get; set; }
  /// <summary>Largest node RelSize.</summary>
  public int RelSizeMax { get; set; }

  #endregion

  #region Map metrics

  /// <summary>Largest X size of a live space's bounds, in cells (each space has its own frame).</summary>
  public int MapSizeX { get; set; }
  /// <summary>Largest Y size of a live space's bounds, in cells.</summary>
  public int MapSizeY { get; set; }
  /// <summary>Largest Z size of a live space's bounds, in cells.</summary>
  public int MapSizeZ { get; set; }
  /// <summary>Live spaces; 0 when the map was not analyzed (no live space).</summary>
  public int MapSpaces { get; set; }
  /// <summary>Live map areas, every state; 0 when the map was not analyzed.</summary>
  public int MapAreas { get; set; }
  /// <summary>Chunks of live spaces holding a cell that is not empty or is owned.</summary>
  public int MapChunks { get; set; }
  /// <summary>Owned cells (owner other than 0) of live spaces.</summary>
  public int MapCellsOwned { get; set; }
  /// <summary>
  /// Non-solid cells of live spaces in use: a face that is not open on any of their six sides (so a wall counts for
  /// both cells it lies between), a feature cell, or in the footprint of a live entity other than a reservation.
  /// </summary>
  public int MapCellsInUse { get; set; }
  /// <summary>Non-solid cells with a floor: their −Z face blocks movement, or the cell below is solid.</summary>
  public int MapSurface { get; set; }
  /// <summary>
  /// Surface cells where a player 2 cells high fits: the cell above is not solid, the face between them does not
  /// block movement, and neither cell lies in the footprint of a live Body prop.
  /// </summary>
  public int MapSurfaceWalkable { get; set; }
  /// <summary>Live map entities, reservations included.</summary>
  public int MapEntities { get; set; }
  /// <summary>Realization pieces.</summary>
  public int MapPieces { get; set; }
  /// <summary>Things a room of its kind needs, such as a toilet, that found no place.</summary>
  public long FixturesLeftOut { get; set; }
  /// <summary>Plans given up for a simpler one because the graph didn't fit.</summary>
  public long GraphFallbacks { get; set; }
  /// <summary>Connections of the graph made by a portal because no real way fit.</summary>
  public long PortalFallbacks { get; set; }

  #endregion

  /// <summary>Errors found in this run; empty for a clean run.</summary>
  public List<string> Issues { get; } = [];

  /// <summary>Whether this run has errors (any <see cref="Issues"/>). Get-only, so not a CSV column.</summary>
  public bool HasErrors => Issues.Count > 0;

  /// <summary>Warnings found in this run (e.g. validator warnings); never make the run fail.</summary>
  public List<string> Warnings { get; } = [];

  /// <summary>
  /// Backing field of <see cref="Generated"/>. Needed because a property with a setter, even a private one, would become
  /// a CSV column.
  /// </summary>
  private bool _generated;

  /// <summary>
  /// True when the run produced a world, which was then analyzed. Get-only, so it is not a CSV
  /// column; set through <see cref="MarkGenerated"/>.
  /// </summary>
  public bool Generated => _generated;

  /// <summary>Marks the run as generated successfully; called right before its world is analyzed.</summary>
  internal void MarkGenerated() => _generated = true;

  /// <summary>Records an error.</summary>
  /// <param name="message">Error description.</param>
  public void Error(string message) => Issues.Add(message);

  /// <summary>Records a warning.</summary>
  /// <param name="message">Warning description.</param>
  public void Warn(string message) => Warnings.Add(message);

  /// <summary>Short identification for report examples, e.g. <c>#12 d5 Simple S7</c>.</summary>
  public string Label => $"#{Index} d{Difficulty} {Builder} S{Size}";
}
