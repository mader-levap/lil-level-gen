using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Support.Catalogs;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// One straight wall in home's look to cut openings into: a room on side A of it, and another room or nothing on side B. The wall
/// runs from U = 0 along U, stands on the floor V = 0, and the rooms are closed all around.
/// </summary>
internal sealed class WallScene
{
  /// <summary>Space of the scene, and the room on side A.</summary>
  public const int SpaceId = 1, RoomA = 1, RoomB = 2;

  /// <summary>Depth of the rooms, away from the wall.</summary>
  public const int Depth = 3;

  /// <summary>Build the scene.</summary>
  /// <param name="zoneA">Zone of the room on side A.</param>
  /// <param name="zoneB">Zone of the room on side B; null for nothing there.</param>
  /// <param name="axis">Normal of the wall.</param>
  /// <param name="length">Length of the wall, cells.</param>
  /// <param name="height">Height of the rooms, cells.</param>
  /// <param name="wall">Boundary type of the wall.</param>
  /// <param name="atMin">Boundary type of the walls across at U = 0.</param>
  /// <param name="atMax">Boundary type of the walls across at the other end.</param>
  /// <param name="graph">The graph; none: an empty one.</param>
  /// <param name="catalog">The catalog; none: home's.</param>
  /// <param name="seed">Seed of the random sequence.</param>
  /// <param name="foundNothing">Collects the queries that found nothing.</param>
  public WallScene(
    string zoneA, string? zoneB, EnDimension axis = EnDimension.X, int length = 5, int height = 3, string wall = "wall.partition",
    string atMin = "wall.party", string atMax = "wall.party", LilGraph? graph = null, ThmCatalog? catalog = null, long seed = 1,
    CatalogRequestRecorder? foundNothing = null)
  {
    Catalog = catalog ?? HomeCatalog.Shared;
    var map = new LilMap();
    var shared = new MapBuildShared(map, CnfLevelGeneration.Default, Catalog, graph, foundNothing is null ? null : foundNothing.Record);
    Context = new MapBuildContext(map, CnfLevelGeneration.Default, new LilWorld().Stats, seed, Catalog, shared: shared);
    Editor.AddSpace();
    Wall = new LilFaceRect(axis, Depth, 0, 0, length, height);

    foreach (var (zone, from) in new[] { (zoneA, 0), (zoneB, Depth) })
    {
      if (zone is null) continue;
      var room = Editor.AddArea(new LilAreaSpec
      {
        SpaceId = SpaceId, Theme = HomeCatalog.ThemeKey, Subtheme = HomeCatalog.Block, Zone = zone, Tags = [$"f.{zone}"],
      });
      Editor.FillOwners(SpaceId, new LilBox(FaceAddressing.ToPoint(axis, from, 0, 0), FaceAddressing.ToPoint(axis, Depth, length, height)), room);
      Write("wall.exterior", axis, from == 0 ? 0 : 2 * Depth, 0, length);
      Write(atMin, axis.GetU(), 0, from, Depth);
      Write(atMax, axis.GetU(), length, from, Depth);
      foreach (var (type, z) in new[] { ("slab.floor", 0), ("slab.roof", height) })
        Editor.FillFaces(SpaceId, axis == EnDimension.X ? new LilFaceRect(EnDimension.Z, z, from, 0, Depth, length)
          : new LilFaceRect(EnDimension.Z, z, 0, from, length, Depth),
          new LilFace(TypeOf(type), 0, 0, 0));
    }
    Write(wall, axis, Depth, 0, length);

    void Write(string type, EnDimension normal, int plane, int minU, int sizeU) =>
      Editor.FillFaces(SpaceId, new LilFaceRect(normal, plane, minU, 0, sizeU, height), new LilFace(TypeOf(type), 0, 0, 0));
  }

  /// <summary>The catalog.</summary>
  public ThmCatalog Catalog { get; }

  /// <summary>Context of a step on the scene.</summary>
  public MapBuildContext Context { get; }

  /// <summary>Editor of the scene.</summary>
  public LevelMapEditor Editor => Context.Editor;

  /// <summary>The wall between the rooms.</summary>
  public LilFaceRect Wall { get; }

  /// <summary>Table index of a boundary type of the catalog.</summary>
  /// <param name="key">Its key.</param>
  public ushort TypeOf(string key) => CatalogEntries.AddBoundaryType(Editor, Catalog, key);

  /// <summary>Make the wall a facade of the room on side A, looking to side B.</summary>
  /// <param name="bays">Widths of its bays.</param>
  /// <returns>Brief of the room.</returns>
  public AreaBrief AsFacade(params int[] bays)
  {
    Editor.SetFacades(RoomA, [new LilFacade { Rect = Wall, Front = EnFaceSide.B, Bays = [.. bays] }]);
    return AreaBriefs.Read(Context, Context.Map.Areas[RoomA - 1]);
  }

  /// <summary>An opening of the scene.</summary>
  /// <param name="id">Its id.</param>
  public LilOpening Opening(int id) => Context.Map.Openings[id - 1];

  /// <summary>Key of an opening's asset or dressing.</summary>
  /// <param name="stringId">Its string id.</param>
  public string Key(int stringId) => Context.Map.Strings[stringId];

  /// <summary>Realize the scene and assert that the map, checked against the catalog, has no issues.</summary>
  public void AssertValid()
  {
    MapRealizer.Realize(Editor, Catalog, CnfLevelGeneration.Default.Style);
    IssueAssert.Clean(new MapValidator(Context.Map, CnfValidMapOpt.Default with { MaxIssuesPerCode = 0 }, Catalog).Validate());
  }
}
