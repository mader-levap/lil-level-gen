using System.Diagnostics;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Outcome of a <see cref="TimedRun"/>.</summary>
/// <typeparam name="T">Result type of the work.</typeparam>
/// <param name="Finished">Whether the work ended (returned or threw) within the hang guard.</param>
/// <param name="Elapsed">Time the work itself ran, from its first to its last instruction; zero when not finished.</param>
/// <param name="Value">The work's result; default when it threw or did not finish.</param>
/// <param name="Error">The exception the work threw, or <see langword="null"/>.</param>
internal sealed record TimedResult<T>(bool Finished, TimeSpan Elapsed, T? Value, Exception? Error);

/// <summary>
/// Times a piece of work for budget tests (an algorithm must not blow up), robust against a busy test run.
/// </summary>
/// <remarks>
/// The work runs on its own dedicated thread, which starts at once, and is timed from inside that thread. The
/// <c>Task.Run(work).Wait(budget)</c> pattern is not used on purpose: xUnit runs suites in parallel and some of them
/// block thread-pool threads, so a queued work item may wait seconds for a pool thread, and that wait would count as
/// work time. The join with a hang guard only keeps a real hang from blocking the test run; compare
/// <see cref="TimedResult{T}.Elapsed"/> with the budget separately.
/// </remarks>
internal static class TimedRun
{
  /// <summary>Default hang guard: far above any budget, only stops a hung run from blocking the test run forever.</summary>
  public static readonly TimeSpan DefaultHangGuard = TimeSpan.FromSeconds(60);

  /// <summary>Run work on a dedicated thread and time it.</summary>
  /// <typeparam name="T">Result type of the work.</typeparam>
  /// <param name="work">The work.</param>
  /// <param name="hangGuard">Longest wait for the work to end; <see cref="DefaultHangGuard"/> when <see langword="null"/>.</param>
  /// <returns>Whether it ended, its own run time, its result or exception.</returns>
  public static TimedResult<T> Run<T>(Func<T> work, TimeSpan? hangGuard = null)
  {
    TimedResult<T>? outcome = null;
    var thread = new Thread(() =>
    {
      var stopwatch = Stopwatch.StartNew();
      try
      {
        var value = work();
        outcome = new TimedResult<T>(true, stopwatch.Elapsed, value, null);
      }
      catch (Exception exception)
      {
        // Captured for the caller: an exception escaping a dedicated thread would crash the test host.
        outcome = new TimedResult<T>(true, stopwatch.Elapsed, default, exception);
      }
    })
    { IsBackground = true, Name = "TimedRun" };
    thread.Start();
    return thread.Join(hangGuard ?? DefaultHangGuard) && outcome is not null
      ? outcome
      : new TimedResult<T>(false, TimeSpan.Zero, default, null);
  }

  /// <summary>Run work without a result on a dedicated thread and time it.</summary>
  /// <param name="work">The work.</param>
  /// <param name="hangGuard">Longest wait for the work to end; <see cref="DefaultHangGuard"/> when <see langword="null"/>.</param>
  /// <returns>Whether it ended, its own run time and its exception; the value is always <see langword="true"/> when it returned.</returns>
  public static TimedResult<bool> Run(Action work, TimeSpan? hangGuard = null) => Run(() =>
  {
    work();
    return true;
  }, hangGuard);
}
