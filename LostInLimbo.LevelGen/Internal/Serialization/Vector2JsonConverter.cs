using System;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>Writes a <see cref="Vector2"/> as <c>[x, y]</c>.</summary>
internal sealed class Vector2JsonConverter : JsonConverter<Vector2>
{
  /// <inheritdoc/>
  public override Vector2 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
  {
    Span<float> values = stackalloc float[2];
    VectorJson.Read(ref reader, values);
    return new Vector2(values[0], values[1]);
  }

  /// <inheritdoc/>
  public override void Write(Utf8JsonWriter writer, Vector2 value, JsonSerializerOptions options) =>
    VectorJson.Write(writer, stackalloc float[] { value.X, value.Y });
}
