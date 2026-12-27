using System;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Data.Config.Map;

/// <summary>
/// <para>Map configuration data: what a map starts with, how large things are, and validator and debug options.</para>
/// </summary>
public sealed record CnfMap
{
  #region Defaults

  /// <summary>Default instance.</summary>
  public static CnfMap Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>
  /// What the map starts with: a whole level, or only a part of one.
  /// </summary>
  public CnfMapStart Start { get; init; } = CnfMapStart.Default;

  /// <summary>
  /// How large rooms and buildings normally are.
  /// </summary>
  public CnfMapScale Scale { get; init; } = CnfMapScale.Default;

  /// <summary>
  /// Validator options.
  /// </summary>
  public CnfValidMapOpt ValidatorOpts { get; init; } = CnfValidMapOpt.Default;

  /// <summary>
  /// Debug options; none so far.
  /// </summary>
  public CnfMapDebug DebugOpts { get; init; } = CnfMapDebug.Default;

  #endregion

  #region Helpers

  /// <summary>
  /// Checks that this map generation config can be used for map generation.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A value of Start, Scale or ValidatorOpts is out of range.</exception>
  /// <exception cref="ArgumentException">A section is null, or Start is invalid.</exception>
  public void Validate()
  {
    ConfigChecks.NotNull(Start, nameof(Start));
    ConfigChecks.NotNull(Scale, nameof(Scale));
    ConfigChecks.NotNull(ValidatorOpts, nameof(ValidatorOpts));
    ConfigChecks.NotNull(DebugOpts, nameof(DebugOpts));

    Start.Validate();
    Scale.Validate();
    ValidatorOpts.Validate();
    DebugOpts.Validate();
  }

  #endregion
}