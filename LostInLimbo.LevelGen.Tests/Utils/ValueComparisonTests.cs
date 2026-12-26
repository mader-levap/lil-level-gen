using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Tests.Utils;

/// <summary>
/// Tests <see cref="ValueComparison"/>: collections compared by content, and hashes that agree with the comparison.
/// </summary>
public sealed class ValueComparisonTests
{
  /// <summary>Tests of sequences.</summary>
  public sealed class SequenceTests
  {
    [Fact]
    public void AreEqual_SeparateSequencesWithSameItems_IsTrue_AndHashesAgree()
    {
      // Arrange: Two arrays with the same items.
      int[] first = [1, 2, 3], second = [1, 2, 3];

      // Act/Assert: Equal by content, so the hashes must be equal too.
      Assert.True(ValueComparison.AreEqual(first, second), "Sequences with the same items should be equal.");
      Assert.Equal(ValueComparison.HashOf(first), ValueComparison.HashOf(second));
    }

    [Theory]
    [InlineData(new[] { 1, 2 }, new[] { 2, 1 })]
    [InlineData(new[] { 1, 2 }, new[] { 1, 3 })]
    [InlineData(new[] { 1, 2 }, new[] { 1, 2, 3 })]
    [InlineData(new[] { 1, 2, 3 }, new[] { 1, 2 })]
    [InlineData(new int[0], null)]
    [InlineData(null, new int[0])]
    public void AreEqual_DifferentSequences_IsFalse(int[]? first, int[]? second)
    {
      // Act/Assert: Order, items and length count, and null equals null only.
      Assert.False(ValueComparison.AreEqual(first, second), "Different sequences should not be equal.");
    }

    [Fact]
    public void AreEqual_BothNull_IsTrue()
    {
      // Act/Assert: Null equals null, and has a hash.
      Assert.True(ValueComparison.AreEqual<int>(null, (IReadOnlyList<int>?)null), "Null should equal null.");
      Assert.Equal(ValueComparison.HashOf((IReadOnlyList<int>?)null), ValueComparison.HashOf((IReadOnlyList<int>?)null));
    }

    [Fact]
    public void HashOf_DifferentItemsOrOrder_Differs()
    {
      // Act: Hash of a sequence, of its reverse and of one with another item.
      var hashes = new[] { ValueComparison.HashOf([1, 2, 3]), ValueComparison.HashOf([3, 2, 1]), ValueComparison.HashOf([1, 2, 4]) };

      // Assert: The items and their order take part.
      Assert.Equal(3, hashes.Distinct().Count());
    }
  }

  /// <summary>Tests of dictionaries.</summary>
  public sealed class DictionaryTests
  {
    [Fact]
    public void AreEqual_SameEntriesInOtherOrder_IsTrue_AndHashesAgree()
    {
      // Arrange: The same entries, added in opposite orders; one value is null.
      var first = new Dictionary<string, string?> { ["a"] = "1", ["b"] = "2", ["c"] = null };
      var second = new Dictionary<string, string?> { ["c"] = null, ["b"] = "2", ["a"] = "1" };

      // Act/Assert: The order doesn't count.
      Assert.True(ValueComparison.AreEqual(first, second), "Dictionaries with the same entries should be equal.");
      Assert.Equal(ValueComparison.HashOf(first), ValueComparison.HashOf(second));
    }

    [Fact]
    public void AreEqual_DifferentKeyValueOrCount_IsFalse()
    {
      // Arrange: A dictionary and variants that differ in one way each.
      var source = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 };
      var otherKey = new Dictionary<string, int> { ["a"] = 1, ["c"] = 2 };
      var otherValue = new Dictionary<string, int> { ["a"] = 1, ["b"] = 3 };
      var larger = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2, ["c"] = 3 };

      // Act/Assert: Each difference is seen from both sides.
      foreach (var other in new[] { otherKey, otherValue, larger, null })
      {
        Assert.False(ValueComparison.AreEqual(source, other), $"Should differ from [{string.Join(", ", other ?? [])}].");
        Assert.False(ValueComparison.AreEqual(other, source), $"[{string.Join(", ", other ?? [])}] should differ from the source.");
      }
    }

    [Fact]
    public void AreEqual_WithComparers_FollowsThem_AndHashesAgree()
    {
      // Arrange: Keys and values that differ in letter case only.
      var ignoreCase = StringComparer.OrdinalIgnoreCase;
      var first = new Dictionary<string, string>(ignoreCase) { ["Key"] = "Value" };
      var second = new Dictionary<string, string>(ignoreCase) { ["kEY"] = "vALUE" };

      // Act/Assert: Equal only when the values are compared without case too.
      Assert.True(ValueComparison.AreEqual(first, second, ignoreCase), "Entries equal without letter case should be equal.");
      Assert.False(ValueComparison.AreEqual(first, second), "Values should be compared exactly without a comparer.");
      Assert.Equal(ValueComparison.HashOf(first, ignoreCase, ignoreCase), ValueComparison.HashOf(second, ignoreCase, ignoreCase));
    }

    [Fact]
    public void HashOf_DifferentEntries_Differs()
    {
      // Act: Hashes of dictionaries that differ in a key or a value.
      var hashes = new[]
      {
        ValueComparison.HashOf(new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 }),
        ValueComparison.HashOf(new Dictionary<string, int> { ["a"] = 1, ["c"] = 2 }),
        ValueComparison.HashOf(new Dictionary<string, int> { ["a"] = 1, ["b"] = 3 }),
      };

      // Assert: Keys and values take part.
      Assert.Equal(3, hashes.Distinct().Count());
    }
  }
}
