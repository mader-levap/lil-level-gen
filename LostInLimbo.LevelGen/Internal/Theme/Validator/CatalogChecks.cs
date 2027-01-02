using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Generator.Validation;
using LostInLimbo.LevelGen.Internal.Serialization;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>
/// The parts of a catalog being checked, where issues go, and the checks that several kinds of entries share. Every issue
/// names one entry by its path, both in its subject and at the start of its message. For one validation; not thread-safe.
/// </summary>
internal sealed class CatalogChecks
{
  /// <summary>Path of the shared tables' file and of its assets.</summary>
  public const string AssetsPath = "assets";

  /// <summary>Path of the materials.</summary>
  public const string MaterialsPath = "materials";

  /// <summary>Path of the boundary types.</summary>
  public const string BoundaryTypesPath = "boundaryTypes";

  /// <summary>Path of the color sets.</summary>
  public const string ColorSetsPath = "colorSets";

  /// <summary>Path of the texture sets.</summary>
  public const string TextureSetsPath = "textureSets";

  /// <summary>Path of the wear sets.</summary>
  public const string WearSetsPath = "wearSets";

  /// <summary>Path of the degeneration data.</summary>
  public const string DegenerationPath = "degeneration";

  /// <summary>Path of a theme without a key.</summary>
  private const string NoKeyPath = "(no key)";

  /// <summary>Create for the parts of one catalog.</summary>
  /// <param name="assets">Shared tables, in key order.</param>
  /// <param name="degeneration">Degeneration data.</param>
  /// <param name="themes">Themes in key order; several may have the same key.</param>
  public CatalogChecks(ThmAssets assets, ThmDegeneration degeneration, IReadOnlyList<ThmTheme> themes)
  {
    Assets = assets;
    Degeneration = degeneration;
    Themes = themes;
  }

  /// <summary>Shared tables.</summary>
  public ThmAssets Assets { get; }

  /// <summary>Degeneration data.</summary>
  public ThmDegeneration Degeneration { get; }

  /// <summary>Themes in key order.</summary>
  public IReadOnlyList<ThmTheme> Themes { get; }

  /// <summary>Issues found so far; not capped.</summary>
  public IssueCollector Issues { get; } = new();

  #region Reporting

  /// <summary>Report an error of one entry.</summary>
  /// <param name="code">Code.</param>
  /// <param name="path">Path of the entry.</param>
  /// <param name="problem">What is wrong, without the path.</param>
  public void Error(EnIssueCode code, string path, string problem) => Issues.Error(code, $"{path}: {problem}", LilIssueSubject.Catalog(path));

  /// <summary>Report a warning about one entry.</summary>
  /// <param name="code">Code.</param>
  /// <param name="path">Path of the entry.</param>
  /// <param name="problem">What is wrong, without the path.</param>
  public void Warn(EnIssueCode code, string path, string problem) => Issues.Warn(code, $"{path}: {problem}", LilIssueSubject.Catalog(path));

  /// <summary>Path of a theme: its key.</summary>
  /// <param name="theme">The theme.</param>
  /// <returns>The path; never empty.</returns>
  public static string PathOf(ThmTheme theme) => theme.Key.Length == 0 ? NoKeyPath : theme.Key;

  #endregion

  #region Keys, tags and references

  /// <summary>
  /// Whether a key has the form all catalog keys have: one or more segments of ASCII letters, digits, underscores
  /// and <c>#</c> (for colors, e.g. <c>paint.#c3cad3</c>), separated by single dots. Capitals are for readability only
  /// (<see cref="CatalogKeys"/>).
  /// </summary>
  /// <param name="key">The key.</param>
  /// <returns>True when it is well-formed.</returns>
  public static bool IsKey(string key) => TagNamespaces.IsDottedName(key, 0, isKey: true);

  /// <summary>Check the form of an entry's key.</summary>
  /// <param name="path">Path of the entry.</param>
  /// <param name="key">Its key.</param>
  public void CheckKey(string path, string key)
  {
    if (!IsKey(key))
      Error(EnIssueCode.CatalogKeyInvalid, path, $"the key \"{key}\" must be letters (a to z in either case), digits, underscores and # in dotted segments.");
  }

  /// <summary>Check the catalog's id: it must be there, and has the form of a key.</summary>
  /// <param name="path">Path of the part with the id.</param>
  /// <param name="id">The id.</param>
  public void CheckId(string path, string id)
  {
    if (id.Length == 0) Error(EnIssueCode.CatalogKeyInvalid, path, "the catalog has no id.");
    else if (!IsKey(id))
      Error(EnIssueCode.CatalogKeyInvalid, path, $"the catalog's id \"{id}\" must be letters (a to z in either case), digits, underscores and # in dotted segments.");
  }

  /// <summary>Check that tags are valid and not structural.</summary>
  /// <param name="path">Path of the entry with the tags.</param>
  /// <param name="tags">The tags.</param>
  /// <param name="what">How the message names them, e.g. "tag".</param>
  public void CheckTags(string path, IEnumerable<string> tags, string what)
  {
    foreach (var tag in tags)
    {
      if (!TagNamespaces.IsValid(tag))
        Error(EnIssueCode.CatalogTagInvalid, path, $"the {what} \"{tag}\" isn't a tag: expected a namespace letter, a dot and a lower-case dotted name.");
      else if (tag[0] == TagNamespaces.Structural)
        Error(EnIssueCode.CatalogTagInvalid, path, $"the {what} \"{tag}\" is structural, which only areas carry.");
    }
  }

  /// <summary>Look up a referenced entry and report when it doesn't exist.</summary>
  /// <typeparam name="T">Type of the entries.</typeparam>
  /// <param name="path">Path of the entry with the reference.</param>
  /// <param name="table">Table to look in.</param>
  /// <param name="key">The referenced key.</param>
  /// <param name="what">How the message names the reference, e.g. "material".</param>
  /// <returns>The entry; null when it doesn't exist.</returns>
  public T? Find<T>(string path, IReadOnlyDictionary<string, T> table, string key, string what) where T : class
  {
    if (table.TryGetValue(key, out var entry)) return entry;
    Error(EnIssueCode.CatalogReferenceMissing, path, $"the {what} \"{key}\" doesn't exist.");
    return null;
  }

  /// <summary>Look up a referenced asset and report when it doesn't exist or has the wrong kind.</summary>
  /// <param name="path">Path of the entry with the reference.</param>
  /// <param name="key">Key of the asset.</param>
  /// <param name="kind">The kind it must have.</param>
  /// <param name="what">How the message names the reference, e.g. "component 0".</param>
  /// <returns>The asset; null when it was reported.</returns>
  public ThmAsset? FindAsset(string path, string key, EnThmAssetKind kind, string what)
  {
    if (Find(path, Assets.Assets, key, what) is not { } asset) return null;
    if (asset.Kind == kind) return asset;
    // An asset without a valid kind is reported on its own.
    if (asset.Kind != EnThmAssetKind.None && EnumBytes.IsDefined(asset.Kind))
      Error(EnIssueCode.CatalogAssetKindWrong, path, $"the {what} \"{key}\" is of kind {asset.Kind}; it must be {kind}.");
    return null;
  }

  #endregion

  #region Values

  /// <summary>Check that an enum value is defined.</summary>
  /// <typeparam name="T">The enum.</typeparam>
  /// <param name="path">Path of the entry.</param>
  /// <param name="name">Name of the field.</param>
  /// <param name="value">Its value.</param>
  public void CheckDefined<T>(string path, string name, T value) where T : struct, Enum
  {
    if (!EnumBytes.IsDefined(value)) Error(EnIssueCode.CatalogEnumUndefined, path, $"{name} has the undefined value {value}.");
  }

  /// <summary>Check that flags have only defined bits.</summary>
  /// <typeparam name="T">The enum.</typeparam>
  /// <param name="path">Path of the entry.</param>
  /// <param name="name">Name of the field.</param>
  /// <param name="value">Its value.</param>
  public void CheckFlags<T>(string path, string name, T value) where T : struct, Enum
  {
    if (!EnumBytes.HasOnlyDefinedBits(value)) Error(EnIssueCode.CatalogEnumUndefined, path, $"{name} has undefined flags ({value}).");
  }

  /// <summary>Check that a weight or factor is finite and above 0.</summary>
  /// <param name="path">Path of the entry.</param>
  /// <param name="name">How the message names it.</param>
  /// <param name="value">The value.</param>
  public void CheckWeight(string path, string name, float value)
  {
    if (!IsPositive(value)) Error(EnIssueCode.CatalogWeightInvalid, path, Text($"{name} {value} must be finite and above 0."));
  }

  /// <summary>Check the tags and factors of preferences.</summary>
  /// <param name="path">Path of the entry with the preferences.</param>
  /// <param name="context">The preferences; null for none.</param>
  public void CheckContext(string path, ThmContext? context)
  {
    if (context is null) return;
    CheckTags(path, context.Prefer.Keys, "preferred tag");
    foreach (var (tag, factor) in context.Prefer) CheckWeight(path, $"the factor of \"{tag}\"", factor);
  }

  /// <summary>Check a range of degeneration.</summary>
  /// <param name="path">Path of the entry.</param>
  /// <param name="min">Lowest value.</param>
  /// <param name="max">Highest value; null for no limit.</param>
  public void CheckDegenerationRange(string path, float min, float? max)
  {
    if (!IsNotNegative(min) || max is { } limit && !(IsNotNegative(limit) && min <= limit))
      Error(EnIssueCode.CatalogDegenerationRangeInvalid, path,
        Text($"the degeneration range {min} to {(max is { } value ? Text($"{value}") : "no limit")} must have finite bounds of at least 0, in ascending order."));
  }

  /// <summary>Check a part's format version.</summary>
  /// <param name="path">Path of the part.</param>
  /// <param name="version">Its version.</param>
  public void CheckVersion(string path, int version)
  {
    if (version != ThmCatalog.CurrentCatalogVersion)
      Error(EnIssueCode.CatalogVersionUnsupported, path,
        Invariant($"the catalog version is {version}; this library supports {ThmCatalog.CurrentCatalogVersion}."));
  }

  /// <summary>
  /// Check an include and find what it admits: its keys, tags, excluded tags and weight, and that its tags match something.
  /// </summary>
  /// <typeparam name="T">Type of the entries.</typeparam>
  /// <param name="path">Path of the include.</param>
  /// <param name="table">The table it picks from.</param>
  /// <param name="tagsOf">Gives an entry's tags.</param>
  /// <param name="what">How messages name an entry, e.g. "asset".</param>
  /// <param name="keys">Its keys.</param>
  /// <param name="tags">Its tags.</param>
  /// <param name="exclude">Its excluded tags.</param>
  /// <param name="weight">Its weight.</param>
  /// <returns>Keys of the admitted entries.</returns>
  public IReadOnlyList<string> CheckInclude<T>(string path, IReadOnlyDictionary<string, T> table, Func<T, IReadOnlyList<string>> tagsOf, string what,
    IReadOnlyList<string> keys, IReadOnlyList<string> tags, IReadOnlyList<string> exclude, float weight) where T : class
  {
    foreach (var key in keys) Find(path, table, key, what);
    CheckTags(path, tags, "tag");
    CheckTags(path, exclude, "excluded tag");
    CheckWeight(path, "the weight", weight);
    if (keys.Count == 0 && tags.Count == 0) Error(EnIssueCode.CatalogIncludeInvalid, path, "the include has neither keys nor tags.");
    else if (exclude.Count > 0 && tags.Count == 0)
      Error(EnIssueCode.CatalogIncludeInvalid, path, "the include excludes tags but has no tags itself; exclusions apply to those only.");

    // Unknown keys are reported above, and invalid tags can't match.
    if (tags.Count > 0 && tags.All(TagNamespaces.IsValid) && IncludeMatcher.Match(table, tagsOf, [], tags, exclude).Count == 0)
      Warn(EnIssueCode.CatalogIncludeEmpty, path, $"no {what} has the tags {string.Join(", ", tags)}{(exclude.Count > 0 ? $" without {string.Join(", ", exclude)}" : "")}.");
    return IncludeMatcher.Match(table, tagsOf, keys, tags, exclude);
  }

  #endregion

  #region Numbers

  /// <summary>Whether a value is finite and above 0.</summary>
  public static bool IsPositive(float value) => value > 0f && float.IsFinite(value);

  /// <summary>Whether a value is finite and at least 0.</summary>
  public static bool IsNotNegative(float value) => value >= 0f && float.IsFinite(value);

  /// <summary>Whether a value lies between 0 and 1, both included.</summary>
  public static bool IsFraction(float value) => value >= 0f && value <= 1f;

  /// <summary>Whether both parts of an anchor are fractions.</summary>
  public static bool IsFraction(Vector2 value) => IsFraction(value.X) && IsFraction(value.Y);

  /// <summary>Whether two lengths are the same, within the position epsilon.</summary>
  public static bool IsSameLength(float first, float second) => Math.Abs(first - second) <= MapTolerances.PositionEpsilon;

  /// <summary>Text with numbers in the invariant culture.</summary>
  public static string Text(FormattableString text) => Invariant(text);

  #endregion
}
