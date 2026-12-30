using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Tests.Utils.Rng;

/// <summary>
/// Tests <see cref="SeededRandom"/>: reproducibility, range compliance, unbiased bounds
/// behavior and deterministic shuffling.
/// </summary>
public sealed class SeededRandomTests
{
  /// <summary>Sub-suite covering the raw 64-bit stream.</summary>
  public sealed class NextULongTests
  {
    [Fact]
    public void NextULong_WithSameSeed_ProducesIdenticalSequence()
    {
      // Arrange: Two generators seeded identically.
      var first = new SeededRandom(42);
      var second = new SeededRandom(42);

      // Act: Draw a short sequence from both.
      var firstSequence = Enumerable.Range(0, 20).Select(_ => first.NextULong()).ToArray();
      var secondSequence = Enumerable.Range(0, 20).Select(_ => second.NextULong()).ToArray();

      // Assert: The sequences match draw for draw.
      Assert.Equal(firstSequence, secondSequence);
    }

    [Fact]
    public void NextULong_WithDifferentSeeds_ProducesDifferentSequences()
    {
      // Arrange: Two generators seeded differently.
      var first = new SeededRandom(1);
      var second = new SeededRandom(2);

      // Act: Draw one value from both.
      var firstValue = first.NextULong();
      var secondValue = second.NextULong();

      // Assert: Different seeds diverge immediately.
      Assert.NotEqual(firstValue, secondValue);
    }

    [Fact]
    public void NextULong_WithSeed42_MatchesPinnedSequence()
    {
      // Arrange: Generator with a known seed.
      var random = new SeededRandom(42);

      // Act: Draw five raw values.
      var draws = Enumerable.Range(0, 5).Select(_ => random.NextULong()).ToArray();

      // Assert: The sequence matches the pinned reference, so the algorithm cannot
      // silently change without breaking reproducibility of generated levels.
      ulong[] expected =
      [
        0xBDD732262FEB6E95UL,
        0x28EFE333B266F103UL,
        0x47526757130F9F52UL,
        0x581CE1FF0E4AE394UL,
        0x09BC585A244823F2UL,
      ];
      Assert.Equal(expected, draws);
    }
  }

  /// <summary>Sub-suite covering bounded integer draws.</summary>
  public sealed class NextIntTests
  {
    [Fact]
    public void NextInt_WithSameSeed_ProducesIdenticalSequence()
    {
      // Arrange: Two generators seeded identically.
      var first = new SeededRandom(7);
      var second = new SeededRandom(7);

      // Act: Draw a short sequence from both.
      var firstSequence = Enumerable.Range(0, 50).Select(_ => first.NextInt(1000)).ToArray();
      var secondSequence = Enumerable.Range(0, 50).Select(_ => second.NextInt(1000)).ToArray();

      // Assert: The sequences match draw for draw.
      Assert.Equal(firstSequence, secondSequence);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NextInt_WithNonPositiveBound_ThrowsArgumentOutOfRangeException(int maxExclusive)
    {
      // Arrange: Generator with a valid seed.
      var random = new SeededRandom(1);

      // Act/Assert: A zero or negative upper bound is rejected naming the parameter.
      Assert.Throws<ArgumentOutOfRangeException>("maxExclusive", () => random.NextInt(maxExclusive));
    }

    [Fact]
    public void NextInt_WithAnyBound_StaysWithinRange()
    {
      // Arrange: Generator with a valid seed.
      var random = new SeededRandom(1234);

      // Act: Draw many values over a small range.
      var draws = Enumerable.Range(0, 500).Select(_ => random.NextInt(6)).ToArray();

      // Assert: Every value is inside the range and every slot gets hit at least once.
      Assert.All(draws, value => Assert.InRange(value, 0, 5));
      Assert.Equal(Enumerable.Range(0, 6), draws.Distinct().OrderBy(value => value));
    }

    [Fact]
    public void NextInt_WithRange_ReturnsValuesInsideRange()
    {
      // Arrange: Generator with a valid seed.
      var random = new SeededRandom(99);

      // Act: Draw many values over [10, 20).
      var draws = Enumerable.Range(0, 500).Select(_ => random.NextInt(10, 20)).ToArray();

      // Assert: Every value is inside the inclusive-exclusive range.
      Assert.All(draws, value => Assert.InRange(value, 10, 19));
    }

    [Fact]
    public void NextInt_WithEqualBounds_ReturnsThatBoundWithoutDrawing()
    {
      // Arrange: A generator and a fresh twin on the same seed.
      var random = new SeededRandom(5);
      var twin = new SeededRandom(5);

      // Act: Ask for a value of an empty range, then draw.
      var value = random.NextInt(7, 7);
      var next = random.NextULong();

      // Assert: The bound, and the stream did not move.
      Assert.Equal(7, value);
      Assert.Equal(twin.NextULong(), next);
    }

    [Fact]
    public void NextInt_WithInvertedBounds_ThrowsArgumentOutOfRangeException()
    {
      // Arrange: Generator with an upper bound below the lower bound.
      var random = new SeededRandom(5);

      // Act/Assert: The inverted range is rejected naming the parameter.
      Assert.Throws<ArgumentOutOfRangeException>("maxExclusive", () => random.NextInt(10, 5));
    }

    [Fact]
    public void NextInt_WithSeed42_MatchesPinnedSequence()
    {
      // Arrange: Generator with a known seed.
      var random = new SeededRandom(42);

      // Act: Draw ten bounded values.
      var draws = Enumerable.Range(0, 10).Select(_ => random.NextInt(100)).ToArray();

      // Assert: The sequence matches the pinned reference (reproducibility guard).
      int[] expected = [21, 19, 30, 48, 70, 38, 81, 12, 85, 66];
      Assert.Equal(expected, draws);
    }

    [Fact]
    public void NextInt_WithBoundThatDoesNotDivideTheDraws_IsUnbiased()
    {
      // Arrange: 2^32 draws hold 1.5 billion twice and a tail of Tail values, which would come up three times out of
      // the 2^32 if it wasn't rejected.
      const int Bound = 1_500_000_000;
      const long Tail = (1L << 32) - 2L * Bound;
      const int DrawCount = 20_000;
      var random = new SeededRandom(42);

      // Act: Share of the values below the tail's size.
      var share = Enumerable.Range(0, DrawCount).Count(_ => random.NextInt(Bound) < Tail) / (double)DrawCount;

      // Assert: Uniform gives 0.863; a kept tail would give 0.904.
      Assert.InRange(share, 0.853, 0.873);
    }

    [Fact]
    public void NextIntInclusive_OverManyDraws_HitsBothBoundsAndNothingOutside()
    {
      // Arrange: A small inclusive range.
      var random = new SeededRandom(42);
      var seen = new HashSet<int>();

      // Act: Draw often enough to see every value.
      for (var i = 0; i < 1000; i++) seen.Add(random.NextIntInclusive(-1, 1));

      // Assert: Exactly the three values of the range, both bounds included.
      Assert.Equal([-1, 0, 1], seen.Order());
    }

    [Fact]
    public void NextIntInclusive_MatchesNextIntWithBoundOneHigher()
    {
      // Arrange: Two generators on the same seed.
      var inclusive = new SeededRandom(7);
      var exclusive = new SeededRandom(7);

      // Act: Draw the same ranges from both.
      var inclusiveDraws = Enumerable.Range(0, 50).Select(i => inclusive.NextIntInclusive(i, 2 * i + 3)).ToList();
      var exclusiveDraws = Enumerable.Range(0, 50).Select(i => exclusive.NextInt(i, 2 * i + 4)).ToList();

      // Assert: Same draws, so switching between the two never shifts a stream.
      Assert.Equal(exclusiveDraws, inclusiveDraws);
    }

    [Fact]
    public void NextIntInclusive_WithEqualBounds_ReturnsThatBound()
    {
      // Act/Assert: A one-value range returns that value.
      Assert.Equal(5, new SeededRandom(1).NextIntInclusive(5, 5));
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(0, int.MaxValue)]
    public void NextIntInclusive_WithInvalidUpperBound_ThrowsArgumentOutOfRangeException(int minInclusive, int maxInclusive)
    {
      // Act/Assert: An inverted range, or an upper bound whose exclusive form would overflow.
      Assert.Throws<ArgumentOutOfRangeException>("maxInclusive", () => new SeededRandom(1).NextIntInclusive(minInclusive, maxInclusive));
    }
  }

  /// <summary>Sub-suite covering bounded long draws.</summary>
  public sealed class NextLongTests
  {
    [Theory]
    [InlineData(0L)]
    [InlineData(-5L)]
    [InlineData(long.MinValue)]
    public void NextLong_WithNonPositiveBound_ThrowsArgumentOutOfRangeException(long maxExclusive)
    {
      // Act/Assert: No value is below such a bound.
      Assert.Throws<ArgumentOutOfRangeException>("maxExclusive", () => new SeededRandom(1).NextLong(maxExclusive));
    }

    [Theory]
    [InlineData(1L)]
    [InlineData(6L)]
    [InlineData(5_000_000_000L)]
    [InlineData(long.MaxValue)]
    public void NextLong_WithSameSeed_ProducesIdenticalValuesWithinRange(long maxExclusive)
    {
      // Arrange: Two generators of one seed.
      var (first, second) = (new SeededRandom(42), new SeededRandom(42));

      // Act: Draw from both.
      var draws = Enumerable.Range(0, 500).Select(_ => first.NextLong(maxExclusive)).ToArray();
      var again = Enumerable.Range(0, 500).Select(_ => second.NextLong(maxExclusive)).ToArray();

      // Assert: The same draws, all in range.
      Assert.Equal(draws, again);
      Assert.All(draws, draw => Assert.InRange(draw, 0, maxExclusive - 1));
    }

    [Fact]
    public void NextLong_WithBoundPastInt_ReachesPastInt()
    {
      // Act: Draw below twice the range of an int.
      var random = new SeededRandom(7);
      var draws = Enumerable.Range(0, 200).Select(_ => random.NextLong(2L * int.MaxValue)).ToArray();

      // Assert: Both halves are drawn.
      Assert.True(draws.Any(draw => draw > int.MaxValue) && draws.Any(draw => draw < int.MaxValue), "Draws must cover the whole range.");
    }

    [Fact]
    public void NextLong_WithBoundThatDoesNotDivideTheDraws_IsUnbiased()
    {
      // Arrange: 2^64 is 2 2/3 of these ranges, so a plain modulo would favor the lower part.
      const long bound = 3L << 61;
      const int count = 30_000;
      var random = new SeededRandom(3);

      // Act: Count the draws in the lower third.
      var lower = Enumerable.Range(0, count).Count(_ => random.NextLong(bound) < bound / 3);

      // Assert: About a third (a plain modulo gives 0.375).
      Assert.InRange(lower / (double)count, 0.31, 0.36);
    }
  }

  /// <summary>Sub-suite covering bounded float draws.</summary>
  public sealed class NextFloatTests
  {
    [Fact]
    public void NextFloat_WithSameSeed_ProducesIdenticalSequence()
    {
      // Arrange: Two generators seeded identically.
      var first = new SeededRandom(7);
      var second = new SeededRandom(7);

      // Act: Draw short sequences from both overloads.
      var firstUnit = Enumerable.Range(0, 50).Select(_ => first.NextFloat(1f)).ToArray();
      var secondUnit = Enumerable.Range(0, 50).Select(_ => second.NextFloat(1f)).ToArray();
      var firstRange = Enumerable.Range(0, 50).Select(_ => first.NextFloat(-2f, 8f)).ToArray();
      var secondRange = Enumerable.Range(0, 50).Select(_ => second.NextFloat(-2f, 8f)).ToArray();

      // Assert: The sequences match draw for draw.
      Assert.Equal(firstUnit, secondUnit);
      Assert.Equal(firstRange, secondRange);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void NextFloat_WithNonPositiveBound_ThrowsArgumentOutOfRangeException(float maxExclusive)
    {
      // Arrange: Generator with a valid seed.
      var random = new SeededRandom(1);

      // Act/Assert: A zero or negative upper bound is rejected naming the parameter.
      Assert.Throws<ArgumentOutOfRangeException>("maxExclusive", () => random.NextFloat(maxExclusive));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void NextFloat_WithNonFiniteBound_ThrowsArgumentOutOfRangeException(float maxExclusive)
    {
      // Arrange: Generator with a valid seed.
      var random = new SeededRandom(1);

      // Act/Assert: A NaN or infinite upper bound is rejected naming the parameter.
      Assert.Throws<ArgumentOutOfRangeException>("maxExclusive", () => random.NextFloat(maxExclusive));
    }

    [Theory]
    [InlineData(float.NaN, 1f)]
    [InlineData(float.NegativeInfinity, 1f)]
    public void NextFloat_WithNonFiniteLowerBound_ThrowsArgumentOutOfRangeException(float minInclusive, float maxExclusive)
    {
      // Arrange: Generator with a valid seed.
      var random = new SeededRandom(1);

      // Act/Assert: A NaN or infinite lower bound is rejected naming the parameter.
      Assert.Throws<ArgumentOutOfRangeException>("minInclusive", () => random.NextFloat(minInclusive, maxExclusive));
    }

    [Theory]
    [InlineData(0f, float.NaN)]
    [InlineData(0f, float.PositiveInfinity)]
    public void NextFloat_WithNonFiniteUpperBound_ThrowsArgumentOutOfRangeException(float minInclusive, float maxExclusive)
    {
      // Arrange: Generator with a valid seed.
      var random = new SeededRandom(1);

      // Act/Assert: A NaN or infinite upper bound is rejected naming the parameter.
      Assert.Throws<ArgumentOutOfRangeException>("maxExclusive", () => random.NextFloat(minInclusive, maxExclusive));
    }

    [Fact]
    public void NextFloat_WithUnitBound_StaysWithinRange()
    {
      // Arrange: Generator with a valid seed.
      var random = new SeededRandom(1234);

      // Act: Draw many values over [0, 1).
      var draws = Enumerable.Range(0, 500).Select(_ => random.NextFloat(1f)).ToArray();

      // Assert: Every value is inside the half-open range and the draws are not constant.
      Assert.All(draws, value => Assert.True(value >= 0f && value < 1f, $"Value {value} is outside [0, 1)."));
      Assert.True(draws.Distinct().Count() > 1, "Expected more than one distinct value.");
    }

    [Fact]
    public void NextFloat_WithRange_ReturnsValuesInsideRange()
    {
      // Arrange: Generator with a valid seed.
      var random = new SeededRandom(99);

      // Act: Draw many values over [10, 20).
      var draws = Enumerable.Range(0, 500).Select(_ => random.NextFloat(10f, 20f)).ToArray();

      // Assert: Every value is inside the inclusive-exclusive range.
      Assert.All(draws, value => Assert.True(value >= 10f && value < 20f, $"Value {value} is outside [10, 20)."));
    }

    [Fact]
    public void NextFloat_WithNegativeRange_ReturnsValuesInsideRange()
    {
      // Arrange: Generator with a fully negative range.
      var random = new SeededRandom(42);

      // Act: Draw many values over [-5, -1).
      var draws = Enumerable.Range(0, 500).Select(_ => random.NextFloat(-5f, -1f)).ToArray();

      // Assert: Every value is inside the inclusive-exclusive range.
      Assert.All(draws, value => Assert.True(value >= -5f && value < -1f, $"Value {value} is outside [-5, -1)."));
    }

    [Fact]
    public void NextFloat_WithEqualBounds_ReturnsThatBoundWithoutDrawing()
    {
      // Arrange: A generator and a fresh twin on the same seed.
      var random = new SeededRandom(5);
      var twin = new SeededRandom(5);

      // Act: Ask for a value of an empty range, then draw.
      var value = random.NextFloat(7.5f, 7.5f);
      var next = random.NextULong();

      // Assert: The bound, and the stream did not move.
      Assert.Equal(7.5f, value);
      Assert.Equal(twin.NextULong(), next);
    }

    [Fact]
    public void NextFloat_WithInvertedBounds_ThrowsArgumentOutOfRangeException()
    {
      // Arrange: Generator with an upper bound below the lower bound.
      var random = new SeededRandom(5);

      // Act/Assert: The inverted range is rejected naming the parameter.
      Assert.Throws<ArgumentOutOfRangeException>("maxExclusive", () => random.NextFloat(10f, 5f));
    }

    [Fact]
    public void NextFloat_WithTinyRange_NeverReachesUpperBound()
    {
      // Arrange: A range one float step wide, where naive mapping rounds up to the bound.
      var random = new SeededRandom(3);
      const float minInclusive = 1.0f;
      const float maxExclusive = 1.0000001f;
      Assert.True(minInclusive < maxExclusive, "Range must span at least one float step.");

      // Act: Draw many values over the tiny range.
      var draws = Enumerable.Range(0, 1000).Select(_ => random.NextFloat(minInclusive, maxExclusive)).ToArray();

      // Assert: Rounding never lets a draw reach the exclusive upper bound.
      Assert.All(draws, value => Assert.True(value >= minInclusive && value < maxExclusive, $"Value {value} reached the upper bound."));
    }

    [Fact]
    public void NextFloat_WithSeed42_MatchesPinnedSequence()
    {
      // Arrange: Generator with a known seed.
      var random = new SeededRandom(42);

      // Act: Draw ten bounded values.
      var draws = Enumerable.Range(0, 10).Select(_ => random.NextFloat(10f)).ToArray();

      // Assert: The sequence matches the pinned reference (reproducibility guard).
      float[] expected = [7.4156485f, 1.5991038f, 2.7860112f, 3.4419065f, 0.38030148f, 8.682281f, 2.184052f, 8.006318f, 3.39931f, 6.1848207f];
      Assert.Equal(expected, draws);
    }

    [Fact]
    public void NextFloat_OverUnitRange_HasRoughlyHalfMean()
    {
      // Arrange: Generator with a valid seed.
      var random = new SeededRandom(1234);

      // Act: Draw ten thousand values over [0, 1).
      var draws = Enumerable.Range(0, 10_000).Select(_ => random.NextFloat(1f)).ToArray();

      // Assert: The mean stays near 0.5, so the distribution is not skewed to an edge.
      var mean = draws.Average();
      Assert.InRange(mean, 0.45, 0.55);
    }
  }

  /// <summary>Sub-suite covering probabilistic boolean draws.</summary>
  public sealed class NextBoolTests
  {
    [Fact]
    public void NextBool_WithSeed_AlwaysTrue()
    {
      // Arrange: Generator with a known seed.
      var random = new SeededRandom(42);

      // Act: Draw ten boolean values. True has a 100% chance.
      var draws = Enumerable.Range(0, 10).Select(_ => random.NextBool(1.0f)).ToArray();

      // Assert: All draws are true.
      CountBools(draws, 10);
    }

    [Fact]
    public void NextBool_WithSeed_AlwaysFalse()
    {
      // Arrange: Generator with a known seed.
      var random = new SeededRandom(42);

      // Act: Draw ten boolean values. True has a 0% chance.
      var draws = Enumerable.Range(0, 10).Select(_ => random.NextBool(0.0f)).ToArray();

      // Assert: All draws are false.
      CountBools(draws, 0);
    }

    [Fact]
    public void NextBool_WithEvenChance_RoughlyHalfTrue()
    {
      // Arrange: Generator with a valid seed.
      var random = new SeededRandom(2);

      // Act: Draw ten thousand boolean values. True has a 50% chance.
      var trueCount = Enumerable.Range(0, 10_000).Count(_ => random.NextBool(0.5f));

      // Assert: About half of the results are true; the band is ten standard deviations wide on each side.
      Assert.InRange(trueCount, 4_500, 5_500);
    }

    [Fact]
    public void NextBool_WithSameSeed_ProducesIdenticalSequence()
    {
      // Arrange: Two generators seeded identically.
      var first = new SeededRandom(42);
      var second = new SeededRandom(42);

      // Act: Draw a short sequence from both.
      var firstSequence = Enumerable.Range(0, 50).Select(_ => first.NextBool(0.3f)).ToArray();
      var secondSequence = Enumerable.Range(0, 50).Select(_ => second.NextBool(0.3f)).ToArray();

      // Assert: The sequences match draw for draw.
      Assert.Equal(firstSequence, secondSequence);
    }

    [Theory]
    [InlineData(-1.0f)]
    [InlineData(-5.0f)]
    public void NextBool_WithChanceBelowZero_AlwaysFalse(float chance)
    {
      // Arrange: Generator with a valid seed.
      var random = new SeededRandom(42);

      // Act: Draw ten values with a chance below the valid range.
      var draws = Enumerable.Range(0, 10).Select(_ => random.NextBool(chance)).ToArray();

      // Assert: Out-of-range chance is clamped to zero, so every draw is false.
      CountBools(draws, 0);
    }

    [Theory]
    [InlineData(1.5f)]
    [InlineData(5.0f)]
    public void NextBool_WithChanceAboveOne_AlwaysTrue(float chance)
    {
      // Arrange: Generator with a valid seed.
      var random = new SeededRandom(42);

      // Act: Draw ten values with a chance above the valid range.
      var draws = Enumerable.Range(0, 10).Select(_ => random.NextBool(chance)).ToArray();

      // Assert: Out-of-range chance is clamped to one, so every draw is true.
      CountBools(draws, 10);
    }

    [Fact]
    public void NextBool_WithNaNChance_ThrowsArgumentOutOfRangeException()
    {
      // Arrange: Generator with a valid seed.
      var random = new SeededRandom(1);

      // Act/Assert: A NaN chance is rejected naming the parameter.
      Assert.Throws<ArgumentOutOfRangeException>("chance", () => random.NextBool(float.NaN));
    }

    [Fact]
    public void NextBool_WithLowChance_ObservesExpectedRate()
    {
      // Arrange: Generator with a valid seed.
      var random = new SeededRandom(1234);

      // Act: Draw ten thousand values with a 25% chance of true.
      var draws = Enumerable.Range(0, 10_000).Select(_ => random.NextBool(0.25f)).ToArray();

      // Assert: The true count stays within a broad band around 2 500, so neither
      // outcome can dominate.
      var trueCount = draws.Count(value => value);
      Assert.InRange(trueCount, 2_000, 3_000);
    }

    [Fact]
    public void NextBool_WithSeed42_MatchesPinnedSequence()
    {
      // Arrange: Generator with a known seed.
      var random = new SeededRandom(42);

      // Act: Draw ten boolean values at even odds.
      var draws = Enumerable.Range(0, 10).Select(_ => random.NextBool(0.5f)).ToArray();

      // Assert: The sequence matches the pinned reference (reproducibility guard).
      bool[] expected = [true, false, true, true, true, true, true, false, true, true];
      Assert.Equal(expected, draws);
    }

    /// <summary>
    /// Asserts how many of the values are true.
    /// </summary>
    /// <param name="result">Array of boolean values.</param>
    /// <param name="expectedTrueCount">How many true values are expected.</param>
    private void CountBools(bool[] result, int expectedTrueCount)
    {
      int actualTrueCount = 0;
      for (int i=0; i<result.Length; i++)
      {
        if (result[i] == true) actualTrueCount++;
      }
      Assert.Equal(expectedTrueCount, actualTrueCount);
    }
  }

  /// <summary>Sub-suite covering uniform element picks.</summary>
  public sealed class PickTests
  {
    [Fact]
    public void Pick_WithSingleElement_ReturnsItWithoutDrawing()
    {
      // Arrange: A generator and a fresh twin on the same seed.
      var random = new SeededRandom(42);
      var twin = new SeededRandom(42);

      // Act: Pick from a one-element list, then draw.
      var picked = random.Pick(new List<string> { "only" });
      var next = random.NextULong();

      // Assert: The element, and the stream did not move.
      Assert.Equal("only", picked);
      Assert.Equal(twin.NextULong(), next);
    }

    [Fact]
    public void Pick_WithSeveralElements_MatchesIndexDraw()
    {
      // Arrange: Two generators on the same seed and a five-element list.
      var random = new SeededRandom(7);
      var twin = new SeededRandom(7);
      List<int> items = [10, 20, 30, 40, 50];

      // Act: Pick, and index by NextInt on the twin.
      var picks = Enumerable.Range(0, 50).Select(_ => random.Pick(items)).ToList();
      var indexed = Enumerable.Range(0, 50).Select(_ => items[twin.NextInt(items.Count)]).ToList();

      // Assert: Same elements.
      Assert.Equal(indexed, picks);
    }

    [Fact]
    public void Pick_OverManyDraws_HitsEveryElementOfArray()
    {
      // Arrange: A small array.
      var random = new SeededRandom(3);
      char[] items = ['a', 'b', 'c'];

      // Act: Pick often.
      var seen = Enumerable.Range(0, 300).Select(_ => random.Pick(items)).ToHashSet();

      // Assert: Every element was picked.
      Assert.Equal(items, seen.Order());
    }

    [Fact]
    public void Pick_WithEmptyOrNullList_Throws()
    {
      // Arrange: A generator.
      var random = new SeededRandom(1);

      // Act/Assert: Nothing to pick from.
      Assert.Throws<ArgumentException>("items", () => random.Pick(new List<int>()));
      Assert.Throws<ArgumentNullException>("items", () => random.Pick<int>(null!));
    }
  }

  /// <summary>Sub-suite covering in-place shuffling.</summary>
  public sealed class ShuffleTests
  {
    [Fact]
    public void Shuffle_WithSameSeed_ProducesIdenticalOrder()
    {
      // Arrange: Two identical lists and two identically seeded generators.
      var first = Enumerable.Range(0, 50).ToList();
      var second = Enumerable.Range(0, 50).ToList();
      var firstRandom = new SeededRandom(3);
      var secondRandom = new SeededRandom(3);

      // Act: Shuffle both lists.
      firstRandom.Shuffle(first);
      secondRandom.Shuffle(second);

      // Assert: Both lists end up in the same order.
      Assert.Equal(first, second);
    }

    [Fact]
    public void Shuffle_WithValidSeed_PreservesElements()
    {
      // Arrange: List and generator.
      var list = Enumerable.Range(0, 40).ToList();
      var random = new SeededRandom(11);

      // Act: Shuffle the list.
      random.Shuffle(list);

      // Assert: The list still contains exactly the original elements.
      Assert.Equal(Enumerable.Range(0, 40), list.OrderBy(value => value));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Shuffle_WithTinyList_DoesNotThrow(int count)
    {
      // Arrange: List too short to contain a swap.
      var list = Enumerable.Range(0, count).ToList();
      var random = new SeededRandom(2);

      // Act/Assert: Shuffling zero or one element is a no-op.
      random.Shuffle(list);
      Assert.Equal(count, list.Count);
    }

    [Fact]
    public void Shuffle_WithNullList_ThrowsArgumentNullException()
    {
      // Arrange: Generator without a list.
      var random = new SeededRandom(1);

      // Act/Assert: A null list is rejected naming the parameter.
      Assert.Throws<ArgumentNullException>("list", () => random.Shuffle<int>(null!));
    }
  }
}
