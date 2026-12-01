using System;
using System.Collections.Generic;
using System.IO;
using static LostInLimbo.LevelGen.Internal.Serialization.WorldBinaryFormat;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>
/// Writing helpers shared by the world and map writers. Invalid world content (nulls, undefined
/// enum values) is reported as <see cref="ArgumentException"/> naming the <c>world</c> parameter.
/// </summary>
internal static class BinaryWritePrimitives
{
  /// <summary>Parameter name reported for invalid world content.</summary>
  internal const string WorldParam = "world";


  /// <summary>Writes a list of identifiers: count, then each identifier.</summary>
  /// <param name="writer">Payload writer.</param>
  /// <param name="ids">Identifiers to write.</param>
  internal static void WriteGuidList(BinaryWriter writer, List<Guid> ids)
  {
    writer.Write(ids.Count);
    foreach (var id in ids) WriteGuid(writer, id);
  }

  /// <summary>Writes an identifier as its 16-byte representation.</summary>
  /// <param name="writer">Payload writer.</param>
  /// <param name="id">Identifier to write.</param>
  internal static void WriteGuid(BinaryWriter writer, Guid id)
  {
    Span<byte> bytes = stackalloc byte[GuidSize];
    id.TryWriteBytes(bytes);
    writer.Write(bytes);
  }

  /// <summary>Writes a flag as one byte, <see cref="FlagFalse"/> or <see cref="FlagTrue"/>.</summary>
  /// <param name="writer">Payload writer.</param>
  /// <param name="value">Flag to write.</param>
  internal static void WriteFlag(BinaryWriter writer, bool value)
  {
    writer.Write(value ? FlagTrue : FlagFalse);
  }

  /// <summary>Writes a presence flag, then the string when present.</summary>
  /// <param name="writer">Payload writer.</param>
  /// <param name="value">String to write, or <see langword="null"/>.</param>
  internal static void WriteNullableString(BinaryWriter writer, string? value)
  {
    WriteFlag(writer, value is not null);
    if (value is not null) writer.Write(value);
  }

  /// <summary>Writes a defined enum value as one byte.</summary>
  /// <typeparam name="T">Enum type; its values fit into a byte.</typeparam>
  /// <param name="writer">Payload writer.</param>
  /// <param name="value">Value to write.</param>
  /// <param name="path">Location of the value, for the error message.</param>
  /// <exception cref="ArgumentException">The value is not a defined member.</exception>
  internal static void WriteEnum<T>(BinaryWriter writer, T value, string path) where T : struct, Enum
  {
    if (!Enum.IsDefined(typeof(T), value))
      throw new ArgumentException($"World holds an undefined {typeof(T).Name} value {value} at {path}.", WorldParam);
    writer.Write(Convert.ToByte(value, System.Globalization.CultureInfo.InvariantCulture));
  }

  /// <summary>Returns the value or reports a null container in the world.</summary>
  /// <typeparam name="T">Reference type of the value.</typeparam>
  /// <param name="value">Value to check.</param>
  /// <param name="path">Location of the value, for the error message.</param>
  /// <returns>The non-null value.</returns>
  /// <exception cref="ArgumentException">The value is <see langword="null"/>.</exception>
  internal static T Require<T>(T? value, string path) where T : class
  {
    return value ?? throw new ArgumentException($"World holds a null {path}.", WorldParam);
  }
}
