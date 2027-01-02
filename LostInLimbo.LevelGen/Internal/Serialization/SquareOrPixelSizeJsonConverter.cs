using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>
/// Writes a <see cref="ThmPixelSize"/> as one number when it is a square, otherwise as <c>[width, height]</c>, and reads both. Only for
/// properties that name it; all others are written by <see cref="PixelSizeJsonConverter"/>.
/// </summary>
internal sealed class SquareOrPixelSizeJsonConverter : JsonConverter<ThmPixelSize>
{
  /// <inheritdoc/>
  public override ThmPixelSize Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
  {
    if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var side)) return new ThmPixelSize(side, side);
    if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("A size in pixels must be a whole number, for a square, or an array of 2 whole numbers.");
    Span<int> values = stackalloc int[2];
    IntArrayJson.Read(ref reader, values);
    return new ThmPixelSize(values[0], values[1]);
  }

  /// <inheritdoc/>
  public override void Write(Utf8JsonWriter writer, ThmPixelSize value, JsonSerializerOptions options)
  {
    if (value.Width == value.Height) writer.WriteNumberValue(value.Width);
    else IntArrayJson.Write(writer, stackalloc int[] { value.Width, value.Height });
  }
}
