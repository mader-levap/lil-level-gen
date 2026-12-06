using System.Diagnostics;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Tests of <see cref="TimedRun"/>: result, timing, captured exceptions, hang guard, independence of the thread pool.</summary>
public sealed class TimedRunTests
{
  /// <summary>Sleep of the timed work in the timing test.</summary>
  private const int SleepMilliseconds = 50;

  [Fact]
  public void Run_ReturnsValueAndWorkTime()
  {
    // Act: Time a sleep that returns a value.
    var result = TimedRun.Run(() =>
    {
      Thread.Sleep(SleepMilliseconds);
      return 42;
    });

    // Assert: Finished with the value, no error, at least the sleep long.
    Assert.True(result is { Finished: true, Value: 42, Error: null }, $"Result: {result}.");
    Assert.True(result.Elapsed >= TimeSpan.FromMilliseconds(SleepMilliseconds - 1), $"Elapsed {result.Elapsed}, slept {SleepMilliseconds} ms.");
  }

  [Fact]
  public void Run_WorkThrows_CapturesException()
  {
    // Act: Time work that throws.
    var result = TimedRun.Run(() => throw new InvalidOperationException("boom"));

    // Assert: Finished, with the exception captured instead of crashing the worker thread.
    Assert.True(result.Finished, "Throwing work still finishes.");
    Assert.True(result.Error is InvalidOperationException { Message: "boom" }, $"Error: {result.Error}.");
  }

  [Fact]
  public void Run_WorkHangs_ReportsNotFinished()
  {
    // Arrange: Work that waits until released.
    using var release = new ManualResetEventSlim();
    try
    {
      // Act: Time it with a short hang guard.
      var result = TimedRun.Run(() => release.Wait(), TimeSpan.FromMilliseconds(100));

      // Assert: Not finished, no error.
      Assert.True(result is { Finished: false, Error: null }, $"Result: {result}.");
    }
    finally
    {
      // Let the worker thread end.
      release.Set();
    }
  }

  [Fact]
  public async Task Run_WithThreadPoolBlocked_StartsAtOnce()
  {
    // Arrange: Block more pool work items than the pool has threads at first, so a queued item would wait.
    using var release = new ManualResetEventSlim();
    var blockers = Enumerable.Range(0, Environment.ProcessorCount * 2).Select(_ => Task.Run(() => release.Wait())).ToArray();
    try
    {
      // Act: Time short work, measuring the whole call from outside too.
      var stopwatch = Stopwatch.StartNew();
      var result = TimedRun.Run(() => Thread.Sleep(10));
      var wall = stopwatch.Elapsed;

      // Assert: The dedicated thread did not wait for the pool.
      Assert.True(result.Finished, "The work did not finish.");
      Assert.True(wall < TimeSpan.FromSeconds(1), $"The call took {wall} with the pool blocked.");
    }
    finally
    {
      // Unblock the pool.
      release.Set();
      await Task.WhenAll(blockers);
    }
  }
}
