using System.Collections;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using LostInLimbo.LevelGen.Data.Result.Map;
using Xunit.Sdk;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Structural assertions over object trees, found by reflection: public instance properties,
/// lists and arrays (by index) and dictionaries (by key). New fields are covered without
/// maintenance. Failures name the path of the first difference, e.g.
/// <c>Graph.Nodes[3].Reach[{guid}][1]</c>.
/// </summary>
/// <remarks>
/// <para>
/// Leaves (primitives, enums, strings, <see cref="decimal"/>, <see cref="Guid"/>, date/time
/// values and <c>System.Numerics</c> types) compare by value; <see cref="float"/> and
/// <see cref="double"/> compare bit for bit, so <c>-0</c> differs from <c>0</c> and NaN equals
/// itself only with the same payload.
/// </para>
/// <para>
/// Named special cases go into <see cref="TryCompareSpecial"/>. The only one: <see cref="LilSpace"/>
/// compares its public properties, then its internal chunk grids over the union of chunk keys, with a
/// missing chunk equal to an all-default one (the internal sorted-keys cache is ignored), then its internal
/// chunk revisions in key order.
/// <see cref="NoSharedReferences"/> also checks that a copied space shares no grid, chunk, chunk array or chunk
/// revisions.
/// </para>
/// </remarks>
internal static class DeepAssert
{
  #region Equal

  /// <summary>Asserts that two object trees carry the same data.</summary>
  /// <param name="expected">Expected tree.</param>
  /// <param name="actual">Actual tree.</param>
  /// <exception cref="XunitException">The trees differ; the message names the path of the first difference.</exception>
  public static void Equal(object? expected, object? actual)
  {
    CompareNode(expected, actual, "$", new HashSet<(object, object)>(new PairComparer()));
  }

  /// <summary>Compares one node of both trees, then recurses into its children.</summary>
  /// <param name="expected">Expected value.</param>
  /// <param name="actual">Actual value.</param>
  /// <param name="path">Path of the node, for failure messages.</param>
  /// <param name="visited">Pairs of reference objects already compared (cycle guard).</param>
  private static void CompareNode(object? expected, object? actual, string path, HashSet<(object, object)> visited)
  {
    if (expected is null || actual is null)
    {
      if (expected is not null || actual is not null) Fail(path, Describe(expected), Describe(actual));
      return;
    }

    var type = expected.GetType();
    if (type != actual.GetType()) Fail(path, $"type {type.Name}", $"type {actual.GetType().Name}");

    if (IsLeaf(type))
    {
      if (!LeafEquals(expected, actual)) Fail(path, Describe(expected), Describe(actual));
      return;
    }

    // Each pair of reference objects is compared once, which stops cycles. An expected object used in several places
    // is still compared with whatever stands there in the actual tree.
    if (!type.IsValueType && !visited.Add((expected, actual))) return;

    if (TryCompareSpecial(expected, actual, path, visited)) return;

    switch (expected)
    {
      case IDictionary expectedDictionary:
        CompareDictionaries(expectedDictionary, (IDictionary)actual, path, visited);
        break;
      case IList expectedList:
        CompareLists(expectedList, (IList)actual, path, visited);
        break;
      case IEnumerable expectedSequence:
        CompareLists(ToList(expectedSequence), ToList((IEnumerable)actual), path, visited);
        break;
      default:
        foreach (var property in ReadableProperties(type))
          CompareNode(property.GetValue(expected), property.GetValue(actual), $"{path}.{property.Name}", visited);
        break;
    }
  }

  /// <summary>Compares two lists element by element.</summary>
  /// <param name="expected">Expected list.</param>
  /// <param name="actual">Actual list.</param>
  /// <param name="path">Path of the list.</param>
  /// <param name="visited">Cycle guard.</param>
  private static void CompareLists(IList expected, IList actual, string path, HashSet<(object, object)> visited)
  {
    if (expected.Count != actual.Count)
      Fail($"{path}.Count", expected.Count.ToString(CultureInfo.InvariantCulture), actual.Count.ToString(CultureInfo.InvariantCulture));
    for (var index = 0; index < expected.Count; index++)
      CompareNode(expected[index], actual[index], $"{path}[{index}]", visited);
  }

  /// <summary>Compares two dictionaries: same key set, then each value under its key, in sorted key order.</summary>
  /// <param name="expected">Expected dictionary.</param>
  /// <param name="actual">Actual dictionary.</param>
  /// <param name="path">Path of the dictionary.</param>
  /// <param name="visited">Cycle guard.</param>
  private static void CompareDictionaries(IDictionary expected, IDictionary actual, string path, HashSet<(object, object)> visited)
  {
    var expectedKeys = SortedKeys(expected);
    foreach (var key in expectedKeys)
      if (!actual.Contains(key)) Fail($"{path}[{key}]", "present", "missing key");
    foreach (var key in SortedKeys(actual))
      if (!expected.Contains(key)) Fail($"{path}[{key}]", "missing key", "present");

    foreach (var key in expectedKeys)
      CompareNode(expected[key], actual[key], $"{path}[{key}]", visited);
  }

  /// <summary>Hook for named special cases: <see cref="LilSpace"/> grids and chunk revisions.</summary>
  /// <param name="expected">Expected value.</param>
  /// <param name="actual">Actual value of the same type.</param>
  /// <param name="path">Path of the value.</param>
  /// <param name="visited">Cycle guard.</param>
  /// <returns><see langword="true"/> when the pair was compared here.</returns>
  private static bool TryCompareSpecial(object expected, object actual, string path, HashSet<(object, object)> visited)
  {
    if (expected is not LilSpace expectedSpace) return false;
    var actualSpace = (LilSpace)actual;
    foreach (var property in ReadableProperties(typeof(LilSpace)))
      CompareNode(property.GetValue(expected), property.GetValue(actual), $"{path}.{property.Name}", visited);

    CompareGrid(expectedSpace.Geometry, actualSpace.Geometry, $"{path}.Geometry", (expectedChunk, actualChunk, chunkPath) =>
    {
      for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
        CompareStruct(expectedChunk?.Cells[index] ?? default, actualChunk?.Cells[index] ?? default, $"{chunkPath} cell {index}", visited);
      for (var index = 0; index < ChunkAddressing.FacesPerChunk; index++)
        CompareStruct(expectedChunk?.Faces[index] ?? default, actualChunk?.Faces[index] ?? default, $"{chunkPath} face {index}", visited);
    });
    CompareGrid(expectedSpace.Owners, actualSpace.Owners, $"{path}.Owners", (expectedChunk, actualChunk, chunkPath) =>
    {
      for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
        CompareStruct(expectedChunk?.Owner[index] ?? 0, actualChunk?.Owner[index] ?? 0, $"{chunkPath} owner {index}", visited);
    });
    var expectedRevisions = string.Join(", ", expectedSpace.ChunkRevisions.Select(entry => $"({entry.Key.X},{entry.Key.Y},{entry.Key.Z})={entry.Value}"));
    var actualRevisions = string.Join(", ", actualSpace.ChunkRevisions.Select(entry => $"({entry.Key.X},{entry.Key.Y},{entry.Key.Z})={entry.Value}"));
    if (expectedRevisions != actualRevisions) Fail($"{path}.ChunkRevisions", expectedRevisions, actualRevisions);
    return true;
  }

  /// <summary>
  /// Compares two chunk grids over the union of their chunk keys, in (Z, Y, X) order; a missing chunk is
  /// passed as <see langword="null"/> and compares as all defaults.
  /// </summary>
  /// <typeparam name="TChunk">Chunk type.</typeparam>
  /// <param name="expected">Expected grid.</param>
  /// <param name="actual">Actual grid.</param>
  /// <param name="path">Path of the grid.</param>
  /// <param name="compareChunks">Compares the contents of two chunks (either may be null).</param>
  private static void CompareGrid<TChunk>(
    LilChunkGrid<TChunk> expected, LilChunkGrid<TChunk> actual, string path, Action<TChunk?, TChunk?, string> compareChunks) where TChunk : class
  {
    var keys = expected.SortedKeys.Union(actual.SortedKeys).OrderBy(key => key, ChunkAddressing.KeyComparer);
    foreach (var key in keys)
    {
      expected.TryGet(key, out var expectedChunk);
      actual.TryGet(key, out var actualChunk);
      compareChunks(expectedChunk, actualChunk, $"{path} chunk ({key.X},{key.Y},{key.Z})");
    }
  }

  /// <summary>Compares two grid values; walks them only when they differ, so a match costs one equality check.</summary>
  /// <typeparam name="T">Value type.</typeparam>
  /// <param name="expected">Expected value.</param>
  /// <param name="actual">Actual value.</param>
  /// <param name="path">Path of the value.</param>
  /// <param name="visited">Cycle guard.</param>
  private static void CompareStruct<T>(T expected, T actual, string path, HashSet<(object, object)> visited) where T : struct
  {
    if (!EqualityComparer<T>.Default.Equals(expected, actual)) CompareNode(expected, actual, path, visited);
  }

  #endregion

  #region NoSharedReferences

  /// <summary>
  /// Asserts that a copy shares no mutable reference object with its source: every array,
  /// collection or object with a settable (not init-only) property is a different instance.
  /// Immutable objects (strings, init-only records) may be shared; their mutable parts are still
  /// checked.
  /// </summary>
  /// <param name="source">Source tree.</param>
  /// <param name="copy">Copied tree with the same shape.</param>
  /// <exception cref="XunitException">A mutable object is shared; the message names its path.</exception>
  public static void NoSharedReferences(object? source, object? copy)
  {
    CheckSharing(source, copy, "$", new HashSet<(object, object)>(new PairComparer()));
  }

  /// <summary>Checks one node of both trees for sharing, then recurses into its children.</summary>
  /// <param name="source">Source value.</param>
  /// <param name="copy">Copied value.</param>
  /// <param name="path">Path of the node.</param>
  /// <param name="visited">Pairs of source and copy already checked (cycle guard).</param>
  private static void CheckSharing(object? source, object? copy, string path, HashSet<(object, object)> visited)
  {
    if (source is null || copy is null) return;
    var type = source.GetType();
    if (IsLeaf(type) || type != copy.GetType()) return;
    if (!type.IsValueType)
    {
      if (ReferenceEquals(source, copy) && IsMutable(type))
        throw new XunitException($"DeepAssert.NoSharedReferences failed at {path}: the copy shares this {type.Name} instance with the source.");
      // By pair, since a source object used in several places may have a different copy at each.
      if (!visited.Add((source, copy))) return;
    }

    if (source is LilSpace sourceSpace) CheckSpaceSharing(sourceSpace, (LilSpace)copy, path);

    switch (source)
    {
      case IDictionary sourceDictionary:
        var copyDictionary = (IDictionary)copy;
        foreach (var key in SortedKeys(sourceDictionary))
          if (copyDictionary.Contains(key)) CheckSharing(sourceDictionary[key], copyDictionary[key], $"{path}[{key}]", visited);
        break;
      case IList sourceList:
        var copyList = (IList)copy;
        for (var index = 0; index < Math.Min(sourceList.Count, copyList.Count); index++)
          CheckSharing(sourceList[index], copyList[index], $"{path}[{index}]", visited);
        break;
      case IEnumerable:
        break;
      default:
        foreach (var property in ReadableProperties(type))
          CheckSharing(property.GetValue(source), property.GetValue(copy), $"{path}.{property.Name}", visited);
        break;
    }
  }

  /// <summary>Checks that two spaces share no grid, chunk, chunk array or chunk revisions.</summary>
  /// <param name="source">Source space.</param>
  /// <param name="copy">Copied space.</param>
  /// <param name="path">Path of the space.</param>
  private static void CheckSpaceSharing(LilSpace source, LilSpace copy, string path)
  {
    void Fail(string what) =>
      throw new XunitException($"DeepAssert.NoSharedReferences failed at {path}.{what}: the copy shares this instance with the source.");

    if (ReferenceEquals(source.Geometry, copy.Geometry)) Fail("Geometry");
    if (ReferenceEquals(source.Owners, copy.Owners)) Fail("Owners");
    if (ReferenceEquals(source.ChunkRevisions, copy.ChunkRevisions)) Fail("ChunkRevisions");
    foreach (var (key, chunk) in source.Geometry.SortedChunks())
    {
      if (!copy.Geometry.TryGet(key, out var copied)) continue;
      if (ReferenceEquals(chunk, copied) || ReferenceEquals(chunk.Cells, copied.Cells) || ReferenceEquals(chunk.Faces, copied.Faces))
        Fail($"Geometry chunk ({key.X},{key.Y},{key.Z})");
    }
    foreach (var (key, chunk) in source.Owners.SortedChunks())
    {
      if (!copy.Owners.TryGet(key, out var copied)) continue;
      if (ReferenceEquals(chunk, copied) || ReferenceEquals(chunk.Owner, copied.Owner))
        Fail($"Owners chunk ({key.X},{key.Y},{key.Z})");
    }
  }

  /// <summary>
  /// True for arrays, collections and types with a settable (not init-only) public property. Read-only collections don't count: data
  /// classes only use them around private copies.
  /// </summary>
  /// <param name="type">Reference type to test.</param>
  /// <returns>Whether instances can be changed after construction.</returns>
  private static bool IsMutable(Type type)
  {
    if (type.IsGenericType && (type.GetGenericTypeDefinition() == typeof(ReadOnlyCollection<>) || type.GetGenericTypeDefinition() == typeof(ReadOnlyDictionary<,>)))
      return false;
    if (type.IsArray || typeof(IEnumerable).IsAssignableFrom(type)) return true;
    return ReadableProperties(type).Any(property =>
      property.SetMethod is { IsPublic: true } setter
      && !setter.ReturnParameter.GetRequiredCustomModifiers().Any(modifier => modifier.FullName == IsExternalInitName));
  }

  /// <summary>
  /// Full name of the modifier marking init-only setters. Matched by name: the library (netstandard2.1)
  /// declares its own polyfill, so its records use a different type than the test assembly's.
  /// </summary>
  private const string IsExternalInitName = "System.Runtime.CompilerServices.IsExternalInit";

  #endregion

  #region Helpers

  /// <summary>Compares pairs of objects by reference, not by value: records have value equality of their own.</summary>
  private sealed class PairComparer : IEqualityComparer<(object First, object Second)>
  {
    /// <inheritdoc/>
    public bool Equals((object First, object Second) pair, (object First, object Second) other) =>
      ReferenceEquals(pair.First, other.First) && ReferenceEquals(pair.Second, other.Second);

    /// <inheritdoc/>
    public int GetHashCode((object First, object Second) pair) =>
      HashCode.Combine(RuntimeHelpers.GetHashCode(pair.First), RuntimeHelpers.GetHashCode(pair.Second));
  }

  /// <summary>True for types compared as a whole rather than walked.</summary>
  /// <param name="type">Runtime type of a value.</param>
  /// <returns>Whether the type is a leaf.</returns>
  private static bool IsLeaf(Type type)
  {
    return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal)
      || type == typeof(Guid) || type == typeof(DateTime) || type == typeof(DateTimeOffset)
      || type == typeof(TimeSpan) || type.Namespace == "System.Numerics";
  }

  /// <summary>Compares two leaves of the same type; floating-point values bit for bit.</summary>
  /// <param name="expected">Expected leaf.</param>
  /// <param name="actual">Actual leaf.</param>
  /// <returns>Whether they are equal.</returns>
  private static bool LeafEquals(object expected, object actual)
  {
    return expected switch
    {
      float value => BitConverter.SingleToInt32Bits(value) == BitConverter.SingleToInt32Bits((float)actual),
      double value => BitConverter.DoubleToInt64Bits(value) == BitConverter.DoubleToInt64Bits((double)actual),
      _ => expected.Equals(actual),
    };
  }

  /// <summary>Public instance properties with a getter and no index parameters, in declaration order.</summary>
  /// <param name="type">Type to inspect.</param>
  /// <returns>The properties.</returns>
  private static IEnumerable<PropertyInfo> ReadableProperties(Type type)
  {
    return type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
      .Where(property => property.GetMethod is { IsPublic: true } && property.GetIndexParameters().Length == 0)
      .OrderBy(property => property.MetadataToken);
  }

  /// <summary>Dictionary keys in a deterministic order: natural order when comparable, else by text.</summary>
  /// <param name="dictionary">Dictionary to read.</param>
  /// <returns>The sorted keys.</returns>
  private static List<object> SortedKeys(IDictionary dictionary)
  {
    var keys = dictionary.Keys.Cast<object>().ToList();
    if (keys.All(key => key is IComparable)) keys.Sort(Comparer<object>.Default);
    else keys.Sort((left, right) => string.CompareOrdinal(left.ToString(), right.ToString()));
    return keys;
  }

  /// <summary>Materializes a sequence that is not a list.</summary>
  /// <param name="sequence">Sequence to read.</param>
  /// <returns>Its elements in enumeration order.</returns>
  private static IList ToList(IEnumerable sequence) => sequence.Cast<object?>().ToList();

  /// <summary>Text of a value for failure messages.</summary>
  /// <param name="value">Value to describe.</param>
  /// <returns>The description.</returns>
  private static string Describe(object? value)
  {
    return value switch
    {
      null => "null",
      string text => $"\"{text}\"",
      IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
      _ => value.ToString() ?? value.GetType().Name,
    };
  }

  /// <summary>Throws the failure for <see cref="Equal"/>.</summary>
  /// <param name="path">Path of the difference.</param>
  /// <param name="expected">Description of the expected side.</param>
  /// <param name="actual">Description of the actual side.</param>
  private static void Fail(string path, string expected, string actual)
  {
    throw new XunitException($"DeepAssert.Equal failed at {path}: expected {expected}, actual {actual}.");
  }

  #endregion
}
