using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Config.Map;

/// <summary>Tests <see cref="CnfMapScale"/>: its defaults, its ranges and JSON.</summary>
public sealed class CnfMapScaleTests
{
  /// <summary>Scales just within their ranges and just out of them, by name, with the setting that is wrong (null = valid).</summary>
  private static readonly Dictionary<string, (CnfMapScale Scale, string? Wrong)> Scales = new()
  {
    ["default"] = (CnfMapScale.Default, null),
    ["smallest"] = (new() { RoomArea = 0.1f, SizeTolerance = 0f, MaxStoreys = 1, MaxFootprintLength = 1, MaxFootprintWidth = 1, MaxSealedShare = 0f }, null),
    ["largest"] = (new()
    {
      RoomArea = 1e6f, SizeTolerance = 1f, MaxStoreys = 2 * CoordinateLimits.MaxCoordinate, MaxFootprintLength = 2 * CoordinateLimits.MaxCoordinate,
      MaxFootprintWidth = 2 * CoordinateLimits.MaxCoordinate, MaxSealedShare = 1f,
    }, null),
    ["room of 0 m²"] = (new() { RoomArea = 0f }, "RoomArea"),
    ["room without an area"] = (new() { RoomArea = float.NaN }, "RoomArea"),
    ["endless room"] = (new() { RoomArea = float.PositiveInfinity }, "RoomArea"),
    ["negative tolerance"] = (new() { SizeTolerance = -0.01f }, "SizeTolerance"),
    ["tolerance above 1"] = (new() { SizeTolerance = 1.01f }, "SizeTolerance"),
    ["no storeys"] = (new() { MaxStoreys = 0 }, "MaxStoreys"),
    ["too many storeys"] = (new() { MaxStoreys = 2 * CoordinateLimits.MaxCoordinate + 1 }, "MaxStoreys"),
    ["length 0"] = (new() { MaxFootprintLength = 0, MaxFootprintWidth = 0 }, "MaxFootprintLength"),
    ["too long"] = (new() { MaxFootprintLength = 2 * CoordinateLimits.MaxCoordinate + 1 }, "MaxFootprintLength"),
    ["width 0"] = (new() { MaxFootprintWidth = 0 }, "MaxFootprintWidth"),
    ["wider than long"] = (new() { MaxFootprintLength = 20, MaxFootprintWidth = 21 }, "MaxFootprintWidth"),
    ["negative sealed share"] = (new() { MaxSealedShare = -0.01f }, "MaxSealedShare"),
    ["sealed share above 1"] = (new() { MaxSealedShare = 1.01f }, "MaxSealedShare"),
  };

  /// <summary>Names of <see cref="Scales"/>.</summary>
  public static TheoryData<string> Names => new(Scales.Keys);

  [Theory]
  [MemberData(nameof(Names))]
  public void Validate_OfTheMapConfig_ThrowsNamingWhatIsOutOfRange(string name)
  {
    // Arrange: A map config with the scale.
    var (scale, wrong) = Scales[name];
    var map = CnfMap.Default with { Scale = scale };

    // Act/Assert: Refused only when something is out of range.
    if (wrong is null) map.Validate();
    else Assert.Throws<ArgumentOutOfRangeException>(wrong, map.Validate);
  }

  [Fact]
  public void Validate_WithoutAScale_ThrowsNamingIt()
  {
    // Act/Assert: As JSON can leave it.
    Assert.Throws<ArgumentException>("Scale", (CnfMap.Default with { Scale = null! }).Validate);
  }

  [Fact]
  public void JsonRoundtrip_KeepsEverySetting()
  {
    // Arrange: A config whose scale has no default value.
    var scale = new CnfMapScale { RoomArea = 9.5f, SizeTolerance = 0.25f, MaxStoreys = 3, MaxFootprintLength = 30, MaxFootprintWidth = 20, MaxSealedShare = 0.1f };
    var config = CnfLevelGeneration.Default with { Map = CnfMap.Default with { Scale = scale } };

    // Act: Serialize then deserialize.
    var roundtripped = LevelGenSerializer.DeserializeConfig(LevelGenSerializer.SerializeConfig(config));

    // Assert: The same scale.
    Assert.Equal(scale, roundtripped.Map.Scale);
  }
}
