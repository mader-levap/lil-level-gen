using System.Globalization;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Runs code under a culture that writes numbers unlike English ones: decimal comma, U+2212 as the minus sign and a
/// percent sign in front. Made by hand, so it is the same on every system.
/// </summary>
internal static class ForeignCulture
{
  /// <summary>The culture.</summary>
  private static readonly CultureInfo Culture = Create();

  /// <summary>Run a function under the culture; the previous one is restored afterwards.</summary>
  /// <param name="function">The function.</param>
  /// <typeparam name="T">Type of the result.</typeparam>
  /// <returns>What it returned.</returns>
  public static T Run<T>(Func<T> function)
  {
    var previous = CultureInfo.CurrentCulture;
    CultureInfo.CurrentCulture = Culture;
    try
    {
      return function();
    }
    finally
    {
      CultureInfo.CurrentCulture = previous;
    }
  }

  /// <summary>Run a function under the invariant culture; the previous one is restored afterwards.</summary>
  /// <param name="function">The function.</param>
  /// <typeparam name="T">Type of the result.</typeparam>
  /// <returns>What it returned.</returns>
  public static T RunInvariant<T>(Func<T> function)
  {
    var previous = CultureInfo.CurrentCulture;
    CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    try
    {
      return function();
    }
    finally
    {
      CultureInfo.CurrentCulture = previous;
    }
  }

  /// <summary>Make the culture.</summary>
  private static CultureInfo Create()
  {
    var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
    culture.NumberFormat.NumberDecimalSeparator = ",";
    culture.NumberFormat.NumberGroupSeparator = ".";
    culture.NumberFormat.PercentDecimalSeparator = ",";
    culture.NumberFormat.PercentPositivePattern = 2;
    culture.NumberFormat.NegativeSign = "\u2212";
    return CultureInfo.ReadOnly(culture);
  }
}
