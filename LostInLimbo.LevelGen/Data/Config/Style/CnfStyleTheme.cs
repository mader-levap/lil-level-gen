using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Data.Config.Style;

/// <summary>
/// One theme of a level's style: how often it is used, which of its subthemes, and the values of its knobs.
/// </summary>
/// <remarks>
/// Immutable: collections are copied when they are set and enumerate in key order, whatever order they were given in.
/// Upper and lower case make no difference in keys, as in the catalog they refer to; setting a collection with two keys that
/// differ only in case throws an <see cref="ArgumentException"/>. Two entries with the same content are equal.
/// </remarks>
public sealed record CnfStyleTheme
{
  #region Fields

  /// <summary>Key of the theme in the theme catalog; non-empty.</summary>
  public string Theme { get; init; } = "";

  /// <summary>Chance to be picked for a part of the level, relative to the other themes listed; greater than 0.</summary>
  public float Weight { get; init; } = 1f;

  /// <summary>Private copy behind <see cref="Subthemes"/>.</summary>
  private readonly IReadOnlyDictionary<string, float> _subthemes = Sorted(new Dictionary<string, float>());

  /// <summary>
  /// The subthemes that may be used, with their weights (greater than 0). Empty means all subthemes of the theme, by their
  /// own weights.
  /// </summary>
  public IReadOnlyDictionary<string, float> Subthemes
  {
    get => _subthemes;
    // A null (e.g. from JSON) is kept, so that Validate reports it.
    init => _subthemes = value is null ? value! : Sorted(value);
  }

  /// <summary>Private copy behind <see cref="Knobs"/>.</summary>
  private readonly IReadOnlyDictionary<string, string> _knobs = Sorted(new Dictionary<string, string>());

  /// <summary>
  /// Values of the theme's knobs by knob key, for the whole level. A knob not named has its default value
  /// (<see cref="Data.Theme.Themes.ThmKnob.Default"/>).
  /// </summary>
  public IReadOnlyDictionary<string, string> Knobs
  {
    get => _knobs;
    // A null (e.g. from JSON) is kept, so that Validate reports it.
    init => _knobs = value is null ? value! : Sorted(value);
  }

  #endregion

  #region Helpers

  /// <summary>
  /// Checks the shape of this entry; see <see cref="CnfStyle.Validate"/>.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A weight is not a finite value above 0.</exception>
  /// <exception cref="ArgumentException">Something is <see langword="null"/>, or the theme has no key.</exception>
  public void Validate()
  {
    if (string.IsNullOrEmpty(Theme)) throw new ArgumentException("A style theme must have a theme key.", nameof(Theme));

    var place = $"Style theme '{Theme}'";
    ConfigChecks.FinitePositive(Weight, nameof(Weight), $"{place}: weight");
    if (Subthemes is null) throw new ArgumentException($"{place}: subthemes must not be null.", nameof(Subthemes));
    if (Knobs is null) throw new ArgumentException($"{place}: knobs must not be null.", nameof(Knobs));
    foreach (var (subtheme, weight) in Subthemes) ConfigChecks.FinitePositive(weight, nameof(Subthemes), $"{place}: weight of subtheme '{subtheme}'");
    foreach (var (knob, value) in Knobs)
      if (value is null) throw new ArgumentException($"{place}: value of knob '{knob}' must not be null.", nameof(Knobs));
  }

  /// <summary>Whether both entries have the same content.</summary>
  /// <param name="other">Entry to compare with.</param>
  /// <returns>True when equal.</returns>
  public bool Equals(CnfStyleTheme? other) =>
    ReferenceEquals(this, other)
    || (other is not null && CatalogKeys.AreEqual(Theme, other.Theme) && Weight.Equals(other.Weight)
      && ValueComparison.AreEqual(_subthemes, other._subthemes) && ValueComparison.AreEqual(_knobs, other._knobs, CatalogKeys.Comparer));

  /// <inheritdoc/>
  public override int GetHashCode() =>
    HashCode.Combine(CatalogKeys.Comparer.GetHashCode(Theme), Weight, ValueComparison.HashOf(_subthemes, CatalogKeys.Comparer),
      ValueComparison.HashOf(_knobs, CatalogKeys.Comparer, CatalogKeys.Comparer));

  /// <summary>A read-only copy of a dictionary in key order, found by any spelling of a key.</summary>
  private static IReadOnlyDictionary<string, T> Sorted<T>(IReadOnlyDictionary<string, T> source)
  {
    var copy = new SortedDictionary<string, T>(CatalogKeys.Comparer);
    foreach (var (key, value) in source)
      if (!copy.TryAdd(key, value)) throw new ArgumentException($"The key '{key}' of a style theme is there twice: upper and lower case make no difference.");
    return new ReadOnlyDictionary<string, T>(copy);
  }

  #endregion
}
