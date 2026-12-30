using LostInLimbo.LevelGen.Internal.Utils.Evals;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Tests.Utils.Evals;

/// <summary>
/// Tests <see cref="EvalWeights"/>: reproducibility, range compliance, and boundary behavior.
/// </summary>
public sealed class EvalWeightsTests
{
  /// <summary>Picks made where a single pair could be equal by chance.</summary>
  private const int Repeats = 50;

  /// <summary>Tests of weighted picks over int values.</summary>
  public sealed class IntTests
  {
    [Fact]
    public void Pick_Int_WithSameSeed_ReturnsSameValue()
    {
      // Act: Pick from the same table twice with identically seeded generators.
      var first = EvalWeights.Pick(new SeededRandom(42), [22, 33, 44], [1, 1, 1]);
      var second = EvalWeights.Pick(new SeededRandom(42), [22, 33, 44], [1, 1, 1]);

      // Assert: Same seed and inputs produce identical results.
      Assert.Equal(first, second);
    }

    [Fact]
    public void Pick_Int_WithDifferentSeeds_ProducesDifferentValues()
    {
      // Act: Pick from the same table once with each of many differently seeded generators.
      var picks = Enumerable.Range(0, Repeats).Select(seed => EvalWeights.Pick(new SeededRandom(seed), [22, 33, 44], [1, 1, 1])).ToArray();

      // Assert: The seed matters; two alone may pick the same value.
      Assert.True(picks.Distinct().Count() > 1, $"All {Repeats} seeds picked {picks[0]}.");
    }

    [Fact]
    public void Pick_Int_TwoCallsInRow_ProducesDifferentValues()
    {
      // Act: Pick from the same table many times with the same generator.
      var random = new SeededRandom(42);
      var picks = Enumerable.Range(0, Repeats).Select(_ => EvalWeights.Pick(random, [22, 33, 44], [1, 1, 1])).ToArray();

      // Assert: Each pick continues the stream, so not all are alike; two in a row may be.
      Assert.True(picks.Distinct().Count() > 1, $"All {Repeats} picks were {picks[0]}.");
    }

    [Fact]
    public void Pick_Int_SingleValue_ReturnsThatValue()
    {
      // Act: Pick from a one-element table.
      var value = EvalWeights.Pick(new SeededRandom(42), [7], [1]);

      // Assert: Only one value is available.
      Assert.Equal(7, value);
    }

    [Fact]
    public void Pick_Int_WithManyDraws_FollowsWeights()
    {
      // Arrange: Fixed seed keeps the test deterministic.
      var random = new SeededRandom(42);

      int[] values = [22, 33, 44];
      int[] weights = [5, 3, 2]; // in total 10

      const int SampleCount = 20_000;
      int[] counts = new int[values.Length];

      // Act: Draw samples and tally distribution statistics.
      for (int i = 0; i < SampleCount; i++)
      {
        int value = EvalWeights.Pick(random, values, weights);
        for (int j=0; j<values.Length; j++)
        {
          if (value == values[j]) {
            counts[j]++;
            break;
          }
        }
      }

      // Assert: Shares follow the weights, within more than five standard deviations.
      Assert.InRange(counts[0] / (double)SampleCount, 0.48, 0.52); // 22 has weight 5 out of 10
      Assert.InRange(counts[1] / (double)SampleCount, 0.28, 0.32); // 33 has weight 3 out of 10
      Assert.InRange(counts[2] / (double)SampleCount, 0.18, 0.22); // 44 has weight 2 out of 10
    }

    #region Exceptions

    [Fact]
    public void Pick_Int_EmptyArray_ThrowsArgumentException()
    {
      // Act/Assert: Empty array is rejected.
      Assert.Throws<ArgumentException>("values",
        () => EvalWeights.Pick(new SeededRandom(7), Array.Empty<int>(), [1, 2]));
    }

    [Fact]
    public void Pick_Int_DifferentSizeArray_ThrowsArgumentException()
    {
      // Act/Assert: Arrays with different lengths are rejected.
      Assert.Throws<ArgumentException>("weights",
        () => EvalWeights.Pick(new SeededRandom(7), [1, 2, 3], [1, 2]));
    }

    #endregion
  }

  /// <summary>Tests of weighted picks over float values.</summary>
  public sealed class FloatTests
  {
    [Fact]
    public void Pick_Float_WithSameSeed_ReturnsSameValue()
    {
      // Act: Pick from the same table twice with identically seeded generators.
      var first = EvalWeights.Pick(new SeededRandom(42), [1.0f, 1.5f, 2.0f], [1, 1, 1]);
      var second = EvalWeights.Pick(new SeededRandom(42), [1.0f, 1.5f, 2.0f], [1, 1, 1]);

      // Assert: Same seed and inputs produce identical results.
      Assert.Equal(first, second);
    }

    [Fact]
    public void Pick_Float_WithDifferentSeeds_ProducesDifferentValues()
    {
      // Act: Pick from the same table once with each of many differently seeded generators.
      var picks = Enumerable.Range(0, Repeats).Select(seed => EvalWeights.Pick(new SeededRandom(seed), [1.0f, 1.5f, 2.0f], [1, 1, 1])).ToArray();

      // Assert: The seed matters; two alone may pick the same value.
      Assert.True(picks.Distinct().Count() > 1, $"All {Repeats} seeds picked {picks[0]}.");
    }

    [Fact]
    public void Pick_Float_TwoCallsInRow_ProducesDifferentValues()
    {
      // Act: Pick from the same table many times with the same generator.
      var random = new SeededRandom(42);
      var picks = Enumerable.Range(0, Repeats).Select(_ => EvalWeights.Pick(random, [1.0f, 1.5f, 2.0f], [1, 1, 1])).ToArray();

      // Assert: Each pick continues the stream, so not all are alike; two in a row may be.
      Assert.True(picks.Distinct().Count() > 1, $"All {Repeats} picks were {picks[0]}.");
    }

    [Fact]
    public void Pick_Float_SingleValue_ReturnsThatValue()
    {
      // Act: Pick from a one-element table.
      var value = EvalWeights.Pick(new SeededRandom(42), [7.0f], [7]);

      // Assert: Only one value is available.
      Assert.Equal(7.0f, value);
    }

    [Fact]
    public void Pick_Float_WithManyDraws_FollowsWeights()
    {
      // Arrange: Fixed seed keeps the test deterministic.
      var random = new SeededRandom(42);

      float[] values = [1.0f, 1.5f, 2.0f];
      int[] weights = [5, 3, 2]; // in total 10

      const int sampleCount = 20_000;
      int[] counts = new int[values.Length];

      // Act: Draw samples and tally distribution statistics.
      for (int i = 0; i < sampleCount; i++)
      {
        float value = EvalWeights.Pick(random, values, weights);
        for (int j=0; j<values.Length; j++)
        {
          // we can get away with straight comparison of floats here
          if (value == values[j]) {
            counts[j]++;
            break;
          }
        }
      }

      // Assert: Shares follow the weights, within more than five standard deviations.
      Assert.InRange(counts[0] / (double)sampleCount, 0.48, 0.52); // 1.0 has weight 5 out of 10
      Assert.InRange(counts[1] / (double)sampleCount, 0.28, 0.32); // 1.5 has weight 3 out of 10
      Assert.InRange(counts[2] / (double)sampleCount, 0.18, 0.22); // 2.0 has weight 2 out of 10
    }

    #region Exceptions

    [Fact]
    public void Pick_Float_EmptyArray_ThrowsArgumentException()
    {
      // Act/Assert: Empty array is rejected.
      Assert.Throws<ArgumentException>("values",
        () => EvalWeights.Pick(new SeededRandom(7), Array.Empty<float>(), [1, 2]));
    }

    [Fact]
    public void Pick_Float_DifferentSizeArray_ThrowsArgumentException()
    {
      // Act/Assert: Arrays with different lengths are rejected.
      Assert.Throws<ArgumentException>("weights",
        () => EvalWeights.Pick(new SeededRandom(7), [1.0f, 1.5f, 2.0f], [1, 2]));
    }

    #endregion
  }

  /// <summary>Tests of the constant-time input checks and the documented weight contract.</summary>
  public sealed class ValidationTests
  {
    [Fact]
    public void Pick_NullRandom_ThrowsArgumentNullException()
    {
      // Act/Assert: A missing generator is rejected with its parameter name.
      Assert.Throws<ArgumentNullException>("random",
        () => EvalWeights.Pick(null!, [1, 2], [1, 1]));
    }

    [Fact]
    public void Pick_NullValues_ThrowsArgumentNullException()
    {
      // Act/Assert: Missing values are rejected with their parameter name.
      Assert.Throws<ArgumentNullException>("values",
        () => EvalWeights.Pick<int>(new SeededRandom(7), null!, [1, 1]));
    }

    [Fact]
    public void Pick_NullWeights_ThrowsArgumentNullException()
    {
      // Act/Assert: Missing weights are rejected with their parameter name.
      Assert.Throws<ArgumentNullException>("weights",
        () => EvalWeights.Pick(new SeededRandom(7), [1, 2], null!));
    }

    [Fact]
    public void Pick_WeightTotalAtIntMax_PicksValue()
    {
      // Act: Draw with weights summing exactly to the largest allowed total.
      var value = EvalWeights.Pick(new SeededRandom(7), [1, 2], [int.MaxValue - 1, 1]);

      // Assert: The draw succeeds and returns one of the values.
      Assert.Contains(value, new[] { 1, 2 });
    }

    [Theory]
    [InlineData(int.MaxValue, 1, 0)] // an int sum wraps to a negative number
    [InlineData(int.MaxValue, int.MaxValue, 5)] // an int sum wraps back to 3
    public void Pick_WeightTotalAboveIntMax_ThrowsNamingWeights(int first, int second, int third)
    {
      // Act: Draw with a total that doesn't fit.
      var exception = Assert.Throws<ArgumentOutOfRangeException>("weights",
        () => EvalWeights.Pick(new SeededRandom(7), [1, 2, 3], [first, second, third]));

      // Assert: The message gives the real total.
      Assert.Contains(((long)first + second + third).ToString(), exception.Message);
    }

    [Fact]
    public void Pick_WithZeroWeight_NeverPicksThatValue()
    {
      // Arrange: Fixed seed keeps the test deterministic.
      var random = new SeededRandom(42);

      // Act/Assert: Across many draws, the zero-weight value is never returned.
      for (int i = 0; i < 1000; i++)
        Assert.NotEqual(33, EvalWeights.Pick(random, [22, 33, 44], [1, 0, 1]));
    }

    [Fact]
    public void Pick_WithAllZeroWeights_ThrowsArgumentOutOfRangeException()
    {
      // Act/Assert: A zero total cannot be drawn from; the documented caller error surfaces
      // from the draw itself rather than from per-weight validation.
      Assert.Throws<ArgumentOutOfRangeException>(
        () => EvalWeights.Pick(new SeededRandom(7), [1, 2], [0, 0]));
    }
  }

  /// <summary>Tests that pin the pick rule shared by the generator's weighted choices.</summary>
  public sealed class RuleTests
  {
    /// <summary>Reference roll-and-subtract walk: roll below the weight total, then subtract weights until the roll drops below 0.</summary>
    private static int SubtractWalk(SeededRandom random, int[] weights)
    {
      var roll = random.NextInt(weights.Sum());
      for (var index = 0; index < weights.Length; index++)
      {
        roll -= weights[index];
        if (roll < 0) return index;
      }
      throw new InvalidOperationException("Reference walk ran past its weights.");
    }

    [Fact]
    public void Pick_MatchesSubtractWalkReference()
    {
      // Arrange: Weight arrays of 2 to 6 entries, zeros included, from a separate generator.
      var shapes = new SeededRandom(1234);
      for (var seed = 0; seed < 500; seed++)
      {
        var weights = new int[2 + shapes.NextInt(5)];
        for (var index = 0; index < weights.Length; index++) weights[index] = shapes.NextInt(4);
        if (weights.Sum() == 0) weights[0] = 1;
        var values = Enumerable.Range(0, weights.Length).ToArray();

        // Act: Pick with both rules from identically seeded generators.
        var shared = new SeededRandom(seed);
        var reference = new SeededRandom(seed);
        var picked = EvalWeights.Pick(shared, values, weights);
        var expected = SubtractWalk(reference, weights);

        // Assert: Same index, and both consumed exactly one draw.
        Assert.Equal(expected, picked);
        Assert.Equal(reference.NextInt(1000), shared.NextInt(1000));
      }
    }

    [Fact]
    public void Pick_AcceptsListInputs()
    {
      // Arrange: The same values and weights as arrays and as lists.
      int[] values = [22, 33, 44, 55];
      int[] weights = [3, 1, 0, 2];

      // Act/Assert: Same result on the same seed for every seed tried.
      for (var seed = 0; seed < 50; seed++)
      {
        var fromArrays = EvalWeights.Pick(new SeededRandom(seed), values, weights);
        var fromLists = EvalWeights.Pick(new SeededRandom(seed), values.ToList(), weights.ToList());
        Assert.Equal(fromArrays, fromLists);
      }
    }
  }
}
