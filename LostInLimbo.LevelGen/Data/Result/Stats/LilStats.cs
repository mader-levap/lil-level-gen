namespace LostInLimbo.LevelGen.Data.Result.Stats;

/// <summary>
/// <para>Statistics about the created world.</para>
/// </summary>
public sealed record LilStats
{
  /// <summary>How many map steps were made during generation so far (see <see cref="EnPhase.Map"/>).</summary>
  public long Steps { get; set; } = 0;

  /// <summary>How often the map could not follow the graph as asked and took a simpler way that still works. Not counted yet.</summary>
  public long GraphFallbacks { get; set; } = 0;

  /// <summary>How often two areas were joined by a portal because no ordinary way fitted. Not counted yet.</summary>
  public long PortalFallbacks { get; set; } = 0;

  /// <summary>How many fixtures a room should have had (e.g. a stove) but had no place for. Not counted yet.</summary>
  public long FixturesLeftOut { get; set; } = 0;
}