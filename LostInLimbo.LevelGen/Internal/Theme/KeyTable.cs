using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace LostInLimbo.LevelGen.Internal.Theme;

/// <summary>
/// A table of a theme catalog: read-only, in key order, and found by a key in any mix of upper and lower case
/// (<see cref="CatalogKeys"/>). It enumerates the keys as they were written.
/// </summary>
/// <typeparam name="T">Type of the entries.</typeparam>
internal sealed class KeyTable<T> : ReadOnlyDictionary<string, T>
{
  /// <summary>The keys as they were written, by themselves.</summary>
  private readonly Dictionary<string, string> _spellings;

  /// <summary>Wrap entries.</summary>
  /// <param name="entries">The entries, sorted by <see cref="CatalogKeys.Comparer"/>; must not change afterwards.</param>
  public KeyTable(SortedDictionary<string, T> entries) : base(entries) => _spellings = KeyTable.SpellingsOf(entries.Keys);

  /// <summary>A key as the table writes it.</summary>
  /// <param name="key">The key, in any spelling.</param>
  /// <returns>The table's own spelling; the key as given when the table lacks it.</returns>
  public string SpellingOf(string key) => _spellings.GetValueOrDefault(key, key);
}

/// <summary>Helpers for the spelling of keys in tables.</summary>
internal static class KeyTable
{
  /// <summary>Keys as they are written, to be found by any spelling.</summary>
  /// <param name="keys">The keys; of equal ones the first counts.</param>
  /// <returns>Each key by itself.</returns>
  public static Dictionary<string, string> SpellingsOf(IEnumerable<string> keys)
  {
    var result = new Dictionary<string, string>(CatalogKeys.Comparer);
    foreach (var key in keys) result.TryAdd(key, key);
    return result;
  }

  /// <summary>A key as a table of a catalog writes it.</summary>
  /// <typeparam name="T">Type of the entries.</typeparam>
  /// <param name="table">The table.</param>
  /// <param name="key">The key, in any spelling.</param>
  /// <returns>The table's own spelling; the key as given when the table lacks it or is not one of a catalog.</returns>
  public static string SpellingIn<T>(IReadOnlyDictionary<string, T> table, string key) =>
    table is KeyTable<T> known ? known.SpellingOf(key) : key;
}
