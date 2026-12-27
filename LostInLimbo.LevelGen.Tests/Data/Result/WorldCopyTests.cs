using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Api;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Generator.Graph.GraphTestCreate;

namespace LostInLimbo.LevelGen.Tests.Data.Result;

/// <summary>
/// Tests <see cref="WorldCopy"/>: value preservation, detachment of every mutable part
/// and public input validation.
/// </summary>
public sealed class WorldCopyTests
{
  /// <summary>Relative size used by test nodes; only required to satisfy <see cref="LilNode.RelSize"/>.</summary>
  private const int NodeRelSize = 1;

  /// <summary>Edge cap used by test nodes; negative means no limit.</summary>
  private const int NodeMaxEdges = -1;

  /// <summary>
  /// Builds a populated world covering every mutable surface: map phase, non-zero stats,
  /// nodes with POIs, style and reach metadata, and an edge with a condition.
  /// </summary>
  /// <returns>World with data on all copy-relevant members.</returns>
  private static LilWorld PopulatedWorld()
  {
    var startPoiId = Id(11);
    var keyPoiId = Id(12);
    return new LilWorld
    {
      Phase = EnPhase.Map,
      Graph = new LilGraph
      {
        Nodes =
        [
          new LilNode
          {
            Id = Id(1),
            RelSize = NodeRelSize,
            MaxEdges = NodeMaxEdges,
            Style = new LilStyle { Group = "Lobby" },
            Pois = [new LilPoi { Id = startPoiId, Type = EnPoiType.Start }],
            Reach = new Dictionary<Guid, List<Guid>> { [startPoiId] = [keyPoiId] },
          },
          new LilNode
          {
            Id = Id(2),
            RelSize = NodeRelSize,
            MaxEdges = NodeMaxEdges,
            Secret = true,
            BuildOrder = 1,
            Pois = [new LilPoi { Id = keyPoiId, Type = EnPoiType.Solution, Name = "Key" }],
            OpenReach = [startPoiId],
          },
          new LilNode
          {
            Id = Id(3),
            RelSize = NodeRelSize,
            MaxEdges = NodeMaxEdges,
            Pois = [new LilPoi { Id = Id(13), Type = EnPoiType.Exit }],
          },
        ],
        Edges =
        [
          new LilEdge
          {
            Id = Id(21),
            From = Id(1),
            To = Id(2),
            Direction = EnPassageDirection.OneWay,
            Chokepoint = true,
            Conditions = [new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = keyPoiId }],
          },
        ],
      },
      Stats = new LilStats { Steps = 42, GraphFallbacks = 1, PortalFallbacks = 2, FixturesLeftOut = 3 },
    };
  }

  [Fact]
  public void Copy_OfStackingMap_KeepsSurfaceFaces()
  {
    // Arrange: The stacking room, whose side crate offers a surface for resting on its −X face.
    var source = new LilWorld { Map = TestMaps.Stacking.Create() };

    // Act: Copy it.
    var copy = WorldCopy.Copy(source);

    // Assert: Equal, faces included.
    Assert.NotNull(copy);
    DeepAssert.Equal(source, copy);
    Assert.Equal(EnRestFaces.XMinus, copy.Map.EntityTypes[TestMaps.Stacking.SideCrate].Surfaces[1].Face);
  }

  [Fact]
  public void Copy_KeepsInnerBoxes()
  {
    // Arrange: The fully populated map, whose stairs and cup have inner boxes smaller than their boxes.
    var source = new LilWorld { Map = TestMaps.FullyPopulated.Create() };

    // Act: Copy it.
    var copy = WorldCopy.Copy(source);

    // Assert: Equal, the inner boxes and the stairs' outer box included.
    Assert.NotNull(copy);
    DeepAssert.Equal(source, copy);
    Assert.True(copy.Map.Features.Any(feature => feature.InnerMin == new Vector3(0f, 0.1f, 0f)), "The stairs' inner box must be copied.");
    Assert.True(copy.Map.Features.Any(feature => feature.OuterMin == new Vector3(0f, 0.05f, 0f) && feature.OuterMax == new Vector3(2f, 0.95f, 2f)),
      "The stairs' outer box must be copied.");
    Assert.True(copy.Map.EntityTypes.Any(type => type.InnerBox.Min == new Vector3(-0.04f, -0.04f, 0f)), "The cup's inner box must be copied.");
    Assert.True(copy.Map.EntityTypes.Any(type => type.MapCollisions.Any(box => box.Max == new Vector3(0.07f, 0.05f, 0.15f))),
      "The cup's map collision box must be copied.");
  }

  [Fact]
  public void Copy_WithNullSource_ReturnsNull()
  {
    // Act: Copy a null source.
    var copy = WorldCopy.Copy(null);

    // Assert: A null source produces a null copy instead of an exception.
    Assert.Null(copy);
  }

  [Fact]
  public void Copy_OfDefaultWorld_ProducesIndependentEmptyWorld()
  {
    // Arrange: A pristine world in its initial state.
    var source = new LilWorld();

    // Act: Copy the pristine world.
    var copy = WorldCopy.Copy(source);

    // Assert: The copy starts from the same initial state with fresh containers.
    Assert.NotNull(copy);
    Assert.NotSame(source, copy);
    Assert.NotSame(source.Meta, copy.Meta);
    Assert.NotSame(source.Graph, copy.Graph);
    Assert.NotSame(source.Map, copy.Map);
    Assert.NotSame(source.Stats, copy.Stats);
    Assert.NotSame(source.Graph.Nodes, copy.Graph.Nodes);
    Assert.NotSame(source.Graph.Edges, copy.Graph.Edges);
    Assert.Equal(EnPhase.Prepass, copy.Phase);
    Assert.Equal(0L, copy.Stats.Steps);
    Assert.Empty(copy.Graph.Nodes);
    Assert.Empty(copy.Graph.Edges);
  }

  [Fact]
  public void Copy_OfPopulatedWorld_PreservesValues()
  {
    // Arrange: A world with data on every copy-relevant surface.
    var source = PopulatedWorld();

    // Act: Copy the populated world.
    var copy = WorldCopy.Copy(source);

    // Assert: Top-level values are preserved.
    Assert.NotNull(copy);
    Assert.Equal(source.Phase, copy.Phase);
    Assert.Equal(source.Stats, copy.Stats);

    // Assert: Node contents are preserved element-wise (record equality would compare the
    // lists by reference, so the assertions check members explicitly).
    Assert.Equal(source.Graph.Nodes.Count, copy.Graph.Nodes.Count);
    for (var i = 0; i < source.Graph.Nodes.Count; i++)
    {
      var expected = source.Graph.Nodes[i];
      var actual = copy.Graph.Nodes[i];
      Assert.Equal(expected.Id, actual.Id);
      Assert.Equal(expected.RelSize, actual.RelSize);
      Assert.Equal(expected.MaxEdges, actual.MaxEdges);
      Assert.Equal(expected.Secret, actual.Secret);
      Assert.Equal(expected.BuildOrder, actual.BuildOrder);
      Assert.Equal(expected.Style.Group, actual.Style.Group);
      Assert.Equal(expected.Pois.Count, actual.Pois.Count);
      Assert.Equal(expected.Pois[0].Id, actual.Pois[0].Id);
      Assert.Equal(expected.Pois[0].Type, actual.Pois[0].Type);
      Assert.Equal(expected.Pois[0].Name, actual.Pois[0].Name);

      // Assert: Reach entries are preserved entry-wise (keys and required lists).
      Assert.Equal(expected.Reach.Count, actual.Reach.Count);
      foreach (var (startPoiId, required) in expected.Reach)
      {
        Assert.True(actual.Reach.ContainsKey(startPoiId), "Start POI reach entry was not copied.");
        Assert.Equal(required, actual.Reach[startPoiId]);
      }

      // Assert: Open reach lists are preserved element-wise.
      Assert.Equal(expected.OpenReach, actual.OpenReach);
    }

    // Assert: Edge contents are preserved element-wise.
    var expectedEdge = Assert.Single(source.Graph.Edges);
    var actualEdge = Assert.Single(copy.Graph.Edges);
    Assert.Equal(expectedEdge.Id, actualEdge.Id);
    Assert.Equal(expectedEdge.From, actualEdge.From);
    Assert.Equal(expectedEdge.To, actualEdge.To);
    Assert.Equal(expectedEdge.Direction, actualEdge.Direction);
    Assert.Equal(expectedEdge.Chokepoint, actualEdge.Chokepoint);
    Assert.Equal(expectedEdge.Secret, actualEdge.Secret);
    var expectedCondition = Assert.Single(expectedEdge.Conditions);
    var actualCondition = Assert.Single(actualEdge.Conditions);
    Assert.Equal(expectedCondition.Type, actualCondition.Type);
    Assert.Equal(expectedCondition.RequiresPoi, actualCondition.RequiresPoi);
  }

  [Fact]
  public void Copy_CopiesNodeAndEdgeInstances()
  {
    // Arrange: A world with data on every copy-relevant surface.
    var source = PopulatedWorld();

    // Act: Copy the populated world.
    var copy = WorldCopy.Copy(source);
    Assert.NotNull(copy);

    // Assert: Nodes, edges and their nested lists are fresh instances, not shared references.
    for (var i = 0; i < source.Graph.Nodes.Count; i++)
    {
      Assert.NotSame(source.Graph.Nodes[i], copy.Graph.Nodes[i]);
      Assert.NotSame(source.Graph.Nodes[i].Pois, copy.Graph.Nodes[i].Pois);
      Assert.NotSame(source.Graph.Nodes[i].Reach, copy.Graph.Nodes[i].Reach);
      Assert.NotSame(source.Graph.Nodes[i].OpenReach, copy.Graph.Nodes[i].OpenReach);
    }

    // Assert: Even the inner reach lists are fresh instances.
    var sourceRequired = Assert.Single(source.Graph.Nodes[0].Reach.Values);
    var actualRequired = Assert.Single(copy.Graph.Nodes[0].Reach.Values);
    Assert.NotSame(sourceRequired, actualRequired);

    Assert.NotSame(source.Graph.Edges[0], copy.Graph.Edges[0]);
    Assert.NotSame(source.Graph.Edges[0].Conditions, copy.Graph.Edges[0].Conditions);
  }

  [Fact]
  public void Copy_OfPopulatedWorld_EqualsSourceAndSharesNoMutableState()
  {
    // Arrange: A world with data on every copy-relevant surface.
    var source = PopulatedWorld();

    // Act: Copy the populated world.
    var copy = WorldCopy.Copy(source);

    // Assert: Every public member is equal (found by reflection, so new fields are covered),
    // and no list, dictionary or mutable object is shared with the source.
    DeepAssert.Equal(source, copy);
    DeepAssert.NoSharedReferences(source, copy);
  }

  [Fact]
  public void Copy_KeepsMeta_WithoutSharingIt()
  {
    // Arrange: A world with both meta values, properties and config.
    var source = PopulatedWorld();
    source.Meta.Props = new PropMain { TextSeed = "mordor", Difficulty = 3 };
    source.Meta.Config = LevelGenConfig.Execute(source.Meta.Props, DebugThemeCatalog.Shared);

    // Act: Copy it, also with the revisions reset.
    var copy = WorldCopy.Copy(source);
    var reset = WorldCopy.CopyWithRevisionsReset(source);

    // Assert: The same data, and nothing mutable shared.
    DeepAssert.Equal(source, copy);
    DeepAssert.NoSharedReferences(source, copy);
    Assert.Equal(source.Meta.Props, reset?.Meta.Props);
    Assert.Equal(source.Meta.Config, reset?.Meta.Config);

    // Assert: Replacing the copy's meta values leaves the source alone.
    copy!.Meta.Props = null;
    copy.Meta.Config = null;
    Assert.NotNull(source.Meta.Props);
    Assert.NotNull(source.Meta.Config);
  }

  [Fact]
  public void Copy_SharesTheCatalog()
  {
    // Arrange: A world with a catalog, which never changes.
    var source = PopulatedWorld();
    source.Meta.Catalog = DebugThemeCatalog.Create();

    // Act: Copy it, also with the revisions reset.
    var copy = WorldCopy.Copy(source);
    var reset = WorldCopy.CopyWithRevisionsReset(source);

    // Assert: All three have the same one; replacing the copy's leaves the source alone.
    Assert.Same(source.Meta.Catalog, copy!.Meta.Catalog);
    Assert.Same(source.Meta.Catalog, reset!.Meta.Catalog);
    copy.Meta.Catalog = null;
    Assert.NotNull(source.Meta.Catalog);
  }

  [Fact]
  public void Copy_MutatingCopy_LeavesSourceUntouched()
  {
    // Arrange: A world with data on every copy-relevant surface.
    var source = PopulatedWorld();

    // Act: Mutate the copy's graph, stats and phase.
    var copy = WorldCopy.Copy(source);
    Assert.NotNull(copy);

    foreach (var node in copy.Graph.Nodes)
    {
      node.Pois.Clear();
      node.Reach.Clear();
    }

    copy.Graph.Edges[0].Conditions.Clear();
    copy.Graph.Nodes.Clear();
    copy.Graph.Edges.Clear();
    copy.Graph = new();
    copy.Stats.Steps = -1;
    copy.Stats = new();
    copy.Phase = EnPhase.Prepass;

    // Assert: The source still carries all of its original data.
    Assert.Equal(EnPhase.Map, source.Phase);
    Assert.Equal(42L, source.Stats.Steps);
    Assert.Equal(3, source.Graph.Nodes.Count);
    Assert.All(source.Graph.Nodes, node => Assert.Single(node.Pois));
    var sourceEdge = Assert.Single(source.Graph.Edges);
    Assert.Single(sourceEdge.Conditions);
    var sourceReach = Assert.Single(source.Graph.Nodes[0].Reach);
    Assert.Single(sourceReach.Value);
  }

  [Fact]
  public void Copy_OfWorldWithReach_DetachesReach()
  {
    // Arrange: A world whose first node carries one reach entry with one required POI.
    var source = PopulatedWorld();

    // Act: Copy, then replace the copy's reach list and add an extra entry.
    var copy = WorldCopy.Copy(source);
    Assert.NotNull(copy);
    var copyNode = copy.Graph.Nodes[0];
    var startPoiId = Assert.Single(copyNode.Reach.Keys);
    copyNode.Reach[startPoiId] = [Id(98)];
    copyNode.Reach[Id(99)] = [];

    // Assert: The source kept its original dictionary and required list; the copy's changes
    // are visible only on the copy's side.
    var sourceNode = source.Graph.Nodes[0];
    Assert.NotSame(sourceNode.Reach, copyNode.Reach);
    var sourceRequired = Assert.Single(sourceNode.Reach.Values);
    Assert.NotSame(sourceRequired, copyNode.Reach[startPoiId]);
    Assert.Equal(startPoiId, Assert.Single(sourceNode.Reach.Keys));
    Assert.Single(sourceRequired);
    Assert.Equal(2, copyNode.Reach.Count);
  }

  [Fact]
  public void Copy_OfWorldWithOpenReach_DetachesOpenReach()
  {
    // Arrange: A world whose second node is openly reachable from one start.
    var source = PopulatedWorld();

    // Act: Copy, then change the copy's open reach list.
    var copy = WorldCopy.Copy(source);
    Assert.NotNull(copy);
    copy.Graph.Nodes[1].OpenReach.Add(Id(99));

    // Assert: The source kept its single entry; the change is visible only on the copy.
    Assert.Single(source.Graph.Nodes[1].OpenReach);
    Assert.Equal(2, copy.Graph.Nodes[1].OpenReach.Count);
  }

  [Fact]
  public void Copy_OfFullyPopulatedMap_EqualsSourceAndSharesNoMutableState()
  {
    // Arrange: A world holding the fully populated map.
    var source = new LilWorld { Map = TestMaps.FullyPopulated.Create() };

    // Act: Copy it.
    var copy = WorldCopy.Copy(source);

    // Assert: Same data, grids included, and no shared lists, records, grids, chunks or arrays.
    DeepAssert.Equal(source, copy);
    DeepAssert.NoSharedReferences(source, copy);
  }

  [Fact]
  public void Copy_MutatingCopiedMap_LeavesSourceUntouched()
  {
    // Arrange: A copied world holding the fully populated map.
    var source = new LilWorld { Map = TestMaps.FullyPopulated.Create() };
    var copy = WorldCopy.Copy(source)!;
    var cell = new LilPoint(-18, -2, -3);

    // Act: Change the copy's grid, records and lists.
    copy.Map.Spaces[0].WriteCell(cell, LilCell.Empty);
    copy.Map.Spaces[0].WriteOwner(cell, 0);
    copy.Map.Areas[0].Tags.Add(99);
    copy.Map.Openings[0].Secret = false;
    copy.Map.Strings.Add("copy only");
    copy.Map.EntityTypes[1].Occupancy = EnOccupancy.None;

    // Assert: The source keeps its values.
    Assert.Equal(LilCell.Solid(1), source.Map.Spaces[0].GetCell(cell));
    Assert.Equal(TestMaps.FullyPopulated.Duct, source.Map.Spaces[0].GetOwner(cell));
    Assert.Equal(TestMaps.FullyPopulated.Create().Areas[0].Tags, source.Map.Areas[0].Tags);
    Assert.True(source.Map.Openings[0].Secret, "Source opening should stay secret.");
    Assert.DoesNotContain("copy only", source.Map.Strings);
    Assert.NotEqual(EnOccupancy.None, source.Map.EntityTypes[1].Occupancy);
  }

  [Fact]
  public void CopyWithRevisionsReset_WithNullSource_ReturnsNull()
  {
    // Act: Copy nothing.
    var copy = WorldCopy.CopyWithRevisionsReset(null);

    // Assert: Null.
    Assert.Null(copy);
  }

  [Fact]
  public void CopyWithRevisionsReset_OfFullyPopulatedMap_ZeroesRevisionsAndKeepsStampedChunks()
  {
    // Arrange: A world holding the fully populated map (revisions and chunk stamps above 0).
    var source = new LilWorld { Map = TestMaps.FullyPopulated.Create() };
    var stamped = source.Map.Spaces.ConvertAll(space => space.ChunkRevisions.Keys.ToList());

    // Act: Copy it with revisions reset.
    var copy = WorldCopy.CopyWithRevisionsReset(source)!;

    // Assert: Map revisions and every chunk stamp are 0; the same chunks stay stamped.
    Assert.Equal(0, copy.Map.Revision);
    Assert.Equal(0, copy.Map.RealizedRevision);
    for (var i = 0; i < copy.Map.Spaces.Count; i++)
    {
      Assert.Equal(stamped[i], copy.Map.Spaces[i].ChunkRevisions.Keys);
      Assert.All(copy.Map.Spaces[i].ChunkRevisions.Values, revision => Assert.Equal(0, revision));
    }
  }

  [Fact]
  public void CopyWithRevisionsReset_OfFullyPopulatedMap_KeepsOtherDataAndSourceUntouched()
  {
    // Arrange: A world holding the fully populated map.
    var source = new LilWorld { Map = TestMaps.FullyPopulated.Create() };
    var sourceRevision = source.Map.Revision;
    var sourceStamps = source.Map.Spaces.ConvertAll(space => space.ChunkRevisions.ToList());

    // Act: Copy it with revisions reset, and build the expected world from a plain copy with revisions zeroed by hand.
    var reset = WorldCopy.CopyWithRevisionsReset(source)!;
    var expected = WorldCopy.Copy(source)!;
    expected.Map.Revision = 0;
    expected.Map.RealizedRevision = 0;
    foreach (var space in expected.Map.Spaces)
      foreach (var key in space.ChunkRevisions.Keys.ToList()) space.ChunkRevisions[key] = 0;

    // Assert: Equal to a plain copy with revisions zeroed by hand, detached, and the source keeps its revisions.
    DeepAssert.Equal(expected, reset);
    DeepAssert.NoSharedReferences(source, reset);
    Assert.Equal(sourceRevision, source.Map.Revision);
    Assert.Equal(sourceStamps, source.Map.Spaces.ConvertAll(space => space.ChunkRevisions.ToList()));
  }
}
