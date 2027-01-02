using System;
using System.Text.Json;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>Reads and writes a few whole numbers as a JSON array, shared by the converters of sizes and places in images.</summary>
internal static class IntArrayJson
{
  /// <summary>Read an array of exactly as many whole numbers as <paramref name="values"/> holds.</summary>
  /// <param name="reader">Reader, at the start of the value; afterwards at the array's end.</param>
  /// <param name="values">Receives the numbers.</param>
  /// <exception cref="JsonException">The value is no array, has another length, or holds something else.</exception>
  public static void Read(ref Utf8JsonReader reader, scoped Span<int> values)
  {
    if (reader.TokenType != JsonTokenType.StartArray) throw Bad(values.Length);
    for (var index = 0; index < values.Length; index++)
      if (!reader.Read() || reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out values[index])) throw Bad(values.Length);
    if (!reader.Read() || reader.TokenType != JsonTokenType.EndArray) throw Bad(values.Length);
  }

  /// <summary>Write numbers as an array.</summary>
  /// <param name="writer">Writer.</param>
  /// <param name="values">The numbers.</param>
  public static void Write(Utf8JsonWriter writer, ReadOnlySpan<int> values)
  {
    writer.WriteStartArray();
    foreach (var value in values) writer.WriteNumberValue(value);
    writer.WriteEndArray();
  }

  /// <summary>The error for a value that isn't such an array.</summary>
  private static JsonException Bad(int count) => new(Invariant($"Pixels must be an array of {count} whole numbers."));
}
