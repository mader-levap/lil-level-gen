using System;
using System.Collections.Generic;
using System.IO;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using static LostInLimbo.LevelGen.Internal.Serialization.WorldBinaryFormat;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>
/// Reading helpers shared by the world and map readers. They report invalid data as
/// <see cref="InvalidDataException"/> (through <see cref="Fail"/>), except data that ends too early
/// (<see cref="EndOfStreamException"/>) and invalid UTF-8 (<see cref="System.Text.DecoderFallbackException"/>), which
/// <see cref="WorldBinaryReader"/> converts. Payload readers must be bounded to their section (a
/// <see cref="BoundedReadStream"/>), so counts and string lengths can be checked against the bytes left before
/// anything is allocated.
/// </summary>
internal static class BinaryReadPrimitives
{
  /// <summary>Reads a list of identifiers: count, then each identifier.</summary>
  /// <param name="reader">Payload reader.</param>
  /// <param name="what">Name of the list, for error messages.</param>
  /// <returns>The identifiers in stored order.</returns>
  internal static List<Guid> ReadGuidList(BinaryReader reader, string what) => ReadList(reader, what, GuidSize, ReadGuid);

  /// <summary>Reads a list: a checked count (see <see cref="ReadCount"/>), then each item.</summary>
  /// <typeparam name="T">Item type.</typeparam>
  /// <param name="reader">Payload reader.</param>
  /// <param name="what">Name of the items, for error messages.</param>
  /// <param name="minElementSize">Smallest serialized size of one item in bytes; positive.</param>
  /// <param name="readItem">Reads one item.</param>
  /// <returns>The items in stored order.</returns>
  internal static List<T> ReadList<T>(BinaryReader reader, string what, int minElementSize, Func<BinaryReader, T> readItem)
  {
    var count = ReadCount(reader, what, minElementSize);
    var items = new List<T>(Capacity(count));
    for (var index = 0; index < count; index++) items.Add(readItem(reader));
    return items;
  }

  /// <summary>Reads a condition list (opening locks, edge conditions): count, then type byte and POI id per condition.</summary>
  /// <param name="reader">Payload reader.</param>
  /// <param name="what">Name of the conditions, e.g. <c>"edge condition"</c>, for error messages.</param>
  /// <returns>The conditions in stored order.</returns>
  internal static List<LilCondition> ReadConditionList(BinaryReader reader, string what) =>
    ReadList(reader, what, MinConditionSize, conditionReader =>
    {
      var type = ReadEnum<EnConditionType>(conditionReader, what + " type");
      return new LilCondition { Type = type, RequiresPoi = ReadGuid(conditionReader) };
    });

  /// <summary>
  /// Reads an element count; it must not be negative, and that many elements of at least
  /// <paramref name="minElementSize"/> bytes must fit in the bytes left in the section.
  /// </summary>
  /// <param name="reader">Payload reader over a section (see <see cref="WorldBinaryReader"/>).</param>
  /// <param name="what">Name of the counted elements, for error messages.</param>
  /// <param name="minElementSize">Smallest serialized size of one element in bytes; positive.</param>
  /// <returns>The count.</returns>
  internal static int ReadCount(BinaryReader reader, string what, int minElementSize)
  {
    var count = reader.ReadInt32();
    if (count < 0) throw Fail(Invariant($"the {what} count {count} is negative."));
    var remaining = SectionRemaining(reader);
    if (count > remaining / minElementSize)
      throw Fail(Invariant($"the {what} count {count} needs at least {(long)count * minElementSize} bytes, but the section has {remaining} left."));
    return count;
  }

  /// <summary>Bytes left in the section the payload reader is bounded to.</summary>
  /// <param name="reader">Payload reader created by <see cref="WorldBinaryReader"/>.</param>
  /// <returns>The bytes left.</returns>
  /// <exception cref="InvalidOperationException">The reader is not bounded to a section (a bug in the caller).</exception>
  internal static long SectionRemaining(BinaryReader reader)
  {
    return reader.BaseStream is BoundedReadStream bounded
      ? bounded.Remaining
      : throw new InvalidOperationException("Payload readers must be bounded to their section.");
  }

  /// <summary>Initial list capacity for a count read from data, capped at <see cref="MaxInitialCapacity"/>.</summary>
  /// <param name="count">Count read from data.</param>
  /// <returns>Capacity to reserve.</returns>
  internal static int Capacity(int count) => Math.Min(count, MaxInitialCapacity);

  /// <summary>Reads an identifier from its 16-byte representation.</summary>
  /// <param name="reader">Payload reader.</param>
  /// <returns>The identifier.</returns>
  internal static Guid ReadGuid(BinaryReader reader)
  {
    Span<byte> bytes = stackalloc byte[GuidSize];
    ReadExactly(reader, bytes);
    return new Guid(bytes);
  }

  /// <summary>Reads a flag byte; only <see cref="FlagFalse"/> and <see cref="FlagTrue"/> are valid.</summary>
  /// <param name="reader">Payload reader.</param>
  /// <param name="what">Name of the flag, for error messages.</param>
  /// <returns>The flag.</returns>
  internal static bool ReadFlag(BinaryReader reader, string what)
  {
    var value = reader.ReadByte();
    return value switch
    {
      FlagFalse => false,
      FlagTrue => true,
      _ => throw Fail($"the {what} flag byte {value} is neither {FlagFalse} nor {FlagTrue}."),
    };
  }

  /// <summary>Reads a presence flag, then the string when present.</summary>
  /// <param name="reader">Payload reader.</param>
  /// <param name="what">Name of the string, for error messages.</param>
  /// <returns>The string, or <see langword="null"/> when absent.</returns>
  internal static string? ReadNullableString(BinaryReader reader, string what)
  {
    return ReadFlag(reader, what + " presence") ? ReadBoundedString(reader, what) : null;
  }

  /// <summary>
  /// Reads a string in the <c>BinaryWriter.Write(string)</c> layout (7-bit encoded byte length,
  /// then UTF-8 bytes). Unlike <c>BinaryReader.ReadString</c>, it checks the length against the
  /// bytes left in the section before allocating, and reads long strings in chunks so memory grows
  /// only as bytes actually arrive.
  /// </summary>
  /// <param name="reader">Payload reader over a section.</param>
  /// <param name="what">Name of the string, for error messages.</param>
  /// <returns>The string.</returns>
  internal static string ReadBoundedString(BinaryReader reader, string what)
  {
    var length = Read7BitEncodedLength(reader, what);
    var remaining = SectionRemaining(reader);
    if (length > remaining)
      throw Fail(Invariant($"the {what} length {length} exceeds the {remaining} bytes left in the section."));

    if (length <= StringChunkSize)
    {
      var bytes = new byte[length];
      ReadExactly(reader, bytes);
      return Utf8.GetString(bytes);
    }

    using var buffer = new MemoryStream();
    var chunk = new byte[StringChunkSize];
    for (var left = length; left > 0;)
    {
      var part = chunk.AsSpan(0, Math.Min(left, StringChunkSize));
      ReadExactly(reader, part);
      buffer.Write(part);
      left -= part.Length;
    }

    return Utf8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
  }

  /// <summary>Reads a non-negative <c>int</c> in 7-bit encoding (at most 5 bytes, as <c>BinaryWriter</c> writes it).</summary>
  /// <param name="reader">Payload reader.</param>
  /// <param name="what">Name of the value, for error messages.</param>
  /// <returns>The value.</returns>
  internal static int Read7BitEncodedLength(BinaryReader reader, string what)
  {
    const int bitsPerByte = 7;
    const int maxBytes = 5;
    const byte valueMask = 0x7F;
    const byte continueFlag = 0x80;

    var value = 0L;
    for (var index = 0; index < maxBytes; index++)
    {
      var part = reader.ReadByte();
      value |= (long)(part & valueMask) << (bitsPerByte * index);
      if ((part & continueFlag) == 0)
      {
        if (value > int.MaxValue) throw Fail(Invariant($"the {what} length {value} is too large."));
        return (int)value;
      }
    }

    throw Fail($"the {what} length is malformed.");
  }

  /// <summary>Reads an enum byte; it must be a defined member.</summary>
  /// <typeparam name="T">Enum type.</typeparam>
  /// <param name="reader">Payload reader.</param>
  /// <param name="what">Name of the value, for error messages.</param>
  /// <returns>The enum value.</returns>
  internal static T ReadEnum<T>(BinaryReader reader, string what) where T : struct, Enum
  {
    var raw = reader.ReadByte();
    var value = (T)Enum.ToObject(typeof(T), raw);
    if (!Enum.IsDefined(typeof(T), value)) throw Fail($"the {what} value {raw} is not a defined {typeof(T).Name}.");
    return value;
  }

  /// <summary>Fills the buffer completely from the reader.</summary>
  /// <param name="reader">Reader to read from.</param>
  /// <param name="buffer">Buffer to fill.</param>
  /// <exception cref="EndOfStreamException">The data ends before the buffer is full.</exception>
  internal static void ReadExactly(BinaryReader reader, Span<byte> buffer)
  {
    var filled = 0;
    while (filled < buffer.Length)
    {
      var read = reader.Read(buffer.Slice(filled));
      if (read == 0) throw new EndOfStreamException();
      filled += read;
    }
  }

  /// <summary>Creates the exception reporting invalid data.</summary>
  /// <param name="reason">What is wrong, as a sentence fragment ending with a period.</param>
  /// <param name="inner">Underlying exception, if any.</param>
  /// <returns>The exception to throw.</returns>
  internal static InvalidDataException Fail(string reason, Exception? inner = null)
  {
    return new InvalidDataException($"Invalid saved world: {reason}", inner);
  }
}
