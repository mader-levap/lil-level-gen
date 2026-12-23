namespace LostInLimbo.LevelGen.Data.Result.Stats;

/// <summary>
/// <para>Statistics about the created world.</para>
/// </summary>
public sealed record LilStats
{
  /// <summary>How many map steps were made during generation so far (see <see cref="EnPhase.Map"/>).</summary>
  public long Steps { get; set; } = 0;
}