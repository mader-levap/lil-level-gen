using System;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Data.Config;

/// <summary>
/// <para>
/// Very, very detailed and extensive configuration for generating a level.
/// To simplify it, you can generate configuration using <see cref="Api.LevelGenConfig"/>.
/// </para>
/// </summary>
/// <remarks>
/// <para>
/// The same seed with the same configuration always produces the same level.
/// </para>
/// <para>
/// This is the root of the JSON configuration file. The shape maps one-to-one to JSON via <see cref="Api.Serializers.LevelGenSerializer"/>.
/// </para>
/// </remarks>
public sealed record CnfLevelGeneration
{
  /// <summary>Version of the configuration and properties format (<see cref="Prop.PropMain.ConfigVersion"/>) currently written by the serializer.</summary>
  public const int CurrentConfigVersion = 1;

  #region Defaults

  /// <summary>Default instance.</summary>
  public static CnfLevelGeneration Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>
  /// Schema version of this configuration. Increment when the JSON format changes in a way that
  /// introduces incompatibility so that older files can be detected and migrated.
  /// </summary>
  public int ConfigVersion { get; init; } = CurrentConfigVersion;

  /// <summary>General configuration.</summary>
  public CnfGeneral General { get; init; } = CnfGeneral.Default;

  /// <summary>Style configuration.</summary>
  public CnfStyle Style { get; init; } = CnfStyle.Default;

  /// <summary>Graph configuration.</summary>
  public CnfGraph Graph { get; init; } = CnfGraph.Default;

  /// <summary>Map configuration.</summary>
  public CnfMap Map { get; init; } = CnfMap.Default;

  /// <summary>Debug configuration. Ignored if null.</summary>
  public CnfDebug? Debug { get; init; } = null;

  #endregion

  #region Helpers

  /// <summary>
  /// Validates the invariants of this configuration and all its sections (general, style, graph, map and, when set, debug).
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A numeric setting is out of range, or a section carries an invalid value.</exception>
  /// <exception cref="ArgumentException">A section is <see langword="null"/>.</exception>
  public void Validate()
  {
    ConfigChecks.AtLeast(ConfigVersion, 1, nameof(ConfigVersion));
    ConfigChecks.NotNull(General, nameof(General));
    ConfigChecks.NotNull(Style, nameof(Style));
    ConfigChecks.NotNull(Graph, nameof(Graph));
    ConfigChecks.NotNull(Map, nameof(Map));
    // Debug can be null.

    // Validate all sections.
    General.Validate();
    Style.Validate();
    Graph.Validate();
    Map.Validate();
    Debug?.Validate();
  }

  #endregion
}
