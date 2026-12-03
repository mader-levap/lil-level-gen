using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map;

namespace LostInLimbo.LevelGen.Tests.Data.Config.Map;

/// <summary>
/// Tests the map debug options and their place in the map config.
/// </summary>
public sealed class CnfMapDebugTests
{
  [Theory]
  [InlineData(null)]
  [InlineData("test")]
  [InlineData("placeholder")]
  public void Validate_WithNoOrRegisteredForcedBuilder_DoesNotThrow(string? forcedBuilder)
  {
    // Arrange: Options letting the generator choose, or forcing a registered builder.
    var debug = new CnfMapDebug { ForcedBuilder = forcedBuilder };

    // Act: Validate.
    var exception = Record.Exception(debug.Validate);

    // Assert: Accepted.
    Assert.True(exception is null, $"Forced builder '{forcedBuilder}' was rejected: {exception?.Message}");
  }

  [Theory]
  [InlineData("")]
  [InlineData("nope")]
  [InlineData("Test")]
  public void Validate_WithUnknownForcedBuilder_ThrowsNamingForcedBuilder(string forcedBuilder)
  {
    // Arrange: Options forcing a builder that is not registered (names are case-sensitive).
    var debug = new CnfMapDebug { ForcedBuilder = forcedBuilder };

    // Act/Assert: Rejected naming the property.
    Assert.Throws<ArgumentException>("ForcedBuilder", debug.Validate);
  }

  [Fact]
  public void CnfMapValidate_WithNullDebugOpts_ThrowsNamingDebugOpts()
  {
    // Arrange: Map config without debug options.
    var map = CnfMap.Default with { DebugOpts = null! }; // Deliberately invalid input.

    // Act/Assert: Rejected naming the section.
    Assert.Throws<ArgumentException>("DebugOpts", map.Validate);
  }

  [Fact]
  public void CnfMapValidate_WithUnknownForcedBuilder_Throws()
  {
    // Arrange: Map config forcing an unknown builder.
    var map = CnfMap.Default with { DebugOpts = new CnfMapDebug { ForcedBuilder = "nope" } };

    // Act/Assert: The map config validates its debug options.
    Assert.Throws<ArgumentException>("ForcedBuilder", map.Validate);
  }

  [Fact]
  public void SerializerRoundtrip_PreservesForcedBuilder()
  {
    // Arrange: Config forcing the test builder.
    var config = CnfLevelGeneration.Default with
    {
      Map = CnfMap.Default with { DebugOpts = new CnfMapDebug { ForcedBuilder = "test" } },
    };

    // Act: Serialize then deserialize.
    var roundtripped = LevelGenSerializer.DeserializeConfig(LevelGenSerializer.SerializeConfig(config));

    // Assert: The forced builder survives.
    Assert.True(roundtripped.Map.DebugOpts.ForcedBuilder == "test",
      $"Forced builder after roundtrip: '{roundtripped.Map.DebugOpts.ForcedBuilder}'.");
  }
}
