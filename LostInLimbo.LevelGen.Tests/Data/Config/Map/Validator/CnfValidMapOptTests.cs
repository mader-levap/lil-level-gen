using LostInLimbo.LevelGen.Data.Config.Map.Validator;

namespace LostInLimbo.LevelGen.Tests.Data.Config.Map.Validator;

/// <summary>
/// Tests validation of the map validator option record <see cref="CnfValidMapOpt"/>:
/// every flag value is usable, the issue cap must not be negative, and the opening minimums must be finite and
/// not negative.
/// </summary>
public sealed class CnfValidMapOptTests
{
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void CnfValidMapOpt_Validate_WithAnyFlag_DoesNotThrow(bool enabled)
  {
    // Arrange: Map validator options with the given flag.
    var options = new CnfValidMapOpt { Enabled = enabled };

    // Act/Assert: Every value validates.
    options.Validate();
  }

  [Fact]
  public void CnfValidMapOpt_Default_CapsIssuesAtDefaultValue()
  {
    // Act/Assert: The documented default cap.
    Assert.Equal(20, CnfValidMapOpt.Default.MaxIssuesPerCode);
    Assert.Equal(CnfValidMapOpt.DefaultMaxIssuesPerCode, CnfValidMapOpt.Default.MaxIssuesPerCode);
  }

  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  [InlineData(1000)]
  public void CnfValidMapOpt_Validate_WithNonNegativeCap_DoesNotThrow(int cap)
  {
    // Act/Assert: 0 (unlimited) and positive caps are valid.
    new CnfValidMapOpt { MaxIssuesPerCode = cap }.Validate();
  }

  [Fact]
  public void CnfValidMapOpt_Validate_WithNegativeCap_ThrowsArgumentOutOfRangeException()
  {
    // Act/Assert: A negative cap is rejected, naming the property.
    Assert.Throws<ArgumentOutOfRangeException>(nameof(CnfValidMapOpt.MaxIssuesPerCode), () => new CnfValidMapOpt { MaxIssuesPerCode = -1 }.Validate());
  }

  [Fact]
  public void CnfValidMapOpt_Default_OpeningMinimumsAreTheDocumentedValues()
  {
    // Act/Assert: The defaults equal their constants, and validate.
    var options = CnfValidMapOpt.Default;
    Assert.True(options.MinWindowGlass == CnfValidMapOpt.DefaultMinWindowGlass && options.MinWalkWidth == CnfValidMapOpt.DefaultMinWalkWidth
      && options.MinWalkHeight == CnfValidMapOpt.DefaultMinWalkHeight && options.MinCrawlSize == CnfValidMapOpt.DefaultMinCrawlSize,
      $"Defaults {options.MinWindowGlass}, {options.MinWalkWidth}, {options.MinWalkHeight}, {options.MinCrawlSize}.");
    options.Validate();
  }

  [Theory]
  [InlineData(nameof(CnfValidMapOpt.MinWindowGlass), -0.1f)]
  [InlineData(nameof(CnfValidMapOpt.MinWalkWidth), float.NaN)]
  [InlineData(nameof(CnfValidMapOpt.MinWalkHeight), float.PositiveInfinity)]
  [InlineData(nameof(CnfValidMapOpt.MinCrawlSize), -0.1f)]
  [InlineData(nameof(CnfValidMapOpt.MinCrawlSize), float.NaN)]
  [InlineData(nameof(CnfValidMapOpt.MinWindowGlass), float.PositiveInfinity)]
  public void CnfValidMapOpt_Validate_WithBadOpeningMinimum_ThrowsArgumentOutOfRangeException(string field, float value)
  {
    // Arrange: Options with one bad minimum.
    var options = field switch
    {
      nameof(CnfValidMapOpt.MinWindowGlass) => new CnfValidMapOpt { MinWindowGlass = value },
      nameof(CnfValidMapOpt.MinWalkWidth) => new CnfValidMapOpt { MinWalkWidth = value },
      nameof(CnfValidMapOpt.MinWalkHeight) => new CnfValidMapOpt { MinWalkHeight = value },
      _ => new CnfValidMapOpt { MinCrawlSize = value },
    };

    // Act/Assert: Rejected, naming the field.
    Assert.Throws<ArgumentOutOfRangeException>(field, () => options.Validate());
  }

  [Fact]
  public void CnfValidMapOpt_Validate_WithOpeningMinimumsAtZero_DoesNotThrow()
  {
    // Act/Assert: 0 disables a check and is valid.
    new CnfValidMapOpt { MinWindowGlass = 0, MinWalkWidth = 0, MinWalkHeight = 0, MinCrawlSize = 0 }.Validate();
  }
}
