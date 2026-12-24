using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Data.Config;

/// <summary>
/// Tests the invariants of the root level generation configuration.
/// </summary>
public sealed class CnfLevelGenerationTests
{
  [Fact]
  public void Validate_WithNullGraph_ThrowsArgumentExceptionNamingGraph()
  {
    // Arrange: Default config with its graph section nulled out (defensive guard).
    var config = CnfLevelGeneration.Default with { Graph = null! };

    // Act/Assert: The null section is rejected and the exception names Graph,
    // never the neighboring General section.
    Assert.Throws<ArgumentException>("Graph", () => config.Validate());
  }

  [Fact]
  public void Validate_WithNullGeneral_ThrowsArgumentExceptionNamingGeneral()
  {
    // Arrange: Default config with its general section nulled out (defensive guard).
    var config = CnfLevelGeneration.Default with { General = null! };

    // Act/Assert: The null section is rejected and the exception names General.
    Assert.Throws<ArgumentException>("General", () => config.Validate());
  }

  [Fact]
  public void Validate_WithConfigVersionBelowOne_ThrowsNamingConfigVersion()
  {
    // Arrange: Config declaring a schema version this library does not write.
    var config = CnfLevelGeneration.Default with { ConfigVersion = 0 };

    // Act/Assert: The out-of-range version is rejected naming the offending property.
    Assert.Throws<ArgumentOutOfRangeException>("ConfigVersion", () => config.Validate());
  }

  [Fact]
  public void Validate_WithNullDebug_DoesNotThrow()
  {
    // Arrange: Config without the optional debug section (its default state).
    var config = CnfLevelGeneration.Default;

    // Act/Assert: The debug section is optional, so a missing one is valid.
    Assert.Null(config.Debug);
    config.Validate();
  }

  [Fact]
  public void Validate_WithInvalidDebugSection_ThrowsNamingTestBuilderSleep()
  {
    // Arrange: Config whose debug section violates its own invariants.
    var config = TestConfigs.WithDebug(new CnfDebug { TestBuilderSleep = -1 });

    // Act/Assert: The nested section validates its own property and names it.
    Assert.Throws<ArgumentOutOfRangeException>("TestBuilderSleep", () => config.Validate());
  }

  [Fact]
  public void Validate_Default_DoesNotThrow()
  {
    // Arrange/Act: The default instance carries valid defaults in every section.
    var config = CnfLevelGeneration.Default;

    // Assert: No invariant is violated, so validation completes normally.
    config.Validate();
  }
}
