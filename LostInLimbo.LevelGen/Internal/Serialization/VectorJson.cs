using System;
using System.Text.Json;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>Reads and writes vectors as JSON arrays of numbers, shared by the vector converters.</summary>
internal static class VectorJson
{
  /// <summary>Read an array of exactly as many finite numbers as <paramref name="values"/> holds.</summary>
  /// <param name="reader">Reader, at the start of the value; afterwards at the array's end.</param>
  /// <param name="values">Receives the numbers.</param>
  /// <exception cref="JsonException">The value is no array, has another length, or holds something else.</exception>
  public static void Read(ref Utf8JsonReader reader, scoped Span<float> values)
  {
    if (reader.TokenType != JsonTokenType.StartArray) throw Bad(values.Length);
    for (var index = 0; index < values.Length; index++)
    {
      if (!reader.Read() || reader.TokenType != JsonTokenType.Number) throw Bad(values.Length);
      if (!reader.TryGetSingle(out values[index]) || !float.IsFinite(values[index])) throw Bad(values.Length);
    }
    if (!reader.Read() || reader.TokenType != JsonTokenType.EndArray) throw Bad(values.Length);
  }

  /// <summary>Write numbers as an array.</summary>
  /// <param name="writer">Writer.</param>
  /// <param name="values">The numbers.</param>
  /// <exception cref="ArgumentException">A number is not finite.</exception>
  public static void Write(Utf8JsonWriter writer, ReadOnlySpan<float> values)
  {
    writer.WriteStartArray();
    foreach (var value in values) writer.WriteNumberValue(value);
    writer.WriteEndArray();
  }

  /// <summary>The error for a value that isn't such an array.</summary>
  private static JsonException Bad(int count) => new(Invariant($"A vector must be an array of {count} finite numbers."));
}
