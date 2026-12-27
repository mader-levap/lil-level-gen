using System;
using System.Diagnostics;
using System.Threading;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Internal.Generator;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Status;
using LostInLimbo.LevelGen.Internal.Status.Data;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Api;

/// <summary>
/// <para>
/// Session-scoped entry point for the entire level generator. Serves as a layer between the
/// consumer and the internals. Each session owns its own run state (status, generator and
/// cancellation source), so sessions are fully independent: a consumer holds one session for
/// its generation pipeline, or creates separate sessions for concurrent, isolated pipelines
/// (e.g. a live level and a preview).
/// </para>
/// <para>
/// Commands like <see cref="Start"/>, <see cref="Resume"/>, <see cref="Cancel"/> and <see cref="Pause"/> are
/// asynchronous and return immediately. The exceptions: when a run is in flight, <see cref="Clear"/> pauses the run
/// and waits (up to a timeout) for the worker to stop before clearing; <see cref="Restore"/> checks and copies the
/// given world on the calling thread.
/// </para>
/// </summary>
public sealed class LevelGenSession
{
  #region State

  /// <summary>
  /// Single source of truth for generation status of this session. Owned here; generators
  /// receive it and publish their transitions from the worker thread.
  /// </summary>
  private readonly GenerationStatusStore _statusStore = new();

  /// <summary>
  /// Generator instance owned by the current or last run. Every read and write holds
  /// <see cref="_runGate"/>, which also provides the memory barriers, so the field needs no
  /// <see langword="volatile"/>. The worker thread never reads it; it receives its generator directly.
  /// </summary>
  private LevelGenerator? _generator;

  /// <summary>
  /// Serializes the claim + install of a run's state and its replacement/disposal against
  /// <see cref="Cancel"/>, <see cref="Pause"/> and <see cref="Clear"/>. Every access to
  /// <see cref="_runSource"/> or <see cref="_generator"/> must hold this gate, and a claim only
  /// runs under it, so those fields always belong to the run the status currently reports - and
  /// a source is never disposed while <see cref="Cancel"/> is invoking it.
  /// </summary>
  private readonly object _runGate = new();

  /// <summary>
  /// Id of the last run started from scratch or restored (<see cref="LilWorld.RunId"/>); 0 before the first. Written
  /// under <see cref="_runGate"/>.
  /// </summary>
  private long _lastRunId;

  /// <summary>
  /// Cancellation source of the run that currently holds the claim, or of the last run.
  /// Retired (disposed and replaced) when a new run claims, and by <see cref="Restore"/> and <see cref="Clear"/>.
  /// </summary>
  private CancellationTokenSource? _runSource;

  /// <summary>Default upper bound <see cref="Clear"/> waits for an in-flight run to stop.</summary>
  private static readonly TimeSpan DefaultClearTimeout = TimeSpan.FromSeconds(10);

  /// <summary>Poll interval used while waiting for an in-flight run to reach a terminal state.</summary>
  private static readonly TimeSpan TerminalPollInterval = TimeSpan.FromMilliseconds(10);

  #endregion

  #region Test seams
  // Hooks used by tests to hold open otherwise unreachable interleaving windows. They are never
  // set in production (always <see langword="null"/>); tests set them before and clear them
  // after the act they synchronize, and their bodies must not call back into commands that take
  // <see cref="_runGate"/> on the same thread while the claim hook holds it. Because the hooks
  // are per-session, a hook can only ever fire in commands issued on its own session.

  /// <summary>
  /// Test-only hook invoked inside <see cref="Start"/> and <see cref="Resume"/> after the run was
  /// claimed but before its generator and cancellation source are installed - the window in which
  /// <see cref="Cancel"/>/<see cref="Pause"/> must not resolve a retired run's state.
  /// </summary>
  internal volatile Action? AfterClaimTestHook;

  /// <summary>
  /// Test-only hook invoked inside <see cref="Start"/> and <see cref="Resume"/> outside the gate, just before
  /// the worker thread is started. An exception it throws acts as a failure to start the thread.
  /// </summary>
  internal volatile Action? BeforeThreadStartTestHook;

  /// <summary>
  /// Test-only hook invoked inside <see cref="Clear(TimeSpan?)"/> after it captured the claim id
  /// and observed a running run, but before it requests the pause - the window in which a newer
  /// run may claim, which <see cref="Clear"/> then must not disturb.
  /// </summary>
  internal volatile Action? BeforeClearPauseTestHook;

  /// <summary>
  /// Test-only hook invoked inside <see cref="World"/> after the call sampled the state it will
  /// report and before it copies the world - the window in which a newer run may
  /// claim, which must not change which run's world is copied.
  /// </summary>
  internal volatile Action? WorldSampleTestHook;

  #endregion

  #region Commands

  /// <summary>
  /// Begin level generation based on the given config and theme catalog. Will discard all and any partial data,
  /// including the world built by any previous run. The run takes the session's next run id
  /// (<see cref="LilWorld.RunId"/>), carried by every world it publishes.
  /// </summary>
  /// <param name="enRunKind">The kind of run.</param>
  /// <param name="config">Configuration data for level generation.</param>
  /// <param name="catalog">
  /// Theme data to generate from, usually the one <paramref name="config"/> was generated with. The world keeps it
  /// (<see cref="LilWorldMeta.Catalog"/>), so a restored run needs no other. Until there are builders for real themes, every
  /// level is a placeholder room, whose builder asks for certain <c>debug.*</c> entries by name; a catalog without them is refused.
  /// </param>
  /// <param name="cancellationToken">
  /// Optional external token. When canceled, the run stops at its next checkpoint and reports
  /// <see cref="EnGenResult.Cancelled"/>. The token is linked into a source owned by this call,
  /// so this method does not need to observe it again; pass it to <see cref="Resume"/> as well
  /// if subsequent runs should honor it too.
  /// </param>
  /// <param name="props">
  /// Properties <paramref name="config"/> was generated from, or <see langword="null"/> when unknown. Only stored in
  /// the world next to the config (<see cref="LilWorldMeta.Props"/>); they don't affect generation.
  /// </param>
  /// <returns>True if successfully started generation, otherwise false.</returns>
  /// <exception cref="ArgumentNullException">Config or catalog is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentOutOfRangeException">A numeric config or props setting is out of range,
  /// or <paramref name="enRunKind"/> is not a defined value of <see cref="EnRunKind"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The configuration or the properties violate their own invariants; the catalog has errors
  /// (<see cref="Theme.ThemeCatalogValidation"/>), lacks something the style names
  /// (<see cref="CnfLevelGeneration.Style"/>), or lacks an entry the map builder needs; the map starts with a theme, subtheme
  /// or zone the catalog lacks or the style can't draw (<see cref="Data.Config.Map.CnfMap.Start"/>). The message names it.
  /// </exception>
  public bool Start(
    EnRunKind enRunKind, CnfLevelGeneration config, ThmCatalog catalog, CancellationToken cancellationToken = default, PropMain? props = null)
  {
    // Validate before claiming so configuration errors cannot leave the status stuck at "running".
    // This is the only validation pass; the generator trusts its caller.
    ValidateRunKind(enRunKind);
    ValidateConfig(config);
    ValidateCatalog(catalog, config);
    props?.Validate();

    return ClaimAndRun(
      // The seed is final at this point (any clock fallback was baked in when the config
      // was created), so the Running status reports it from the claim onward.
      () => _statusStore.TryBeginRun(config.General.Seed),
      // Under the gate after the claim: each run from scratch takes the next id (see LilWorld.RunId).
      () => new LevelGenerator(enRunKind, config, catalog, _statusStore, ++_lastRunId, props),
      exception => PublishError(config.General.Seed, exception),
      cancellationToken);
  }

  /// <summary>
  /// Resume level generation, applying the given run kind to the next segment. The run keeps its
  /// <see cref="LilWorld.RunId"/>. Works only if generation is <b>paused</b>: the run kind's budget was
  /// exhausted, an explicit <see cref="Pause"/> request stopped the previous segment, or a partial world
  /// was restored (<see cref="Restore"/>).
  /// </summary>
  /// <param name="enRunKind">The kind of run.</param>
  /// <param name="cancellationToken">
  /// Optional external token, honored exactly like in <see cref="Start"/>. A token given to a
  /// previous <see cref="Start"/> call does not carry over automatically; pass it again here if
  /// this resumed run should honor it as well.
  /// </param>
  /// <remarks>
  /// When the run can't be launched (e.g. the system can't start a thread), the session stays
  /// <see cref="EnGenResult.Paused"/> with its status and world unchanged, except that
  /// <see cref="GenerationStatus.Error"/> holds the reason; it can be resumed again.
  /// </remarks>
  /// <returns>
  /// True if successfully resumed generation, otherwise false. A refusal, a launch failure,
  /// or a violated internal invariant (see <see cref="EnGenResult.Error"/>) all return false;
  /// use <see cref="Status"/> to tell them apart.
  /// </returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="enRunKind"/> is not a defined
  /// value of <see cref="EnRunKind"/>.</exception>
  public bool Resume(EnRunKind enRunKind, CancellationToken cancellationToken = default)
  {
    // Validate before claiming so an invalid run kind cannot leave the status stuck at "running".
    ValidateRunKind(enRunKind);

    GenerationSnapshot? paused = null;
    return ClaimAndRun(
      () => _statusStore.TryBeginResume(out paused),
      () =>
      {
        // The run is claimed, so no worker can be executing this generator yet: safe to update
        // the kind before Thread.Start releases it to the worker.
        var generator = _generator ?? throw new InvalidOperationException(
          "Resume requires an existing paused generator, but none is present.");
        generator.SetRunKind(enRunKind);
        return generator;
      },
      exception => RestorePaused(paused, exception),
      cancellationToken);
  }

  /// <summary>
  /// Puts a partial world, e.g. one loaded from a file, into this session as a paused run, so <see cref="Resume"/>
  /// continues it as if it had never left the session. Replaces the previous run and its world.
  /// </summary>
  /// <remarks>
  /// <para>
  /// The session takes a copy, so later changes of <paramref name="world"/> have no effect. The status becomes
  /// <see cref="EnGenResult.Paused"/>: seed from the config, completion computed from the world, and the graph
  /// warnings found again by validating the graph. The elapsed time is not part of a world, so it counts from here.
  /// The run takes the session's next run id (<see cref="LilWorld.RunId"/>).
  /// </para>
  /// <para>
  /// Runs on the calling thread and starts nothing. Deterministic: the finished level is the same as without saving
  /// and loading.
  /// </para>
  /// </remarks>
  /// <param name="world">Partial world with its config and catalog; not changed. See <see cref="CanRestore"/> for what is accepted.</param>
  /// <returns>True if the session is now paused with this world; false while a run is in flight (nothing changes).</returns>
  /// <exception cref="ArgumentNullException"><paramref name="world"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The world can't be continued; the message tells why. Nothing changes.</exception>
  public bool Restore(LilWorld world)
  {
    if (world is null) throw new ArgumentNullException(nameof(world));

    // Outside the gate: checking and copying a big world must not block the other commands.
    if (WorldRestoreCheck.FindProblem(world, out var graphWarnings) is { } problem) throw new ArgumentException(problem, nameof(world));
    var copy = WorldCopy.Copy(world)!;

    lock (_runGate)
    {
      // Runs are claimed under the gate only, so no run can begin after this check.
      if (_statusStore.Current.Result == EnGenResult.Running) return false;

      var generator = LevelGenerator.Restore(copy, graphWarnings, _statusStore, _lastRunId + 1);
      if (!_statusStore.TryRestorePaused(generator.CreatePausedSnapshot())) return false;

      _lastRunId++;
      InstallRunState(generator, null); // Resume brings its own source.
      return true;
    }
  }

  /// <summary>
  /// Checks whether a world can be continued by <see cref="Restore"/>. Changes nothing; safe to call on any thread.
  /// </summary>
  /// <remarks>
  /// Refused: a world without a valid config or without a theme catalog free of errors, one whose catalog lacks something the
  /// config's style or map start names or, until the map is built, an entry the map builder needs, a completed one, one whose graph failed
  /// validation (or fails the validation its config asks for), one whose map is too broken to be edited
  /// (see <see cref="Editor.LevelMapEditor"/>), and one with a pending area whose builder is not registered.
  /// </remarks>
  /// <param name="world">World to check.</param>
  /// <param name="problem">Why the world can't be continued, as a sentence; <see langword="null"/> when it can.</param>
  /// <returns>True if the world can be continued.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="world"/> is <see langword="null"/>.</exception>
  public static bool CanRestore(LilWorld world, out string? problem)
  {
    if (world is null) throw new ArgumentNullException(nameof(world));

    problem = WorldRestoreCheck.FindProblem(world, out _);
    return problem is null;
  }

  /// <summary>
  /// Request cancellation of the run that is currently in flight.
  /// The worker stops at its next checkpoint and publishes <see cref="EnGenResult.Cancelled"/>;
  /// the partial world of a canceled run is discarded.
  /// </summary>
  /// <remarks>
  /// Best-effort: a run that reaches a terminal state concurrently may still report
  /// <see cref="EnGenResult.Finished"/> or <see cref="EnGenResult.Paused"/>. An explicit
  /// <see cref="Pause"/> request that is already pending takes precedence over cancellation.
  /// Calling this when no run is in flight is a no-op.
  /// <para>
  /// A paused session is not in flight, so it cannot be canceled: this method returns
  /// <see langword="false"/>, the status stays <see cref="EnGenResult.Paused"/> and
  /// <see cref="World"/> still returns the partial world. An external token given to
  /// <see cref="Start"/> or <see cref="Resume"/> is likewise not observed while paused. To
  /// discard a paused session, call <see cref="Clear"/> (back to <see cref="EnGenResult.None"/>,
  /// never blocks in this state).
  /// </para>
  /// </remarks>
  /// <returns>
  /// <see langword="true"/> if a running generation was asked to cancel;
  /// <see langword="false"/> otherwise.
  /// </returns>
  public bool Cancel()
  {
    // Fast path: nothing to cancel outside of a running claim.
    if (_statusStore.Current.Result != EnGenResult.Running) return false;

    lock (_runGate)
    {
      // Re-check under the gate: while waiting for it the run may have reached a terminal state
      // and Clear may have retired the source, so the fast-path observation can go stale.
      if (_statusStore.Current.Result != EnGenResult.Running) return false;

      if (_runSource is null) return false;

      _runSource.Cancel();
      return true;
    }
  }

  /// <summary>
  /// Request pause of the run that is currently in flight. The worker stops at its next step boundary
  /// and publishes <see cref="EnGenResult.Paused"/>; the partial world is preserved and
  /// <see cref="Resume"/> can continue generation later.
  /// </summary>
  /// <remarks>
  /// The request is observed only at step boundaries: processing of a running step is never
  /// interrupted (unlike cancellation, which is also observed inside the graph phase and map
  /// validation). The partial world a pause leaves is therefore consistent, same as after a
  /// Step/Area run.
  /// <para>
  /// Returns <see langword="false"/> when there is nothing to pause: no run is in flight, or
  /// the run already reached a terminal state. A request accepted while the final step was
  /// still executing may lose the race to completion; in that rare case the run reports
  /// <see cref="EnGenResult.Finished"/> despite this method returning
  /// <see langword="true"/>. A paused run never reports
  /// <see cref="EnGenResult.Cancelled"/>: pause takes precedence over cancellation.
  /// </para>
  /// <para>
  /// Once paused, the run can no longer be canceled (see <see cref="Cancel"/>); discard it
  /// with <see cref="Clear"/> or continue generation with <see cref="Resume"/>.
  /// </para>
  /// </remarks>
  /// <returns>
  /// <see langword="true"/> if a running generation was asked to pause;
  /// <see langword="false"/> otherwise.
  /// </returns>
  public bool Pause()
  {
    // Resolving the generator under the gate pairs it with the claim: a run that is claimed but
    // has not installed its state yet can no longer be acknowledged against the previous run's
    // generator, and a request can never be credited to a run that is already retired.
    lock (_runGate)
    {
      return _generator?.TryRequestPause() ?? false;
    }
  }

  /// <summary>
  /// Restores the pristine never-ran state: status back to <see cref="EnGenResult.None"/> with
  /// no error, no generator, and no live cancellation source, so <see cref="World"/> returns
  /// <see langword="null"/>. A subsequent <see cref="Start"/> begins from scratch. This is the
  /// intended way to discard a paused (or otherwise terminal) session without starting a new run.
  /// </summary>
  /// <remarks>
  /// Unlike the other commands, this one may block. When a run is in flight, the call first
  /// requests a pause (the same request <see cref="Pause"/> issues), then waits for the worker
  /// to stop at its next step boundary before clearing; the wait is bounded by
  /// <paramref name="timeout"/>. Callers that must never block can pause themselves, wait until
  /// <see cref="Status"/> reports a terminal state, and then call this method - it then never
  /// waits.
  /// <para>
  /// Designed for a single consumer: concurrent calls or calls racing a
  /// <see cref="Start"/>/<see cref="Resume"/> are resolved by the internal claims. This call
  /// captures the claim id of the run it observes and only clears while that same run still
  /// holds the claim; a run that wins a concurrent claim is neither paused nor cleared by
  /// this call, and a new run that claims after this call started makes it return
  /// <see langword="false"/>.
  /// </para>
  /// </remarks>
  /// <param name="timeout">
  /// Optional upper bound for waiting out an in-flight run. <see cref="TimeSpan.Zero"/> means
  /// not waiting at all: while a run is in flight this call then always returns
  /// <see langword="false"/> and clears nothing (the pause is still requested); only a state
  /// that is already terminal or idle is cleared. When <see langword="null"/>, a default of
  /// 10 seconds is used.
  /// </param>
  /// <returns>
  /// <see langword="true"/> if the state was cleared;
  /// <see langword="false"/> if the run was in flight when this call began and did not stop
  /// within <paramref name="timeout"/> (a <see cref="TimeSpan.Zero"/> timeout always takes
  /// this path while a run is in flight), or another run claimed the state in the meantime -
  /// in both cases nothing was cleared.
  /// </returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is negative.</exception>
  public bool Clear(TimeSpan? timeout = null)
  {
    if (timeout.HasValue && timeout.Value < TimeSpan.Zero)
      throw new ArgumentOutOfRangeException(nameof(timeout), timeout, "Clear timeout must not be negative.");

    var effectiveTimeout = timeout ?? DefaultClearTimeout;

    // Identify the run this call intends to clear. Everything below is conditional on this
    // id staying current: a concurrent Start or Resume bumps it and makes this call refuse
    // instead of wiping state that belongs to the newly claimed run.
    var claimId = _statusStore.ClaimId;

    // A worker only exists while the status is Running; clearing under it would let the
    // worker publish its terminal state over the fresh snapshot. Pause first, then wait
    // for the cooperative stop at the next step boundary.
    if (_statusStore.Current.Result == EnGenResult.Running)
    {
      BeforeClearPauseTestHook?.Invoke();

      // Pause only the run this call captured: the claim id is re-checked in the same gate
      // section that resolves the generator, and claims run under that gate too, so a run that
      // claimed since the capture above is never disturbed by a pause meant for another run.
      lock (_runGate)
      {
        if (_statusStore.ClaimId != claimId) return false; // A newer run claimed; it must not be paused by a clear meant for an older one.

        _generator?.TryRequestPause(); // Best-effort: may return false if the run reached a terminal state in the meantime.
      }

      // Zero budget: the outcome is decided by the entry observation above, not by a re-sample
      // after the pause - a run that is in flight when this call began never counts as stopped
      // within a zero timeout, so a pause landing before the wait's first read (or a worker
      // stopping at its first checkpoint) can never flip this call into a clear.
      if (effectiveTimeout == TimeSpan.Zero) return false;

      if (!WaitForTerminal(claimId, effectiveTimeout)) return false; // Timed out, or a newer run claimed; either way nothing was cleared.
    }

    // Retire the source and the generator under the gate so neither can be observed (or the
    // source disposed) while a concurrent claim installs fresh run state.
    lock (_runGate)
    {
      // The compare-and-swap closes the race where a concurrent Start or Resume claims a run
      // between the check above and this point: a run that wins the claim is never disturbed.
      if (!_statusStore.TryPublishIdle(claimId)) return false;

      InstallRunState(null, null);
    }

    return true;
  }

  /// <summary>
  /// Polls the status store until the run identified by <paramref name="claimId"/> is no longer
  /// <see cref="EnGenResult.Running"/>, a newer run claims the state, or the timeout elapses.
  /// </summary>
  /// <param name="claimId">Claim id captured when this wait decided which run to wait for.</param>
  /// <param name="timeout">Maximum time to wait.</param>
  /// <returns>
  /// <see langword="true"/> if the observed run reached a terminal state;
  /// <see langword="false"/> if a newer run claimed in the meantime (do not clear) or on timeout.
  /// </returns>
  private bool WaitForTerminal(long claimId, TimeSpan timeout)
  {
    var stopwatch = Stopwatch.StartNew();
    while (true)
    {
      // A new claim means this wait no longer observes the run it was started for; waiting
      // out the new run and then clearing would wipe state that won the race.
      if (_statusStore.ClaimId != claimId) return false;

      if (_statusStore.Current.Result != EnGenResult.Running) return true;
      if (stopwatch.Elapsed >= timeout) return false;
      Thread.Sleep(TerminalPollInterval);
    }
  }

  #endregion

  #region Data

  /// <summary>
  /// Get the status of generation.
  /// </summary>
  /// <returns>Status of generation.</returns>
  public GenerationStatus Status()
  {
    return _statusStore.Current;
  }

  /// <summary>
  /// Get a copy of the world built by the current or last run.
  /// </summary>
  /// <remarks>
  /// The method returns a world only for stable states:
  /// <see cref="EnGenResult.Paused"/> (the partial world of a paused or restored run),
  /// <see cref="EnGenResult.Finished"/> (complete world) and
  /// <see cref="EnGenResult.ValidationError"/> (the rejected graph, so a consumer can debug
  /// the failed checks reported in <see cref="GenerationStatus.ValidationIssues"/>).
  /// It returns <see langword="null"/> while running, after <see cref="EnGenResult.Error"/>
  /// (partial world must not be used), after <see cref="EnGenResult.Cancelled"/> (canceled
  /// runs discard their partial world), and before the first run. Status and world are sampled
  /// as one pair, so a returned world always belongs to the status this call observed (and
  /// that snapshot's publish guarantees the final data is visible to the caller), never to
  /// a run that claimed in the meantime.
  /// <para>
  /// Each call returns a fresh deep copy (see <see cref="WorldCopy"/>) owned by the caller:
  /// the generator's own data can never be reached through it. Mutating the returned world is
  /// safe and has no effect on the generator, on the store, or on what any later call returns.
  /// </para>
  /// </remarks>
  /// <returns>
  /// A deep copy of the world of the current or last run when its state is stable,
  /// otherwise <see langword="null"/>.
  /// </returns>
  public LilWorld? World()
  {
    // One atomic sample carries both the status and the world it exposes, so the two halves can
    // never come from two different runs while a concurrent claim, clear or terminal publish
    // lands between reading the status and resolving the world. The stored world is a frozen
    // copy published at the run's terminal state, so deep-copying it needs no gate: nothing
    // ever mutates it, neither the generator nor other consumers.
    var snapshot = _statusStore.CurrentSnapshot;
    WorldSampleTestHook?.Invoke();
    var result = snapshot.Status.Result;
    return result.CarriesWorld() ? WorldCopy.Copy(snapshot.World) : null;
  }

  #endregion

  #region Helpers

  /// <summary>
  /// Validates a generation config before its run is claimed, so a bad config cannot leave
  /// the status stuck at <see cref="EnGenResult.Running"/>. The single validation pass for a run:
  /// generators receive the config already validated by this method.
  /// </summary>
  /// <param name="config">Configuration to validate. Must not be <see langword="null"/>.</param>
  /// <exception cref="ArgumentNullException">Config is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentOutOfRangeException">A numeric config setting is out of range.</exception>
  /// <exception cref="ArgumentException">The configuration violates its own invariants.</exception>
  private static void ValidateConfig(CnfLevelGeneration config)
  {
    if (config is null) throw new ArgumentNullException(nameof(config));
    config.Validate();
  }

  /// <summary>
  /// Validates a theme catalog before its run is claimed: it has no errors, and it has what the config's style, its start and the
  /// root builder name.
  /// </summary>
  /// <param name="catalog">Catalog to validate.</param>
  /// <param name="config">Valid configuration of the run.</param>
  /// <exception cref="ArgumentNullException">Catalog is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The catalog has errors or lacks something the run names.</exception>
  private static void ValidateCatalog(ThmCatalog catalog, CnfLevelGeneration config)
  {
    if (catalog is null) throw new ArgumentNullException(nameof(catalog));
    if (CatalogCheck.FindProblem(catalog) is { } problem) throw new ArgumentException(problem, nameof(catalog));
    if (StyleCheck.FindProblem(config.Style, catalog) is { } styleProblem) throw new ArgumentException(styleProblem, nameof(config));
    if (StartCheck.FindProblem(config.Map.Start, config.Style, catalog) is { } startProblem) throw new ArgumentException(startProblem, nameof(config));
    if (MapBuilderRegistry.RootBuilder(config.Map.Start).FindCatalogProblem(catalog, config.Style, MapBuilderRegistry.Find) is { } needsProblem)
      throw new ArgumentException(needsProblem, nameof(catalog));
  }

  /// <summary>
  /// Rejects a run kind that is not a defined value of <see cref="EnRunKind"/>, e.g. an
  /// out-of-range cast. Runs before any claim, so a bad argument never leaves the status running.
  /// </summary>
  /// <param name="enRunKind">Run kind to check.</param>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="enRunKind"/> is not defined.</exception>
  private static void ValidateRunKind(EnRunKind enRunKind)
  {
    if (!Enum.IsDefined(typeof(EnRunKind), enRunKind))
      throw new ArgumentOutOfRangeException(nameof(enRunKind), enRunKind, "Unknown run kind.");
  }

  /// <summary>
  /// Claims a run, installs its state and launches its worker: the shared body of
  /// <see cref="Start"/> and <see cref="Resume"/>.
  /// </summary>
  /// <remarks>
  /// The gate makes claim + install one atomic step with respect to <see cref="Cancel"/>,
  /// <see cref="Pause"/> and <see cref="Clear"/>: no observer can see a claimed run whose
  /// cancellation source and generator still belong to the previous run. The claim precedes any
  /// allocation inside the gate, so a refused claim neither touches the active run's source nor
  /// builds a throwaway generator.
  /// </remarks>
  /// <param name="tryClaim">Claims the run in the status store; false refuses the command. Runs under the gate.</param>
  /// <param name="prepareGenerator">
  /// Provides the generator for the claimed run. Runs under the gate after a successful claim,
  /// so no worker can be using the generator yet.
  /// </param>
  /// <param name="onFailure">Ends the claim when anything after it fails; must publish a status other than running.</param>
  /// <param name="cancellationToken">Optional external token linked into the run's own source.</param>
  /// <returns>True if the worker was launched; false if the claim was refused or anything after it failed.</returns>
  private bool ClaimAndRun(
    Func<bool> tryClaim,
    Func<LevelGenerator> prepareGenerator,
    Action<Exception> onFailure,
    CancellationToken cancellationToken)
  {
    try
    {
      LevelGenerator generator;
      CancellationTokenSource source;
      lock (_runGate)
      {
        if (!tryClaim()) return false;

        AfterClaimTestHook?.Invoke();
        generator = prepareGenerator();
        source = CreateRunSource(cancellationToken);
        InstallRunState(generator, source);
      }

      // The thread is started outside the gate so the worker (and any Cancel of the freshly
      // installed source) never waits on command bookkeeping.
      RunOnNewThread(generator, source.Token);
      return true;
    }
    catch (Exception exception)
    {
      // A failure after the claim (e.g. the thread can't be started) must not leave the
      // status stuck at "running". No worker runs here, so nothing else publishes.
      onFailure(exception);
      return false;
    }
  }

  /// <summary>
  /// Puts a session back into the paused state its failed resume started from (see
  /// <see cref="LevelGenerator.RestorePaused"/>).
  /// </summary>
  /// <param name="paused">Snapshot replaced by the claim of the resume; <see langword="null"/> if it failed before claiming.</param>
  /// <param name="exception">Why the resume failed.</param>
  private void RestorePaused(GenerationSnapshot? paused, Exception exception)
  {
    lock (_runGate)
    {
      if (_generator is not null && paused is not null) _generator.RestorePaused(paused, exception);
      // Violated invariant: without a generator the session could never be resumed.
      else PublishError(_statusStore.Current.Seed, exception);
    }
  }

  /// <summary>
  /// Ends the current claim as <see cref="EnGenResult.Error"/>, capturing the exception.
  /// </summary>
  /// <param name="seed">Seed of the failed run.</param>
  /// <param name="exception">Failure to report.</param>
  private void PublishError(long seed, Exception exception)
  {
    _statusStore.Publish(new GenerationStatus { Result = EnGenResult.Error, Seed = seed, Error = exception });
  }

  /// <summary>
  /// Creates the cancellation source for a new run. When the caller supplied an external token,
  /// the source is linked to it, so canceling that token cancels the run as well.
  /// </summary>
  /// <param name="externalToken">Optional caller-owned token. May be <see cref="CancellationToken.None"/>.</param>
  /// <returns>A fresh source; the caller owns it until it is installed via <see cref="InstallRunState"/>.</returns>
  private static CancellationTokenSource CreateRunSource(CancellationToken externalToken)
  {
    return externalToken.CanBeCanceled
      ? CancellationTokenSource.CreateLinkedTokenSource(externalToken)
      : new CancellationTokenSource();
  }

  /// <summary>
  /// Publishes the new run's generator and cancellation source as the current ones and retires
  /// the previous run's source, as one atomic step. Also used by <see cref="Restore"/> (a paused run has no source)
  /// and <see cref="Clear"/> (neither).
  /// </summary>
  /// <remarks>
  /// Must only be called while holding <see cref="_runGate"/> and after a successful
  /// claim: the claim guarantees no worker is still using the previous source, and callers
  /// already hold the gate <see cref="Cancel"/> serializes on (the nested lock is reentrant),
  /// so the disposal below can never race an in-flight cancellation. Because the claim runs
  /// under the same gate, <see cref="_generator"/> and <see cref="_runSource"/> can never be
  /// observed together with a status that belongs to a different run - and assigning
  /// <see cref="_generator"/> there pairs with <see cref="Clear"/> nulling it under the gate.
  /// </remarks>
  /// <param name="generator">Generator of the run that holds the claim; null for none.</param>
  /// <param name="source">Cancellation source of the run that holds the claim; null when nothing runs.</param>
  private void InstallRunState(LevelGenerator? generator, CancellationTokenSource? source)
  {
    lock (_runGate)
    {
      var previous = _runSource;
      _runSource = source;
      _generator = generator;
      previous?.Dispose();
    }
  }

  /// <summary>
  /// Runs <see cref="LevelGenerator.Execute"/> on a dedicated background thread so that
  /// callers of commands like <see cref="Start"/> or <see cref="Resume"/> return immediately.
  /// The background thread will not keep the process alive on shutdown.
  /// </summary>
  /// <remarks>
  /// A failure to create or start the thread is thrown to the caller, which ends the claim, so
  /// the status can never remain stuck at <see cref="EnGenResult.Running"/>. The run's
  /// cancellation source stays installed in that case and is retired by the next run or by
  /// <see cref="Clear"/>.
  /// </remarks>
  /// <param name="generator">Generator to execute.</param>
  /// <param name="cancellationToken">Token governing the run, handed to the worker thread.</param>
  private void RunOnNewThread(LevelGenerator generator, CancellationToken cancellationToken)
  {
    BeforeThreadStartTestHook?.Invoke();
    var thread = new Thread(() => generator.Execute(cancellationToken))
    {
      IsBackground = true,
      Name = "LostInLimbo.LevelGenerator",
    };
    thread.Start();
  }

  #endregion
}
