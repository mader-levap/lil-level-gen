using System.Collections.Generic;

namespace LostInLimbo.LevelGen.Internal.Theme;

/// <summary>
/// How keys of a theme catalog compare: upper and lower case make no difference, so <c>home.sideTable</c> and
/// <c>home.sidetable</c> are the same key. Everything that looks up, sorts or draws by key goes through here, so the way a key
/// is written never changes a level.
/// </summary>
/// <remarks>
/// Only ASCII letters have two cases, as keys hold no others. Order is that of the lower-case forms:
/// <see cref="System.StringComparer.OrdinalIgnoreCase"/> finds the same keys equal, but compares the upper-case forms and so puts
/// <c>_</c> after the letters. Tags don't compare this way; they are lower case only.
/// </remarks>
internal static class CatalogKeys
{
  /// <summary>Compares, sorts and hashes keys; null comes first.</summary>
  public static KeyComparer Comparer { get; } = new();

  /// <summary>Whether two keys are the same.</summary>
  /// <param name="first">A key, or null.</param>
  /// <param name="second">Another one, or null.</param>
  /// <returns>True when they differ at most in case.</returns>
  public static bool AreEqual(string? first, string? second) => Comparer.Equals(first, second);

  /// <summary>The form all spellings of a key share, e.g. to derive a seed from it.</summary>
  /// <param name="key">The key.</param>
  /// <returns>The key with its ASCII letters in lower case.</returns>
  public static string Normalize(string key) => string.Create(key.Length, key, (target, source) =>
  {
    for (var index = 0; index < target.Length; index++) target[index] = Lower(source[index]);
  });

  /// <summary>An ASCII letter in lower case; any other character as it is.</summary>
  private static char Lower(char character) => character is >= 'A' and <= 'Z' ? (char)(character | 0x20) : character;

  /// <summary>See <see cref="Comparer"/>.</summary>
  internal sealed class KeyComparer : IComparer<string?>, IEqualityComparer<string?>
  {
    /// <summary>Start value of the FNV-1a hash.</summary>
    private const uint HashStart = 2166136261;

    /// <summary>Factor of the FNV-1a hash.</summary>
    private const uint HashFactor = 16777619;

    /// <inheritdoc/>
    public int Compare(string? x, string? y)
    {
      if (ReferenceEquals(x, y)) return 0;
      if (x is null) return -1;
      if (y is null) return 1;
      for (var index = 0; index < x.Length && index < y.Length; index++)
      {
        if (x[index] == y[index]) continue;
        var order = Lower(x[index]).CompareTo(Lower(y[index]));
        if (order != 0) return order;
      }
      return x.Length.CompareTo(y.Length);
    }

    /// <inheritdoc/>
    public bool Equals(string? x, string? y) => x?.Length == y?.Length && Compare(x, y) == 0;

    /// <inheritdoc/>
    public int GetHashCode(string? obj)
    {
      if (obj is null) return 0;
      var hash = HashStart;
      foreach (var character in obj) hash = unchecked((hash ^ Lower(character)) * HashFactor);
      return unchecked((int)hash);
    }
  }
}
