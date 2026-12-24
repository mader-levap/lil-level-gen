using System;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>Writes a <see cref="Vector3"/> as <c>[x, y, z]</c>.</summary>
internal sealed class Vector3JsonConverter : JsonConverter<Vector3>
{
  /// <inheritdoc/>
  public override Vector3 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
  {
    Span<float> values = stackalloc float[3];
    VectorJson.Read(ref reader, values);
    return new Vector3(values[0], values[1], values[2]);
  }

  /// <inheritdoc/>
  public override void Write(Utf8JsonWriter writer, Vector3 value, JsonSerializerOptions options) =>
    VectorJson.Write(writer, stackalloc float[] { value.X, value.Y, value.Z });
}
