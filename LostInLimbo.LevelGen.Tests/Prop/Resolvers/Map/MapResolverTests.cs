using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Internal.Prop.Data;
using LostInLimbo.LevelGen.Internal.Prop.Resolvers.Map;

namespace LostInLimbo.LevelGen.Tests.Prop.Resolvers.Map;

/// <summary>
/// Tests map configuration resolution: validator enablement and defaults. Determinism and validity
/// are in <see cref="ResolverContractTests"/>.
/// </summary>
public sealed class MapResolverTests
{
  [Fact]
  public void Execute_EnablesValidatorOpts()
  {
    // Act: Resolve map configuration.
    var config = new MapResolver(PropMain.Default, PropData.Default with { Seed = 42 }).Execute();

    // Assert: Map validation is enabled and everything else stays at default.
    Assert.Equal(CnfValidMapOpt.DefEnabled, config.ValidatorOpts);
    Assert.True(config.ValidatorOpts.Enabled, "Map validation should be enabled.");
  }
}
