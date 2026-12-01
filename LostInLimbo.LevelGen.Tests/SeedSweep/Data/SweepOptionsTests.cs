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
}
