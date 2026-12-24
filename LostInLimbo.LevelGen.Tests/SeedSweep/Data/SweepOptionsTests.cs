using LostInLimbo.LevelGen.SeedSweep.Data;

namespace LostInLimbo.LevelGen.Tests.SeedSweep.Data;

/// <summary>Tests the derived properties of <see cref="SweepOptions"/>.</summary>
public sealed class SweepOptionsTests
{
  [Fact]
  public void Timeout_IsTimeoutSecondsAsTimeSpan()
  {
    // Arrange: Options with a five-second timeout.
    var options = new SweepOptions { TimeoutSeconds = 5 };

    // Act/Assert: The timeout is the same duration as a TimeSpan.
    Assert.Equal(TimeSpan.FromSeconds(5), options.Timeout);
  }

  [Theory]
  [InlineData(1, 1)]
  [InlineData(2, 1)]
  [InlineData(3, 1)]
  [InlineData(16, 8)]
  public void DefaultParallelism_IsHalfOfProcessorsButAtLeastOne(int processorCount, int expected)
  {
    // Act/Assert: Half, rounded down, but never 0.
    Assert.Equal(expected, SweepOptions.DefaultParallelism(processorCount));
  }

  [Fact]
  public void EffectiveParallelism_UsesDefaultOnlyForZero()
  {
    // Act/Assert: 0 stands for the default of this computer; any other value is used as it is.
    Assert.Equal(SweepOptions.DefaultParallelism(Environment.ProcessorCount), new SweepOptions().EffectiveParallelism);
    Assert.Equal(3, new SweepOptions { Parallelism = 3 }.EffectiveParallelism);
  }
}
