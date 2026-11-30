using LostInLimbo.LevelGen.Data.Config.Map.Validator;

namespace LostInLimbo.LevelGen.Tests.Data.Config.Map.Validator;

/// <summary>
/// Tests validation of the map validator option record <see cref="CnfValidMapOpt"/>:
/// every flag value is usable, and the issue cap must not be negative.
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
    // Assert: The documented default cap.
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
    var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new CnfValidMapOpt { MaxIssuesPerCode = -1 }.Validate());
    Assert.Equal(nameof(CnfValidMapOpt.MaxIssuesPerCode), exception.ParamName);
  }
}
