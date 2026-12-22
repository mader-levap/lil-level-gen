using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;

namespace LostInLimbo.LevelGen.Api.Serializers;

/// <summary>
/// Serializes and deserializes data to and from JSON strings.
/// </summary>
/// <remarks>
/// <para>Supported data classes:</para>
/// <list type="bullet">
/// <item><see cref="CnfLevelGeneration"/></item>
/// <item><see cref="PropMain"/></item>
/// </list>
/// <para>This type defines the single canonical JSON format shared by all consumers (editor, game):
/// camelCase property names, indented output for hand-editable files. Reading is case-insensitive
/// to be forgiving of hand-written files, but everything this type writes is camelCase.
/// Enum values cross this boundary as PascalCase member names (e.g. <c>"Linear"</c>); numeric
/// enum values are rejected during parsing so a file can never depend on the order of enum members.
/// Only strings cross this boundary; file reading and writing stay with the callers.</para>
/// </remarks>
public static class LevelGenSerializer
{
  /// <summary>Serializer options shared by reading and writing, so the format stays consistent.</summary>
  private static readonly JsonSerializerOptions Options = CreateOptions(indented: true);

  /// <summary>
  /// Same format on one line, for data embedded in a saved world: indented JSON uses the line endings of the system,
  /// so the same data would give other bytes on another platform.
  /// </summary>
  private static readonly JsonSerializerOptions CompactOptions = CreateOptions(indented: false);

  /// <summary>Creates the options of the canonical format.</summary>
  /// <param name="indented">Whether written JSON is indented; reading accepts both.</param>
  /// <returns>The options.</returns>
  private static JsonSerializerOptions CreateOptions(bool indented) => new()
  {
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    WriteIndented = indented,
    // Unknown members are rejected so a typo'd key in a hand-edited config is surfaced
    // instead of silently dropped. (Relevant on deserialization; harmless on write.)
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
  };

  #region CnfLevelGeneration

  /// <summary>
  /// Serializes a configuration into canonical JSON.
  /// </summary>
  /// <param name="config">Configuration to write. Validated before writing.</param>
  /// <returns>JSON text representing configuration.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="config"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The configuration violates its own invariants.</exception>
  public static string SerializeConfig(CnfLevelGeneration config) =>
    SerializeValidated(config, nameof(config), value => value.Validate(), Options);

  /// <summary>Like <see cref="SerializeConfig"/>, on one line (see <see cref="CompactOptions"/>).</summary>
  /// <param name="config">Configuration to write. Validated before writing.</param>
  /// <returns>JSON text without line breaks.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="config"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The configuration violates its own invariants.</exception>
  internal static string SerializeConfigCompact(CnfLevelGeneration config) =>
    SerializeValidated(config, nameof(config), value => value.Validate(), CompactOptions);

  /// <summary>
  /// Deserializes canonical JSON into a configuration and validates the result.
  /// </summary>
  /// <param name="json">JSON text previously produced by <see cref="SerializeConfig"/> or written by hand.</param>
  /// <returns>The deserialized, validated configuration. Properties missing from the JSON keep their defaults.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="json"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The JSON is empty, malformed, describes a <c>ConfigVersion</c> other than the one this library
  /// supports, or violates configuration invariants.
  /// </exception>
  public static CnfLevelGeneration DeserializeConfig(string json) =>
    DeserializeVersioned<CnfLevelGeneration>(json, value => value.ConfigVersion, value => value.Validate());

  #endregion

  #region PropMain

  /// <summary>
  /// Serializes a properties dataset into canonical JSON.
  /// </summary>
  /// <param name="props">Properties to write. Validated before writing.</param>
  /// <returns>JSON text representing properties.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="props"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The properties violate their own invariants.</exception>
  public static string SerializeProperties(PropMain props) =>
    SerializeValidated(props, nameof(props), value => value.Validate(), Options);

  /// <summary>Like <see cref="SerializeProperties"/>, on one line (see <see cref="CompactOptions"/>).</summary>
  /// <param name="props">Properties to write. Validated before writing.</param>
  /// <returns>JSON text without line breaks.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="props"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The properties violate their own invariants.</exception>
  internal static string SerializePropertiesCompact(PropMain props) =>
    SerializeValidated(props, nameof(props), value => value.Validate(), CompactOptions);

  /// <summary>
  /// Deserializes canonical JSON into a properties dataset and validates the result.
  /// </summary>
  /// <param name="json">JSON text previously produced by <see cref="SerializeProperties"/> or written by hand.</param>
  /// <returns>The deserialized, validated properties dataset. Properties missing from the JSON keep their defaults.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="json"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The JSON is empty, malformed, describes a <c>ConfigVersion</c> other than the one this library
  /// supports, or violates properties dataset invariants.
  /// </exception>
  public static PropMain DeserializeProperties(string json) =>
    DeserializeVersioned<PropMain>(json, value => value.ConfigVersion, value => value.Validate());

  #endregion

  #region Shared

  /// <summary>Validates a value, then writes it as canonical JSON.</summary>
  /// <typeparam name="T">Data class.</typeparam>
  /// <param name="value">Value to write.</param>
  /// <param name="paramName">Name of the public parameter, for the null check.</param>
  /// <param name="validate">Throws when the value violates its invariants.</param>
  /// <param name="options">Options to write with.</param>
  /// <returns>JSON text.</returns>
  private static string SerializeValidated<T>(T? value, string paramName, Action<T> validate, JsonSerializerOptions options) where T : class
  {
    if (value is null) throw new ArgumentNullException(paramName);

    validate(value);

    return JsonSerializer.Serialize(value, options);
  }

  /// <summary>
  /// Parses canonical JSON, then checks the result is not null, carries the supported
  /// <see cref="CnfLevelGeneration.CurrentConfigVersion"/> and validates. Every failure names the <c>json</c> parameter.
  /// </summary>
  /// <typeparam name="T">Data class; its name appears in parse errors.</typeparam>
  /// <param name="json">JSON text.</param>
  /// <param name="versionOf">Reads the parsed value's <c>ConfigVersion</c>.</param>
  /// <param name="validate">Throws when the value violates its invariants.</param>
  /// <returns>The parsed, validated value.</returns>
  private static T DeserializeVersioned<T>(string json, Func<T, int> versionOf, Action<T> validate) where T : class
  {
    if (json is null) throw new ArgumentNullException(nameof(json));

    if (string.IsNullOrWhiteSpace(json))
      throw new ArgumentException("JSON must not be empty.", nameof(json));

    T? value;
    try
    {
      value = JsonSerializer.Deserialize<T>(json, Options);
    }
    catch (JsonException exception)
    {
      throw new ArgumentException(
        $"JSON is not a valid {typeof(T).Name}: {exception.Message}",
        nameof(json),
        exception);
    }

    if (value is null)
      throw new ArgumentException("JSON deserialized to null.", nameof(json));

    var version = versionOf(value);
    if (version != CnfLevelGeneration.CurrentConfigVersion)
    {
      throw new ArgumentException(
        $"Config version {version} is different than the supported version " +
        $"{CnfLevelGeneration.CurrentConfigVersion}. Update the library or the config file.",
        nameof(json));
    }

    validate(value);
    return value;
  }

  #endregion
}
