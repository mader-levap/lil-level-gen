using System;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Internal.Prop.Data;

namespace LostInLimbo.LevelGen.Internal.Prop.Resolvers;

/// <summary>
/// Resolves general configuration.
/// </summary>
/// <param name="propMain">Property dataset.</param>
/// <param name="propData">Internal data supporting config generation.</param>
internal sealed class GeneralResolver(PropMain propMain, PropData propData)
  : AResolver<CnfGeneral>(propMain, propData, SaltGeneralResolver)
{
  /// <summary>Salt for the general resolver sub-seed; keeps this pass off other passes' streams.</summary>
  private const long SaltGeneralResolver = 0x63666767656E; // "cfggen"

  /// <summary>Center of the degeneration range per difficulty step.</summary>
  private const float DegenerationPerDifficulty = 10.0f;

  /// <summary>Half-width of the degeneration range around its center.</summary>
  private const float DegenerationSpread = 20.0f;

  /// <summary>Lowest allowed degeneration; the range is clamped to it.</summary>
  private const float MinDegeneration = 0.0f;

  /// <summary>Range of wear at the lowest difficulty.</summary>
  private const float EasiestWearFrom = 0.1f, EasiestWearTo = 0.5f;

  /// <summary>Range of wear at the highest difficulty.</summary>
  private const float HardestWearFrom = 0.5f, HardestWearTo = 1.0f;

  /// <inheritdoc/>
  /// <remarks>
  /// Resolve general configuration based on given property dataset.
  /// </remarks>
  /// <returns>Resolved general configuration.</returns>
  public override CnfGeneral Execute()
  {
    return CnfGeneral.Default with
    {
      Seed = ResolveSeed(),
      Degeneration = ResolveDegeneration(),
      Wear = ResolveWear(), // drawn last, so the values above don't depend on it
    };
  }

  #region Field resolvers

  /// <summary>
  /// Resolve the world seed. It is resolved once by <see cref="ConfigGenerator"/> (text-seed hash
  /// or clock, see <see cref="PropMain.TextSeed"/>) and passed in through
  /// <see cref="PropData.WorldSeed"/>; this resolver never reads the clock itself.
  /// </summary>
  /// <returns>Seed.</returns>
  private long ResolveSeed()
  {
    return PropData.WorldSeed;
  }

  /// <summary>
  /// Resolve degeneration level. Scales strictly with difficulty, though there is still high variance.
  /// </summary>
  /// <remarks>
  /// Treats <see cref="PropMain.Difficulty"/> as step: each step has its own range from - to and actual
  /// degeneration is chosen from that range. Lower value is capped at 0.0.
  /// </remarks>
  /// <returns>Degeneration level.</returns>
  private float ResolveDegeneration()
  {
    float baseValue = PropMain.Difficulty * DegenerationPerDifficulty;
    float from = Math.Max(MinDegeneration, baseValue - DegenerationSpread);
    float to = baseValue + DegenerationSpread;
    return Random.NextFloat(from, to);
  }

  /// <summary>
  /// Resolve wear. Its range moves evenly with difficulty from the easiest to the hardest one, so even
  /// the easiest level shows some age.
  /// </summary>
  /// <returns>Wear, 0 to 1.</returns>
  private float ResolveWear()
  {
    float share = (float)PropMain.Difficulty / PropMain.MaxDifficulty;
    float from = EasiestWearFrom + (HardestWearFrom - EasiestWearFrom) * share;
    float to = EasiestWearTo + (HardestWearTo - EasiestWearTo) * share;
    return Random.NextFloat(from, to);
  }

  #endregion
}