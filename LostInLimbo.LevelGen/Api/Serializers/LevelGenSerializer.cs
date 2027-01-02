using System;
using System.Collections;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Serialization;
using LostInLimbo.LevelGen.Internal.Theme;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Api.Serializers;

/// <summary>
/// Serializes and deserializes data to and from JSON strings.
/// </summary>
/// <remarks>
/// <para>Supported data classes:</para>
/// <list type="bullet">
/// <item><see cref="CnfLevelGeneration"/></item>
/// <item><see cref="PropMain"/></item>
/// <item><see cref="ThmAssets"/>, <see cref="ThmDegeneration"/> and <see cref="ThmTheme"/>, the parts of a theme catalog</item>
/// </list>
/// <para>This type defines the single canonical JSON format shared by all consumers (editor, game):
/// camelCase property names, indented output for hand-editable files. Reading is case-insensitive
/// to be forgiving of hand-written files, but everything this type writes is camelCase.
/// Enum values cross this boundary as PascalCase member names (e.g. <c>"Linear"</c>); numeric
/// enum values are rejected during parsing so a file can never depend on the order of enum members.
/// A key that appears twice in one object is rejected too. Vectors are arrays, <c>[x, y, z]</c>.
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

  /// <summary>
  /// The options for theme catalogs: as <see cref="Options"/>, but nulls and empty collections are left out when writing,
  /// since most entries use few of their fields. Other values are written even when they are the default, so a default
  /// changed later never changes the meaning of a file.
  /// </summary>
  private static readonly JsonSerializerOptions CatalogOptions = CreateCatalogOptions(indented: true);

  /// <summary><see cref="CatalogOptions"/> on one line, for the catalog in a saved world (see <see cref="CompactOptions"/>).</summary>
  private static readonly JsonSerializerOptions CompactCatalogOptions = CreateCatalogOptions(indented: false);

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
    // Without this the last of two equal keys silently wins, so an entry pasted twice would lose one copy.
    AllowDuplicateProperties = false,
    Converters =
    {
      new JsonStringEnumConverter(allowIntegerValues: false), new Vector2JsonConverter(), new Vector3JsonConverter(), new PixelSizeJsonConverter(),
      new PixelRectJsonConverter(),
    },
  };

  /// <summary>Creates the options for theme catalogs (see <see cref="CatalogOptions"/>).</summary>
  /// <param name="indented">Whether written JSON is indented; reading accepts both.</param>
  /// <returns>The options.</returns>
  private static JsonSerializerOptions CreateCatalogOptions(bool indented) => new(CreateOptions(indented))
  {
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { SkipEmptyCollections } },
  };

  /// <summary>Makes a type's properties that hold an empty collection be left out when writing.</summary>
  /// <param name="type">Contract of the type.</param>
  private static void SkipEmptyCollections(JsonTypeInfo type)
  {
    if (type.Kind != JsonTypeInfoKind.Object) return;
    foreach (var property in type.Properties)
    {
      if (property.PropertyType == typeof(string) || !typeof(IEnumerable).IsAssignableFrom(property.PropertyType)) continue;
      property.ShouldSerialize = (_, value) => value is IEnumerable items && items.GetEnumerator().MoveNext();
    }
  }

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
    DeserializeVersioned<CnfLevelGeneration>(json, Options, "Config", CnfLevelGeneration.CurrentConfigVersion, value => value.ConfigVersion, value =>
    {
      value.Validate();
      return value;
    });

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
    DeserializeVersioned<PropMain>(json, Options, "Config", CnfLevelGeneration.CurrentConfigVersion, value => value.ConfigVersion, value =>
    {
      value.Validate();
      return value;
    });

  #endregion

  #region ThmAssets

  /// <summary>
  /// Serializes boundary types, materials and assets into canonical JSON (<c>_assets.json</c>). Entries are written in
  /// key order; nulls and empty collections are left out.
  /// </summary>
  /// <param name="assets">Data to write. Only its structure is checked, not whether it makes sense.</param>
  /// <returns>JSON text.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="assets"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// Something in it is null that must not be, a number is not finite, an enum value is undefined, or its version is not
  /// <see cref="ThmCatalog.CurrentCatalogVersion"/>.
  /// </exception>
  public static string SerializeAssets(ThmAssets assets) =>
    SerializeCatalogPart(assets, nameof(assets), value => value.CatalogVersion, ThemeCopy.Of, CatalogOptions);

  /// <summary>Like <see cref="SerializeAssets"/>, on one line (see <see cref="CompactOptions"/>).</summary>
  /// <param name="assets">Data to write.</param>
  /// <returns>JSON text without line breaks.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="assets"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">As for <see cref="SerializeAssets"/>.</exception>
  internal static string SerializeAssetsCompact(ThmAssets assets) =>
    SerializeCatalogPart(assets, nameof(assets), value => value.CatalogVersion, ThemeCopy.Of, CompactCatalogOptions);

  /// <summary>
  /// Deserializes boundary types, materials and assets from canonical JSON. The result can't be changed afterwards.
  /// </summary>
  /// <param name="json">JSON text previously produced by <see cref="SerializeAssets"/> or written by hand.</param>
  /// <returns>The data; properties missing from the JSON keep their defaults. Whether it makes sense is not checked.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="json"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The JSON is empty, malformed, has an unknown or repeated key or a null that isn't allowed, or describes another
  /// version than <see cref="ThmCatalog.CurrentCatalogVersion"/>.
  /// </exception>
  public static ThmAssets DeserializeAssets(string json) =>
    DeserializeCatalogPart<ThmAssets>(json, value => value.CatalogVersion, ThemeCopy.Of);

  #endregion

  #region ThmDegeneration

  /// <summary>
  /// Serializes degeneration data into canonical JSON (<c>_degeneration.json</c>). Entries are written in key order; nulls and empty
  /// collections are left out.
  /// </summary>
  /// <param name="degeneration">Data to write. Only its structure is checked, not whether it makes sense.</param>
  /// <returns>JSON text.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="degeneration"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// Something in it is null that must not be, a number is not finite, an enum value is undefined, or its version is not
  /// <see cref="ThmCatalog.CurrentCatalogVersion"/>.
  /// </exception>
  public static string SerializeDegeneration(ThmDegeneration degeneration) =>
    SerializeCatalogPart(degeneration, nameof(degeneration), value => value.CatalogVersion, ThemeCopy.Of, CatalogOptions);

  /// <summary>Like <see cref="SerializeDegeneration"/>, on one line (see <see cref="CompactOptions"/>).</summary>
  /// <param name="degeneration">Data to write.</param>
  /// <returns>JSON text without line breaks.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="degeneration"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">As for <see cref="SerializeDegeneration"/>.</exception>
  internal static string SerializeDegenerationCompact(ThmDegeneration degeneration) =>
    SerializeCatalogPart(degeneration, nameof(degeneration), value => value.CatalogVersion, ThemeCopy.Of, CompactCatalogOptions);

  /// <summary>
  /// Deserializes degeneration data from canonical JSON. The result can't be changed afterwards.
  /// </summary>
  /// <param name="json">JSON text previously produced by <see cref="SerializeDegeneration"/> or written by hand.</param>
  /// <returns>The data; properties missing from the JSON keep their defaults. Whether it makes sense is not checked.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="json"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The JSON is empty, malformed, has an unknown or repeated key or a null that isn't allowed, or describes another
  /// version than <see cref="ThmCatalog.CurrentCatalogVersion"/>.
  /// </exception>
  public static ThmDegeneration DeserializeDegeneration(string json) =>
    DeserializeCatalogPart<ThmDegeneration>(json, value => value.CatalogVersion, ThemeCopy.Of);

  #endregion

  #region ThmTheme

  /// <summary>
  /// Serializes a theme into canonical JSON (<c>&lt;theme&gt;.json</c>). Entries are written in key order; nulls and empty
  /// collections are left out.
  /// </summary>
  /// <param name="theme">Data to write. Only its structure is checked, not whether it makes sense.</param>
  /// <returns>JSON text.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="theme"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// Something in it is null that must not be, a number is not finite, an enum value is undefined, or its version is not
  /// <see cref="ThmCatalog.CurrentCatalogVersion"/>.
  /// </exception>
  public static string SerializeTheme(ThmTheme theme) =>
    SerializeCatalogPart(theme, nameof(theme), value => value.CatalogVersion, ThemeCopy.Of, CatalogOptions);

  /// <summary>Like <see cref="SerializeTheme"/>, on one line (see <see cref="CompactOptions"/>).</summary>
  /// <param name="theme">Data to write.</param>
  /// <returns>JSON text without line breaks.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="theme"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">As for <see cref="SerializeTheme"/>.</exception>
  internal static string SerializeThemeCompact(ThmTheme theme) =>
    SerializeCatalogPart(theme, nameof(theme), value => value.CatalogVersion, ThemeCopy.Of, CompactCatalogOptions);

  /// <summary>
  /// Deserializes a theme from canonical JSON. The result can't be changed afterwards.
  /// </summary>
  /// <param name="json">JSON text previously produced by <see cref="SerializeTheme"/> or written by hand.</param>
  /// <returns>The data; properties missing from the JSON keep their defaults. Whether it makes sense is not checked.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="json"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The JSON is empty, malformed, has an unknown or repeated key or a null that isn't allowed, or describes another
  /// version than <see cref="ThmCatalog.CurrentCatalogVersion"/>.
  /// </exception>
  public static ThmTheme DeserializeTheme(string json) =>
    DeserializeCatalogPart<ThmTheme>(json, value => value.CatalogVersion, ThemeCopy.Of);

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
  /// Parses canonical JSON, then checks the result is not null, carries the supported version and finishes it. Every
  /// failure up to the version names the <c>json</c> parameter.
  /// </summary>
  /// <typeparam name="T">Data class; its name appears in parse errors.</typeparam>
  /// <param name="json">JSON text.</param>
  /// <param name="options">Options to read with.</param>
  /// <param name="format">Name of the format, for the version error: <c>Config</c> or <c>Catalog</c>.</param>
  /// <param name="supportedVersion">The version this library reads.</param>
  /// <param name="versionOf">Reads the parsed value's version.</param>
  /// <param name="finish">Validates or copies the value; throws when it is not acceptable.</param>
  /// <returns>The finished value.</returns>
  private static T DeserializeVersioned<T>(
    string json, JsonSerializerOptions options, string format, int supportedVersion, Func<T, int> versionOf, Func<T, T> finish) where T : class
  {
    if (json is null) throw new ArgumentNullException(nameof(json));

    if (string.IsNullOrWhiteSpace(json))
      throw new ArgumentException("JSON must not be empty.", nameof(json));

    T? value;
    try
    {
      value = JsonSerializer.Deserialize<T>(json, options);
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
    if (version != supportedVersion) throw new ArgumentException(VersionProblem(format, version, supportedVersion), nameof(json));

    return finish(value);
  }

  /// <summary>Message about an unsupported version.</summary>
  /// <param name="format">Name of the format: <c>Config</c> or <c>Catalog</c>.</param>
  /// <param name="version">The version found.</param>
  /// <param name="supportedVersion">The version this library reads and writes.</param>
  /// <returns>The message.</returns>
  private static string VersionProblem(string format, int version, int supportedVersion) =>
    Invariant($"{format} version {version} is different than the supported version {supportedVersion}. ") +
    $"Update the library or the {format.ToLowerInvariant()} file.";

  /// <summary>Copies a part of a theme catalog, which checks its structure and sorts it, then writes it as canonical JSON.</summary>
  /// <typeparam name="T">Data class.</typeparam>
  /// <param name="value">Value to write.</param>
  /// <param name="paramName">Name of the public parameter, for exceptions.</param>
  /// <param name="versionOf">Reads the value's version.</param>
  /// <param name="copy">Copies the value; gets the parameter's name for exceptions.</param>
  /// <param name="options">Options to write with.</param>
  /// <returns>JSON text.</returns>
  private static string SerializeCatalogPart<T>(
    T? value, string paramName, Func<T, int> versionOf, Func<T, string, T> copy, JsonSerializerOptions options) where T : class
  {
    if (value is null) throw new ArgumentNullException(paramName);
    if (versionOf(value) != ThmCatalog.CurrentCatalogVersion)
      throw new ArgumentException(VersionProblem("Catalog", versionOf(value), ThmCatalog.CurrentCatalogVersion), paramName);

    var copied = copy(value, paramName);
    try
    {
      return JsonSerializer.Serialize(copied, options);
    }
    catch (Exception exception) when (exception is JsonException or ArgumentException)
    {
      throw new ArgumentException($"{typeof(T).Name} can't be written as JSON: {exception.Message}", paramName, exception);
    }
  }

  /// <summary>Parses a part of a theme catalog and returns a copy that can't be changed.</summary>
  /// <typeparam name="T">Data class; its name appears in parse errors.</typeparam>
  /// <param name="json">JSON text.</param>
  /// <param name="versionOf">Reads the parsed value's version.</param>
  /// <param name="copy">Copies the value; gets the parameter's name for exceptions.</param>
  /// <returns>The copy.</returns>
  private static T DeserializeCatalogPart<T>(string json, Func<T, int> versionOf, Func<T, string, T> copy) where T : class =>
    DeserializeVersioned<T>(json, CatalogOptions, "Catalog", ThmCatalog.CurrentCatalogVersion, versionOf, value => copy(value, nameof(json)));

  #endregion
}
