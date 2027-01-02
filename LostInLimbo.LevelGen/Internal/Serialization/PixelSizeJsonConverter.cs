using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>Writes a <see cref="ThmPixelSize"/> as <c>[width, height]</c>.</summary>
internal sealed class PixelSizeJsonConverter : JsonConverter<ThmPixelSize>
{
  /// <inheritdoc/>
  public override ThmPixelSize Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
  {
    Span<int> values = stackalloc int[2];
    IntArrayJson.Read(ref reader, values);
    return new ThmPixelSize(values[0], values[1]);
  }

  /// <inheritdoc/>
  public override void Write(Utf8JsonWriter writer, ThmPixelSize value, JsonSerializerOptions options) =>
    IntArrayJson.Write(writer, stackalloc int[] { value.Width, value.Height });
}
