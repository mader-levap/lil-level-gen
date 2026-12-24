using LostInLimbo.LevelGen.SeedSweep.Runner;

namespace LostInLimbo.LevelGen.Tests.SeedSweep.Runner;

/// <summary>
/// Tests that <see cref="TimerResolution"/> can be used safely. Its effect on sleeps depends on the computer and its load,
/// so it is not tested.
/// </summary>
public sealed class TimerResolutionTests
{
  [Fact]
  public void Dispose_CalledTwice_DoesNotThrow()
  {
    // Arrange: A raised resolution.
    var timer = TimerResolution.Raise();

    // Act: Give it back twice.
    var exception = Record.Exception(() =>
    {
      timer.Dispose();
      timer.Dispose();
    });

    // Assert: Nothing was thrown.
    Assert.True(exception is null, $"Threw: {exception}");
  }

  [Fact]
  public void Raise_Nested_DoesNotThrow()
  {
    // Act: Two requests at once, given back in the order they were made.
    var exception = Record.Exception(() =>
    {
      var first = TimerResolution.Raise();
      using var second = TimerResolution.Raise();
      first.Dispose();
    });

    // Assert: Nothing was thrown.
    Assert.True(exception is null, $"Threw: {exception}");
  }
}
