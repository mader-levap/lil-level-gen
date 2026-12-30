namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Seeds for tests that check a rule on many generated results, and must have met some situation among them. Which seeds bring that situation
/// changes with every change of the generator, so a fixed number of seeds would make such a test fail by chance.
/// </summary>
internal static class SweepSeeds
{
  /// <summary>Seeds from 0 on: at least some, then further ones until the test has met all it needs.</summary>
  /// <param name="least">Seeds that are always tried.</param>
  /// <param name="most">Seeds after which it gives up; so many that this doesn't happen by chance.</param>
  /// <param name="isDone">Whether the test has met all it needs; asked before each further seed.</param>
  /// <returns>The seeds, one by one. The test still has to assert that it has met all.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="least"/> is negative or above <paramref name="most"/>.</exception>
  public static IEnumerable<int> Until(int least, int most, Func<bool> isDone)
  {
    ArgumentOutOfRangeException.ThrowIfNegative(least);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(least, most);
    ArgumentNullException.ThrowIfNull(isDone);
    return Seeds();

    IEnumerable<int> Seeds()
    {
      for (var seed = 0; seed < least || (seed < most && !isDone()); seed++) yield return seed;
    }
  }
}
