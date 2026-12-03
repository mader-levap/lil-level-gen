using System;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;

namespace LostInLimbo.LevelGen.Data.Config.Map;

/// <summary>
/// Debug options of map generation. Used in tests and development; not used in the actual game.
/// </summary>
/// <remarks>
/// Planned: the switch of the map-versus-graph check joins this record.
/// </remarks>
public sealed record CnfMapDebug
{
  #region Defaults

  /// <summary>Default instance: no forced builder.</summary>
  public static CnfMapDebug Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>
  /// Name of the map builder that builds the root of an empty map; <see langword="null"/> uses the default
  /// (<c>"placeholder"</c>). Otherwise it must be a registered builder name: <c>"placeholder"</c> (one hardcoded
  /// room) or <c>"test"</c> (only steps and sleeps, see <see cref="CnfDebug.TestBuilderSteps"/>).
  /// </summary>
  public string? ForcedBuilder { get; init; } = null;

  #endregion

  #region Helpers

  /// <summary>
  /// Checks that these options can be used for map generation.
  /// </summary>
  /// <exception cref="ArgumentException"><see cref="ForcedBuilder"/> is empty or names no registered builder.</exception>
  public void Validate()
  {
    if (ForcedBuilder is null) return;
    if (!MapBuilderRegistry.IsRegistered(ForcedBuilder))
      throw new ArgumentException(
        $"Forced builder '{ForcedBuilder}' is not a registered map builder (known: {string.Join(", ", MapBuilderRegistry.Names)}).",
        nameof(ForcedBuilder));
  }

  #endregion
}
