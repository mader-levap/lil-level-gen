using LostInLimbo.LevelGen.Data.Config;

namespace LostInLimbo.LevelGen.Tests.Data.Config;

/// <summary>
/// Tests the invariants of the general configuration section.
/// </summary>
public sealed class CnfGeneralTests
{
  [Theory]
  [InlineData(-1.0f)]
  [InlineData(float.NaN)]
  [InlineData(float.PositiveInfinity)]
  [InlineData(float.NegativeInfinity)]
  public void Validate_WithDegenerationOutsideValidRange_ThrowsNamingDegeneration(float degeneration)
  {
    // Arrange: General config with a degeneration level that is negative or not finite.
    var general = new CnfGeneral { Degeneration = degeneration };

    // Act/Assert: The out-of-range value is rejected naming the offending property.
    Assert.Throws<ArgumentOutOfRangeException>("Degeneration", () => general.Validate());
  }

  [Theory]
  [InlineData(0.0f)]
  [InlineData(0.5f)]
  [InlineData(1.5f)]
  public void Validate_WithFiniteNonNegativeDegeneration_DoesNotThrow(float degeneration)
  {
    // Arrange: General config with a degeneration level inside the valid range.
    var general = new CnfGeneral { Degeneration = degeneration };

    // Act/Assert: Validation completes normally for any finite value >= 0.
    general.Validate();
  }

  [Theory]
  [InlineData(-0.01f)]
  [InlineData(1.01f)]
  [InlineData(float.NaN)]
  [InlineData(float.PositiveInfinity)]
  public void Validate_WithWearOutsideValidRange_ThrowsNamingWear(float wear)
  {
    // Arrange: General config with a wear that is no share.
    var general = new CnfGeneral { Wear = wear };

    // Act/Assert: Rejected, naming the property.
    Assert.Throws<ArgumentOutOfRangeException>("Wear", () => general.Validate());
  }

  [Fact]
  public void Validate_WithDefaultInstance_DoesNotThrow()
  {
    // Arrange/Act: The default instance uses the default seed and degeneration.
    var general = CnfGeneral.Default;

    // Assert: No invariant is violated, so validation completes normally.
    general.Validate();
  }
}
