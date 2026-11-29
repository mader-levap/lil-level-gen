namespace LostInLimbo.LevelGen.Data.Status;

/// <summary>
/// Severity of a <see cref="LilIssue"/> reported by a validator or a generation pass.
/// </summary>
/// <remarks>
/// There is deliberately no value 0, so a <see langword="default"/> severity is detectably invalid.
/// </remarks>
public enum EnIssueSeverity : byte
{
  /// <summary>Suspicious but harmless; never fails a result (see <see cref="LilResult.Success"/>).</summary>
  Warning = 1,
  /// <summary>A real problem; any error fails a result.</summary>
  Error = 2,
}
