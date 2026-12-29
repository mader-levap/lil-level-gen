using System;
using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Data.Config;

/// <summary>
/// General configuration data.
/// </summary>
/// <remarks>
/// Data here has a critical impact on generation.
/// </remarks>
public sealed record CnfGeneral
{
  /// <summary>Default seed.</summary>
  public const long DefaultSeed = 0L;

  /// <summary>Default degeneration degree - no degeneration at all.</summary>
  public const float DefaultDegeneration = 0.0f;

  /// <summary>Default wear - everything looks new.</summary>
  public const float DefaultWear = 0.0f;

  #region Defaults

  /// <summary>Default instance.</summary>
  public static CnfGeneral Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>
  /// World seed from which all other seeds are derived deterministically.
  /// Two runs with the same configuration produce identical output.
  /// </summary>
  public long Seed { get; init; } = DefaultSeed;

  /// <summary>
  /// Level of degeneration. The more the world is degenerated, the worse the effects on map generation.
  /// 0.0 means no corruption.
  /// </summary>
  public float Degeneration { get; init; } = DefaultDegeneration;

  /// <summary>
  /// How worn the level looks, 0 (new) to 1 (fully worn out). Only natural ageing, such as chipped paint, dirt and rust; what
  /// should not be there comes from <see cref="Degeneration"/>. It doesn't influence what is generated.
  /// </summary>
  public float Wear { get; init; } = DefaultWear;

  #endregion

  #region Helpers

  /// <summary>
  /// Checks that this config can be used for generation.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">
  /// <see cref="Degeneration"/> is not finite or is negative, or <see cref="Wear"/> is not from 0 to 1.
  /// </exception>
  public void Validate()
  {
    ConfigChecks.FiniteAtLeast(Degeneration, 0f, nameof(Degeneration));
    ConfigChecks.Chance(Wear, nameof(Wear));
  }

  #endregion
}
