using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Internal.Generator.Graph;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Generator.Prepass;
using LostInLimbo.LevelGen.Internal.Status;
using LostInLimbo.LevelGen.Internal.Status.Data;

namespace LostInLimbo.LevelGen.Internal.Generator;

/// <summary>
/// <para>Main class managing the entire generation and its passes. Should be run in its own thread.</para>
/// <para>Updates the status during execution, so the consumer can show progress.</para>
/// </summary>
/// <remarks>
/// Prepass, graph and finalization each complete within a single execution; the map
/// phase advances one map builder step at a time (see <see cref="MainLoop"/>).
/// Mutates its world in place on the worker thread; the live instance never leaves the worker:
/// terminal publishes pair a frozen deep copy of it with a <see cref="EnGenResult.Paused"/>,
/// <see cref="EnGenResult.Finished"/> or <see cref="EnGenResult.ValidationError"/> status in
/// the store (the validation copy exposes the rejected graph for debugging), and every other
/// outcome pairs with no world at all (see <see cref="PublishTerminal"/>).
/// </remarks>
internal sealed class LevelGenerator
{
  #region State

  /// <summary>Kind of run. Mutated only between runs via <see cref="SetRunKind"/>.</summary>
  private EnRunKind _enRunKind;
  /// <summary>Configuration data for level generation.</summary>
  private readonly CnfLevelGeneration _config;
  /// <summary>Preparatory data based on config.</summary>
  private PrepData? _prepData;
  /// <summary>Shared, thread-safe status sink owned by the API layer.</summary>
  private readonly GenerationStatusStore _statusStore;

  /// <summary>World: partial or complete result of generation. Only a frozen deep copy of it
  /// reaches consumers, through <see cref="PublishTerminal"/>; the live instance stays on the
  /// worker thread for the whole lifetime of the run.</summary>
  private readonly LilWorld _world;

  /// <summary>
  /// Serializes pause requests against terminal publishes, so <see cref="TryRequestPause"/>
  /// never accepts a request for a run that has already committed to a terminal state, and
  /// the pause flag is always consumed together with that commit.
  /// </summary>
  private readonly object _pauseGate = new();

  /// <summary>
  /// Pause request flag. Written and consumed under <see cref="_pauseGate"/>; read without the
  /// gate at step boundaries, so it is volatile.
  /// </summary>
  private volatile bool _pauseRequested;

  /// <summary>
  /// Every issue reported by the validators of this generator, in reporting order. An error
  /// stops the current run (see <see cref="_validationFailed"/>). Never cleared: graph
  /// validation does not run again after a resume, so its warnings must survive it, and a
  /// validation error is terminal (a fresh start creates a new generator). Worker-thread only.
  /// </summary>
  private readonly List<LilIssue> _validationIssues = [];

  /// <summary>
  /// Immutable snapshot of <see cref="_validationIssues"/> handed to published statuses
  /// (see <see cref="GenerationStatus.ValidationIssues"/>). Refreshed by <see cref="AddValidationResult"/>.
  /// </summary>
  private IReadOnlyList<LilIssue> _validationIssuesSnapshot = [];

  /// <summary>True once a validator reported an error; the run then ends with <see cref="EnGenResult.ValidationError"/>.</summary>
  private bool _validationFailed;

  /// <summary>
  /// Last overall completion published by this generator (see <see cref="GenerationStatus.Completion"/>).
  /// Worker-thread only. Survives between runs of the same generator, so a resumed run starts
  /// from the progress its predecessor reached.
  /// </summary>
  private float _completion;

  /// <summary>
  /// Processing time of this generator (see <see cref="GenerationStatus.Elapsed"/>). Started at
  /// the beginning of <see cref="Execute"/> and stopped in <see cref="PublishTerminal"/>, so it
  /// accumulates over resumed runs and skips paused time. Diagnostic only: it never influences
  /// generated data. Worker-thread only; consecutive runs are ordered by the session's claim.
  /// </summary>
  private readonly Stopwatch _stopwatch = new();

  /// <summary>
  /// Highest map-phase fraction published so far; map progress is never published lower than this, even
  /// across pause and resume (builders' estimates may drop when new areas are planned).
  /// </summary>
  private float _mapFraction;

  /// <summary>
  /// Test-only hook invoked at every step boundary after the pause check and before the token check - the
  /// window in which a cancellation may still be overridden by a pause. Null in production.
  /// </summary>
  internal Action? StopCheckTestHook { get; set; }

  /// <summary>
  /// World seed of this generator's run, reported in every status it publishes
  /// (see <see cref="GenerationStatus.Seed"/>).
  /// </summary>
  internal long Seed => _config.General.Seed;

  #endregion

  #region Lifecycle and run control

  /// <summary>
  /// Prepares the level generator. Assumes the API layer already checked the config
  /// (see <see cref="CnfLevelGeneration.Validate"/>) and that the catalog fits it, before the run was claimed.
  /// </summary>
  /// <param name="enRunKind">The kind of run.</param>
  /// <param name="config">Configuration data for level generation. Must not be <see langword="null"/> and must be valid.</param>
  /// <param name="catalog">Theme catalog of the world (<see cref="LilWorldMeta.Catalog"/>).</param>
  /// <param name="statusStore">Store receiving status snapshots during execution.</param>
  /// <param name="runId">Id of the run, stored in <see cref="LilWorld.RunId"/> and never read; at least 1.</param>
  /// <param name="props">Properties the config was generated from, stored in <see cref="LilWorldMeta.Props"/> and never
  /// read; may be <see langword="null"/>.</param>
  /// <exception cref="ArgumentNullException">Catalog or status store is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="runId"/> is below 1.</exception>
  public LevelGenerator(
    EnRunKind enRunKind, CnfLevelGeneration config, ThmCatalog catalog, GenerationStatusStore statusStore, long runId = 1, PropMain? props = null)
    : this(new LilWorld { Meta = new LilWorldMeta { Props = props, Config = config, Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog)) } },
      enRunKind, config, statusStore, runId)
  {
  }

  /// <summary>Prepares a generator over the given world; shared by a new and a restored run.</summary>
  /// <param name="world">World to generate; owned by this generator from now on.</param>
  /// <param name="enRunKind">The kind of run.</param>
  /// <param name="config">Valid configuration.</param>
  /// <param name="statusStore">Store receiving status snapshots during execution.</param>
  /// <param name="runId">Id of the run; at least 1.</param>
  private LevelGenerator(LilWorld world, EnRunKind enRunKind, CnfLevelGeneration config, GenerationStatusStore statusStore, long runId)
  {
    if (statusStore is null) throw new ArgumentNullException(nameof(statusStore));
    if (runId < 1) throw new ArgumentOutOfRangeException(nameof(runId), runId, "Run id must be at least 1.");
    _world = world;
    _world.RunId = runId;

    _enRunKind = enRunKind;
    _config = config;
    _statusStore = statusStore;
  }

  /// <summary>
  /// Creates a generator that continues a partial world, in the state in which the generator that made the world paused.
  /// </summary>
  /// <remarks>
  /// Everything a generator holds besides its world is found again: the prepass data (its generator is deterministic),
  /// the progress and the graph warnings. The elapsed time starts at zero. Publishes nothing
  /// (see <see cref="CreatePausedSnapshot"/>); the kind of the run is set when it is resumed.
  /// </remarks>
  /// <param name="world">Private copy of a world that passed <see cref="WorldRestoreCheck"/>; owned by the generator from now on.</param>
  /// <param name="graphWarnings">Warnings of that check.</param>
  /// <param name="statusStore">Store receiving status snapshots during execution.</param>
  /// <param name="runId">Id of the run; at least 1.</param>
  /// <returns>The generator, ready to be executed.</returns>
  internal static LevelGenerator Restore(LilWorld world, IReadOnlyList<LilIssue> graphWarnings, GenerationStatusStore statusStore, long runId)
  {
    var config = world.Meta.Config ?? throw new ArgumentException("The world has no configuration.", nameof(world));
    var generator = new LevelGenerator(world, EnRunKind.All, config, statusStore, runId);
    if (world.Phase > EnPhase.Prepass) generator._prepData = new PrepassGenerator(config).Create();
    generator.AddValidationResult(LilResult.FromIssues(graphWarnings));
    if (world.Phase == EnPhase.Map) generator._mapFraction = generator.NewMapGenerator().EstimateProgress();
    generator._completion = GenerationProgress.Compute(world.Phase, world.Phase == EnPhase.Map ? generator._mapFraction : 0f);
    return generator;
  }

  /// <summary>
  /// The snapshot of this generator while it is paused: its status and a copy of its world. Must only be called while
  /// it isn't running.
  /// </summary>
  /// <returns>The snapshot to publish.</returns>
  internal GenerationSnapshot CreatePausedSnapshot() => new(BuildStatus(EnGenResult.Paused), WorldCopy.Copy(_world));

  /// <summary>
  /// Sets the kind of the next run. Called by the API layer when resuming a paused generation
  /// with a different run kind than the original run used. Must only be called after the run
  /// has been claimed, so no other thread can be executing this generator at the time.
  /// </summary>
  /// <param name="enRunKind">The kind of run.</param>
  internal void SetRunKind(EnRunKind enRunKind)
  {
    _enRunKind = enRunKind;
  }

  /// <summary>
  /// Requests that the currently running execution stop at its next step boundary and report
  /// <see cref="EnGenResult.Paused"/>. Called by the API layer on the consumer's thread while
  /// the worker thread is inside <see cref="Execute"/>.
  /// </summary>
  /// <remarks>
  /// Pause has precedence over cancellation: when both a pause and a cancellation are pending
  /// at a checkpoint, the run reports <see cref="EnGenResult.Paused"/> and keeps the partial
  /// world. It never rewrites <see cref="EnGenResult.Error"/> or
  /// <see cref="EnGenResult.Finished"/>: a failed run has no work to pause, and a run that
  /// completed its final step before observing the request finishes normally.
  /// </remarks>
  /// <returns>
  /// <see langword="true"/> if a run was in flight and the request was accepted;
  /// <see langword="false"/> if no run is running (already finished, paused, canceled,
  /// failed, or never started), so there is nothing to pause.
  /// </returns>
  internal bool TryRequestPause()
  {
    lock (_pauseGate)
    {
      // Re-check under the gate: a run that committed to a terminal state while we waited
      // for the gate can no longer observe this request, so it must not be acknowledged.
      if (_statusStore.Current.Result != EnGenResult.Running) return false;

      _pauseRequested = true;
      return true;
    }
  }

  /// <summary>
  /// Puts back the paused state after a resume that claimed the run but could not launch it.
  /// </summary>
  /// <remarks>
  /// Must only be called while the run is claimed and no worker was started, so nothing changed
  /// in this generator since it paused. A pause requested in between is dropped: the run is
  /// paused, and the request must not stop the next resume.
  /// </remarks>
  /// <param name="paused">Snapshot that the claim of the resume replaced.</param>
  /// <param name="reason">Why the launch failed; reported in <see cref="GenerationStatus.Error"/>.</param>
  internal void RestorePaused(GenerationSnapshot paused, Exception reason)
  {
    lock (_pauseGate)
    {
      _pauseRequested = false;
      _statusStore.Publish(paused.Status with { Error = reason }, paused.World);
    }
  }

  #endregion

  #region Status publishing

  /// <summary>
  /// Publishes a <see cref="EnGenResult.Running"/> status with the overall completion of the
  /// given position in the run (see <see cref="GenerationProgress"/>).
  /// </summary>
  /// <remarks>
  /// Needs no <see cref="_pauseGate"/>: it is only called from the worker thread while the run
  /// is executing, so the published result stays <see cref="EnGenResult.Running"/> and
  /// <see cref="TryRequestPause"/> (which only reads the result) is unaffected. The API layer
  /// publishes only before the worker starts or after it ends, never concurrently with it.
  /// </remarks>
  /// <param name="phase">Phase the run is in.</param>
  /// <param name="phaseFraction">Progress within <paramref name="phase"/>, from 0.0 to 1.0.</param>
  private void PublishProgress(EnPhase phase, float phaseFraction)
  {
    _completion = GenerationProgress.Compute(phase, phaseFraction);
    _statusStore.Publish(BuildStatus(EnGenResult.Running));
  }

  /// <summary>
  /// Builds a status snapshot of this run with the current completion, validation issues and
  /// elapsed time; shared by the progress, start and terminal publishes.
  /// </summary>
  /// <param name="result">Result to report.</param>
  /// <param name="error">Exception to attach; only set for <see cref="EnGenResult.Error"/>.</param>
  /// <returns>The status to publish.</returns>
  private GenerationStatus BuildStatus(EnGenResult result, Exception? error = null)
  {
    return new GenerationStatus
    {
      Result = result,
      Seed = Seed,
      Completion = _completion,
      Error = error,
      ValidationIssues = _validationIssuesSnapshot,
      Elapsed = _stopwatch.Elapsed,
    };
  }

  /// <summary>
  /// Publishes a terminal status snapshot for a run that is no longer executing, consuming any
  /// pending pause request. A canceled run ends through <see cref="TryPublishCanceled"/> instead.
  /// </summary>
  /// <remarks>
  /// Takes <see cref="_pauseGate"/> itself. The pause flag is cleared together with the publish, so a
  /// request accepted by <see cref="TryRequestPause"/> always belongs to the run that publishes next, and no
  /// stale pause leaks into a later run. Paused, finished and validation-failed results (see
  /// <see cref="EnGenResultExtensions.CarriesWorld"/>) carry a frozen deep copy of this generator's world into
  /// the store (see <see cref="WorldCopy"/>), so the live instance is never handed out and <c>World</c> reads
  /// status and world as one unit; every other result hides the world by pairing with <see langword="null"/>.
  /// <para>A finished run reports a completion of exactly 1.0; every other result keeps the
  /// last completion reached (see <see cref="_completion"/>), so progress stops where the run stopped.</para>
  /// <para>Every result carries the validation issues collected so far (see <see cref="_validationIssues"/>).</para>
  /// </remarks>
  /// <param name="result">Terminal result to publish.</param>
  /// <param name="error">Exception to attach when publishing <see cref="EnGenResult.Error"/>.</param>
  private void PublishTerminal(EnGenResult result, Exception? error = null)
  {
    // Stop first: the elapsed time covers generation, not the world copy below.
    _stopwatch.Stop();
    lock (_pauseGate)
    {
      // A pending pause never changes these results: a validation failure reports its graph,
      // not a pause, and a failure or completion has no work to pause.
      _pauseRequested = false;
      if (result == EnGenResult.Finished) _completion = 1.0f;
      var world = result.CarriesWorld() ? WorldCopy.Copy(_world) : null;
      _statusStore.Publish(BuildStatus(result, error), world);
    }
  }

  /// <summary>
  /// Ends the run as <see cref="EnGenResult.Cancelled"/> (without a world), unless a pause is pending.
  /// </summary>
  /// <remarks>
  /// The only place that decides between pause and cancellation once a cancellation was seen. The
  /// decision is final: after true, <see cref="TryRequestPause"/> refuses; after false, the pause
  /// request stays pending until <see cref="PublishTerminal"/> consumes it.
  /// </remarks>
  /// <returns>
  /// True if the run was published as canceled; false if a pause takes precedence, so nothing was
  /// published and the caller must end the run as <see cref="EnGenResult.Paused"/>.
  /// </returns>
  private bool TryPublishCanceled()
  {
    lock (_pauseGate)
    {
      if (_pauseRequested) return false;

      _stopwatch.Stop();
      _statusStore.Publish(BuildStatus(EnGenResult.Cancelled));
      return true;
    }
  }

  #endregion

  #region Execution

  /// <summary>
  /// Starts or resumes generation.
  /// </summary>
  /// <remarks>
  /// A caught exception does not propagate: this method is meant to run on a background thread,
  /// where an unhandled exception would terminate the host process. Instead the failure is
  /// reported through the status store as <see cref="EnGenResult.Error"/> with the exception
  /// captured in <see cref="GenerationStatus.Error"/>.
  /// <para>
  /// A failed graph validation is not an exception: it ends the run as
  /// <see cref="EnGenResult.ValidationError"/> with the issues in
  /// <see cref="GenerationStatus.ValidationIssues"/> and the built graph published alongside it,
  /// so a consumer can inspect the rejected graph (see <see cref="RunGraph"/>).
  /// </para>
  /// <para>
  /// Cancellation is not a failure: when <paramref name="cancellationToken"/> is canceled, the run
  /// stops at its next checkpoint and reports <see cref="EnGenResult.Cancelled"/> with a
  /// <see langword="null"/> error instead. An explicit pause request (see
  /// <see cref="TryRequestPause"/>) has precedence over cancellation: a run with both pending
  /// reports <see cref="EnGenResult.Paused"/> and keeps its partial world.
  /// </para>
  /// <para>
  /// Progress: <see cref="GenerationStatus.Completion"/> is republished at every phase
  /// transition and after every map step, weighted per phase (see <see cref="GenerationProgress"/>).
  /// It never decreases within a run and a resumed run starts where the previous one stopped.
  /// </para>
  /// </remarks>
  /// <param name="cancellationToken">
  /// Token governing this run. Checked before generation starts, at step boundaries, inside
  /// the graph phase (between and within its passes, see <see cref="GraphGenerator.Execute"/>)
  /// and inside map validation - a running map step is never interrupted.
  /// </param>
  public void Execute(CancellationToken cancellationToken = default)
  {
    _stopwatch.Start();
    // A resumed run continues from the progress (and elapsed time) the previous run of this
    // generator reached, and keeps the validation warnings reported so far.
    _statusStore.Publish(BuildStatus(EnGenResult.Running));
    try
    {
      EnGenResult genResult;
      try
      {
        // First checkpoint: a token canceled before the run got going ends it right away.
        cancellationToken.ThrowIfCancellationRequested();
        genResult = RunGeneration(cancellationToken);
      }
      catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
      {
        // Only our own token maps to Canceled; an unrelated OperationCanceledException
        // still falls through to the generic handler below and reports an error.
        if (TryPublishCanceled()) return;

        // A pause takes precedence, so the world gets published: realize it like any other stop in the map phase.
        if (_world.Phase == EnPhase.Map) NewMapGenerator().Realize();
        genResult = EnGenResult.Paused;
      }
      PublishTerminal(genResult); // Finished, Paused or ValidationError here.
    }
    catch (Exception exception)
    {
      PublishTerminal(EnGenResult.Error, exception);
    }
  }

  /// <summary>
  /// Runs the generation passes in order: prepass, graph, the map loop (one map builder step at a
  /// time, until the root builder reports the map complete), then finalization.
  /// </summary>
  /// <param name="cancellationToken">Token checked at every step boundary.</param>
  /// <returns>
  /// Generation result: Finished when all steps are done, Paused when the run stopped early
  /// (including the debug stop of <see cref="CnfDebug.EndAtPhase"/>), or ValidationError when
  /// validation failed.
  /// </returns>
  private EnGenResult RunGeneration(CancellationToken cancellationToken)
  {
    if (_config.Debug?.FailAtStart == true) throw new InvalidOperationException("Deliberate failure at start.");

    MainLoop(cancellationToken);

    // A validation failure ends the run with its dedicated result even when a pause request
    // or the end of a Step/Area run would otherwise stop the run at this boundary.
    if (_validationFailed) return EnGenResult.ValidationError;

    // Complete generation means the level is done; otherwise the run stopped early (a Step/Area
    // run did its work, or an explicit pause request) and can be resumed with remaining steps.
    return IsGenerationComplete() ? EnGenResult.Finished : EnGenResult.Paused;
  }

  /// <summary>
  /// Runs the phases in order, starting from the phase the world is in.
  /// </summary>
  /// <remarks>
  /// Each pass returns false to stop the run early: a pause request, a validation failure, or
  /// the debug stop of <see cref="CnfDebug.EndAtPhase"/> (see <see cref="CompletePhase"/>).
  /// </remarks>
  /// <param name="cancellationToken">Token checked at every step boundary.</param>
  private void MainLoop(CancellationToken cancellationToken)
  {
    if (!RunPrepass(cancellationToken)) return;
    if (!RunGraph(cancellationToken)) return;
    if (!RunMap(cancellationToken)) return;
    RunFinalization(cancellationToken);
  }

  #endregion

  #region Phases

  /// <summary>
  /// Step-boundary checkpoint shared by every phase: ends the run on a pending pause or a
  /// canceled token before the next step starts.
  /// </summary>
  /// <remarks>
  /// The pause is checked first, so a run with both pending stops as a pause here; a
  /// cancellation seen here or elsewhere still gives way to a pause requested before
  /// <see cref="TryPublishCanceled"/> ends the run.
  /// </remarks>
  /// <param name="cancellationToken">Token governing this run.</param>
  /// <returns>True when a pause is pending and the run should end.</returns>
  /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
  private bool StopRequested(CancellationToken cancellationToken)
  {
    // Pause checkpoint: a request pending before the next step starts ends the run.
    if (_pauseRequested) return true;
    StopCheckTestHook?.Invoke();
    // Cancellation checkpoint: a token canceled before the next step starts ends the run.
    cancellationToken.ThrowIfCancellationRequested();
    return false;
  }

  /// <summary>
  /// <para>Execute the prepass generator. This is considered a single step.</para>
  /// </summary>
  /// <returns>
  /// True if the run should continue, otherwise false: a pause was requested before the step
  /// started, or <see cref="CnfDebug.EndAtPhase"/> stops the run after this phase.
  /// </returns>
  private bool RunPrepass(CancellationToken cancellationToken)
  {
    // Are we in the correct phase?
    if (_world.Phase != EnPhase.Prepass) return true;
    // Pause or cancellation checkpoint before the next step starts.
    if (StopRequested(cancellationToken)) return false;

    PrepassGenerator prepassGenerator = new(_config);
    _prepData = prepassGenerator.Create();
    return CompletePhase(EnPhase.Prepass, EnPhase.Graph);
  }

  /// <summary>
  /// <para>Execute the graph generator. This is considered a single step.</para>
  /// </summary>
  /// <remarks>
  /// A validation failure does not throw: the graph is fully built at that point, so the step
  /// records the issues (see <see cref="_validationIssues"/>) and stops the run instead,
  /// letting <see cref="RunGeneration"/> report <see cref="EnGenResult.ValidationError"/> with
  /// the intact world for debugging.
  /// </remarks>
  /// <exception cref="InvalidOperationException">
  /// The graph build reported failure. The world's graph may be partially mutated at that
  /// point, so the run fails instead of pausing: the partial world is never published and
  /// the build is never re-run against the non-empty graph on resume.
  /// </exception>
  /// <returns>
  /// <see langword="true"/> to continue with the next phase; <see langword="false"/> when a
  /// pause was requested before the step started, when validation failed (the reason is
  /// kept in <see cref="_validationIssues"/>) or when <see cref="CnfDebug.EndAtPhase"/>
  /// stops the run after this phase. A failed build throws instead of returning
  /// <see langword="false"/>.
  /// </returns>
  private bool RunGraph(CancellationToken cancellationToken)
  {
    // Are we in the correct phase?
    if (_world.Phase != EnPhase.Graph) return true;
    // Pause or cancellation checkpoint before the next step starts.
    if (StopRequested(cancellationToken)) return false;

    GraphGenerator graphGenerator = new(_config, GetPrepData(), _world);
    PhaseRunResult result = graphGenerator.Execute(cancellationToken);
    if (!HandleBuildOutcome(result, EnPhase.Graph, validationAllowed: true)) return false; // Still on Graph phase.
    return CompletePhase(EnPhase.Graph, EnPhase.Map);
  }

  /// <summary>
  /// <para>Execute the map generator. This can and will take many steps.</para>
  /// </summary>
  /// <remarks>
  /// <para>
  /// Loops while generation is not complete yet (see <see cref="IsGenerationComplete"/>) and the
  /// run kind still allows more work (see <see cref="MayRunNextStep"/>): <see cref="EnRunKind.All"/> runs until
  /// generation completes, <see cref="EnRunKind.Area"/> until the area it started on is finished, and
  /// <see cref="EnRunKind.Step"/> runs at most one step per execution.
  /// </para>
  /// <para>
  /// Each loop first passes the step-boundary checkpoint (<see cref="StopRequested"/>: a pause
  /// request, then the token), and then calls the map generator to execute a single step.
  /// </para>
  /// <para>
  /// Every stop in the map phase realizes the map (<see cref="MapGenerator.Realize"/>): a pause, the end of the run
  /// kind's work or completion (before finalization validates it). A failed step or a cancellation does not; when a
  /// pause overrides the cancellation, <see cref="Execute"/> realizes instead.
  /// </para>
  /// </remarks>
  /// <exception cref="InvalidOperationException">
  /// The map build reported failure. The world's map may be partially mutated at that
  /// point, so the run fails instead of pausing: the partial world is never published and
  /// the build is never re-run against the non-empty map on resume.
  /// </exception>
  /// <returns>
  /// <see langword="true"/> to continue with the next phase - also when the world is not in
  /// the map phase, so the run skips this pass, and when the run kind's work ended before the map
  /// completed (the world stays in <see cref="EnPhase.Map"/>; the next pass then does nothing,
  /// so the run ends as paused); <see langword="false"/> when a pause was
  /// requested before the next step started (the world stays in
  /// <see cref="EnPhase.Map"/>) or when the map completed and <see cref="CnfDebug.EndAtPhase"/>
  /// stops the run after this phase. A failed build throws instead of returning
  /// <see langword="false"/>.
  /// </returns>
  private bool RunMap(CancellationToken cancellationToken)
  {
    // Are we in the correct phase?
    if (_world.Phase != EnPhase.Map) return true;

    // One generator (and so one editor) for the whole call: only its steps change the map until it returns.
    var mapGenerator = NewMapGenerator();
    var mayRunStep = true;
    var paused = false;
    while (mayRunStep && !mapGenerator.IsComplete())
    {
      // Pause or cancellation checkpoint before the next step starts.
      if (StopRequested(cancellationToken))
      {
        paused = true;
        break;
      }

      var areaId = mapGenerator.PendingAreaId();
      PhaseRunResult result = mapGenerator.ExecuteStep();
      // Map validation runs separately in Finalization, so a step never reports ValidationFailed.
      HandleBuildOutcome(result, EnPhase.Map, validationAllowed: false);

      mayRunStep = MayRunNextStep(areaId, mapGenerator.PendingAreaId());
      // Never publish a lower map fraction than before.
      _mapFraction = Math.Max(_mapFraction, mapGenerator.EstimateProgress());
      PublishProgress(EnPhase.Map, _mapFraction);
    }

    // Every stop realizes: a pause, the end of the run kind's work or a complete map.
    mapGenerator.Realize();
    if (paused) return false;
    if (mapGenerator.IsComplete()) return CompletePhase(EnPhase.Map, EnPhase.Finalization);
    return true;
  }

  /// <summary>
  /// Whether the run kind allows another map step in this execution, after a step that succeeded.
  /// </summary>
  /// <param name="areaBefore">Area pending before the step; null when the step built the root or had no area to work on.</param>
  /// <param name="areaAfter">Area pending after the step; null when none is.</param>
  /// <returns>
  /// Always for <see cref="EnRunKind.All"/>, never for <see cref="EnRunKind.Step"/>; for <see cref="EnRunKind.Area"/>
  /// while the step's area is still the pending one, so its builder needs more steps.
  /// </returns>
  private bool MayRunNextStep(int? areaBefore, int? areaAfter) => _enRunKind switch
  {
    EnRunKind.All => true,
    EnRunKind.Area => areaBefore is not null && areaBefore == areaAfter,
    _ => false,
  };

  /// <summary>
  /// <para>Finalize generation. This is considered a single step.</para>
  /// </summary>
  private void RunFinalization(CancellationToken cancellationToken)
  {
    // Are we in the correct phase?
    if (_world.Phase != EnPhase.Finalization) return;
    // Pause or cancellation checkpoint before the next step starts.
    if (StopRequested(cancellationToken)) return;

    // Enabled is the generator's switch; the validator itself always validates.
    LilResult mapValidationResult = _config.Map.ValidatorOpts.Enabled
      ? new MapValidator(_world.Map, _config.Map.ValidatorOpts, _world.Meta.Catalog, _config.Style, isFinished: true).Validate(cancellationToken)
      : LilResult.Succeed();
    AddValidationResult(mapValidationResult);
    if (!mapValidationResult.Success) return; // Still on Finalization phase.

    _world.Phase = EnPhase.Completed;
  }

  #endregion

  #region Helpers

  /// <summary>
  /// Records the issues of a validation result and refreshes the published snapshot; an error
  /// marks the run as failed on validation.
  /// </summary>
  /// <param name="result">Validation result to record.</param>
  private void AddValidationResult(LilResult result)
  {
    if (result.Issues.Count == 0) return;

    _validationIssues.AddRange(result.Issues);
    _validationIssuesSnapshot = _validationIssues.ToArray();
    if (!result.Success) _validationFailed = true;
  }

  /// <summary>
  /// Applies the outcome of one phase run (graph build or map step) to this run.
  /// </summary>
  /// <param name="result">Result of the phase run.</param>
  /// <param name="phase">Phase that produced it; names the phase in exception messages.</param>
  /// <param name="validationAllowed">
  /// True if the phase may report <see cref="EnGenerationOutcome.ValidationFailed"/>. The map
  /// phase passes false: map validation runs separately in Finalization.
  /// </param>
  /// <returns>
  /// True on success (warnings, if any, are recorded); false when validation failed (the issues
  /// are recorded in <see cref="_validationIssues"/> and the run should stop).
  /// </returns>
  /// <exception cref="InvalidOperationException">
  /// The build failed, or the outcome is unknown or not allowed for <paramref name="phase"/>.
  /// </exception>
  private bool HandleBuildOutcome(PhaseRunResult result, EnPhase phase, bool validationAllowed)
  {
    switch (result.Outcome)
    {
      case EnGenerationOutcome.Success:
        AddValidationResult(result.Result); // Warnings only, if any.
        return true;
      case EnGenerationOutcome.BuildFailed:
        // A failed build leaves the world partially mutated; fail the whole run so the
        // partial world is never published and the build is never re-run on resume.
        throw new InvalidOperationException(phase + " generation failed. Reason: " + result.Result.Summary());
      case EnGenerationOutcome.ValidationFailed when validationAllowed:
        // The phase result is fully built; keep the issues so the run can report a validation
        // failure with the intact world instead of a plain error without one.
        AddValidationResult(result.Result);
        return false;
      default:
        throw new InvalidOperationException("Unknown or invalid " + phase + " outcome: " + result.Outcome + ".");
    }
  }

  /// <summary>
  /// Moves the world from a finished phase to the next one and decides whether the run goes on.
  /// </summary>
  /// <remarks>
  /// When <see cref="CnfDebug.EndAtPhase"/> names the finished phase, the run stops here as if
  /// paused at the start of the next phase. The stop fires only on the transition, so a
  /// resumed run never finishes that phase again and continues normally.
  /// <para>Publishes the progress of the start of <paramref name="next"/>.</para>
  /// </remarks>
  /// <param name="finished">Phase that just finished.</param>
  /// <param name="next">Phase the world moves to.</param>
  /// <returns>True if the run should continue, false if the debug stop ends it.</returns>
  private bool CompletePhase(EnPhase finished, EnPhase next)
  {
    _world.Phase = next;
    PublishProgress(next, 0.0f);
    return _config.Debug?.EndAtPhase != finished;
  }

  /// <summary>
  /// Check if level generation as a whole is completed.
  /// </summary>
  private bool IsGenerationComplete()
  {
    return _world.Phase == EnPhase.Completed;
  }

  /// <summary>A map generator over this generator's world.</summary>
  private MapGenerator NewMapGenerator() => new(_config, GetPrepData(), _world);

  /// <summary>
  /// Returns the prepass data required by every phase after prepass.
  /// </summary>
  /// <exception cref="InvalidOperationException">
  /// The world is past the prepass phase, but the prepass neither ran on this generator nor was redone by
  /// <see cref="Restore"/>.
  /// </exception>
  private PrepData GetPrepData()
  {
    return _prepData ?? throw new InvalidOperationException(
      $"Phase {_world.Phase} requires prepass data, but the prepass has not run on this generator.");
  }

  #endregion
}
