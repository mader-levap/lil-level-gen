using System;
using LostInLimbo.LevelGen.Data.Result.Stats;

namespace LostInLimbo.LevelGen.Data.Config;

/// <summary>
/// Debug configuration data.
/// </summary>
/// <remarks>
/// Used in tests and development for debugging. Not used in the actual game.
/// </remarks>
public sealed record CnfDebug
{
  /// <summary>Default total sleep of the test map builder, in milliseconds.</summary>
  public const int DefaultTestBuilderSleep = 0;

  /// <summary>Default number of map steps the test map builder runs.</summary>
  public const int DefaultTestBuilderSteps = 10;

  #region Defaults

  /// <summary>Default instance.</summary>
  public static CnfDebug Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>
  /// If true, the run throws an exception right at its start, which ends it with
  /// <see cref="Data.Status.EnGenResult.Error"/>.
  /// </summary>
  public bool FailAtStart { get; init; } = false;

  /// <summary>
  /// If true, the graph build reports failure, which fails the whole run.
  /// </summary>
  public bool FailGraphBuild { get; init; } = false;

  /// <summary>
  /// If true, graph validation reports failure after a successful build, which ends the run
  /// with <see cref="Data.Status.EnGenResult.ValidationError"/> and exposes the built graph.
  /// Independent of <see cref="Graph.Validator.CnfValidGraphOpt.Enabled"/>: the deliberate
  /// failure is reported even when validation is disabled.
  /// </summary>
  public bool FailGraphValidation { get; init; } = false;

  /// <summary>
  /// If true, a successful graph validation additionally reports a warning
  /// (<see cref="Data.Status.EnIssueCode.DebugWarning"/>). A warning never fails the run, so this
  /// lets tests follow a warning through the pipeline into
  /// <see cref="Data.Status.GenerationStatus.ValidationIssues"/>. Independent of
  /// <see cref="Graph.Validator.CnfValidGraphOpt.Enabled"/>.
  /// </summary>
  public bool WarnGraphValidation { get; init; } = false;

  /// <summary>
  /// If not null, generation stops after the given phase finishes, as if paused at the beginning of the next phase.
  /// </summary>
  /// <remarks>
  /// <para>
  /// The run reports <see cref="Status.EnGenResult.Paused"/> and publishes its world, whose
  /// phase is the next one (e.g. <see cref="EnPhase.Map"/> with a complete graph and no map
  /// steps for <see cref="EnPhase.Graph"/>). Lets tests skip the work of later phases.
  /// </para>
  /// <para>
  /// The stop fires once, when the phase finishes: resuming continues normally. A validation
  /// failure still wins, as the phase did not finish. <see cref="EnPhase.Finalization"/> and
  /// <see cref="EnPhase.Completed"/> have no effect - the run finishes as usual.
  /// </para>
  /// </remarks>
  public EnPhase? EndAtPhase { get; init; } = null;

  /// <summary>
  /// How long the test map builder (builder <c>"test"</c>, see <see cref="Map.CnfMapDebug.ForcedBuilder"/>)
  /// pretends to work, in milliseconds; 0 returns immediately. Other builders ignore it. Split evenly across
  /// <see cref="TestBuilderSteps"/> steps: the per-step sleep is this value divided by the step count
  /// (integer division).
  /// </summary>
  public int TestBuilderSleep { get; init; } = DefaultTestBuilderSleep;

  /// <summary>
  /// How many map steps the test map builder runs before its map is complete; other builders ignore it.
  /// Each run kind advances a different number of steps: All runs all remaining steps, Area and Step run a
  /// single step and then pause. Must be at least 1.
  /// </summary>
  public int TestBuilderSteps { get; init; } = DefaultTestBuilderSteps;

  #endregion

  #region Helpers

  /// <summary>
  /// Checks that this config can be used.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A numeric setting is out of range or <see cref="EndAtPhase"/> is not a defined phase.</exception>
  public void Validate()
  {
    if (TestBuilderSleep < 0)
      throw new ArgumentOutOfRangeException(nameof(TestBuilderSleep), TestBuilderSleep, "Test builder sleep must be >= 0 milliseconds.");

    if (TestBuilderSteps < 1)
      throw new ArgumentOutOfRangeException(nameof(TestBuilderSteps), TestBuilderSteps, "Test builder steps must be >= 1.");

    if (EndAtPhase is { } endAtPhase && !Enum.IsDefined(typeof(EnPhase), endAtPhase))
      throw new ArgumentOutOfRangeException(nameof(EndAtPhase), endAtPhase, "End-at phase must be a defined phase or null.");
  }

  #endregion
}
