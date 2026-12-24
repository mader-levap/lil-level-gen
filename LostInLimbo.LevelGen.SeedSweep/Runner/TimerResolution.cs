using System.Runtime.InteropServices;

namespace LostInLimbo.LevelGen.SeedSweep.Runner;

/// <summary>
/// Keeps the Windows timer at 1 ms while it exists, so that a short <see cref="Thread.Sleep(int)"/> really is short: by
/// default it lasts until the next timer tick, up to about 15 ms. Does nothing on other systems, which don't need it.
/// </summary>
/// <remarks>
/// Windows counts the requests, so several may exist at once; the last one disposed restores the default. Since Windows 10
/// version 2004 a request affects only the process that makes it. A refused request is ignored: sleeps just stay longer.
/// </remarks>
internal sealed class TimerResolution : IDisposable
{
  /// <summary>Requested time between two timer ticks, in milliseconds; the finest this Windows function offers.</summary>
  private const uint PeriodMs = 1;

  /// <summary>Result of the Windows functions on success (<c>TIMERR_NOERROR</c>).</summary>
  private const uint NoError = 0;

  /// <summary>Whether a granted request has to be given back.</summary>
  private bool _raised;

  /// <summary>Remembers whether the request was granted.</summary>
  private TimerResolution(bool raised) => _raised = raised;

  /// <summary>Requests the fine timer.</summary>
  /// <returns>The request; dispose it to give it back.</returns>
  public static TimerResolution Raise() => new(OperatingSystem.IsWindows() && BeginPeriod(PeriodMs) == NoError);

  /// <summary>Gives the request back; further calls do nothing.</summary>
  public void Dispose()
  {
    if (!_raised) return;

    _raised = false;
    EndPeriod(PeriodMs);
  }

  /// <summary>Requests a timer period (<c>timeBeginPeriod</c>).</summary>
  /// <param name="milliseconds">Longest wanted time between two ticks.</param>
  /// <returns><see cref="NoError"/>, or an error code when the period is not supported.</returns>
  [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod", ExactSpelling = true)]
  private static extern uint BeginPeriod(uint milliseconds);

  /// <summary>Gives a request back (<c>timeEndPeriod</c>).</summary>
  /// <param name="milliseconds">The same value as in the request.</param>
  /// <returns><see cref="NoError"/>, or an error code.</returns>
  [DllImport("winmm.dll", EntryPoint = "timeEndPeriod", ExactSpelling = true)]
  private static extern uint EndPeriod(uint milliseconds);
}
