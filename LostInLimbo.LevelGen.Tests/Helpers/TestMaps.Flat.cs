using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using static LostInLimbo.LevelGen.Tests.Generator.Graph.GraphTestCreate;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>A map made from a graph, as builders would make it.</summary>
internal static partial class TestMaps
{
  /// <summary>
  /// A finished map of the graph <see cref="GraphFixtures.Locked"/>, two layers high per storey. Areas, from −X to +X:
  /// <code>
  /// Building (1), nodes 1 2 3
  ///   Flat (2), nodes 1 2:  Kitchen (5), node 2 | Living (4), node 1 | Hall (3), node 1
  ///   Stairs (6), node 3, east of the flat; Landing (8), node 3, on top of it
  ///   Sealed (7), reserved, north of the flat
  /// </code>
  /// Passages: 1 a door between Living and Hall; 2 an open border between Kitchen and Living for edge 101; 3 the locked door
  /// between Flat and Stairs for edge 102, which leads into the Hall; 4 a ladder from Stairs through a hatch to Landing.
  /// </summary>
  public static class Flat
  {
    /// <summary>Area ids.</summary>
    public const int Building = 1, Unit = 2, Hall = 3, Living = 4, Kitchen = 5, Stairs = 6, Sealed = 7, Landing = 8;

    /// <summary>Passage ids.</summary>
    public const int RoomDoor = 1, OpenBorder = 2, FlatDoor = 3, Climb = 4;

    /// <summary>Create the map.</summary>
    public static LilMap Create() => CreateWorld().Map;

    /// <summary>Create the finished world, with its graph.</summary>
    public static LilWorld CreateWorld()
    {
      var world = new LilWorld { Meta = new LilWorldMeta { Catalog = DebugThemeCatalog.Shared }, Graph = GraphFixtures.Locked() };
      world.Map.Degeneration = 50f;
      world.Map.Wear = 0.5f;
      var editor = new LevelMapEditor(world.Map, 1);
      var space = editor.AddSpace();
      var wall = new LilFace(editor.AddBoundaryType(
        new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = SolidMountable, Thickness = 0.2f }), 0, 0, 0);
      var slab = new LilFace(editor.AddBoundaryType(
        new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = Solid, Thickness = 0.2f }), 0, 0, 0);

      Add(0, EnAreaRole.Normal, [Id(1), Id(2), Id(3)], [Id(GraphFixtures.Start), Id(GraphFixtures.Exit), Id(GraphFixtures.Key)], DebugKeys.Theme);
      editor.SetFacades(Building, [new LilFacade { Rect = new LilFaceRect(EnDimension.Y, 0, 0, 0, 8, 2), Front = EnFaceSide.A, Bays = [3, 3, 2] }]);
      editor.AddArea(new LilAreaSpec
      {
        SpaceId = space, ParentId = Building, GraphNodeIds = [Id(1), Id(2)], PoiIds = [Id(GraphFixtures.Start), Id(GraphFixtures.Key)], Degeneration = 20f, Wear = 0.75f,
        Tags = ["s.unit", "f.flat"],
      });
      Add(Unit, EnAreaRole.Normal, [Id(1)], [Id(GraphFixtures.Start)]);
      Add(Unit, EnAreaRole.Normal, [Id(1)], []);
      Add(Unit, EnAreaRole.Normal, [Id(2)], [Id(GraphFixtures.Key)]);
      Add(Building, EnAreaRole.Normal, [Id(3)], [Id(GraphFixtures.Exit)]);
      Add(Building, EnAreaRole.Reserved, [], [], zone: DebugKeys.OutdoorsZone);
      Add(Building, EnAreaRole.Normal, [Id(3)], []);
      editor.FillOwners(space, Box(0, 0, 0, 1, 3, 1), Kitchen);
      editor.FillOwners(space, Box(2, 0, 0, 3, 3, 1), Living);
      editor.FillOwners(space, Box(4, 0, 0, 5, 3, 1), Hall);
      editor.FillOwners(space, Box(6, 0, 0, 7, 3, 1), Stairs);
      editor.FillOwners(space, Box(0, 4, 0, 5, 5, 1), Sealed);
      editor.FillOwners(space, Box(6, 0, 2, 7, 3, 3), Landing);
      editor.FillCells(space, Box(-1, 0, 0, -1, 1, 1), LilCell.Solid());

      editor.FillFaces(space, new LilFaceRect(EnDimension.X, 2, 0, 0, 2, 2), wall);
      foreach (var plane in new[] { 4, 6, 8 }) editor.FillFaces(space, new LilFaceRect(EnDimension.X, plane, 0, 0, 4, 2), wall);
      editor.FillFaces(space, new LilFaceRect(EnDimension.Y, 4, 0, 0, 6, 2), wall);
      editor.FillFaces(space, new LilFaceRect(EnDimension.Z, 2, 6, 0, 2, 4), slab);

      var frame = new LilInset(0.1f, 0.1f, 0.1f, 0.1f); // as wide as the slab and walls beside it reach in
      Passage(Living, Hall, EnPassageKind.Door);
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = space, Rect = new LilFaceRect(EnDimension.X, 4, 1, 0, 1, 2), Kind = EnOpeningKind.Doorway, PassageId = RoomDoor,
      });
      Passage(Kitchen, Living, EnPassageKind.Open, 101);
      Passage(Unit, Stairs, EnPassageKind.Door, 102);
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = space, Rect = new LilFaceRect(EnDimension.X, 6, 1, 0, 1, 2), Kind = EnOpeningKind.Doorway, PassageId = FlatDoor,
        Inset = frame, Locks = [Condition(GraphFixtures.Key)],
      });
      Passage(Stairs, Landing, EnPassageKind.Climb);
      editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = space, Kind = EnFeatureKind.Ladder, Box = Box(7, 3, 0, 7, 3, 1), Mount = EnMount.XPlus, PassageId = Climb,
      });
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = space, Rect = new LilFaceRect(EnDimension.Z, 2, 7, 3, 1, 1), Kind = EnOpeningKind.Hatch, PassageId = Climb, Inset = frame,
      });
      foreach (var passage in new[] { RoomDoor, OpenBorder, FlatDoor, Climb }) editor.MarkPassageRealized(passage);

      Poi(GraphFixtures.Start, new LilPoint(5, 3, 0));
      Poi(GraphFixtures.Key, new LilPoint(0, 0, 0));
      Poi(GraphFixtures.Exit, new LilPoint(6, 0, 0));
      foreach (var leaf in new[] { Hall, Living, Kitchen, Stairs, Sealed, Landing }) editor.FinalizeArea(leaf);
      return world;

      void Add(int parent, EnAreaRole role, Guid[] nodes, Guid[] pois, string? theme = null, string? zone = null) => editor.AddArea(
        new LilAreaSpec { SpaceId = space, ParentId = parent, Role = role, GraphNodeIds = nodes, PoiIds = pois, Theme = theme, Zone = zone });

      void Passage(int areaA, int areaB, EnPassageKind kind, int? edge = null) => editor.AddPassage(new LilPassageSpec
      {
        AreaA = areaA, AreaB = areaB, Kind = kind, Direction = EnPassageDirection.Bidirectional, Required = true, GraphEdgeId = edge is { } id ? Id(id) : null,
      });

      void Poi(int id, LilPoint cell) => editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Poi, Type = EntityType(editor, "poi"), SpaceId = space, Anchor = cell, PoiId = Id(id),
        Position = new Vector3(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f),
      });
    }
  }
}
