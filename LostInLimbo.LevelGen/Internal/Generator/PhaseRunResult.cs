using System;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelGen.Internal.Generator;

/// <summary>
/// Result of one phase run (<see cref="Graph.GraphGenerator.Execute"/> or
/// <see cref="Map.MapGenerator.ExecuteStep"/>): the outcome of the run plus the issues that
/// explain it.
/// </summary>
/// <param name="Outcome">What happened during the run; see <see cref="EnGenerationOutcome"/>.</param>
/// <param name="Result">
/// Issues of the run: the build errors for <see cref="EnGenerationOutcome.BuildFailed"/>,
/// otherwise the validation issues. Holds at least one error if and only if
/// <paramref name="Outcome"/> is not <see cref="EnGenerationOutcome.Success"/>; a successful
/// run may still carry validation warnings.
/// </param>
internal sealed record PhaseRunResult(EnGenerationOutcome Outcome, LilResult Result)
{
  /// <summary>Creates a successful result.</summary>
  /// <param name="validation">Successful validation result, possibly with warnings; <see langword="null"/> means no issues.</param>
  /// <returns>Result with <see cref="EnGenerationOutcome.Success"/>.</returns>
  /// <exception cref="ArgumentException"><paramref name="validation"/> contains an error.</exception>
  public static PhaseRunResult Succeed(LilResult? validation = null)
  {
    validation ??= LilResult.Succeed();
    if (!validation.Success)
      throw new ArgumentException("A successful run must not carry errors.", nameof(validation));

    return new PhaseRunResult(EnGenerationOutcome.Success, validation);
  }

  /// <summary>Creates a result for a failed build.</summary>
  /// <param name="result">Failed build result.</param>
  /// <returns>Result with <see cref="EnGenerationOutcome.BuildFailed"/>.</returns>
  /// <exception cref="ArgumentException"><paramref name="result"/> has no error.</exception>
  public static PhaseRunResult FailBuild(LilResult result)
    => new(EnGenerationOutcome.BuildFailed, RequireFailure(result));

  /// <summary>Creates a result for a phase result rejected by validation.</summary>
  /// <param name="result">Failed validation result.</param>
  /// <returns>Result with <see cref="EnGenerationOutcome.ValidationFailed"/>.</returns>
  /// <exception cref="ArgumentException"><paramref name="result"/> has no error.</exception>
  public static PhaseRunResult FailValidation(LilResult result)
    => new(EnGenerationOutcome.ValidationFailed, RequireFailure(result));

  /// <summary>Guards the result of a failed outcome.</summary>
  /// <param name="result">Result to check.</param>
  /// <returns>The result, unchanged.</returns>
  /// <exception cref="ArgumentException">The result is null or has no error.</exception>
  private static LilResult RequireFailure(LilResult result)
  {
    if (result is null || result.Success)
      throw new ArgumentException("A failed outcome must carry at least one error.", nameof(result));

    return result;
  }
}
