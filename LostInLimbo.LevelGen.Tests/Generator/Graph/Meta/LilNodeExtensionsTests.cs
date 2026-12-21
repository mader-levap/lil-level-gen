using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Internal.Generator.Graph.Meta;

namespace LostInLimbo.LevelGen.Tests.Generator.Graph.Meta;

/// <summary>
/// Tests the POI lookups and the edge-capacity rule of <see cref="LilNodeExtensions"/>.
/// </summary>
public sealed class LilNodeExtensionsTests
{
  [Fact]
  public void HasPoi_WithMatchingPoi_ReturnsTrue()
  {
    // Arrange: Node holding a start and a solution.
    var node = GraphTestCreate.Node(
      1,
      GraphTestCreate.Poi(10, EnPoiType.Start),
      GraphTestCreate.Poi(11, EnPoiType.Solution));

    // Act/Assert: Both held types are found, whatever their position.
    Assert.True(node.HasPoi(EnPoiType.Start), "Start POI was not found.");
    Assert.True(node.HasPoi(EnPoiType.Solution), "Solution POI was not found.");
  }

  [Fact]
  public void HasPoi_WithoutMatchingPoi_ReturnsFalse()
  {
    // Arrange: Node holding only a start.
    var node = GraphTestCreate.Node(1, GraphTestCreate.Poi(10, EnPoiType.Start));

    // Act/Assert: Other types are not reported.
    Assert.False(node.HasPoi(EnPoiType.Exit), "Node has no exit POI.");
    Assert.False(node.HasPoi(EnPoiType.Goal), "Node has no goal POI.");
  }

  [Fact]
  public void HasPoi_WithEmptyNode_ReturnsFalse()
  {
    // Arrange: Node without POIs.
    var node = GraphTestCreate.Node(1);

    // Act/Assert: Nothing to find.
    Assert.False(node.HasPoi(EnPoiType.Start), "Node without POIs has no start POI.");
  }

  [Fact]
  public void FindPoi_WithSeveralMatches_ReturnsFirstInListOrder()
  {
    // Arrange: Node with an optional goal followed by two goals.
    var node = GraphTestCreate.Node(
      1,
      GraphTestCreate.Poi(10, EnPoiType.OptionalGoal),
      GraphTestCreate.Poi(11, EnPoiType.Goal),
      GraphTestCreate.Poi(12, EnPoiType.Goal));

    // Act: Look for a goal.
    var poi = node.FindPoi(EnPoiType.Goal);

    // Assert: The first goal in list order is returned.
    Assert.NotNull(poi);
    Assert.Equal(GraphTestCreate.Id(11), poi.Id);
  }

  [Fact]
  public void FindPoi_WithoutMatch_ReturnsNull()
  {
    // Arrange: Node holding only an exit.
    var node = GraphTestCreate.Node(1, GraphTestCreate.Poi(10, EnPoiType.Exit));

    // Act/Assert: No solution in this node.
    Assert.Null(node.FindPoi(EnPoiType.Solution));
  }

  [Fact]
  public void Lookups_WithNullNode_ThrowArgumentNullException()
  {
    // Arrange: A missing node.
    LilNode node = null!;

    // Act/Assert: Both lookups reject it naming the parameter.
    Assert.Throws<ArgumentNullException>("node", () => node.HasPoi(EnPoiType.Start));
    Assert.Throws<ArgumentNullException>("node", () => node.FindPoi(EnPoiType.Start));
  }

  [Theory]
  [InlineData(-1, 0, true)]
  [InlineData(-1, 1000, true)]
  [InlineData(0, 0, true)]
  [InlineData(0, 1, false)]
  [InlineData(2, 2, true)]
  [InlineData(2, 3, false)]
  public void HasEdgeCapacity_ComparesCountWithCap(int maxEdges, int edgeCount, bool expected)
  {
    // Arrange: Node with the given cap.
    var node = GraphTestCreate.Node(1) with { MaxEdges = maxEdges };

    // Act/Assert: A negative cap is unlimited, otherwise the count may reach the cap but not exceed it.
    Assert.Equal(expected, node.HasEdgeCapacity(edgeCount));
  }

  [Fact]
  public void HasEdgeCapacity_WithNullNode_ThrowsArgumentNullException()
  {
    // Act/Assert: Null node is rejected by name.
    Assert.Throws<ArgumentNullException>("node", () => ((LilNode)null!).HasEdgeCapacity(0));
  }
}
