using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>Writes a <see cref="ThmPixelRect"/> as <c>[left, top, width, height]</c>.</summary>
internal sealed class PixelRectJsonConverter : JsonConverter<ThmPixelRect>
{
  /// <inheritdoc/>
  public override ThmPixelRect Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
  {
    Span<int> values = stackalloc int[4];
    IntArrayJson.Read(ref reader, values);
    return new ThmPixelRect(values[0], values[1], values[2], values[3]);
  }

  /// <inheritdoc/>
  public override void Write(Utf8JsonWriter writer, ThmPixelRect value, JsonSerializerOptions options) =>
    IntArrayJson.Write(writer, stackalloc int[] { value.Left, value.Top, value.Width, value.Height });
}
