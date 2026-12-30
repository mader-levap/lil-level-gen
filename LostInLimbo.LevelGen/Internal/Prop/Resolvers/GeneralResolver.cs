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

  /// <summary>Least wear at the highest difficulty. At the lowest one it is 0.</summary>
  private const float HardestWearFrom = 0.5f;

  /// <summary>Width of the range of wear at the lowest difficulty, and the full one.</summary>
  private const float EasiestWearWidth = 0.1f, FullWearWidth = 0.5f;

  /// <summary>Difficulty from which on the range of wear has its full width. Lower value = the most possible wear grows faster.</summary>
  private const int FullWearWidthDifficulty = 10;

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
  /// Resolve wear. Easy levels are nearly new; how worn a level can get grows quickly with difficulty,
  /// how worn it has to be only slowly.
  /// </summary>
  /// <remarks>
  /// The lower bound grows with the square of the difficulty. The upper one lies above it by a width that grows evenly up to
  /// <see cref="FullWearWidthDifficulty"/> and stays the same from there on.
  /// </remarks>
  /// <returns>Wear, 0 to 1.</returns>
  private float ResolveWear()
  {
    float share = (float)PropMain.Difficulty / PropMain.MaxDifficulty;
    float from = HardestWearFrom * share * share;
    float widthShare = Math.Min(1.0f, (float)PropMain.Difficulty / FullWearWidthDifficulty);
    float width = Math.Min(FullWearWidth, EasiestWearWidth + (FullWearWidth - EasiestWearWidth) * widthShare);
    return Random.NextFloat(from, from + width);
  }

  #endregion
}