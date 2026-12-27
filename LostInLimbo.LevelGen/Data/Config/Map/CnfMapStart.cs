using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Data.Config.Map;

/// <summary>
/// What a map starts with: a whole level, or only a part of one, such as a single room or flat. Everything left
/// <see langword="null"/> is up to the builder.
/// </summary>
/// <remarks>
/// <para>The placeholder and the test builder read only <see cref="Builder"/>; they check the other settings, but don't use them.</para>
/// <para>
/// Immutable: the tags are copied when they are set. Two starts with the same content are equal. Upper and lower case make no
/// difference in <see cref="Theme"/>, <see cref="Subtheme"/> and <see cref="Zone"/>, as in the catalog they refer to.
/// </para>
/// </remarks>
public sealed record CnfMapStart
{
  #region Defaults

  /// <summary>Default instance: the default builder decides everything.</summary>
  public static CnfMapStart Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>
  /// Name of the map builder that builds the root of an empty map; <see langword="null"/> uses the default
  /// (<c>"placeholder"</c>). Otherwise it must be a registered builder name: <c>"placeholder"</c> (one hardcoded room) or
  /// <c>"test"</c> (only steps and sleeps, see <see cref="CnfDebug.TestBuilderSteps"/>).
  /// </summary>
  public string? Builder { get; init; }

  /// <summary>Size of the start area in cells, each at least 1; <see langword="null"/> = what the builder prefers.</summary>
  public LilPoint? Size { get; init; }

  /// <summary>
  /// Key of the theme, one the style can draw (<see cref="CnfLevelGeneration.Style"/>); <see langword="null"/> = picked by the
  /// style.
  /// </summary>
  public string? Theme { get; init; }

  /// <summary>Key of the subtheme, one of <see cref="Theme"/> the style can draw; <see langword="null"/> = picked by the style.</summary>
  public string? Subtheme { get; init; }

  /// <summary>Key of the zone, one of <see cref="Theme"/>; <see langword="null"/> = the zone named like the start area's function tag.</summary>
  public string? Zone { get; init; }

  /// <summary>Private copy behind <see cref="Tags"/>.</summary>
  private readonly IReadOnlyList<string> _tags = Array.AsReadOnly(Array.Empty<string>());

  /// <summary>
  /// Tags of the start area, saying what it is, e.g. "f.bathroom" or "m.studio": area tags
  /// (<see cref="TagNamespaces.IsAreaTag"/>), each at most once; the order is kept. They join those of the builder; function tags take
  /// the place of the builder's own.
  /// </summary>
  public IReadOnlyList<string> Tags
  {
    get => _tags;
    // A null (e.g. from JSON) is kept, so that Validate reports it.
    init => _tags = value is null ? value! : Array.AsReadOnly(value.ToArray());
  }

  /// <summary>
  /// Whether the level graph decides about the map; <see langword="null"/> = it does, except for a single room. With
  /// <see langword="false"/>, the map ignores the graph.
  /// </summary>
  public bool? UseGraph { get; init; }

  #endregion

  #region Helpers

  /// <summary>
  /// Checks the shape of this config. Whether the theme catalog and the style have the theme, subtheme and zone is checked where
  /// a catalog is given (<see cref="Api.LevelGenSession.Start"/> and <see cref="Api.LevelGenSession.Restore"/>).
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The size is below 1 or too large for the coordinate limits.</exception>
  /// <exception cref="ArgumentException">
  /// The builder isn't registered; a key is empty; a subtheme or a zone has no theme; the tags are <see langword="null"/>, or one
  /// is no area tag or repeated.
  /// </exception>
  public void Validate()
  {
    if (Builder is not null && !MapBuilderRegistry.IsRegistered(Builder))
      throw new ArgumentException(
        $"Start builder '{Builder}' is not a registered map builder (known: {string.Join(", ", MapBuilderRegistry.Names)}).", nameof(Builder));
    if (Size is { } size && !new LilBox(default, size).IsWithinLimits)
      throw new ArgumentOutOfRangeException(nameof(Size), size,
        FormattableString.Invariant($"Start size must be from 1 to {CoordinateLimits.MaxCoordinate} cells on every axis."));

    CheckKey(Theme, nameof(Theme));
    CheckKey(Subtheme, nameof(Subtheme));
    CheckKey(Zone, nameof(Zone));
    // Without a theme, nobody could say whose subtheme or zone it is.
    if (Theme is null && Subtheme is not null) throw new ArgumentException("A start subtheme needs a start theme.", nameof(Subtheme));
    if (Theme is null && Zone is not null) throw new ArgumentException("A start zone needs a start theme.", nameof(Zone));

    ConfigChecks.NotNull(Tags, nameof(Tags));
    var seen = new HashSet<string>(StringComparer.Ordinal);
    foreach (var tag in Tags)
    {
      if (!TagNamespaces.IsAreaTag(tag))
        throw new ArgumentException($"Start tag '{tag}' is not an area tag: areas carry function (f.), modifier (m.) and structural (s.) tags.", nameof(Tags));
      if (!seen.Add(tag)) throw new ArgumentException($"Start tag '{tag}' is listed twice.", nameof(Tags));
    }
  }

  /// <summary>Whether both starts have the same content, with their tags in the same order.</summary>
  /// <param name="other">Start to compare with.</param>
  /// <returns>True when equal.</returns>
  public bool Equals(CnfMapStart? other) =>
    ReferenceEquals(this, other)
    || (other is not null && Builder == other.Builder && Size == other.Size && UseGraph == other.UseGraph
      && CatalogKeys.Comparer.Equals(Theme, other.Theme) && CatalogKeys.Comparer.Equals(Subtheme, other.Subtheme)
      && CatalogKeys.Comparer.Equals(Zone, other.Zone) && ValueComparison.AreEqual(_tags, other._tags));

  /// <inheritdoc/>
  public override int GetHashCode() =>
    HashCode.Combine(Builder, Size, CatalogKeys.Comparer.GetHashCode(Theme), CatalogKeys.Comparer.GetHashCode(Subtheme),
      CatalogKeys.Comparer.GetHashCode(Zone), ValueComparison.HashOf(_tags), UseGraph);

  /// <summary>Requires a key to be left out or to have content.</summary>
  private static void CheckKey(string? key, string name)
  {
    if (key is not null && string.IsNullOrWhiteSpace(key)) throw new ArgumentException($"Start {name} must not be empty; leave it out instead.", name);
  }

  #endregion
}
