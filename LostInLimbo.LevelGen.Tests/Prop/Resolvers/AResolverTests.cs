using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Internal.Prop.Data;
using LostInLimbo.LevelGen.Internal.Prop.Resolvers;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Tests.Prop.Resolvers;

/// <summary>
/// Tests <see cref="AResolver{TConfig}"/>: argument checks, stored inputs and the salted random stream.
/// </summary>
public sealed class AResolverTests
{
  /// <summary>Internal prop seed used by the tests.</summary>
  private const long Seed = 1234;

  /// <summary>Salt used by the tests.</summary>
  private const long Salt = 0x74657374; // "test"

  /// <summary>Number of draws compared between two streams.</summary>
  private const int DrawCount = 16;

  /// <summary>Supporting data carrying <see cref="Seed"/>.</summary>
  private static readonly PropData SeededData = PropData.Default with { Seed = Seed };

  /// <summary>Minimal resolver exposing the protected members; resolves to its own draws.</summary>
  private sealed class TestResolver(PropMain propMain, PropData propData, long salt)
    : AResolver<List<int>>(propMain, propData, salt)
  {
    /// <summary>The stored property dataset.</summary>
    public PropMain StoredMain => PropMain;

    /// <summary>The stored supporting data.</summary>
    public PropData StoredData => PropData;

    /// <inheritdoc/>
    public override List<int> Execute() => Enumerable.Range(0, DrawCount).Select(_ => Random.NextInt(int.MaxValue)).ToList();
  }

  [Fact]
  public void Constructor_WithNullArguments_ThrowsWithParameterNames()
  {
    // Act/Assert: Each null argument is named.
    Assert.Throws<ArgumentNullException>("propMain", () => new TestResolver(null!, SeededData, Salt));
    Assert.Throws<ArgumentNullException>("propData", () => new TestResolver(PropMain.Default, null!, Salt));
  }

  [Fact]
  public void Constructor_StoresInputs()
  {
    // Arrange: Inputs to hand over.
    var propMain = PropMain.Default with { Difficulty = 7 };

    // Act: Create the resolver.
    var resolver = new TestResolver(propMain, SeededData, Salt);

    // Assert: The same instances.
    Assert.Same(propMain, resolver.StoredMain);
    Assert.Same(SeededData, resolver.StoredData);
  }

  [Fact]
  public void Random_IsDerivedFromSeedAndSalt()
  {
    // Arrange: The stream the derivation rule promises.
    var expected = new SeededRandom(SeedDerivation.Derive(Seed, Salt));
    var expectedDraws = Enumerable.Range(0, DrawCount).Select(_ => expected.NextInt(int.MaxValue)).ToList();

    // Act: Draw from the resolver.
    var draws = new TestResolver(PropMain.Default, SeededData, Salt).Execute();

    // Assert: Same draws.
    Assert.Equal(expectedDraws, draws);
  }

  [Fact]
  public void Random_WithDifferentSalt_GivesDifferentStream()
  {
    // Act: Draw from two resolvers that differ only in salt.
    var first = new TestResolver(PropMain.Default, SeededData, Salt).Execute();
    var second = new TestResolver(PropMain.Default, SeededData, Salt + 1).Execute();

    // Assert: The salt keeps the streams apart.
    Assert.NotEqual(first, second);
  }
}
