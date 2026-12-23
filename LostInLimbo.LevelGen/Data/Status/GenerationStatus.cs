using System;
using System.Collections.Generic;

namespace LostInLimbo.LevelGen.Data.Status;

/// <summary>
/// Provides the current status of generation and other related data that allow tracking progress.
/// </summary>
/// <remarks>
/// Immutable snapshot: replace the whole instance instead of mutating it, so the status can be
/// handed to another thread safely.
/// <para>Lifecycle: <see cref="EnGenResult.None"/> (not run yet) → <see cref="EnGenResult.Running"/> →
/// <see cref="EnGenResult.Paused"/> (optional) → <see cref="EnGenResult.Finished"/>,
/// <see cref="EnGenResult.ValidationError"/>, <see cref="EnGenResult.Error"/> or
/// <see cref="EnGenResult.Cancelled"/>.</para>
/// </remarks>
public sealed record GenerationStatus
{
  #region Defaults

  /// <summary>Default instance: never ran, no error.</summary>
  public static GenerationStatus Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>
  /// Current lifecycle state and result of generation.
  /// </summary>
  public EnGenResult Result { get; init; } = EnGenResult.None;

  /// <summary>
  /// Seed used for this generation.
  /// </summary>
  /// <remarks>
  /// <para>
  /// Equals <see cref="Config.CnfGeneral.Seed"/> of the run's configuration. That includes a clock
  /// seed baked into the configuration when it was created from properties without a text seed
  /// (see <see cref="Prop.PropMain.TextSeed"/>), so the reported value always reproduces the run.
  /// </para>
  /// <para>
  /// Reported from the moment a run is claimed, in every result including errors and
  /// cancellation, and kept across pause and resume. 0 for <see cref="EnGenResult.None"/>
  /// (never ran, or cleared); 0 is also a valid seed, so check <see cref="Result"/> to tell them apart.
  /// </para>
  /// </remarks>
  public long Seed { get; init; } = 0;

  /// <summary>
  /// Completion progress: from 0.0 to 1.0.
  /// </summary>
  /// <remarks>
  /// <para>
  /// For consumers, so they can show a progress bar directly using this value. For example,
  /// 0.37 would mean generation is 37% complete.
  /// </para>
  /// <para>
  /// Approximate: each generation phase owns a fixed share of the range, roughly matching its
  /// expected duration, and progress within a phase fills that share. Updated while
  /// <see cref="EnGenResult.Running"/> at every phase transition and after every map step.
  /// </para>
  /// <para>
  /// Never decreases within a run, and a resumed run continues from the paused value.
  /// Exactly 1.0 only for <see cref="EnGenResult.Finished"/>; paused, failed, canceled and
  /// validation-failed runs keep the value they reached. A fresh run starts at 0.0.
  /// </para>
  /// </remarks>
  public float Completion { get; init; } = 0.0f;

  /// <summary>
  /// Processing time the generator has spent on this run so far.
  /// </summary>
  /// <remarks>
  /// <para>
  /// Measured by the worker itself from the start of execution to its terminal state, so it is
  /// exact (no polling delay of the consumer) and excludes the time needed to hand the world
  /// over. Cumulative across <see cref="EnGenResult.Paused"/> and resume: time spent paused
  /// between segments is not counted. While <see cref="EnGenResult.Running"/>, it is the time
  /// up to the latest progress update.
  /// </para>
  /// <para>
  /// Diagnostic only: it depends on the machine and its load, never influences generation and
  /// is not part of the world, so determinism of generated data is unaffected.
  /// <see cref="TimeSpan.Zero"/> for <see cref="EnGenResult.None"/> and for a start that
  /// failed to launch; a resume that failed to launch keeps the paused value.
  /// </para>
  /// </remarks>
  public TimeSpan Elapsed { get; init; } = TimeSpan.Zero;

  /// <summary>
  /// Exception that terminated generation, or the reason why a paused run could not be resumed.
  /// Always non-<see langword="null"/> for <see cref="EnGenResult.Error"/>. For <see cref="EnGenResult.Paused"/>
  /// it is set only after a resume that failed to launch, which leaves the run paused; the next
  /// successful resume clears it. Check <see cref="Result"/>, not this value, to detect a failed run.
  /// Stays <see langword="null"/> for <see cref="EnGenResult.Cancelled"/>, which is a requested
  /// outcome, not a failure, and for <see cref="EnGenResult.ValidationError"/>, which reports its
  /// cause through <see cref="ValidationIssues"/> instead of an exception.
  /// </summary>
  public Exception? Error { get; init; }

  /// <summary>
  /// Every issue reported by the validators (graph and map) of this run so far, in reporting
  /// order; never <see langword="null"/>.
  /// </summary>
  /// <remarks>
  /// <para>
  /// Invariant: contains an <see cref="EnIssueSeverity.Error"/> issue if and only if
  /// <see cref="Result"/> is <see cref="EnGenResult.ValidationError"/>. The cause of
  /// <see cref="EnGenResult.Error"/> is carried by <see cref="Error"/> instead.
  /// </para>
  /// <para>
  /// Warnings never fail a run: they may appear in any status published after a validator ran,
  /// including <see cref="EnGenResult.Running"/>, <see cref="EnGenResult.Paused"/> and
  /// <see cref="EnGenResult.Finished"/>, and they are kept across pause and resume.
  /// Empty for <see cref="EnGenResult.None"/> and before the first validator ran.
  /// </para>
  /// </remarks>
  public IReadOnlyList<LilIssue> ValidationIssues { get; init; } = [];

  #endregion
}
