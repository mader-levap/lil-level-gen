using System;
using System.Globalization;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>
/// Typed entry points to <see cref="EnumBytes{T}"/>: the enum type is inferred from the value, so a check
/// can't name one enum and pass another. Converts with <see cref="Convert.ToByte(object, IFormatProvider)"/>,
/// which boxes; per-cell hot paths call <see cref="EnumBytes{T}"/> with raw bytes instead.
/// </summary>
internal static class EnumBytes
{
  /// <summary>Whether a value is a defined member of its enum.</summary>
  /// <typeparam name="T">Byte-sized enum.</typeparam>
  /// <param name="value">The value.</param>
  /// <returns><see langword="true"/> when defined.</returns>
  public static bool IsDefined<T>(T value) where T : struct, Enum => EnumBytes<T>.IsDefined(ToByte(value));

  /// <summary>Whether a <c>[Flags]</c> value uses only bits of defined flags (any combination, including 0).</summary>
  /// <typeparam name="T">Byte-sized flags enum.</typeparam>
  /// <param name="value">The value.</param>
  /// <returns><see langword="true"/> when no undefined bit is set.</returns>
  public static bool HasOnlyDefinedBits<T>(T value) where T : struct, Enum => EnumBytes<T>.HasOnlyDefinedBits(ToByte(value));

  /// <summary>The raw byte of a byte-sized enum value.</summary>
  private static byte ToByte<T>(T value) where T : struct, Enum => Convert.ToByte(value, CultureInfo.InvariantCulture);
}

/// <summary>
/// Defined values of a byte-sized enum as a lookup table, so per-cell checks of grid bytes avoid
/// <see cref="Enum.IsDefined(Type, object)"/> and its boxing.
/// </summary>
/// <typeparam name="T">Enum whose values fit into a byte.</typeparam>
internal static class EnumBytes<T> where T : struct, Enum
{
  /// <summary>Entry <c>b</c> is <see langword="true"/> when byte <c>b</c> is a defined member.</summary>
  private static readonly bool[] Defined = CreateTable();

  /// <summary>Union of the bits of all members, for <c>[Flags]</c> enums.</summary>
  public static readonly byte AllBits = CreateAllBits();

  /// <summary>Whether a byte is a defined member of <typeparamref name="T"/>.</summary>
  /// <param name="value">Raw byte.</param>
  /// <returns><see langword="true"/> when defined.</returns>
  public static bool IsDefined(byte value) => Defined[value];

  /// <summary>Whether a byte uses only bits of defined flags (any combination, including 0).</summary>
  /// <param name="value">Raw byte.</param>
  /// <returns><see langword="true"/> when no undefined bit is set.</returns>
  public static bool HasOnlyDefinedBits(byte value) => (value & ~AllBits) == 0;

  /// <summary>Builds the lookup table from the enum's members.</summary>
  private static bool[] CreateTable()
  {
    var table = new bool[byte.MaxValue + 1];
    foreach (var value in Enum.GetValues(typeof(T))) table[Convert.ToByte(value, System.Globalization.CultureInfo.InvariantCulture)] = true;
    return table;
  }

  /// <summary>Builds the union of all member bits.</summary>
  private static byte CreateAllBits()
  {
    var bits = 0;
    foreach (var value in Enum.GetValues(typeof(T))) bits |= Convert.ToByte(value, System.Globalization.CultureInfo.InvariantCulture);
    return (byte)bits;
  }
}
