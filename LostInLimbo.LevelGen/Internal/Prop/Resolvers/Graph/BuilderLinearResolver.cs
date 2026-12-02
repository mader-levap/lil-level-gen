using LostInLimbo.LevelGen.Data.Config.Graph.Builder;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Internal.Prop.Data;

namespace LostInLimbo.LevelGen.Internal.Prop.Resolvers.Graph;

/// <summary>
/// Resolves linear graph builder configuration.
/// </summary>
/// <param name="propMain">Property dataset.</param>
/// <param name="propData">Internal data supporting config generation.</param>
internal sealed class BuilderLinearResolver(PropMain propMain, PropData propData)
  : AResolver<CnfGraphBuilderLinear>(propMain, propData, SaltBuilderLinearResolver)
{
  /// <summary>Salt for the linear builder resolver sub-seed; keeps its draws off the graph resolver's stream.</summary>
  private const long SaltBuilderLinearResolver = 0x636667626C696E72; // "cfgblinr"

  // Draw ranges: each pair is [Min, MaxExclusive).

  /// <summary>Smallest drawn <see cref="CnfGraphBuilderLinear.MaxEdges"/> (inclusive).</summary>
  private const int MaxEdgesMin = 3;
  /// <summary>Upper bound of the drawn <see cref="CnfGraphBuilderLinear.MaxEdges"/> (exclusive).</summary>
  private const int MaxEdgesMaxExclusive = 7;

  /// <summary>Smallest drawn <see cref="CnfGraphBuilderLinear.MaxExtraDegree"/> (inclusive).</summary>
  private const int MaxExtraDegreeMin = 2;
  /// <summary>Upper bound of the drawn <see cref="CnfGraphBuilderLinear.MaxExtraDegree"/> (exclusive).</summary>
  private const int MaxExtraDegreeMaxExclusive = 5;

  /// <summary>Smallest drawn <see cref="CnfGraphBuilderLinear.MaxConditionPerRel"/> (inclusive).</summary>
  private const int MaxConditionPerRelMin = 1;
  /// <summary>Upper bound of the drawn <see cref="CnfGraphBuilderLinear.MaxConditionPerRel"/> (exclusive).</summary>
  private const int MaxConditionPerRelMaxExclusive = 5;

  /// <summary>Smallest drawn <see cref="CnfGraphBuilderLinear.MaxConditionDistance"/> (inclusive).</summary>
  private const int MaxConditionDistanceMin = 2;
  /// <summary>Upper bound of the drawn <see cref="CnfGraphBuilderLinear.MaxConditionDistance"/> (exclusive).</summary>
  private const int MaxConditionDistanceMaxExclusive = 5;

  /// <summary>Smallest drawn <see cref="CnfGraphBuilderLinear.MaxSkipDistance"/> (inclusive).</summary>
  private const int MaxSkipDistanceMin = 1;
  /// <summary>Upper bound of the drawn <see cref="CnfGraphBuilderLinear.MaxSkipDistance"/> (exclusive).</summary>
  private const int MaxSkipDistanceMaxExclusive = 4;

  /// <summary>Smallest drawn <see cref="CnfGraphBuilderLinear.ChanceObstacleBypass"/> (inclusive).</summary>
  private const float ChanceObstacleBypassMin = 0f;
  /// <summary>Upper bound of the drawn <see cref="CnfGraphBuilderLinear.ChanceObstacleBypass"/> (exclusive); bypasses stay rare.</summary>
  private const float ChanceObstacleBypassMaxExclusive = 0.05f;

  /// <inheritdoc/>
  /// <remarks>
  /// Resolve linear builder configuration.
  /// </remarks>
  /// <returns>Linear builder configuration.</returns>
  public override CnfGraphBuilderLinear Execute()
  {
    return CnfGraphBuilderLinear.Default with
    {
      MaxEdges = Random.NextInt(MaxEdgesMin, MaxEdgesMaxExclusive),
      MaxExtraDegree = Random.NextInt(MaxExtraDegreeMin, MaxExtraDegreeMaxExclusive),
      MaxConditionPerRel = Random.NextInt(MaxConditionPerRelMin, MaxConditionPerRelMaxExclusive),
      MaxConditionDistance = Random.NextInt(MaxConditionDistanceMin, MaxConditionDistanceMaxExclusive),
      MaxSkipDistance = Random.NextInt(MaxSkipDistanceMin, MaxSkipDistanceMaxExclusive),
      ChanceObstacleBypass = Random.NextFloat(ChanceObstacleBypassMin, ChanceObstacleBypassMaxExclusive),
    };
  }
}
