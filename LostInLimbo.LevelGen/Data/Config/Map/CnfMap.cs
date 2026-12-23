using System;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Data.Config.Map;

/// <summary>
/// <para>Map configuration data.</para>
/// </summary>
/// <remarks>
/// <para>
/// Mostly a placeholder: only validator and debug options so far.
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

  /// <summary>
  /// Debug options (forced builder and similar).
  /// </summary>
  public CnfMapDebug DebugOpts { get; init; } = CnfMapDebug.Default;

  #endregion

  #region Helpers

  /// <summary>
  /// Checks that this map generation config can be used for map generation.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A value of ValidatorOpts is out of range.</exception>
  /// <exception cref="ArgumentException">ValidatorOpts or DebugOpts is null, or DebugOpts is invalid.</exception>
  public void Validate()
  {
    ConfigChecks.NotNull(ValidatorOpts, nameof(ValidatorOpts));
    ConfigChecks.NotNull(DebugOpts, nameof(DebugOpts));

    ValidatorOpts.Validate();
    DebugOpts.Validate();
  }

  #endregion
}