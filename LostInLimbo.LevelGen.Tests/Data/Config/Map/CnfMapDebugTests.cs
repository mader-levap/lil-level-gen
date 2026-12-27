using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map;

namespace LostInLimbo.LevelGen.Tests.Data.Config.Map;

/// <summary>
/// Tests the map debug options, which are empty for now, and their place in the map config.
/// </summary>
public sealed class CnfMapDebugTests
{
  [Fact]
  public void CnfMapValidate_WithNullDebugOpts_ThrowsNamingDebugOpts()
  {
    // Arrange: Map config without debug options.
    var map = CnfMap.Default with { DebugOpts = null! }; // Deliberately invalid input.

    // Act/Assert: Rejected naming the section.
    Assert.Throws<ArgumentException>("DebugOpts", map.Validate);
  }

  [Fact]
  public void SerializerRoundtrip_KeepsEmptyDebugOpts()
  {
    // Arrange: A config with debug options.
    var config = CnfLevelGeneration.Default with { Map = CnfMap.Default with { DebugOpts = new CnfMapDebug() } };

    // Act: Serialize then deserialize.
    var json = LevelGenSerializer.SerializeConfig(config);
    var roundtripped = LevelGenSerializer.DeserializeConfig(json);

    // Assert: The section is written, though it has no fields, and read back.
    Assert.True(json.Contains("\"debugOpts\""), "The JSON has no debugOpts section.");
    Assert.True(roundtripped.Map.DebugOpts == config.Map.DebugOpts, $"Debug options after roundtrip: {roundtripped.Map.DebugOpts}.");
  }
}
