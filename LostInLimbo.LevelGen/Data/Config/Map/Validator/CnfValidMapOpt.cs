namespace LostInLimbo.LevelGen.Data.Config.Map.Validator;

/// <summary>
/// Options controlling map validation in the finalization phase. Currently PLACEHOLDER.
/// </summary>
public sealed record CnfValidMapOpt
{
  #region Defaults

  /// <summary>Default instance.</summary>
  public static CnfValidMapOpt Default { get; } = new();

  /// <summary>Default with validation enabled.</summary>
  public static CnfValidMapOpt DefEnabled { get; } = Default with { Enabled = true };

  #endregion

  #region Fields

  /// <summary>
  /// If true, the generator validates the map in the finalization phase. Only the generator reads
  /// this switch; the validator itself always validates when called.
  /// </summary>
  public bool Enabled { get; init; } = false;

  #endregion

  #region Helpers

  /// <summary>
  /// Checks that these options can be used for validation. Every value of the current flag is
  /// valid; the method exists so the parent config validates every section the same way.
  /// </summary>
  public void Validate()
  {
  }

  #endregion
}
