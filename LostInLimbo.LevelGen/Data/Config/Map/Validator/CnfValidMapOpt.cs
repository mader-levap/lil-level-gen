using System;

namespace LostInLimbo.LevelGen.Data.Config.Map.Validator;

/// <summary>
/// Options controlling map validation in the finalization phase. Currently PLACEHOLDER.
/// </summary>
public sealed record CnfValidMapOpt
{
  #region Defaults

  /// <summary>Default instance.</summary>
  public static CnfValidMapOpt Default { get; } = new();

  /// <summary>Default for <see cref="MaxIssuesPerCode"/>.</summary>
  public const int DefaultMaxIssuesPerCode = 20;

  /// <summary>Default with validation enabled.</summary>
  public static CnfValidMapOpt DefEnabled { get; } = Default with { Enabled = true };

  #endregion

  #region Fields

  /// <summary>
  /// If true, the generator validates the map in the finalization phase. Only the generator reads
  /// this switch; the validator itself always validates when called.
  /// </summary>
  public bool Enabled { get; init; } = false;

  /// <summary>
  /// Most issues reported per issue code (and severity); 0 = unlimited. Past the limit the validator
  /// reports one summary issue with the same code and severity ("… and N more") and no subjects,
  /// so a systematic error cannot flood the result.
  /// </summary>
  public int MaxIssuesPerCode { get; init; } = DefaultMaxIssuesPerCode;

  #endregion

  #region Helpers

  /// <summary>Checks that these options can be used for validation.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><see cref="MaxIssuesPerCode"/> is negative.</exception>
  public void Validate()
  {
    if (MaxIssuesPerCode < 0)
      throw new ArgumentOutOfRangeException(nameof(MaxIssuesPerCode), MaxIssuesPerCode, "The issue cap must not be negative (0 = unlimited).");
  }

  #endregion
}
