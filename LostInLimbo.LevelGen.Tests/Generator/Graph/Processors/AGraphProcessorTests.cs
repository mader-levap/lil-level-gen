using LostInLimbo.LevelGen.Data.Config.Graph.Proc;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Internal.Generator.Graph.Processors;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Tests.Generator.Graph.Processors;

/// <summary>
/// Tests <see cref="AGraphProcessor{TOpt}"/>: argument checks, stored inputs and the salted random stream.
/// </summary>
public sealed class AGraphProcessorTests
{
  /// <summary>Graph sub-seed used by the tests.</summary>
  private const long Seed = 1234;

  /// <summary>Salt used by the tests.</summary>
  private const long Salt = 0x74657374; // "test"

  /// <summary>Number of draws compared between two streams.</summary>
  private const int DrawCount = 16;

  /// <summary>Minimal processor exposing the protected members.</summary>
  private sealed class TestProcessor(LilGraph graph, CnfProcNodeStyleOpt options, long seedGraph, long salt)
    : AGraphProcessor<CnfProcNodeStyleOpt>(graph, options, seedGraph, salt)
  {
    /// <summary>The stored graph.</summary>
    public LilGraph StoredGraph => Graph;

    /// <summary>The stored options.</summary>
    public CnfProcNodeStyleOpt StoredOptions => Options;

    /// <summary>The stored seed.</summary>
    public long StoredSeed => SeedGraph;

    /// <summary>Draws from the pass stream.</summary>
    public List<int> Draw() => Enumerable.Range(0, DrawCount).Select(_ => Random.NextInt(int.MaxValue)).ToList();

    /// <inheritdoc/>
    public override void Execute() { }
  }

  [Fact]
  public void Constructor_WithNullArguments_ThrowsWithParameterNames()
  {
    // Act/Assert: Each null argument is named.
    Assert.Throws<ArgumentNullException>("graph", () => new TestProcessor(null!, CnfProcNodeStyleOpt.Default, Seed, Salt));
    Assert.Throws<ArgumentNullException>("options", () => new TestProcessor(new LilGraph(), null!, Seed, Salt));
  }

  [Fact]
  public void Constructor_StoresInputs()
  {
    // Arrange: Inputs to hand over.
    var graph = new LilGraph();
    var options = CnfProcNodeStyleOpt.Default with { GroupCount = 3 };

    // Act: Create the processor.
    var processor = new TestProcessor(graph, options, Seed, Salt);

    // Assert: The same graph and options, and the seed.
    Assert.Same(graph, processor.StoredGraph);
    Assert.Same(options, processor.StoredOptions);
    Assert.Equal(Seed, processor.StoredSeed);
  }

  [Fact]
  public void Random_IsDerivedFromSeedAndSalt()
  {
    // Arrange: The stream the derivation rule promises.
    var expected = new SeededRandom(SeedDerivation.Derive(Seed, Salt));
    var expectedDraws = Enumerable.Range(0, DrawCount).Select(_ => expected.NextInt(int.MaxValue)).ToList();

    // Act: Draw from the processor.
    var draws = new TestProcessor(new LilGraph(), CnfProcNodeStyleOpt.Default, Seed, Salt).Draw();

    // Assert: Same draws.
    Assert.Equal(expectedDraws, draws);
  }

  [Fact]
  public void Random_WithDifferentSalt_GivesDifferentStream()
  {
    // Act: Draw from two processors that differ only in salt.
    var first = new TestProcessor(new LilGraph(), CnfProcNodeStyleOpt.Default, Seed, Salt).Draw();
    var second = new TestProcessor(new LilGraph(), CnfProcNodeStyleOpt.Default, Seed, Salt + 1).Draw();

    // Assert: The salt keeps the streams apart.
    Assert.NotEqual(first, second);
  }
}
