using System;
using System.Collections.Generic;
using System.Linq;

namespace LostInLimbo.LevelGen.Internal.Theme;

/// <summary>
/// Which entries of a table (assets or materials) an include admits: those it names, and those that have all of its tags
/// and none of its excluded ones. Excluded tags don't apply to named entries. Deterministic.
/// </summary>
internal static class IncludeMatcher
{
  /// <summary>The admitted entries.</summary>
  /// <typeparam name="T">Type of the entries.</typeparam>
  /// <param name="table">The table, in key order.</param>
  /// <param name="tagsOf">Gives an entry's tags.</param>
  /// <param name="keys">Named entries; unknown ones are skipped.</param>
  /// <param name="tags">Tags an entry must have; empty admits none by tag.</param>
  /// <param name="exclude">Tags an entry admitted by tag must not have.</param>
  /// <returns>Their keys, in the order of the table.</returns>
  public static IReadOnlyList<string> Match<T>(IReadOnlyDictionary<string, T> table, Func<T, IReadOnlyList<string>> tagsOf,
    IReadOnlyList<string> keys, IReadOnlyList<string> tags, IReadOnlyList<string> exclude)
  {
    var result = new List<string>();
    foreach (var (key, entry) in table)
      if (keys.Contains(key) || MatchesTags(tagsOf(entry), tags, exclude)) result.Add(key);
    return result;
  }

  /// <summary>Whether an entry has all of an include's tags, at least one being asked for, and none of its excluded ones.</summary>
  private static bool MatchesTags(IReadOnlyList<string> own, IReadOnlyList<string> tags, IReadOnlyList<string> exclude) =>
    tags.Count > 0 && tags.All(own.Contains) && !HasAny(own, exclude);

  /// <summary>Whether two lists of tags share one.</summary>
  /// <param name="own">Tags of an entry.</param>
  /// <param name="tags">Tags to look for.</param>
  /// <returns>True when at least one is in both.</returns>
  public static bool HasAny(IReadOnlyList<string> own, IReadOnlyList<string> tags) => tags.Any(own.Contains);
}
