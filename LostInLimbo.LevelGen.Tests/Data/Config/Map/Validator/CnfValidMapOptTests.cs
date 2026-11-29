using LostInLimbo.LevelGen.Data.Config.Map.Validator;

namespace LostInLimbo.LevelGen.Tests.Data.Config.Map.Validator;

/// <summary>
/// Tests validation of the map validator option record <see cref="CnfValidMapOpt"/>:
/// every flag value is a usable configuration.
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
}
