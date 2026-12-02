using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Internal.Prop.Data;
using LostInLimbo.LevelGen.Internal.Prop.Resolvers.Graph;

namespace LostInLimbo.LevelGen.Tests.Prop.Resolvers.Graph;

/// <summary>
/// Tests simple graph builder option resolution: all options are randomized inside
/// their planned ranges. Determinism and validity are in <see cref="ResolverContractTests"/>.
/// </summary>
public sealed class BuilderSimpleResolverTests
{
  /// <summary>Creates a resolver over a property dataset with the given internal seed.</summary>
  private static BuilderSimpleResolver CreateResolver(long propSeed)
  {
    return new BuilderSimpleResolver(PropMain.Default, PropData.Default with { Seed = propSeed });
  }

  [Fact]
  public void Execute_ReturnsPinnedValues()
  {
    // Act: Resolve simple builder options from a known stream.
    var config = CreateResolver(42).Execute();

    // Assert: The value matches the pinned draw, so the resolver salt and stream order
    // cannot silently change, and it stays inside the planned randomization range.
    Assert.Equal(0.635094225f, config.ChokepointChance);
    Assert.InRange(config.ChokepointChance, 0.2f, 0.95f);
    Assert.Equal(3, config.MaxExtraDegree);
    Assert.InRange(config.MaxExtraDegree, 2, 5);
    Assert.Equal(6, config.MaxExtraDegreeStar);
    Assert.InRange(config.MaxExtraDegreeStar, 4, 8);
  }
}
