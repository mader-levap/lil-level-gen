using System;

namespace LostInLimbo.LevelGen.Data.Config.Map.Validator;

/// <summary>
/// Options controlling map validation: the validation step in the finalization phase and
/// <see cref="Api.Map.LevelMapValidation"/>.
/// </summary>
public sealed record CnfValidMapOpt
{
  #region Defaults

  /// <summary>Default instance.</summary>
  public static CnfValidMapOpt Default { get; } = new();

  /// <summary>Default for <see cref="MaxIssuesPerCode"/>.</summary>
  public const int DefaultMaxIssuesPerCode = 20;

  /// <summary>Default for <see cref="MinWindowGlass"/>, metres.</summary>
  public const float DefaultMinWindowGlass = 0.1f;

  /// <summary>Default for <see cref="MinWalkWidth"/>, metres.</summary>
  public const float DefaultMinWalkWidth = 0.6f;

  /// <summary>Default for <see cref="MinWalkHeight"/>, metres.</summary>
  public const float DefaultMinWalkHeight = 1.7f;

  /// <summary>Default for <see cref="MinCrawlSize"/>, metres.</summary>
  public const float DefaultMinCrawlSize = 0.5f;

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

  /// <summary>
  /// Least clear size of a window (or a run of joined windows) each way, metres: its glass. Clear size is the rect
  /// less, at each edge, the larger of the inset and what perpendicular boundaries cover. 0 disables the check.
  /// </summary>
  public float MinWindowGlass { get; init; } = DefaultMinWindowGlass;

  /// <summary>
  /// Least clear width of a doorway or arch two or more rows high (or a run of joined ones), and least visible width of
  /// a flight of stairs, metres. 0 disables both checks.
  /// </summary>
  public float MinWalkWidth { get; init; } = DefaultMinWalkWidth;

  /// <summary>Least clear height of a doorway or arch two or more rows high, metres. 0 disables the check.</summary>
  public float MinWalkHeight { get; init; } = DefaultMinWalkHeight;

  /// <summary>
  /// Least clear size each way of an opening crawled through, metres: a hatch, vent or hole, and a doorway or arch
  /// one row high. 0 disables the check.
  /// </summary>
  public float MinCrawlSize { get; init; } = DefaultMinCrawlSize;

  #endregion

  #region Helpers

  /// <summary>Checks that these options can be used for validation.</summary>
  /// <exception cref="ArgumentOutOfRangeException">
  /// <see cref="MaxIssuesPerCode"/> is negative, or an opening minimum is negative or not finite.
  /// </exception>
  public void Validate()
  {
    if (MaxIssuesPerCode < 0)
      throw new ArgumentOutOfRangeException(nameof(MaxIssuesPerCode), MaxIssuesPerCode, "The issue cap must not be negative (0 = unlimited).");
    CheckMinimum(MinWindowGlass, nameof(MinWindowGlass));
    CheckMinimum(MinWalkWidth, nameof(MinWalkWidth));
    CheckMinimum(MinWalkHeight, nameof(MinWalkHeight));
    CheckMinimum(MinCrawlSize, nameof(MinCrawlSize));
  }

  /// <summary>Throws unless a minimum size is finite and not negative.</summary>
  private static void CheckMinimum(float value, string name)
  {
    if (!(value >= 0f && value < float.PositiveInfinity))
      throw new ArgumentOutOfRangeException(name, value, "A minimum opening size must be finite and not negative (0 disables the check).");
  }

  #endregion
}
