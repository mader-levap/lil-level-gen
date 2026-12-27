using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Generator.Graph.GraphTestCreate;
using Flat = LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Flat;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Framework;

/// <summary>Tests what a builder gets to know about its area (<see cref="AreaBriefs"/>), mostly on the map <see cref="Flat"/>.</summary>
public sealed class AreaBriefsTests
{
  #region Helpers

  /// <summary>The brief of an area.</summary>
  private static AreaBrief Read(LilWorld world, int areaId)
  {
    var (config, catalog) = (CnfLevelGeneration.Default, world.Meta.Catalog ?? DebugThemeCatalog.Shared);
    var context = new MapBuildContext(world.Map, config, new LilStats(), 1, catalog, null, new MapBuildShared(world.Map, config, catalog, world.Graph));
    return AreaBriefs.Read(context, world.Map.Areas[areaId - 1]);
  }

  /// <summary>Cells as text.</summary>
  private static string Text(IEnumerable<LilPoint> cells) => string.Join(" ", cells.Select(cell => $"{cell.X},{cell.Y},{cell.Z}"));

  /// <summary>Numbers of ids made by <see cref="Id"/>.</summary>
  private static string Text(IEnumerable<Guid> ids) => string.Join(" ", ids.Select(id => int.Parse(id.ToString()[^12..])));

  /// <summary>Passages as text: id, far end, nodes, cells, and a star when one cell is enough.</summary>
  private static string[] Passages(AreaBrief brief) => brief.Passages
    .Select(pin => $"{pin.Passage.Id} to {pin.OtherAreaId}, node {Text(pin.NodeIds)}: {Text(pin.Cells)}{(pin.IsAnyCellEnough ? "*" : "")}").ToArray();

  #endregion

  #region Area

  [Fact]
  public void Read_GivesCellsLookAndTags()
  {
    // Act: The brief of the flat, which has children.
    var world = Flat.CreateWorld();
    var brief = Read(world, Flat.Unit);

    // Assert: The cells of all its rooms, the theme of the building, its own degeneration, sorted tags.
    Assert.Same(world.Map.Areas[Flat.Unit - 1], brief.Area);
    Assert.True(brief.Cells.Cells().SequenceEqual(TestMaps.Box(0, 0, 0, 5, 3, 1).Cells()), Text(brief.Cells.Cells()));
    Assert.Equal(new ThmPath(DebugKeys.Theme, null, null), brief.Path!.Path);
    Assert.Equal(20f, brief.Degeneration);
    Assert.Equal(["f.flat", "s.unit"], brief.Tags);
  }

  [Fact]
  public void Read_GivesNodesEdgesAndPois()
  {
    // Arrange: The graph lists its edges the other way round.
    var world = Flat.CreateWorld();
    world.Graph.Edges.Reverse();

    // Act: The briefs of the flat, and of its kitchen.
    var (flat, kitchen) = (Read(world, Flat.Unit), Read(world, Flat.Kitchen));

    // Assert: Both nodes with the edge between them, and the one out; the kitchen's only edge leads out.
    Assert.Equal("1 2", Text(flat.Nodes.Select(node => node.Id)));
    Assert.Equal("101", Text(flat.InnerEdges.Select(edge => edge.Id)));
    Assert.Equal("102", Text(flat.OuterEdges.Select(edge => edge.Id)));
    Assert.Equal("1001 1005", Text(flat.Pois.Select(poi => poi.Poi.Id)));
    Assert.Equal("1 2", Text(flat.Pois.Select(poi => poi.Node.Id)));
    Assert.Equal(("2", "", "101", "1005"), (Text(kitchen.Nodes.Select(node => node.Id)), Text(kitchen.InnerEdges.Select(edge => edge.Id)),
      Text(kitchen.OuterEdges.Select(edge => edge.Id)), Text(kitchen.Pois.Select(poi => poi.Poi.Id))));
  }

  [Fact]
  public void Read_WithoutNodes_OrWithoutAGraph_GivesNone()
  {
    // Arrange: A map made without a graph.
    var world = new LilWorld { Map = TestMaps.HallGarden.Create() };

    // Act: Briefs of the sealed area, and of one in that map.
    var (sealedArea, hall) = (Read(Flat.CreateWorld(), Flat.Sealed), Read(world, TestMaps.HallGarden.Hall));

    // Assert: No nodes, edges or POIs, and no theme in the bare map; the rest is there.
    foreach (var brief in new[] { sealedArea, hall })
    {
      Assert.True(brief.Nodes.Count + brief.InnerEdges.Count + brief.OuterEdges.Count + brief.Pois.Count == 0, $"Area {brief.Area.Id} has parts of a graph.");
      Assert.True(brief.Cells.Count > 0 && brief.Envelope.Count > 0, $"Area {brief.Area.Id} has no cells.");
    }
    Assert.Null(hall.Path);
    Assert.Empty(hall.Facades);
  }

  [Fact]
  public void Read_OfAnAreaWithoutCells_IsEmpty()
  {
    // Arrange: The landing without its cells.
    var world = Flat.CreateWorld();
    world.Map.Spaces[0].FillOwners(TestMaps.Box(6, 0, 2, 7, 3, 3), 0);
    world.Map.Areas[Flat.Landing - 1].Bounds = null;

    // Act/Assert: No cells, faces or passages.
    var brief = Read(world, Flat.Landing);
    Assert.True(brief.Cells.Count + brief.Envelope.Count + brief.Passages.Count + brief.Features.Count == 0, "There is something in it.");
  }

  [Fact]
  public void Read_OfAnUnknownNode_Throws()
  {
    // Arrange: An area that names a node the graph lacks.
    var world = Flat.CreateWorld();
    world.Map.Areas[Flat.Kitchen - 1].GraphNodeIds[0] = Id(9);

    // Act/Assert: The flow would be lost, so it is an error.
    Assert.Contains(Id(9).ToString(), Assert.Throws<InvalidOperationException>(() => Read(world, Flat.Kitchen)).Message);
  }

  #endregion

  #region Surroundings

  [Fact]
  public void Envelope_TellsWhatLiesBeyondEachFace()
  {
    // Act: The brief of the flat.
    var world = Flat.CreateWorld();
    var brief = Read(world, Flat.Unit);

    // Assert: 6 × 4 × 2 cells. West: half solid, half nothing; south, above and below nothing; north the sealed flat; east the stairs.
    var counts = brief.Envelope.GroupBy(face => (face.Beyond, face.AreaId)).ToDictionary(group => group.Key, group => group.Count());
    Assert.Equal(4, counts[(EnBeyond.Solid, 0)]);
    Assert.Equal(4 + 12 + 2 * 24, counts[(EnBeyond.Void, 0)]);
    Assert.Equal(12, counts[(EnBeyond.Reserved, Flat.Sealed)]);
    Assert.Equal(8, counts[(EnBeyond.Area, Flat.Stairs)]);
    Assert.Equal(4, counts.Count);

    // Assert: Each face lies between a cell of the flat and one that isn't; walls and the door are named.
    Assert.All(brief.Envelope, face => Assert.True(
      brief.Cells.Contains(face.Face.GetCell(face.Inside)) && !brief.Cells.Contains(face.Face.GetCell(face.Inside.Opposite())), $"{face}."));
    Assert.All(brief.Envelope, face => Assert.True((face.BoundaryType == 1) == (face.AreaId != 0), $"Boundary of {face}."));
    Assert.Equal([(5, 1, 0), (5, 1, 1)],
      brief.Envelope.Where(face => face.OpeningId == 2).Select(face => face.Face.GetCell(face.Inside)).Select(cell => (cell.X, cell.Y, cell.Z)));

    // Assert: The order is that of the cells, then of the sides.
    Assert.Equal([(EnDimension.X, EnFaceSide.B), (EnDimension.Y, EnFaceSide.B), (EnDimension.Z, EnFaceSide.B)],
      brief.Envelope.Take(3).Select(face => (face.Face.Axis, face.Inside)));
    Assert.All(brief.Envelope.Take(3), face => Assert.Equal(new LilPoint(0, 0, 0), face.Face.GetCell(face.Inside)));
  }

  [Fact]
  public void Envelope_AtTheEndOfTheCoordinates_IsSolid()
  {
    // Arrange: An area in the last cell of the range.
    var world = new LilWorld();
    var editor = new LevelMapEditor(world.Map, 1);
    editor.AddSpace();
    editor.AddArea(new() { SpaceId = 1 });
    var last = CoordinateLimits.MaxCoordinate - 1;
    editor.SetOwner(1, new LilPoint(last, last, last), 1);

    // Act/Assert: Nothing can be built on three sides.
    var brief = Read(world, 1);
    Assert.Equal([EnBeyond.Void, EnBeyond.Solid, EnBeyond.Void, EnBeyond.Solid, EnBeyond.Void, EnBeyond.Solid], brief.Envelope.Select(face => face.Beyond));
  }

  [Fact]
  public void Envelope_OfAnAreaOfAnyShape_HasNoInnerFaces()
  {
    // Act: The building: rooms on two storeys, with gaps in its box.
    var brief = Read(Flat.CreateWorld(), Flat.Building);

    // Assert: Its faces are those between its cells and others, and it has only the solid block and nothing around it.
    var cells = brief.Cells.Cells().ToList();
    Assert.Equal(6 * 4 * 2 + 2 * 4 * 2 + 6 * 2 * 2 + 2 * 4 * 2, cells.Count);
    var expected = cells.Sum(cell => new[] { EnDimension.X, EnDimension.Y, EnDimension.Z }
      .Sum(axis => (brief.Cells.Contains(cell.Move(axis, -1)) ? 0 : 1) + (brief.Cells.Contains(cell.Move(axis, 1)) ? 0 : 1)));
    Assert.Equal(expected, brief.Envelope.Count);
    Assert.Empty(brief.Neighbors);
    Assert.Empty(brief.Passages);
  }

  [Fact]
  public void Neighbors_ComeWithTheirPath()
  {
    // Act: The areas around the flat.
    var neighbors = Read(Flat.CreateWorld(), Flat.Unit).Neighbors;

    // Assert: By id; the sealed one has a zone of its own.
    Assert.Equal([Flat.Stairs, Flat.Sealed], neighbors.Keys);
    Assert.Equal(new ThmPath(DebugKeys.Theme, null, null), neighbors[Flat.Stairs].Path!.Path);
    Assert.Equal(new ThmPath(DebugKeys.Theme, null, DebugKeys.OutdoorsZone), neighbors[Flat.Sealed].Path!.Path);
    Assert.Equal(EnAreaRole.Reserved, neighbors[Flat.Sealed].Area.Role);
  }

  [Fact]
  public void Facades_AreThoseOfTheNearestAreaThatHasAny()
  {
    // Arrange: The building has facades; the hall gets one of its own.
    var world = Flat.CreateWorld();
    var own = new LilFacade { Rect = new LilFaceRect(EnDimension.Y, 0, 4, 0, 2, 2), Front = EnFaceSide.A, Bays = [2] };
    world.Map.Areas[Flat.Hall - 1].Facades.Add(own);

    // Act/Assert: Inherited over two levels, the building's for itself, and the hall's own.
    var building = world.Map.Areas[Flat.Building - 1].Facades;
    Assert.Equal(building, Read(world, Flat.Kitchen).Facades);
    Assert.Equal(building, Read(world, Flat.Building).Facades);
    Assert.Equal([own], Read(world, Flat.Hall).Facades);
  }

  [Fact]
  public void Facades_OfAnotherSpace_DontCount()
  {
    // Arrange: A cellar of the building in a space of its own, where the building's planes mean nothing.
    var world = Flat.CreateWorld();
    var editor = new LevelMapEditor(world.Map, 1);
    var cellar = editor.AddArea(new LilAreaSpec { SpaceId = editor.AddSpace(), ParentId = Flat.Building });

    // Act/Assert: It has none.
    Assert.Empty(Read(world, cellar).Facades);
  }

  #endregion

  #region Pinned passages

  [Theory]
  [InlineData(Flat.Unit, "3 to 6, node 1: 5,1,0 5,1,1")] // its own door; those between its rooms are not its concern
  [InlineData(Flat.Hall, "1 to 4, node 1: 4,1,0 4,1,1", "3 to 6, node 1: 5,1,0 5,1,1")] // the door of the flat ends here
  [InlineData(Flat.Living, "1 to 3, node 1: 3,1,0 3,1,1", "2 to 5, node 1: 2,2,0 2,3,0 2,2,1 2,3,1*")]
  [InlineData(Flat.Kitchen, "2 to 4, node 2: 1,2,0 1,3,0 1,2,1 1,3,1*")] // the door of the flat doesn't touch it
  [InlineData(Flat.Stairs, "3 to 2, node 3: 6,1,0 6,1,1", "4 to 8, node 3: 6,3,0 7,3,0 7,3,1")]
  [InlineData(Flat.Landing, "4 to 6, node 3: 7,3,2")]
  [InlineData(Flat.Sealed)]
  public void Passages_AreThoseThatTouchTheArea(int areaId, params string[] expected)
  {
    // Act/Assert: By id, with the cells on this side only.
    Assert.Equal(expected, Passages(Read(Flat.CreateWorld(), areaId)));
  }

  [Fact]
  public void Passages_NameTheirEdge()
  {
    // Act/Assert: The graph's edge for the locked door, none for the door between rooms.
    var world = Flat.CreateWorld();
    var brief = Read(world, Flat.Hall);
    Assert.Null(brief.Passages[0].Edge);
    Assert.Same(world.Graph.Edges[1], brief.Passages[1].Edge);
  }

  [Fact]
  public void Passages_WhoseEndsTheAreaHoldsBoth_NameBothNodes()
  {
    // Arrange: The door of the flat realizes the edge between its own two nodes.
    var world = Flat.CreateWorld();
    world.Map.Passages[Flat.FlatDoor - 1].GraphEdgeId = Id(101);

    // Act/Assert: Whoever splits the flat may choose; the hall holds only one of them, and the stairs none.
    Assert.Equal(["3 to 6, node 1 2: 5,1,0 5,1,1"], Passages(Read(world, Flat.Unit)));
    Assert.Equal("3 to 6, node 1: 5,1,0 5,1,1", Passages(Read(world, Flat.Hall))[1]);
    Assert.Equal("3 to 2, node : 6,1,0 6,1,1", Passages(Read(world, Flat.Stairs))[0]);
  }

  [Fact]
  public void Passages_WithoutAnEdge_NameTheNodesBehindTheDoor()
  {
    // Arrange: The door of the flat has no edge, and the stairs hold all nodes.
    var world = Flat.CreateWorld();
    world.Map.Passages[Flat.FlatDoor - 1].GraphEdgeId = null;
    world.Map.Areas[Flat.Stairs - 1].GraphNodeIds = [Id(1), Id(2), Id(3)];

    // Act/Assert: The hall behind the door says node 1, though the passage names the whole flat. Without a node there, the flat says both.
    Assert.Equal("3 to 2, node 1: 6,1,0 6,1,1", Passages(Read(world, Flat.Stairs))[0]);
    world.Map.Areas[Flat.Hall - 1].GraphNodeIds.Clear();
    Assert.Equal("3 to 2, node 1 2: 6,1,0 6,1,1", Passages(Read(world, Flat.Stairs))[0]);
  }

  [Fact]
  public void Passages_OfAnOpenBorder_KeepToTheirRegion()
  {
    // Arrange: The open border is planned at one column only.
    var world = Flat.CreateWorld();
    world.Map.Passages[Flat.OpenBorder - 1].Region = new LilFaceRect(EnDimension.X, 2, 0, 0, 3, 2);

    // Act/Assert: The wall within the region and the open faces beyond it don't count.
    Assert.Equal(["2 to 4, node 2: 1,2,0 1,2,1*"], Passages(Read(world, Flat.Kitchen)));
  }

  [Fact]
  public void Passages_ThatAreRemoved_DoNotCount()
  {
    // Arrange: The door between living room and hall is gone.
    var world = Flat.CreateWorld();
    world.Map.Passages[Flat.RoomDoor - 1].Removed = true;

    // Act/Assert: Only the other one.
    Assert.Equal([Flat.FlatDoor], Read(world, Flat.Hall).Passages.Select(pin => pin.Passage.Id));
  }

  [Fact]
  public void Passages_ByPortal_TouchTheCellsBeforeTheirEnd()
  {
    // Arrange: A room and an annex in another space, joined by a portal. The room also holds the cell with the annex end's coordinates.
    var world = new LilWorld { Map = TestMaps.Passages.Create() };
    world.Map.Spaces[0].FillOwners(new LilBox(default, new LilPoint(1, 1, 1)), 2);
    world.Map.Areas[1].Bounds = new LilBox(default, new LilPoint(4, 2, 1));

    // Act/Assert: Each side has its own end; the cells of the other space don't count, though the coordinates are the room's own.
    Assert.Equal(["1 to 1, node : 2,0,0", "2 to 3, node : 3,0,0"], Passages(Read(world, 2)));
    Assert.Equal(["2 to 2, node : 0,0,0"], Passages(Read(world, 3)));
  }

  #endregion

  #region Pinned features

  [Fact]
  public void Features_PinTheirFootAndArrival()
  {
    // Act: The areas a ladder joins, and one it doesn't.
    var world = Flat.CreateWorld();
    var (below, above, flat) = (Read(world, Flat.Stairs), Read(world, Flat.Landing), Read(world, Flat.Unit));

    // Assert: Below, the ladder and the cell before it; above, the cell over the hatch.
    var (foot, arrival) = (Assert.Single(below.Features), Assert.Single(above.Features));
    Assert.Equal(("6,3,0 7,3,0 7,3,1", ""), (Text(foot.Foot), Text(foot.Arrival)));
    Assert.Equal(("", "7,3,2"), (Text(arrival.Foot), Text(arrival.Arrival)));
    Assert.Empty(flat.Features);
  }

  [Fact]
  public void Features_ThatAreRemoved_OrStandInAnotherSpace_DoNotCount()
  {
    // Arrange: The ladder is gone, and there is a second space.
    var world = Flat.CreateWorld();
    world.Map.Spaces.Add(new LilSpace { Id = 2 });
    world.Map.Features[0].Removed = true;

    // Act/Assert: Not removed, but in a space with the same coordinates, it doesn't count either.
    Assert.Empty(Read(world, Flat.Stairs).Features);
    world.Map.Features[0].Removed = false;
    Assert.Single(Read(world, Flat.Stairs).Features);
    world.Map.Features[0].SpaceId = 2;
    Assert.Empty(Read(world, Flat.Stairs).Features);
  }

  [Theory]
  [InlineData(EnFeatureKind.Stairs, EnFeatureShape.Straight, "2,2,0 2,3,0 2,4,0 2,3,1 2,4,1", "2,5,1")]
  [InlineData(EnFeatureKind.Stairs, EnFeatureShape.UTurn, "2,2,0 2,3,0 2,4,0 2,3,1 2,4,1", "2,2,2")]
  [InlineData(EnFeatureKind.Ramp, EnFeatureShape.None, "2,2,0 2,3,0 2,4,0 2,3,1 2,4,1", "2,5,1")]
  [InlineData(EnFeatureKind.Rope, EnFeatureShape.None, "2,3,0 2,4,0 2,3,1 2,4,1", "2,3,2 2,4,2")] // hangs free: no side is named
  public void Features_OfEveryKind_AreClimbedFromTheRightCells(EnFeatureKind kind, EnFeatureShape shape, string foot, string arrival)
  {
    // Arrange: One area with a feature of 1 × 2 × 2 cells that climbs north; written directly, since only the cells matter.
    var world = new LilWorld();
    world.Map.Spaces.Add(new LilSpace { Id = 1 });
    var room = new LilBox(default, new LilPoint(6, 8, 4));
    world.Map.Areas.Add(new LilMapArea { Id = 1, SpaceId = 1, Bounds = room });
    world.Map.Spaces[0].FillOwners(room, 1);
    world.Map.Features.Add(new LilFeature
    {
      Id = 1, SpaceId = 1, Kind = kind, Shape = shape,
      Direction = kind == EnFeatureKind.Rope ? null : EnDir.N, Box = new LilBox(new LilPoint(2, 3, 0), new LilPoint(1, 2, 2)),
    });

    // Act/Assert: The box with the cells before it, and where it arrives.
    var pin = Assert.Single(Read(world, 1).Features);
    Assert.Equal((foot, arrival), (Text(pin.Foot), Text(pin.Arrival)));
  }

  #endregion
}
