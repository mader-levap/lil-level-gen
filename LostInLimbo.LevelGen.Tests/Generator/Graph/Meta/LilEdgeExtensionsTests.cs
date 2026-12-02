using LostInLimbo.LevelGen.Internal.Generator.Graph.Meta;

namespace LostInLimbo.LevelGen.Tests.Generator.Graph.Meta;

/// <summary>
/// Tests <see cref="LilEdgeExtensions.IsOpenWith"/>: a passage opens only when every condition's POI is held.
/// </summary>
public sealed class LilEdgeExtensionsTests
{
  [Fact]
  public void IsOpenWith_UnconditionedEdge_IsOpenWithNothingHeld()
  {
    // Arrange: An open passage and an empty hand.
    var edge = GraphTestCreate.Edge(101, 1, 2);

    // Act/Assert: Nothing is required, so it is open.
    Assert.True(edge.IsOpenWith([]), "Passage without conditions should be open.");
  }

  [Fact]
  public void IsOpenWith_TwoConditions_OpensOnlyWithBothHeld()
  {
    // Arrange: A passage requiring POIs 10 and 11.
    var edge = GraphTestCreate.Edge(101, 1, 2, conditions: [GraphTestCreate.Condition(10), GraphTestCreate.Condition(11)]);

    // Act/Assert: One of two is not enough; both open it, extra held POIs do not matter.
    Assert.False(edge.IsOpenWith([GraphTestCreate.Id(10)]), "One of two required POIs should not open the passage.");
    Assert.False(edge.IsOpenWith([GraphTestCreate.Id(11), GraphTestCreate.Id(12)]), "The other required POI with an extra one should not open the passage.");
    Assert.True(edge.IsOpenWith([GraphTestCreate.Id(10), GraphTestCreate.Id(11), GraphTestCreate.Id(12)]), "Both required POIs should open the passage.");
  }

  [Fact]
  public void IsOpenWith_NullArguments_ThrowArgumentNullException()
  {
    // Act/Assert: Both arguments are required and named.
    Assert.Throws<ArgumentNullException>("edge", () => LilEdgeExtensions.IsOpenWith(null!, []));
    Assert.Throws<ArgumentNullException>("held", () => GraphTestCreate.Edge(101, 1, 2).IsOpenWith(null!));
  }
}
