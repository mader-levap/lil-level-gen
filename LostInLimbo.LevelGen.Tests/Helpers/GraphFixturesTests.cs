using LostInLimbo.LevelGen.Api.Graph;
using LostInLimbo.LevelGen.Data.Config.Graph.Validator;
using LostInLimbo.LevelGen.Data.Result;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Tests that the graphs of <see cref="GraphFixtures"/> are sound, so a builder that fails on one is to blame itself.</summary>
public sealed class GraphFixturesTests
{
  [Fact]
  public void All_PassTheGraphValidation()
  {
    foreach (var (name, graph) in GraphFixtures.All)
    {
      // Act: Validate it.
      var result = LevelGraphValidation.Validate(new LilWorld { Graph = graph }, CnfValidGraphOpt.Default);

      // Assert: Beatable, without errors.
      Assert.True(result.Success, $"{name}: {result.Summary()}");
    }
  }

  [Fact]
  public void Groups_AreWhatTheirNamesSay()
  {
    // Arrange: Both graphs with a group.
    var (parts, partsGroup) = GraphFixtures.TwoParts();
    var (building, buildingGroup) = GraphFixtures.SeveralEntrances();

    // Act: The edges within the first group, and those that lead into the second.
    var within = parts.Edges.Count(edge => partsGroup.Contains(edge.From) && partsGroup.Contains(edge.To));
    var entrances = building.Edges.Count(edge => buildingGroup.Contains(edge.From) != buildingGroup.Contains(edge.To));

    // Assert: Four nodes with two edges are two parts; three nodes are entrances.
    Assert.True((partsGroup.Count, within) == (4, 2), $"{partsGroup.Count} nodes with {within} edges.");
    Assert.True(entrances == 3, $"{entrances} entrances.");
  }
}
