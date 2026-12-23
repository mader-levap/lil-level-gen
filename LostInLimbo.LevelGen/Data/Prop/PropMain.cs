using System;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Data.Prop;

/// <summary>
/// <para>
/// Main property class. Data here will be used to generate full configuration.
/// </para>
/// </summary>
/// <remarks>
/// <para>
/// With a <see cref="TextSeed"/>, the same properties always produce an identical configuration,
/// and so an identical level. Without one, the clock is used and every run produces a different
/// configuration (within the constraints defined by the properties).
/// </para>
/// <para>
/// This is the root of the JSON properties file. The shape maps one-to-one to JSON via <see cref="Api.Serializers.LevelGenSerializer"/>.
/// </para>
/// </remarks>
public sealed record PropMain
{
  /// <summary>Maximum allowed difficulty.</summary>
  public const int MaxDifficulty = 20;

  #region Defaults

  /// <summary>Default instance.</summary>
  public static PropMain Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>
  /// Schema version of these properties, shared with the configuration format. Increment when the JSON format changes in a way that
  /// introduces incompatibility so that older files can be detected and migrated.
  /// </summary>
  public int ConfigVersion { get; init; } = CnfLevelGeneration.CurrentConfigVersion;

  /// <summary>
  /// Text seed that is hashed into the actual seed. Drives both the world seed and every
  /// random draw of config generation, so the whole level is reproducible from it. Case-sensitive.
  /// If null, empty or whitespace, the current time is used as the seed.
  /// </summary>
  /// <remarks>Must be valid Unicode text: no unpaired surrogates and no U+FFFE.</remarks>
  public string? TextSeed { get; init; } = null;

  /// <summary>
  /// Difficulty. In game these would be descriptive texts like "easy" or "hard", but here it is a number.
  /// </summary>
  /// <remarks>
  /// Allowed range is 0 (easiest) to <see cref="MaxDifficulty"/> (hardest). Difficulty drives graph size range and
  /// the share of difficulty-scaled graph values (<c>Difficulty / MaxDifficulty</c>).
  /// </remarks>
  public int Difficulty { get; init; } = 0;

  /// <summary>If true and possible, map will use different themes.</summary>
  public bool ManyThemes { get; init; } = false;

  #endregion

  #region Helpers

  /// <summary>
  /// Validates the invariants of these properties.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A numeric setting is out of range.</exception>
  /// <exception cref="ArgumentException"><see cref="TextSeed"/> contains a broken Unicode character.</exception>
  public void Validate()
  {
    ConfigChecks.AtLeast(ConfigVersion, 1, nameof(ConfigVersion));

    if (TextSeed is not null) ConfigChecks.NormalizableText(TextSeed, nameof(TextSeed));

    ConfigChecks.AtLeast(Difficulty, 0, nameof(Difficulty));
    ConfigChecks.AtMost(Difficulty, MaxDifficulty, nameof(Difficulty));

    // Validate all sections.
    // PLACEHOLDER
  }

  #endregion
}
