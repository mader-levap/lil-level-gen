using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Utils;

/// <summary>
/// Shared checks for the <c>Validate()</c> methods of configuration and property data, so every
/// section reports the same kind of problem with the same wording. Pure; each check throws with
/// the property name as the parameter name and, for range checks, the offending value.
/// </summary>
internal static class ConfigChecks
{
  /// <summary>Requires an integer to be at least a minimum.</summary>
  /// <param name="value">Value to check.</param>
  /// <param name="min">Smallest allowed value (inclusive).</param>
  /// <param name="name">Property name reported on failure.</param>
  /// <exception cref="ArgumentOutOfRangeException">The value is below <paramref name="min"/>.</exception>
  public static void AtLeast(int value, int min, string name)
  {
    if (value < min) throw new ArgumentOutOfRangeException(name, value, Invariant($"{name} must be at least {min}."));
  }

  /// <summary>Requires an integer to be at most a maximum.</summary>
  /// <param name="value">Value to check.</param>
  /// <param name="max">Largest allowed value (inclusive).</param>
  /// <param name="name">Property name reported on failure.</param>
  /// <exception cref="ArgumentOutOfRangeException">The value is above <paramref name="max"/>.</exception>
  public static void AtMost(int value, int max, string name)
  {
    if (value > max) throw new ArgumentOutOfRangeException(name, value, Invariant($"{name} must not exceed {max}."));
  }

  /// <summary>Requires a float to be finite and at least a minimum.</summary>
  /// <param name="value">Value to check.</param>
  /// <param name="min">Smallest allowed value (inclusive).</param>
  /// <param name="name">Property name reported on failure.</param>
  /// <exception cref="ArgumentOutOfRangeException">The value is NaN, infinite or below <paramref name="min"/>.</exception>
  public static void FiniteAtLeast(float value, float min, string name)
  {
    if (!float.IsFinite(value) || value < min)
      throw new ArgumentOutOfRangeException(name, value, $"{name} must be a finite value of at least {Format(min)}.");
  }

  /// <summary>Requires a float to be finite and above 0.</summary>
  /// <param name="value">Value to check.</param>
  /// <param name="name">Property name reported on failure.</param>
  /// <param name="place">What the value is, for the message.</param>
  /// <exception cref="ArgumentOutOfRangeException">The value is NaN, infinite, 0 or negative.</exception>
  public static void FinitePositive(float value, string name, string place)
  {
    if (!float.IsFinite(value) || value <= 0)
      throw new ArgumentOutOfRangeException(name, value, $"{place} must be a finite value above 0.");
  }

  /// <summary>Requires a float to be finite and within a closed range.</summary>
  /// <param name="value">Value to check.</param>
  /// <param name="min">Smallest allowed value (inclusive).</param>
  /// <param name="max">Largest allowed value (inclusive).</param>
  /// <param name="name">Property name reported on failure.</param>
  /// <exception cref="ArgumentOutOfRangeException">The value is NaN, infinite or outside [<paramref name="min"/>, <paramref name="max"/>].</exception>
  public static void FiniteWithin(float value, float min, float max, string name)
  {
    if (!float.IsFinite(value) || value < min || value > max)
      throw new ArgumentOutOfRangeException(name, value, $"{name} must be a finite value within [{Format(min)}, {Format(max)}].");
  }

  /// <summary>Requires a chance or share: a finite value within [0, 1].</summary>
  /// <param name="value">Value to check.</param>
  /// <param name="name">Property name reported on failure.</param>
  /// <exception cref="ArgumentOutOfRangeException">The value is NaN, infinite or outside [0, 1].</exception>
  public static void Chance(float value, string name) => FiniteWithin(value, 0f, 1f, name);

  /// <summary>Requires a configuration section to be present.</summary>
  /// <typeparam name="T">Section type.</typeparam>
  /// <param name="section">Section to check.</param>
  /// <param name="name">Property name reported on failure.</param>
  /// <returns>The section.</returns>
  /// <exception cref="ArgumentException">The section is <see langword="null"/>.</exception>
  public static T NotNull<T>([NotNull] T? section, string name) where T : class
  {
    return section ?? throw new ArgumentException($"{name} config must not be null.", name);
  }

  /// <summary>Requires text that can be normalized (see <see cref="TextChecks.CanNormalize"/>).</summary>
  /// <param name="value">Text to check.</param>
  /// <param name="name">Property name reported on failure.</param>
  /// <exception cref="ArgumentException">The text holds an unpaired surrogate or U+FFFE.</exception>
  public static void NormalizableText(string value, string name)
  {
    if (!TextChecks.CanNormalize(value))
      throw new ArgumentException($"{name} contains a broken Unicode character (an unpaired surrogate or U+FFFE).", name);
  }

  /// <summary>Formats a bound for messages, independent of the current culture.</summary>
  private static string Format(float value) => value.ToString(CultureInfo.InvariantCulture);
}
