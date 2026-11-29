using LostInLimbo.LevelGen.Data.Config.Graph.Validator;

namespace LostInLimbo.LevelGen.Tests.Data.Config.Graph.Validator;

/// <summary>
/// Tests validation of the graph validator option record <see cref="CnfValidGraphOpt"/>:
/// every flag combination is a usable configuration.
/// </summary>
public sealed class CnfValidGraphOptTests
{
  [Theory]
  [InlineData(false, false)]
  [InlineData(false, true)]
  [InlineData(true, false)]
  [InlineData(true, true)]
  public void CnfValidGraphOpt_Validate_WithAnyFlags_DoesNotThrow(bool enabled, bool allowOneWayDeadEnds)
  {
    // Arrange: Graph validator options with the given flags.
    var options = new CnfValidGraphOpt { Enabled = enabled, AllowOneWayDeadEnds = allowOneWayDeadEnds };

    // Act/Assert: Every combination validates.
    options.Validate();
  }
}
