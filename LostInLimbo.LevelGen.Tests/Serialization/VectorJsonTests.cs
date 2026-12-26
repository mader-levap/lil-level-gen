using System.Numerics;
using System.Text.Json;
using LostInLimbo.LevelGen.Internal.Serialization;

namespace LostInLimbo.LevelGen.Tests.Serialization;

/// <summary>
/// Tests <see cref="VectorJson"/> through its converters: a vector is an array of exactly as many finite numbers as it has components.
/// </summary>
public sealed class VectorJsonTests
{
  /// <summary>Options with both vector converters.</summary>
  private static readonly JsonSerializerOptions Options = new() { Converters = { new Vector2JsonConverter(), new Vector3JsonConverter() } };

  [Fact]
  public void Vectors_RoundTrip_AsArrays()
  {
    // Act: Write both vectors.
    var two = JsonSerializer.Serialize(new Vector2(1.5f, -2f), Options);
    var three = JsonSerializer.Serialize(new Vector3(0.1f, 0f, -3f), Options);

    // Assert: Components in order, and read back unchanged.
    Assert.Equal("[1.5,-2]", two);
    Assert.Equal("[0.1,0,-3]", three);
    Assert.Equal(new Vector2(1.5f, -2f), JsonSerializer.Deserialize<Vector2>(two, Options));
    Assert.Equal(new Vector3(0.1f, 0f, -3f), JsonSerializer.Deserialize<Vector3>(three, Options));
  }

  [Theory]
  [InlineData("[]")]
  [InlineData("[1,2]")]
  [InlineData("[1,2,3,4]")]
  [InlineData("""[1,"2",3]""")]
  [InlineData("[1,null,3]")]
  [InlineData("[1,2,1e999]")]
  [InlineData("[1,2,[3]]")]
  [InlineData("""{"x":1,"y":2,"z":3}""")]
  [InlineData("1")]
  public void Read_NotThreeFiniteNumbers_ThrowsJsonException(string json)
  {
    // Act/Assert: Any other shape, length or content is rejected with the expected form.
    var error = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Vector3>(json, Options));
    Assert.Contains("array of 3 finite numbers", error.Message);
  }
}
