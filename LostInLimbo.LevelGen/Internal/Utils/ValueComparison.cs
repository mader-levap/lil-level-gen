using System;
using System.Collections.Generic;

namespace LostInLimbo.LevelGen.Internal.Utils;

/// <summary>
/// Compares collections by content, for records that hold some: a record itself would only compare the references. Null counts
/// as equal to null only. Pure.
/// </summary>
internal static class ValueComparison
{
  /// <summary>Whether two sequences hold equal items in the same order.</summary>
  /// <typeparam name="T">Item type.</typeparam>
  /// <param name="first">First sequence; may be null.</param>
  /// <param name="second">Second sequence; may be null.</param>
  /// <returns>True when equal.</returns>
  public static bool AreEqual<T>(IReadOnlyList<T>? first, IReadOnlyList<T>? second)
  {
    if (ReferenceEquals(first, second)) return true;
    if (first is null || second is null || first.Count != second.Count) return false;
    for (var i = 0; i < first.Count; i++)
      if (!EqualityComparer<T>.Default.Equals(first[i], second[i])) return false;
    return true;
  }

  /// <summary>Whether two dictionaries have the same keys with equal values, in any order.</summary>
  /// <typeparam name="T">Value type.</typeparam>
  /// <param name="first">First dictionary; may be null.</param>
  /// <param name="second">Second dictionary; may be null. Decides which keys are the same.</param>
  /// <param name="values">Compares the values; null for their own equality.</param>
  /// <returns>True when equal.</returns>
  public static bool AreEqual<T>(IReadOnlyDictionary<string, T>? first, IReadOnlyDictionary<string, T>? second, IEqualityComparer<T>? values = null)
  {
    if (ReferenceEquals(first, second)) return true;
    if (first is null || second is null || first.Count != second.Count) return false;
    values ??= EqualityComparer<T>.Default;
    foreach (var (key, value) in first)
      if (!second.TryGetValue(key, out var other) || !values.Equals(value, other)) return false;
    return true;
  }

  /// <summary>Hash of a sequence that agrees with <see cref="AreEqual{T}(IReadOnlyList{T}, IReadOnlyList{T})"/>.</summary>
  /// <typeparam name="T">Item type.</typeparam>
  /// <param name="items">Sequence; may be null.</param>
  /// <returns>The hash; differs between processes.</returns>
  public static int HashOf<T>(IReadOnlyList<T>? items)
  {
    if (items is null) return 0;
    var hash = new HashCode();
    foreach (var item in items) hash.Add(item);
    return hash.ToHashCode();
  }

  /// <summary>
  /// Hash of a dictionary that agrees with <see cref="AreEqual{T}(IReadOnlyDictionary{string, T}, IReadOnlyDictionary{string, T}, IEqualityComparer{T})"/>,
  /// so it doesn't depend on the order.
  /// </summary>
  /// <typeparam name="T">Value type.</typeparam>
  /// <param name="items">Dictionary; may be null.</param>
  /// <param name="keys">Hashes the keys as the dictionaries compare them; null for exact keys.</param>
  /// <param name="values">Hashes the values as they are compared; null for their own hash.</param>
  /// <returns>The hash; differs between processes.</returns>
  public static int HashOf<T>(IReadOnlyDictionary<string, T>? items, IEqualityComparer<string>? keys = null, IEqualityComparer<T>? values = null)
  {
    if (items is null) return 0;
    var hash = items.Count;
    keys ??= EqualityComparer<string>.Default;
    values ??= EqualityComparer<T>.Default;
    foreach (var (key, value) in items) hash ^= HashCode.Combine(keys.GetHashCode(key), value is null ? 0 : values.GetHashCode(value));
    return hash;
  }
}
