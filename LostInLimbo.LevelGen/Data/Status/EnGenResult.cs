namespace LostInLimbo.LevelGen.Data.Status;

/// <summary>
/// Lifecycle state and result of a generation run.
/// </summary>
/// <remarks>
/// Lifecycle: <see cref="None"/> (never ran) → <see cref="Running"/> → <see cref="Paused"/> (optional) →
/// <see cref="Finished"/>, <see cref="ValidationError"/>, <see cref="Error"/> or <see cref="Cancelled"/>.
/// <para>
/// <see cref="Cancelled"/>, <see cref="ValidationError"/> and <see cref="Error"/> are terminal just
/// like <see cref="Finished"/>: they cannot be resumed, only a fresh <c>Start</c> or a <c>Restore</c> of another world
/// replaces them. Partial data of a canceled run is discarded.
/// </para>
/// <para>
/// Unlike <see cref="Error"/>, <see cref="ValidationError"/> exposes the world built up to the
/// failing check (see <see cref="Api.LevelGenSession.World"/>), so a consumer can inspect the graph
/// and debug the issue; the issues themselves are reported through <see cref="GenerationStatus.ValidationIssues"/>.
/// </para>
/// </remarks>
public enum EnGenResult : byte
{
  /// <summary>Generation has not run yet.</summary>
  None,
  /// <summary>Generation is running at this moment.</summary>
  Running,
  /// <summary>
  /// Generation paused. Can happen if the run kind is not <c>All</c>, if a pause was explicitly requested, or right
  /// after restoring a world.
  /// Incomplete, but consistent map data is available.
  /// </summary>
  Paused,
  /// <summary>Generation finished successfully. Completed map data is available.</summary>
  Finished,
  /// <summary>
  /// Generation failed on validation. Graph or graph and map data is available, though it may be
  /// incomplete, inconsistent or erroneous. For debugging; see
  /// <see cref="GenerationStatus.ValidationIssues"/> for the failed checks.
  /// </summary>
  ValidationError,
  /// <summary>Generation failed. See <see cref="GenerationStatus.Error"/> for details.</summary>
  Error,
  /// <summary>Generation was canceled.</summary>
  Cancelled,
}
