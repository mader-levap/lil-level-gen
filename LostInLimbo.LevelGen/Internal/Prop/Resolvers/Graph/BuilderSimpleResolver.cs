using LostInLimbo.LevelGen.Data.Config.Graph.Builder;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Internal.Prop.Data;

namespace LostInLimbo.LevelGen.Internal.Prop.Resolvers.Graph;

/// <summary>
/// Resolves simple graph builder configuration.
/// </summary>
/// <param name="propMain">Property dataset.</param>
/// <param name="propData">Internal data supporting config generation.</param>
internal sealed class BuilderSimpleResolver(PropMain propMain, PropData propData)
  : AResolver<CnfGraphBuilderSimple>(propMain, propData, SaltBuilderSimpleResolver)
{
  /// <summary>Salt for the simple builder resolver sub-seed; keeps its draws off the graph resolver's stream.</summary>
  private const long SaltBuilderSimpleResolver = 0x6366676273696D70; // "cfgbsimp"

  // Draw ranges: each pair is [Min, MaxExclusive).

  /// <summary>Smallest drawn <see cref="CnfGraphBuilderSimple.ChokepointChance"/> (inclusive).</summary>
  private const float ChokepointChanceMin = 0.2f;
  /// <summary>Upper bound of the drawn <see cref="CnfGraphBuilderSimple.ChokepointChance"/> (exclusive).</summary>
  private const float ChokepointChanceMaxExclusive = 0.95f;

  /// <summary>Smallest drawn <see cref="CnfGraphBuilderSimple.MaxExtraDegree"/> (inclusive).</summary>
  private const int MaxExtraDegreeMin = 2;
  /// <summary>Upper bound of the drawn <see cref="CnfGraphBuilderSimple.MaxExtraDegree"/> (exclusive).</summary>
  private const int MaxExtraDegreeMaxExclusive = 6;

  /// <summary>Smallest drawn <see cref="CnfGraphBuilderSimple.MaxExtraDegreeStar"/> (inclusive).</summary>
  private const int MaxExtraDegreeStarMin = 4;
  /// <summary>Upper bound of the drawn <see cref="CnfGraphBuilderSimple.MaxExtraDegreeStar"/> (exclusive).</summary>
  private const int MaxExtraDegreeStarMaxExclusive = 9;

  /// <inheritdoc/>
  /// <remarks>
  /// Resolve simple builder configuration.
  /// </remarks>
  /// <returns>Simple builder configuration.</returns>
  public override CnfGraphBuilderSimple Execute()
  {
    return CnfGraphBuilderSimple.Default with
    {
      ChokepointChance = Random.NextFloat(ChokepointChanceMin, ChokepointChanceMaxExclusive),
      MaxExtraDegree = Random.NextInt(MaxExtraDegreeMin, MaxExtraDegreeMaxExclusive),
      MaxExtraDegreeStar = Random.NextInt(MaxExtraDegreeStarMin, MaxExtraDegreeStarMaxExclusive),
    };
  }
}