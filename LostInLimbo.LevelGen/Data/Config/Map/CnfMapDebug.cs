namespace LostInLimbo.LevelGen.Data.Config.Map;

/// <summary>
/// Debug options of map generation. Used in tests and development; not used in the actual game.
/// </summary>
/// <remarks>
/// Empty for now. Planned: the switch of the map-versus-graph check.
/// </remarks>
public sealed record CnfMapDebug
{
  #region Defaults

  /// <summary>Default instance.</summary>
  public static CnfMapDebug Default { get; } = new();

  #endregion

  #region Helpers

  /// <summary>
  /// Checks that these options can be used for map generation. There is nothing to check yet.
  /// </summary>
  public void Validate()
  {
  }

  #endregion
}
