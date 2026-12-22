using System;
using System.Threading;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Internal.Status.Data;

namespace LostInLimbo.LevelGen.Internal.Status;

/// <summary>
/// Thread-safe single source of truth for generation status and the world it exposes.
/// </summary>
/// <remarks>
/// Producers replace the whole <see cref="GenerationSnapshot"/> (status + world) instead of
/// mutating it, so consumers can poll <see cref="Current"/> or <see cref="CurrentSnapshot"/>
/// from any thread without locks and always observe a pair that belongs to a single run.
/// Owned by the API layer and injected into generators; contains no knowledge of when
/// status transitions happen.
/// </remarks>
internal sealed class GenerationStatusStore
{
  /// <summary>Latest status snapshot. Replaced as a whole, never mutated.</summary>
  private GenerationSnapshot _snapshot = GenerationSnapshot.Default;

  /// <summary>
  /// Id of the most recent successful claim (see <see cref="TryBeginRun"/>,
  /// <see cref="TryBeginResume"/> and <see cref="TryRestorePaused"/>). Bumped immediately after the
  /// claim's status CAS succeeds; a claim that loses the CAS never bumps the id.
  /// </summary>
  private long _claimId;

  /// <summary>
  /// Latest status snapshot. Safe to read from any thread at any time.
  /// </summary>
  public GenerationStatus Current => Volatile.Read(ref _snapshot).Status;

  /// <summary>
  /// Latest status and world snapshot, read as one unit. Safe to read from any thread.
  /// </summary>
  /// <remarks>
  /// Use this instead of reading <see cref="Current"/> and resolving a world separately:
  /// only the pair guarantees that both halves describe the same run, even while a concurrent
  /// claim installs a new generator or the worker publishes a terminal state.
  /// </remarks>
  public GenerationSnapshot CurrentSnapshot => Volatile.Read(ref _snapshot);

  /// <summary>
  /// Id of the run that holds (or last held) the claim. Safe to read from any thread.
  /// </summary>
  /// <remarks>
  /// Lets callers such as clearing the API state attribute a status observation to one
  /// specific run: a concurrent claim bumps the id, which invalidates any decision
  /// captured under the previous id (fail-closed: the stale caller refuses to act).
  /// </remarks>
  public long ClaimId => Interlocked.Read(ref _claimId);

  /// <summary>
  /// Replaces the whole status snapshot.
  /// </summary>
  /// <param name="status">New status.</param>
  /// <param name="world">
  /// World to pair with the status, or <see langword="null"/> (default) when the status must
  /// not expose one. Terminal publishes of a paused, finished or validation-failed run pass a
  /// frozen deep copy of the generator's world here so consumers can read status and world as
  /// one unit; the store treats the paired world as immutable and never mutates it.
  /// </param>
  public void Publish(GenerationStatus status, LilWorld? world = null)
  {
    Volatile.Write(ref _snapshot, new GenerationSnapshot(status, world));
  }

  /// <summary>
  /// Atomically claims the right to start a run.
  /// </summary>
  /// <remarks>
  /// The published Running status starts at zero completion, exposes no world and already
  /// carries <paramref name="seed"/>, so <see cref="GenerationStatus.Seed"/> is valid from the
  /// moment the run is claimed.
  /// </remarks>
  /// <param name="seed">World seed of the run being claimed (see <see cref="GenerationStatus.Seed"/>).</param>
  /// <returns>
  /// <see langword="true"/> if the store was idle and is now marked as running;
  /// <see langword="false"/> if a run is already in progress.
  /// </returns>
  public bool TryBeginRun(long seed = 0)
  {
    // Built once per call; the CAS pins the snapshot that was checked, not this one.
    var running = new GenerationSnapshot(new GenerationStatus { Result = EnGenResult.Running, Seed = seed }, null);

    return TryTransition(
      current => current.Status.Result == EnGenResult.Running ? null : running,
      bumpClaim: true);
  }

  /// <summary>
  /// Atomically claims the right to resume a paused run.
  /// </summary>
  /// <remarks>
  /// Stronger than <see cref="TryBeginRun"/>: the claim only succeeds when the current snapshot
  /// is <see cref="EnGenResult.Paused"/>, so a caller that checked for "paused" earlier cannot
  /// claim a state that changed in between.
  /// <para>A resume continues the same run, so everything the paused status reported (seed,
  /// completion, elapsed time, validation issues) is kept; only the result changes, the
  /// reason of an earlier failed resume is dropped and the world is no longer exposed.</para>
  /// </remarks>
  /// <param name="paused">
  /// The snapshot this claim replaced, so a resume that can't launch can put it back;
  /// <see langword="null"/> when the claim is refused.
  /// </param>
  /// <returns>
  /// <see langword="true"/> if the run was paused and is now marked as running;
  /// <see langword="false"/> otherwise.
  /// </returns>
  public bool TryBeginResume(out GenerationSnapshot? paused)
  {
    // Set on every attempt; the last one is the snapshot the successful swap replaced.
    GenerationSnapshot? replaced = null;
    var claimed = TryTransition(
      current =>
      {
        replaced = null;
        if (current.Status.Result != EnGenResult.Paused) return null;

        replaced = current;

        // Fresh snapshot carrying the paused status; the CAS still pins the exact snapshot
        // that was checked, so the claim stays atomic.
        return new GenerationSnapshot(current.Status with { Result = EnGenResult.Running, Error = null }, null);
      },
      bumpClaim: true);
    paused = replaced;
    return claimed;
  }

  /// <summary>
  /// Atomically replaces the state with a paused run that did not run in this store (a restored world).
  /// </summary>
  /// <remarks>
  /// Counts as a claim, although nothing runs: a caller that captured the claim id of the previous run (such as a
  /// clear) then refuses to act on the restored one.
  /// </remarks>
  /// <param name="paused">Snapshot to publish: a <see cref="EnGenResult.Paused"/> status with its world.</param>
  /// <returns>True if published; false if a run is in progress.</returns>
  public bool TryRestorePaused(GenerationSnapshot paused)
  {
    return TryTransition(
      current => current.Status.Result == EnGenResult.Running ? null : paused,
      bumpClaim: true);
  }

  /// <summary>
  /// Atomically publishes the pristine idle snapshot (<see cref="GenerationSnapshot.Default"/>),
  /// but only while the run identified by <paramref name="expectedClaimId"/> still holds the
  /// claim and no run is in flight.
  /// </summary>
  /// <remarks>
  /// Used by clearing the API state. Two conditions must hold, each closing a race:
  /// <list type="bullet">
  /// <item>The status must not be <see cref="EnGenResult.Running"/>, so a run that is
  /// currently executing is never overwritten.</item>
  /// <item>The claim id must be the one the caller observed before deciding to clear, so a
  /// run that won a concurrent claim (and possibly already reached a terminal state of its
  /// own) is never wiped by a reset meant for an earlier run.</item>
  /// </list>
  /// The order of checks matters: the snapshot is read first and the claim id is checked
  /// against it afterwards, so an entire claim (which updates the status before bumping the
  /// id) cannot fit between the two checks undetected. The compare-and-swap then pins the
  /// exact snapshot that was checked, so a claim landing after the checks causes a refusal
  /// instead of an overwrite.
  /// </remarks>
  /// <param name="expectedClaimId">Claim id captured by the caller when it inspected the state.</param>
  /// <returns>
  /// <see langword="true"/> if the store was reset to idle;
  /// <see langword="false"/> if a run is in progress or another run claimed in the meantime.
  /// </returns>
  public bool TryPublishIdle(long expectedClaimId)
  {
    return TryTransition(
      current =>
      {
        if (current.Status.Result == EnGenResult.Running) return null;

        // Checked after the snapshot read: a completed claim updates the status before it
        // bumps the id, so its state is either seen here as Running or, once terminal, rejected
        // by this id check - never CAS'd away.
        if (Interlocked.Read(ref _claimId) != expectedClaimId) return null;

        return GenerationSnapshot.Default;
      },
      bumpClaim: false);
  }

  /// <summary>
  /// Lock-free compare-and-swap transition shared by the claims and the idle reset.
  /// </summary>
  /// <remarks>
  /// Reads the snapshot, asks <paramref name="next"/> what should replace it, and installs the
  /// replacement only if the snapshot is still the one that was read; otherwise it retries with
  /// a fresh read. The compare-and-swap pins the exact snapshot <paramref name="next"/>
  /// inspected, so a concurrent change between the check and the swap causes a retry, never
  /// an overwrite. The claim id is bumped only after a successful swap, so a claim that loses
  /// the race never bumps it.
  /// </remarks>
  /// <param name="next">
  /// Called after every snapshot read, including retries: returns the snapshot to install, or
  /// <see langword="null"/> to refuse the transition for that snapshot. May run more than once,
  /// so it must have no side effects beyond values that every call sets anew.
  /// </param>
  /// <param name="bumpClaim">True to bump the claim id after a successful swap (claims only).</param>
  /// <returns><see langword="true"/> if the replacement was installed; <see langword="false"/> if refused.</returns>
  private bool TryTransition(Func<GenerationSnapshot, GenerationSnapshot?> next, bool bumpClaim)
  {
    while (true)
    {
      var current = Volatile.Read(ref _snapshot);
      var replacement = next(current);
      if (replacement is null) return false; // Refused for this snapshot.

      // Succeeds only if nobody else changed the snapshot since we read it.
      if (ReferenceEquals(Interlocked.CompareExchange(ref _snapshot, replacement, current), current))
      {
        if (bumpClaim) Interlocked.Increment(ref _claimId);
        return true;
      }
    }
  }
}
