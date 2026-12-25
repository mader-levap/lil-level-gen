using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Data.Config.Style;

/// <summary>
/// <para>Style configuration data: which themes a level is made of, and which style settings (knobs) they have.</para>
/// </summary>
/// <remarks>
/// Immutable: the list is copied when it is set, so worlds can share it. Two styles with the same content are equal. Upper and
/// lower case make no difference in keys, as in the catalog they refer to.
/// </remarks>
public sealed record CnfStyle
{
  #region Defaults

  /// <summary>Default instance: every theme of the catalog, with its default look.</summary>
  public static CnfStyle Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>Private copy behind <see cref="Themes"/>.</summary>
  private readonly IReadOnlyList<CnfStyleTheme> _themes = [];

  /// <summary>
  /// The themes of the level, each at most once; the order is kept. Empty means every theme of the catalog whose
  /// <see cref="Theme.Themes.ThmTheme.Weight"/> is above 0, by that weight and with the default values of its knobs.
  /// </summary>
  public IReadOnlyList<CnfStyleTheme> Themes
  {
    get => _themes;
    // A null (e.g. from JSON) is kept, so that Validate reports it.
    init => _themes = value is null ? value! : Array.AsReadOnly(value.ToArray());
  }

  #endregion

  #region Helpers

  /// <summary>
  /// Checks the shape of this config. Whether a theme catalog has the themes, subthemes, knobs and values it names is
  /// checked where a catalog is given (<see cref="Api.LevelGenSession.Start"/> and <see cref="Api.LevelGenSession.Restore"/>).
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A weight is not a finite value above 0.</exception>
  /// <exception cref="ArgumentException">Something is <see langword="null"/>, a theme has no key, or a theme is listed twice.</exception>
  public void Validate()
  {
    ConfigChecks.NotNull(Themes, nameof(Themes));

    var keys = new HashSet<string>(CatalogKeys.Comparer);
    foreach (var theme in Themes)
    {
      ConfigChecks.NotNull(theme, "Style theme");
      theme.Validate();
      if (!keys.Add(theme.Theme)) throw new ArgumentException($"Style theme '{theme.Theme}' is listed twice.", nameof(Themes));
    }
  }

  /// <summary>Whether both styles list equal themes in the same order.</summary>
  /// <param name="other">Style to compare with.</param>
  /// <returns>True when equal.</returns>
  public bool Equals(CnfStyle? other) =>
    ReferenceEquals(this, other) || (other is not null && ValueComparison.AreEqual(_themes, other._themes));

  /// <inheritdoc/>
  public override int GetHashCode() => ValueComparison.HashOf(_themes);

  #endregion
}
