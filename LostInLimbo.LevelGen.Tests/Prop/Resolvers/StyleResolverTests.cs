using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Internal.Prop.Data;
using LostInLimbo.LevelGen.Internal.Prop.Resolvers;

namespace LostInLimbo.LevelGen.Tests.Prop.Resolvers;

/// <summary>
/// Tests style configuration resolution. Style is currently a placeholder pass that
/// returns the default section unchanged. Determinism and validity are in <see cref="ResolverContractTests"/>.
/// </summary>
public sealed class StyleResolverTests
{
  [Fact]
  public void Execute_ReturnsStyleDefault()
  {
    // Act: Resolve style configuration.
    var config = new StyleResolver(PropMain.Default, PropData.Default with { Seed = 42 }).Execute();

    // Assert: Style resolution is still a placeholder returning the default section.
    Assert.Equal(CnfStyle.Default, config);
  }
}
