using System;
using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Data.Config.Graph.Builder;

/// <summary>
/// <para>Configuration of the Simple graph builder (<see cref="EnGraphBuilder.Simple"/>): passage chokepoint chance and degree caps.</para>
/// </summary>
public sealed record CnfGraphBuilderSimple
{
  #region Defaults

  /// <summary>Default instance.</summary>
  public static CnfGraphBuilderSimple Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>
  /// Chance that a given relationship is a chokepoint (only one physical passage allowed for map generation).
  /// </summary>
  public float ChokepointChance { get; init; } = 0.5f;

  /// <summary>
  /// Total-degree eligibility threshold for the extra-relationships phase: nodes whose degree has reached this cap are skipped,
  /// so extras never push total degree above it (inclusive).
  /// </summary>
  public int MaxExtraDegree { get; init; } = 4;

  /// <summary>
  /// Maximum number of relationships a node may gain in the skeleton phase (inclusive). A central node that reaches this cap
  /// hands its remaining nodes over to a new central.
  /// </summary>
  public int MaxExtraDegreeStar { get; init; } = 7;

  #endregion

  #region Helpers

  /// <summary>
  /// Checks that this config can be used for generation.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A value is out of range.</exception>
  public void Validate()
  {
    ConfigChecks.Chance(ChokepointChance, nameof(ChokepointChance));
    ConfigChecks.AtLeast(MaxExtraDegree, 0, nameof(MaxExtraDegree));
    ConfigChecks.AtLeast(MaxExtraDegreeStar, 2, nameof(MaxExtraDegreeStar));
  }

  #endregion
}
