using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using static LostInLimbo.LevelGen.Tests.Generator.Graph.GraphTestCreate;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Tests <see cref="BuilderInvariants"/>: a sound map passes, and each way to break it is found and named.</summary>
public sealed class BuilderInvariantsTests
{
  /// <summary>Ways to break the map <see cref="Flat"/>, each with a problem it must lead to.</summary>
  private static readonly (string Problem, Action<LilWorld> Break)[] Breaks =
  [
    ("Passage 1 is still planned.", world => world.Map.Passages[Flat.RoomDoor - 1].State = EnPassageState.Planned),

    ("Area 4 holds node 9, which the graph doesn't have.", world => Area(world, Flat.Living).GraphNodeIds[0] = Id(9)),
    ("Area 3 lists POI 9, which the graph doesn't have.", world => Area(world, Flat.Hall).PoiIds[0] = Id(9)),
    ("Passage 2 realizes edge 9, which the graph doesn't have.", world => world.Map.Passages[Flat.OpenBorder - 1].GraphEdgeId = Id(9)),

    ("Node 2 of area 2 is in none of its children.", world => Area(world, Flat.Kitchen).GraphNodeIds[0] = Id(1)),
    ("Leaf 5 holds 2 nodes.", world => Area(world, Flat.Kitchen).GraphNodeIds.Add(Id(3))),
    ("Leaf 8 holds no node, but is not reserved.", world => Area(world, Flat.Landing).GraphNodeIds.Clear()),

    ("Node 1 falls into 2 parts.", world => world.Map.Openings[0].PassableFrom = EnOpeningPass.None),
    ("Node 1 falls into 2 parts.", world => world.Map.Openings[0].PassableFrom = EnOpeningPass.FromSideA),
    ("Node 1 falls into 2 parts.", world => world.Map.Openings[0].Locks.Add(Condition(GraphFixtures.Key))),
    ("Node 3 falls into 2 parts.", world => world.Map.Spaces[0].FillFaces(new LilFaceRect(EnDimension.Z, 2, 7, 3, 1, 1), new LilFace(2, 0, 0, 0))),

    ("Nodes 1, 3 are joined between areas 3 and 6 without a passage of an edge.",
      world => world.Map.Spaces[0].WriteFace(new LilFaceRef(new LilPoint(6, 3, 0), EnDimension.X), default)),
    ("Nodes 1, 3 are joined between areas 3 and 6 without a passage of an edge.", world => world.Map.Openings[1].PassageId = 0),
    ("Nodes 1, 2 are joined between areas 5 and 4 without a passage of an edge.", world => world.Map.Passages[Flat.OpenBorder - 1].GraphEdgeId = null),
    ("Edge 101 has no passage.", world => world.Map.Passages[Flat.OpenBorder - 1].Removed = true),
    ("Edge 102 is a chokepoint, but has 2 passages.", world => world.Map.Passages[Flat.RoomDoor - 1].GraphEdgeId = Id(102)),
    ("Edge 101 has no passage.", world => world.Map.Passages[Flat.OpenBorder - 1].GraphEdgeId = Id(102)),

    ("Passage 3 realizes edge 101 from 1 to 2, but joins 1 to 3.", world => world.Map.Passages[Flat.FlatDoor - 1].GraphEdgeId = Id(101)),
    ("Passage 2 realizes edge 101 from 1 to 2, but joins none to none.",
      world => world.Map.Spaces[0].FillFaces(new LilFaceRect(EnDimension.X, 2, 0, 0, 4, 2), new LilFace(1, 0, 0, 0))),
    ("Passage 1 has no edge, but joins the nodes 1, 2.", world => Area(world, Flat.Living).GraphNodeIds[0] = Id(2)),

    ("Passage 2 leads against its edge 101.", world => world.Graph.Edges[0] = world.Graph.Edges[0] with { Direction = EnPassageDirection.OneWay }),
    ("Passage 3 is Bidirectional, but its edge is OneWay.",
      world => world.Graph.Edges[1] = world.Graph.Edges[1] with { Direction = EnPassageDirection.OneWay }),
    ("Passage 3 is not secret, unlike its edge.", world => world.Graph.Edges[1] = world.Graph.Edges[1] with { Secret = true }),
    ("Passage 3 is secret, unlike its edge.", world => world.Map.Passages[Flat.FlatDoor - 1].Secret = true),
    ("Opening 2 is secret, unlike its edge.", world => world.Map.Openings[1].Secret = true),
    ("Opening 2 has other conditions than its edge.", world => world.Map.Openings[1].Locks.Clear()),
    ("Passage 2 has no opening to be locked or secret.", world => world.Graph.Edges[0].Conditions.Add(Condition(GraphFixtures.Key))),

    ("POI 1003 is listed by no root area.", world => world.Graph.Nodes[0].Pois.Add(Poi(GraphFixtures.Goal, EnPoiType.Goal))),
    ("Area 2 lists the POIs 1001, 1005, but its children list 1005.", world => Area(world, Flat.Hall).PoiIds.Clear()),
    ("Area 2 lists the POIs 1001, 1005, but its children list 1001, 1001, 1005.", world => Area(world, Flat.Living).PoiIds.Add(Id(GraphFixtures.Start))),
    ("Leaf 4 lists POI 1005, but not its node.",
      world => (Area(world, Flat.Living).PoiIds, Area(world, Flat.Kitchen).PoiIds) = (Area(world, Flat.Kitchen).PoiIds, [])),
    ("POI 1001 of leaf 3 stands in: none.", world => world.Map.Entities[0].Removed = true),
    ("POI 1001 of leaf 3 stands in: 4.", world => world.Map.Entities[0].Anchor = new LilPoint(3, 3, 0)),
    ("POI 1001 of leaf 3 stands in: 3, 5.", world => world.Map.Entities[1].PoiId = Id(GraphFixtures.Start)),
  ];

  /// <summary>An area by id.</summary>
  private static LilMapArea Area(LilWorld world, int id) => world.Map.Areas[id - 1];

  [Fact]
  public void FindProblems_OfASoundMap_FindsNone()
  {
    // Act/Assert: The map built from its graph.
    BuilderInvariants.AssertHold(Flat.CreateWorld());
  }

  [Fact]
  public void FindProblems_NamesEachBrokenRule()
  {
    foreach (var (problem, breakMap) in Breaks)
    {
      // Arrange: The sound map, broken in one way.
      var world = Flat.CreateWorld();
      breakMap(world);

      // Act: Look for problems.
      var problems = BuilderInvariants.FindProblems(world);

      // Assert: It is found.
      Assert.True(problems.Contains(problem), $"Expected \"{problem}\", found:\n{string.Join("\n", problems)}");
    }
  }

  [Theory]
  [InlineData(true, 0)]
  [InlineData(false, 1)]
  public void FindProblems_OfAPortalBetweenNodes_NeedsAnEdge(bool hasEdge, int expected)
  {
    // Arrange: A root area per node, in two places a portal joins, with a passage of the edge or of none.
    var world = new LilWorld { Graph = GraphFixtures.Chain() };
    world.Graph.Nodes.RemoveRange(2, 2);
    world.Graph.Edges.RemoveRange(1, 2);
    var editor = new LevelMapEditor(world.Map, 1);
    editor.AddSpace();
    for (var index = 0; index < 2; index++)
    {
      editor.AddArea(new LilAreaSpec { SpaceId = 1, GraphNodeIds = [Id(index + 1)], PoiIds = index == 0 ? [Id(GraphFixtures.Start)] : [] });
      editor.FillOwners(1, Box(index * 5, 0, 0, index * 5 + 1, 1, 1), index + 1);
      editor.FinalizeArea(index + 1);
    }
    editor.AddEntity(new LilEntitySpec
    {
      Kind = EnEntityKind.Poi, Type = EntityType(editor, "poi"), SpaceId = 1, Anchor = new LilPoint(0, 0, 0),
      Position = new(0.5f), PoiId = Id(GraphFixtures.Start),
    });
    var passage = editor.AddPassage(new LilPassageSpec { AreaA = 1, AreaB = 2, Kind = EnPassageKind.Portal, GraphEdgeId = hasEdge ? Id(101) : null });
    editor.AddPortal(new LilPortalSpec
    {
      From = new LilPortalEnd(1, new LilFaceRect(EnDimension.X, 2, 0, 0, 1, 2), EnFaceSide.A),
      To = new LilPortalEnd(1, new LilFaceRect(EnDimension.X, 5, 0, 0, 1, 2), EnFaceSide.B),
      PassageId = passage,
    });
    editor.MarkPassageRealized(passage);

    // Act: Look for problems.
    var problems = BuilderInvariants.FindProblems(world);

    // Assert: Without the edge, the portal joins two nodes that shouldn't be.
    Assert.True(problems.Count(problem => problem == "Nodes 1, 2 are joined by portal 1 without a passage of an edge.") == expected,
      string.Join("\n", problems));
    Assert.True(!hasEdge || problems.Count == 0, string.Join("\n", problems));
  }

  [Fact]
  public void FindProblems_WithoutNodes_ChecksOnlyPassages()
  {
    // Arrange: The map with no nodes in its areas, and a passage nobody finished.
    var world = Flat.CreateWorld();
    foreach (var area in world.Map.Areas) area.GraphNodeIds.Clear();
    world.Map.Passages[0].State = EnPassageState.Planned;

    // Act/Assert: The passage is all there is to say.
    Assert.Equal(["Passage 1 is still planned."], BuilderInvariants.FindProblems(world));
  }

  [Fact]
  public void FindStepProblems_NamesPendingAreasWithoutABuilder()
  {
    // Arrange: One planned area of a registered builder, one of an unknown one, one without a name, and an unknown one that is finished.
    var map = new LilMap();
    var editor = new LevelMapEditor(map, 1);
    editor.AddSpace();
    foreach (var builder in new[] { "placeholder", "gone", null, "gone" }) editor.AddArea(new LilAreaSpec { SpaceId = 1, Builder = builder });
    editor.FinalizeArea(4);

    // Act: Look for problems after a step.
    var problems = BuilderInvariants.FindStepProblems(map, MapBuilderRegistry.Find);

    // Assert: Areas 2 and 3.
    Assert.Equal(["Area 2 is Planned, but no builder is called 'gone'.", "Area 3 is Planned, but no builder is called ''."], problems);
  }
}
