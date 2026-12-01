using System;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Data.Config.Map;

/// <summary>
/// <para>Map configuration data.</para>
/// </summary>
/// <remarks>
/// <para>
/// Currently placeholder.
/// </para>
/// </remarks>
public sealed record CnfMap
{
  // Constants here

  #region Defaults

  /// <summary>Default instance.</summary>
  public static CnfMap Default { get; } = new();

  #endregion

  #region Fields

  // actual fields here

  /// <summary>
  /// Validator options.
  /// </summary>
  public CnfValidMapOpt ValidatorOpts { get; init; } = CnfValidMapOpt.Default;

  #endregion

  #region Helpers

  /// <summary>
  /// Checks that this map generation config can be used for map generation.
  /// </summary>
  /// <exception cref="ArgumentException">ValidatorOpts is null.</exception>
  public void Validate()
  {
    ConfigChecks.NotNull(ValidatorOpts, nameof(ValidatorOpts));

    ValidatorOpts.Validate();
  }

  #endregion
}