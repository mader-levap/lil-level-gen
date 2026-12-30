using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using static LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder.PlaceholderFurnishing;
using static LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder.PlaceholderRoom;
using static LostInLimbo.LevelGen.Support.DebugCatalog.DebugItems;
using static LostInLimbo.LevelGen.Support.DebugCatalog.DebugOpenings;
using static LostInLimbo.LevelGen.Support.DebugCatalog.DebugStructure;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Placeholder;

/// <summary>
/// Tests the placeholder room's entities: types, spawn, door clearance, lights, props, surface items and their placement rules.
/// </summary>
public sealed class PlaceholderFurnishingTests
{
  #region Helpers

  /// <summary>Seeds swept by most tests.</summary>
  private static readonly long[] Seeds = Enumerable.Range(0, 20).Select(seed => (long)seed).ToArray();

  /// <summary>Tolerance of vector comparisons.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>Book of the debug catalog: lying, or standing on its bottom edge. Things pile on a lying one.</summary>
  private static readonly ItemDef Book = new(DebugKeys.Book, EnItemPlacement.OnSurface);

  /// <summary>Vase of the debug catalog, upright only.</summary>
  private static readonly ItemDef Vase = new(DebugKeys.Vase, EnItemPlacement.OnSurface);

  /// <summary>Items the debug catalog has for surfaces.</summary>
  private static readonly IReadOnlyList<ItemDef> SurfaceItems = PlaceholderFurnishing.SurfaceItems(DebugThemeCatalog.Shared);

  /// <summary>Every item a room made from the debug catalog can have.</summary>
  private static readonly IReadOnlyList<ItemDef> Items = [.. PlaceholderFurnishing.Items, .. SurfaceItems];

  /// <summary>The debug catalog with other assets.</summary>
  /// <param name="change">Changes the assets, by key.</param>
  private static ThmCatalog CatalogWith(Action<Dictionary<string, ThmAsset>> change)
  {
    var shared = DebugThemeCatalog.Shared;
    var assets = shared.Assets.Assets.ToDictionary(entry => entry.Key, entry => entry.Value);
    change(assets);
    return ThmCatalog.Create(shared.Assets with { Assets = assets }, shared.Degeneration, shared.Themes.Values);
  }

  /// <summary>A completed placeholder world for a world seed.</summary>
  private static LilWorld CompletedWorld(long seed)
  {
    var world = MapRunHelpers.NewWorld();
    var generator = new MapGenerator(CnfLevelGeneration.Default with { General = new CnfGeneral { Seed = seed } }, world,
      new MapBuilderPlaceholder(), name => MapBuilderRegistry.TryGet(name, out var builder) ? builder : null);
    MapRunHelpers.RunToCompletion(generator);
    return world;
  }

  /// <summary>The room box: bounds of the <c>inside</c> area (id 2).</summary>
  private static LilBox Room(LilMap map) => map.Areas[1].Bounds!.Value; // The inside area always owns its room.

  /// <summary>
  /// A hand-made room of sizeX × sizeY × 3 cells at the origin, built by <see cref="PlaceholderRoom.Build"/> with its
  /// door reserved (<see cref="PlaceholderFurnishing.Reserve"/>), changed by <paramref name="beforeFurnish"/>, then
  /// furnished.
  /// </summary>
  private static (LilMap Map, RoomLayout Layout) FurnishedRoom(int sizeX, int sizeY, long seed,
    Action<LevelMapEditor, RoomLayout>? beforeFurnish = null, LilPoint origin = default, ThmCatalog? catalog = null)
  {
    var map = new LilMap();
    var context = new MapBuildContext(map, CnfLevelGeneration.Default, new LilStats(), seed, catalog ?? DebugThemeCatalog.Shared);
    var editor = context.Editor;
    var spaceId = editor.AddSpace();
    var areaId = editor.AddArea(new LilAreaSpec { SpaceId = spaceId, Tags = [MapBuilderPlaceholder.InsideTag] });
    editor.FillOwners(spaceId, new LilBox(origin, new LilPoint(sizeX, sizeY, MapBuilderPlaceholder.InsideHeight)), areaId);
    var inside = map.Areas[areaId - 1];
    var layout = PlaceholderRoom.Build(context, inside);
    PlaceholderFurnishing.Reserve(context, inside, layout);
    beforeFurnish?.Invoke(editor, layout);
    PlaceholderFurnishing.Furnish(context, inside);
    return (map, layout);
  }

  /// <summary>Key prefix of the path reservation types.</summary>
  private static readonly string PathKeyPrefix = DebugKeys.EntityPrefix + PathKeeper.KeyPrefix;

  /// <summary>Type key of an entity.</summary>
  private static string KeyOf(LilMap map, LilEntity entity) => map.Strings[map.EntityTypes[entity.Type].Key];

  /// <summary>Whether an entity is a path reservation (these have no item definition).</summary>
  private static bool IsPath(LilMap map, LilEntity entity) => KeyOf(map, entity).StartsWith(PathKeyPrefix, StringComparison.Ordinal);

  /// <summary>Live entities other than reservations.</summary>
  private static List<LilEntity> Entities(LilMap map) => map.Entities.Where(entity => !entity.Removed && entity.Kind != EnEntityKind.Reserve).ToList();

  /// <summary>Live reservations whose type key starts with a text.</summary>
  private static List<LilEntity> Reservations(LilMap map, string keyStart) =>
    map.Entities.Where(entity => !entity.Removed && entity.Kind == EnEntityKind.Reserve && KeyOf(map, entity).StartsWith(keyStart, StringComparison.Ordinal)).ToList();

  /// <summary>Start of the type keys of the reservations beside doors.</summary>
  private const string DoorClearanceStart = "reserve.clearance.opening.";

  /// <summary>Start of the type keys of the reservations beside an item, or beside any.</summary>
  private static string ItemClearanceStart(string itemKey = DebugKeys.EntityPrefix) => "reserve.clearance." + itemKey;

  /// <summary>Entity types of the items, by their key.</summary>
  private static readonly Dictionary<string, LilEntityType> Types = ItemTypes();

  /// <summary>Entity type of an item.</summary>
  private static LilEntityType TypeOf(ItemDef item) => Types[item.Key];

  /// <summary>Add every item's type to an empty map.</summary>
  private static Dictionary<string, LilEntityType> ItemTypes()
  {
    var map = new LilMap();
    var editor = new LevelMapEditor(map, 0);
    return Items.ToDictionary(item => item.Key, item => map.EntityTypes[CatalogEntries.AddEntityType(editor, DebugThemeCatalog.Shared, item.Key)]);
  }

  /// <summary>Live path reservations.</summary>
  private static List<LilEntity> Paths(LilMap map) => map.Entities.Where(entity => !entity.Removed && IsPath(map, entity)).ToList();

  /// <summary>The item definition of an entity, by its type key.</summary>
  private static ItemDef ItemOf(LilMap map, LilEntity entity)
  {
    var key = map.Strings[map.EntityTypes[entity.Type].Key];
    return Items.Single(item => item.Key == key);
  }

  /// <summary>Live entities of an item (by type key, so entities of other types are fine).</summary>
  private static List<LilEntity> EntitiesOf(LilMap map, params ItemDef[] items) =>
    Entities(map).Where(entity => items.Any(item => item.Key == map.Strings[map.EntityTypes[entity.Type].Key])).ToList();

  /// <summary>Footprint of an entity.</summary>
  private static LilBox Footprint(LilMap map, LilEntity entity) => EntityFootprint.Cells(entity, map.EntityTypes[entity.Type]);

  /// <summary>Asserts no live non-reservation entity claiming <see cref="EnOccupancy.Body"/> reaches the cells.</summary>
  private static void AssertNoBodyIn(LilMap map, LilBox cells, string what)
  {
    foreach (var entity in Entities(map)
      .Where(entity => entity.Kind != EnEntityKind.Reserve && (map.EntityTypes[entity.Type].Occupancy & EnOccupancy.Body) != 0))
      Assert.False(Footprint(map, entity).Cells().Any(cells.Contains),
        $"{what} {cells} is reached by {ItemOf(map, entity).Key} (footprint {Footprint(map, entity)}).");
  }

  /// <summary>Whether two vectors are equal within <see cref="Tolerance"/>.</summary>
  private static bool Near(Vector3 a, Vector3 b) => Vector3.Distance(a, b) <= Tolerance;

  /// <summary>Unit normal pointing into the room from the wall a mount faces.</summary>
  private static Vector3 InwardNormal(EnMount mount) => mount switch
  {
    EnMount.XMinus => Vector3.UnitX,
    EnMount.XPlus => -Vector3.UnitX,
    EnMount.YMinus => Vector3.UnitY,
    EnMount.YPlus => -Vector3.UnitY,
    _ => throw new ArgumentOutOfRangeException(nameof(mount), mount, "Not a wall mount."),
  };

  /// <summary>Whether a rotation is a quarter turn about Z.</summary>
  private static bool IsQuarterTurn(Quaternion rotation)
  {
    var forward = Vector3.Transform(Vector3.UnitY, rotation);
    return Near(Vector3.Transform(Vector3.UnitZ, rotation), Vector3.UnitZ)
      && new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY }.Any(axis => Near(forward, axis));
  }

  #endregion

  #region Types

  /// <summary>The debug entity types: keys, boxes, occupancy, surfaces and rest faces.</summary>
  public sealed class TypeTests
  {
    [Fact]
    public void Types_AreTheDebugEntries()
    {
      // Arrange: A completed map.
      var map = CompletedWorld(0).Map;

      // Act: The entity types that aren't reservations, by key.
      var types = map.EntityTypes.Skip(1).Where(type => !map.Strings[type.Key].Contains("reserve.", StringComparison.Ordinal))
        .ToDictionary(type => map.Strings[type.Key]);

      // Assert: Exactly the items, with the boxes, occupancy and surfaces of their assets.
      Assert.True(types.Count == Items.Count, $"Types: {string.Join(", ", types.Keys)}.");
      foreach (var item in Items)
      {
        Assert.True(types.TryGetValue(item.Key, out var type), $"Missing type {item.Key}.");
        var asset = DebugThemeCatalog.Shared.Assets.Assets[item.Key];
        Assert.True((type!.Box, type.Occupancy) == (asset.Box, asset.Occupancy),
          $"{item.Key}: {type.Box} {type.Occupancy}.");
        Assert.True(type.Surfaces.Select(surface => (surface.Min, surface.Max, surface.Face)).SequenceEqual(asset.Surfaces.Select(surface => (surface.Min, surface.Max, surface.Face))),
          $"{item.Key}: surfaces {string.Join(", ", type.Surfaces)}.");
      }
    }

    [Fact]
    public void StackingData_OnlySupportsHaveSurfaces_OnlySurfaceItemsRest()
    {
      // Arrange/Act/Assert: The table has its top; the bookcase four 0.4 m compartments and its top; the book its cover,
      // offered while it lies; only surface items may be carried (book lying or on its edge, vase upright).
      Assert.True(TypeOf(Table).Surfaces.Count == 1 && TypeOf(Table).Surfaces[0].IsOpenAbove &&
        TypeOf(Table).Surfaces[0].Min.Z == TypeOf(Table).Box.Max.Z, "Table top.");
      Assert.True(TypeOf(Bookcase).Surfaces.Count == 5
        && TypeOf(Bookcase).Surfaces.Take(4).All(surface => MathF.Abs(surface.Max.Z - surface.Min.Z - CompartmentHeight) <= Tolerance)
        && TypeOf(Bookcase).Surfaces[4].IsOpenAbove && TypeOf(Bookcase).Surfaces[4].Min.Z == TypeOf(Bookcase).Box.Max.Z, "Bookcase compartments and top.");
      Assert.True(TypeOf(Book).Surfaces.Count == 1 && TypeOf(Book).Surfaces[0].IsOpenAbove && TypeOf(Book).Surfaces[0].Face == EnRestFaces.Bottom
        && TypeOf(Book).Surfaces[0].Min.Z == TypeOf(Book).Box.Max.Z, "Book cover.");
      Assert.True(Items.Except([Table, Bookcase, Book]).All(item => TypeOf(item).Surfaces.Count == 0), "Only the table, the bookcase and the book have surfaces.");
      Assert.True((TypeOf(Book).RestFaces, TypeOf(Vase).RestFaces) == (EnRestFaces.Bottom | EnRestFaces.XMinus, EnRestFaces.Bottom), "Rest faces of book and vase.");
      Assert.True(Items.Except(SurfaceItems).All(item => TypeOf(item).RestFaces == EnRestFaces.None), "Only surface items may be carried.");
      Assert.True(SurfaceItems.All(item => item.Placement == EnItemPlacement.OnSurface), "Surface items are placed on surfaces.");
    }

    [Fact]
    public void Boxes_FollowPivotRules()
    {
      // Arrange/Act/Assert: Floor items pivot at the bottom center, wall items at the back center, the ceiling lamp at the
      // top center.
      Assert.True((TypeOf(Table).Box.Min, TypeOf(Table).Box.Max) == (new Vector3(-0.8f, -0.4f, 0), new Vector3(0.8f, 0.4f, 0.75f)), "Table box.");
      Assert.True((TypeOf(Painting).Box.Min, TypeOf(Painting).Box.Max) == (new Vector3(-0.4f, 0, -0.3f), new Vector3(0.4f, 0.05f, 0.3f)), "Painting box.");
      Assert.True((TypeOf(LampCeiling).Box.Min, TypeOf(LampCeiling).Box.Max) == (new Vector3(-0.25f, -0.25f, -0.4f), new Vector3(0.25f, 0.25f, 0)),
        "Ceiling lamp box.");
      Assert.True(Items.All(item => item.Key.StartsWith("debug.ent.", StringComparison.Ordinal)), "Every key has the debug prefix.");
    }
  }

  #endregion

  #region Spawn

  /// <summary>The spawn: its cell nearest the center, its facing, and its fallbacks.</summary>
  public sealed class SpawnTests
  {
    [Fact]
    public void Spawn_IsOnTheFreeCellNearestTheCenter()
    {
      var offCenter = 0;
      foreach (var seed in SweepSeeds.Until(Seeds.Length, 1000, () => offCenter > 0))
      {
        // Arrange: A completed map.
        var world = CompletedWorld(seed);
        var map = world.Map;
        var room = Room(map);

        // Act: The spawn entities.
        var spawns = Entities(map).Where(entity => entity.Kind == EnEntityKind.Spawn).ToList();

        // Assert: One spawn.start on the floor, at the center of its cell.
        var spawn = Assert.Single(spawns);
        var cell = spawn.Anchor;
        Assert.True(ItemOf(map, spawn) == Spawn, $"Seed {seed}: spawn type {ItemOf(map, spawn).Key}.");
        Assert.True(room.Contains(cell) && cell.Z == room.Min.Z, $"Seed {seed}: anchor {cell} not on the floor of room {room}.");
        Assert.True(Near(spawn.Position, new Vector3(cell.X + 0.5f, cell.Y + 0.5f, cell.Z)) && spawn.Mount == EnMount.Floor,
          $"Seed {seed}: position {spawn.Position}, mount {spawn.Mount}.");

        // Assert: Every floor cell before it (nearer the center, then (Y, X)) refuses even the unturned spawn (the
        // fallback facing) without the spawn there; whatever blocked it then blocks it still, since the spawn is placed
        // before anything but reservations.
        var center = new LilPoint(room.Min.X + (room.Size.X - 1) / 2, room.Min.Y + (room.Size.Y - 1) / 2, room.Min.Z);
        var copy = WorldCopy.Copy(world)!;
        var editor = new LevelMapEditor(copy.Map, seed);
        editor.RemoveEntity(spawn.Id);
        var before =
          from y in Enumerable.Range(room.Min.Y, room.Size.Y)
          from x in Enumerable.Range(room.Min.X, room.Size.X)
          let other = new LilPoint(x, y, room.Min.Z)
          orderby Math.Abs(x - center.X) + Math.Abs(y - center.Y), y, x
          select other;
        foreach (var other in before.TakeWhile(other => other != cell))
        {
          var spec = new LilEntitySpec
          {
            Kind = spawn.Kind, Type = spawn.Type, SpaceId = spawn.SpaceId, Position = new Vector3(other.X + 0.5f, other.Y + 0.5f, other.Z),
            Rotation = Quaternion.Identity, Anchor = other, Mount = EnMount.Floor,
          };
          Assert.True(editor.FindEntityConflicts(spec).Count > 0, $"Seed {seed}: spawn at {cell}, but {other} (center {center}) is free.");
        }
        if (cell != center) offCenter++;
      }

      // Assert: The seeds include a room whose path crosses the center, so the rule is exercised.
      Assert.True(offCenter > 0, "No seed moved the spawn off the center cell.");
    }

    [Fact]
    public void Spawn_IsAlwaysPlaced_InEveryRoomSize_WithFloorToSpare()
    {
      var (leastFree, worst) = (int.MaxValue, "");
      for (var sizeX = MapBuilderPlaceholder.InsideMinSize; sizeX <= MapBuilderPlaceholder.InsideMaxSize; sizeX++)
      {
        for (var sizeY = MapBuilderPlaceholder.InsideMinSize; sizeY <= MapBuilderPlaceholder.InsideMaxSize; sizeY++)
        {
          foreach (var seed in Enumerable.Range(0, 40))
          {
            // Arrange/Act: A furnished hand-made room; before furnishing, count the floor cells no reservation covers and no
            // window in the thick wall or with a curtain is above.
            var free = 0;
            var (map, layout) = FurnishedRoom(sizeX, sizeY, seed, (editor, layout) =>
            {
              var reserved = editor.Map.Entities.Where(entity => !entity.Removed && entity.Kind == EnEntityKind.Reserve)
                .SelectMany(entity => Footprint(editor.Map, entity).Cells()).Where(cell => cell.Z == layout.Room.Min.Z).ToHashSet();
              reserved.UnionWith(CellsUnderDeepWindows(editor.Map, layout));
              free = sizeX * sizeY - reserved.Count;
            });
            var what = $"{sizeX} × {sizeY}, seed {seed}";

            // Assert: Exactly one spawn, on the room's floor.
            var spawn = Assert.Single(Entities(map), entity => entity.Kind == EnEntityKind.Spawn);
            Assert.True(layout.Room.Contains(spawn.Anchor) && spawn.Anchor.Z == layout.Room.Min.Z, $"{what}: spawn at {spawn.Anchor}.");
            if (free < leastFree) (leastFree, worst) = (free, what);
          }
        }
      }

      // Assert: Even the most crowded room leaves a good part of its floor to the spawn.
      Assert.True(leastFree >= MinFreeFloorCells, $"Only {leastFree} floor cells free ({worst}).");
    }

    /// <summary>
    /// The floor cells under windows that reach far into the room: those in the thick wall, which pushes the spawn to the
    /// window's frame, and those with a curtain.
    /// </summary>
    private static IEnumerable<LilPoint> CellsUnderDeepWindows(LilMap map, RoomLayout layout) =>
      map.Openings.Where(opening => !opening.Removed && opening.Kind == EnOpeningKind.Window
          && (opening.DressingBack != 0 || (opening.Rect.Axis == layout.ThickWall.Axis && opening.Rect.Plane == layout.ThickWall.Plane)))
        .SelectMany(opening => opening.Rect.GetCells(opening.Front.Opposite()).Cells().Select(cell => cell with { Z = layout.Room.Min.Z }));

    [Fact]
    public void Spawn_Unturned_FitsEveryFloorCellFreeOfReservations_ExceptUnderDeepWindows()
    {
      foreach (var (sizeX, sizeY) in new[] { (4, 4), (4, 7), (5, 5), (7, 7), (8, 8) })
      {
        foreach (var seed in Enumerable.Range(0, 20))
        {
          // Arrange: A furnished room; an editor over it with everything but the reservations removed (the state the
          // spawn is placed in).
          var (map, layout) = FurnishedRoom(sizeX, sizeY, seed);
          var spawn = Entities(map).Single(entity => entity.Kind == EnEntityKind.Spawn);
          var editor = new LevelMapEditor(map, seed);
          foreach (var entity in map.Entities.Where(entity => !entity.Removed && entity.Kind != EnEntityKind.Reserve && entity.Support == 0).ToList())
            if (!entity.Removed) editor.RemoveEntity(entity.Id);
          var reserved = map.Entities.Where(entity => !entity.Removed).SelectMany(entity => Footprint(map, entity).Cells()).ToHashSet();
          var floor = new LilBox(layout.Room.Min, new LilPoint(layout.Room.Size.X, layout.Room.Size.Y, 1));

          var underWindows = CellsUnderDeepWindows(map, layout).ToHashSet();

          foreach (var cell in floor.Cells().Where(cell => !reserved.Contains(cell)))
          {
            // Act: Ask about the unturned spawn (the fallback facing) on the cell, as when the spawn is placed.
            var spec = new LilEntitySpec
            {
              Kind = EnEntityKind.Spawn, Type = spawn.Type, SpaceId = spawn.SpaceId, Position = new Vector3(cell.X + 0.5f, cell.Y + 0.5f, cell.Z),
              Anchor = cell, Mount = EnMount.Floor, Rotation = Quaternion.Identity,
            };
            var conflicts = editor.FindEntityConflicts(spec);

            if (underWindows.Contains(cell))
            {
              // Assert: Refused for the window alone.
              Assert.True(conflicts.Count == 1 && conflicts[0].Code == EnIssueCode.MapEntityBlocksOpening,
                $"{sizeX} × {sizeY}, seed {seed}, {cell} under a window: {string.Join("; ", conflicts.Select(issue => issue.Message))}");
              continue;
            }

            // Assert: It fits, so with the free cells of the sweep test the spawn is always placed. (Turned 45°, it often
            // doesn't: beside a wall it claims the wall's face, refused under a window.)
            Assert.True(conflicts.Count == 0,
              $"{sizeX} × {sizeY}, seed {seed}, {cell}: {string.Join("; ", conflicts.Select(issue => issue.Message))}");
          }
        }
      }
    }

    /// <summary>
    /// <see cref="TestMaps.Paths"/> with a spawn type, a window in the south wall over cell (3, 0, 0), and every floor
    /// cell reserved except <paramref name="free"/>. Its walls are as thick as the placeholder's ordinary ones, not 0.2 m,
    /// which would bring the window within contact distance of a spawn facing north.
    /// </summary>
    private static (LevelMapEditor Editor, LilEntitySpec Spawn) SpawnRoom(params LilPoint[] free)
    {
      var editor = TestMaps.Paths.CreateEditor();
      SetWallThickness(editor, DebugStructure.WallThickness);
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = TestMaps.Paths.Space, Rect = new LilFaceRect(EnDimension.Y, 0, 3, 0, 1, 1), Kind = EnOpeningKind.Window,
      });
      var reserve = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.reserve.cell", Box = new(new Vector3(-0.35f, -0.35f, 0.15f), new Vector3(0.35f, 0.35f, 0.85f)), Occupancy = EnOccupancy.Body,
      });
      foreach (var cell in SpawnRoomBox.Cells().Where(cell => cell.Z == 0 && !free.Contains(cell)))
      {
        editor.AddEntity(new LilEntitySpec
        {
          Kind = EnEntityKind.Reserve, Type = reserve, SpaceId = TestMaps.Paths.Space, Position = new Vector3(cell.X + 0.5f, cell.Y + 0.5f, 0f),
          Anchor = cell, Rotation = Quaternion.Identity,
        });
      }
      var type = editor.AddEntityType(new LilEntityTypeSpec { Key = Spawn.Key, Box = TypeOf(Spawn).Box, Occupancy = TypeOf(Spawn).Occupancy });
      var spec = new LilEntitySpec
      {
        Kind = EnEntityKind.Spawn, Type = type, SpaceId = TestMaps.Paths.Space, Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4),
      };
      return (editor, spec);
    }

    /// <summary>Make all walls of the map this thick, meters.</summary>
    private static void SetWallThickness(LevelMapEditor editor, float thickness)
    {
      foreach (var type in editor.Map.BoundaryTypes.Where(type => type.Kind == EnBoundaryKind.Wall)) type.Thickness = thickness;
    }

    /// <summary>The room box of <see cref="TestMaps.Paths"/>.</summary>
    private static readonly LilBox SpawnRoomBox =
      TestMaps.Box(0, 0, 0, TestMaps.Paths.SizeX - 1, TestMaps.Paths.SizeY - 1, TestMaps.Paths.SizeZ - 1);

    [Fact]
    public void PlaceSpawn_WithTheCenterFree_KeepsTheDrawnFacing()
    {
      // Arrange: Only the center cell free.
      var center = new LilPoint(3, 2, 0);
      var (editor, spawn) = SpawnRoom(center);

      // Act: Place the spawn turned 45°.
      var id = PlaceSpawn(editor, spawn, SpawnRoomBox);

      // Assert: On the center cell, at its center, turned as drawn.
      var placed = editor.Map.Entities[id - 1];
      Assert.True(placed.Anchor == center && Near(placed.Position, new Vector3(3.5f, 2.5f, 0f)) && placed.Rotation == spawn.Rotation,
        $"Spawn at {placed.Anchor} ({placed.Position}), rotation {placed.Rotation}.");
    }

    [Fact]
    public void PlaceSpawn_UnderAWindow_FallsBackToFacingNorth_OnTheSameCell()
    {
      // Arrange: Only the cell under the window free (2 cells from the center), and an inner cell farther away (3 cells)
      // where the turned spawn would fit.
      var (window, far) = (new LilPoint(3, 0, 0), new LilPoint(1, 3, 0));
      var (editor, spawn) = SpawnRoom(window, far);
      var turned = spawn with { Position = new Vector3(3.5f, 0.5f, 0f), Anchor = window, Mount = EnMount.Floor };
      Assert.True(editor.FindEntityConflicts(turned).Count > 0, "Turned 45°, the spawn should reach the window's face.");

      // Act: Place the spawn turned 45°.
      var id = PlaceSpawn(editor, spawn, SpawnRoomBox);

      // Assert: It stays on the nearest free cell, facing north, rather than moving away to keep its facing.
      var placed = editor.Map.Entities[id - 1];
      Assert.True(placed.Anchor == window && placed.Rotation == Quaternion.Identity, $"Spawn at {placed.Anchor}, rotation {placed.Rotation}.");
    }

    [Fact]
    public void PlaceSpawn_UnderAWindowInAThickWall_TakesTheNextCell()
    {
      // Arrange: Only the cell under the window free, and an inner cell farther away; the wall pushes the spawn to the window.
      var (window, far) = (new LilPoint(3, 0, 0), new LilPoint(1, 3, 0));
      var (editor, spawn) = SpawnRoom(window, far);
      SetWallThickness(editor, DebugStructure.ThickWallThickness);

      // Act: Place the spawn turned 45°.
      var id = PlaceSpawn(editor, spawn, SpawnRoomBox);

      // Assert: No facing fits under the window, so it stands on the other cell, turned as drawn.
      var placed = editor.Map.Entities[id - 1];
      Assert.True(placed.Anchor == far && placed.Rotation == spawn.Rotation, $"Spawn at {placed.Anchor}, rotation {placed.Rotation}.");
    }

    [Fact]
    public void PlaceSpawn_WithNoFreeCell_ThrowsInvalidOperationException()
    {
      // Arrange: Every floor cell reserved.
      var (editor, spawn) = SpawnRoom();

      // Act/Assert: Placing the spawn throws.
      Assert.Throws<InvalidOperationException>(() => PlaceSpawn(editor, spawn, SpawnRoomBox));
    }

    /// <summary>Fewest floor cells the reservations must leave free in any room (a margin, well above the one the spawn needs).</summary>
    private const int MinFreeFloorCells = 6;

    [Fact]
    public void Spawn_FacesACompassDirection_AndStaysInItsCell()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: A completed map and its spawn.
        var map = CompletedWorld(seed).Map;
        var spawn = Entities(map).Single(entity => entity.Kind == EnEntityKind.Spawn);

        // Act: Its facing and footprint.
        var facing = SpawnFacingIndex(spawn.Rotation);
        var footprint = Footprint(map, spawn);

        // Assert: Z stays up, +Y maps onto one of the 8 compass directions; the footprint is the anchor cell alone.
        Assert.True(facing >= 0, $"Seed {seed}: rotation {spawn.Rotation} is not a compass direction.");
        Assert.True(footprint.Min == spawn.Anchor && footprint.Size.X == 1 && footprint.Size.Y == 1,
          $"Seed {seed}: footprint {footprint}, anchor {spawn.Anchor}.");
      }
    }

    [Fact]
    public void Spawn_Facing_CoversEveryDirectionAcrossSeeds()
    {
      // Arrange/Act: The spawn facing of many seeds.
      var facings = Enumerable.Range(0, 100)
        .Select(seed => SpawnFacingIndex(Entities(CompletedWorld(seed).Map).Single(entity => entity.Kind == EnEntityKind.Spawn).Rotation))
        .ToHashSet();

      // Assert: Every direction appears.
      Assert.True(facings.SetEquals(Enumerable.Range(0, SpawnFacings)), $"Facings seen: {string.Join(", ", facings.OrderBy(facing => facing))}.");
    }

    /// <summary>Index (steps of 360° / <see cref="SpawnFacings"/> counterclockwise from +Y) of a facing about Z; −1 if the rotation is none.</summary>
    private static int SpawnFacingIndex(Quaternion rotation)
    {
      if (!Near(Vector3.Transform(Vector3.UnitZ, rotation), Vector3.UnitZ)) return -1;
      var forward = Vector3.Transform(Vector3.UnitY, rotation);
      for (var index = 0; index < SpawnFacings; index++)
      {
        var angle = index * 2 * MathF.PI / SpawnFacings;
        if (Near(forward, new Vector3(-MathF.Sin(angle), MathF.Cos(angle), 0))) return index;
      }
      return -1;
    }
  }

  #endregion

  #region Door clearance

  /// <summary>Reservations in front of doors, climbs, wardrobes and bookcases, and their links.</summary>
  public sealed class ClearanceTests
  {
    [Fact]
    public void DoorClearance_IsReservedAndHoldsNoOtherBody()
    {
      foreach (var seed in Enumerable.Range(0, 50))
      {
        // Arrange: A completed map, and per door the two cells on each side of it.
        var map = CompletedWorld(seed).Map;
        var doors = map.Openings.Where(opening => !opening.Removed && opening.Kind == EnOpeningKind.Doorway).ToList();
        var expected = doors.SelectMany(door => new[] { door.Rect.GetCells(EnFaceSide.A), door.Rect.GetCells(EnFaceSide.B) }).ToList();

        // Act: The door clearances, and those bound to each door.
        var reserves = Reservations(map, DoorClearanceStart);
        var bound = doors.Select(door => LevelMapQueries.GetLinks(map, LilMapObjectRef.Opening(door.Id))
          .Where(link => link.Kind == EnObjectLinkKind.Bound).Select(link => Footprint(map, map.Entities[link.B.Id - 1])).ToHashSet()).ToList();

        // Assert: One per door and side, covering exactly those cells and bound to its door; no other body's footprint reaches them.
        Assert.True(reserves.Count == expected.Count, $"Seed {seed}: {reserves.Count} door clearances for {doors.Count} doors.");
        var footprints = reserves.Select(reserve => Footprint(map, reserve)).ToHashSet();
        Assert.True(footprints.SetEquals(expected), $"Seed {seed}: footprints {string.Join(", ", footprints)}, expected {string.Join(", ", expected)}.");
        for (var index = 0; index < doors.Count; index++)
          Assert.True(bound[index].SetEquals(expected.Skip(2 * index).Take(2)), $"Seed {seed}: door {doors[index].Rect} is bound to {string.Join(", ", bound[index])}.");
        foreach (var box in expected) AssertNoBodyIn(map, box, $"Seed {seed}: the door clearance at {box}");
      }
    }

    [Fact]
    public void RemovingDoor_RemovesItsClearances()
    {
      // Arrange: A completed map, its door and a fresh editor.
      var map = CompletedWorld(0).Map;
      var door = map.Openings.First(opening => opening.Kind == EnOpeningKind.Doorway);
      var reserves = LevelMapQueries.GetLinks(map, LilMapObjectRef.Opening(door.Id)).Select(link => link.B).ToList();

      // Act: Remove the door.
      var removed = new LevelMapEditor(map, 0).RemoveOpening(door.Id);

      // Assert: The door and both clearances are gone, nothing else.
      Assert.True(reserves.Count == 2, $"{reserves.Count} clearances.");
      Assert.True(removed.ToHashSet().SetEquals(reserves.Append(LilMapObjectRef.Opening(door.Id))), $"Removed: {string.Join(", ", removed)}.");
    }

    [Fact]
    public void ClimbClearance_CoversTheClimbAndTheStairsLanding_IsBoundToIt_AndHoldsNothingElse()
    {
      var climbs = new HashSet<EnFeatureKind>();
      foreach (var seed in Enumerable.Range(0, 100))
      {
        // Arrange: A completed map and its climb.
        var map = CompletedWorld(seed).Map;
        var room = Room(map);
        var climb = map.Features.SingleOrDefault(feature => !feature.Removed);
        var reserves = Reservations(map, StairsClearance.Key).Concat(Reservations(map, LadderClearance.Key)).ToList();
        if (climb is null)
        {
          Assert.True(reserves.Count == 0, $"Seed {seed}: a climb clearance without a climb.");
          continue;
        }
        climbs.Add(climb.Kind);

        // Act: The climb's room cells, plus for stairs the landing before the near end. A ladder is thin and stands
        // against its cell's wall side, so its own column is enough (the path keeps its approach clear).
        var cells = new LilBox(climb.Box.Min, new LilPoint(climb.Box.Size.X, climb.Box.Size.Y, room.Size.Z));
        var expected = cells;
        if (climb.Kind == EnFeatureKind.Stairs)
        {
          var (dx, dy) = climb.Direction!.Value.GetOffset();
          var lower = StairRules.Ends(climb.Box, climb.Direction!.Value, climb.Shape).Lower.Min;
          var landing = new LilPoint(lower.X - dx, lower.Y - dy, lower.Z);
          var min = new LilPoint(Math.Min(cells.Min.X, landing.X), Math.Min(cells.Min.Y, landing.Y), cells.Min.Z);
          var max = new LilPoint(Math.Max(cells.Max.X, landing.X + 1), Math.Max(cells.Max.Y, landing.Y + 1), cells.Max.Z);
          expected = new LilBox(min, new LilPoint(max.X - min.X, max.Y - min.Y, max.Z - min.Z));
        }

        // Assert: One clearance of the climb's kind, footprint exactly those cells, bound to the climb.
        var reserve = Assert.Single(reserves);
        var key = climb.Kind == EnFeatureKind.Stairs ? StairsClearance.Key : LadderClearance.Key;
        Assert.True(KeyOf(map, reserve) == key, $"Seed {seed}: clearance {KeyOf(map, reserve)} for a {climb.Kind}.");
        Assert.True(Footprint(map, reserve) == expected, $"Seed {seed}: footprint {Footprint(map, reserve)}, expected {expected}.");
        var links = LevelMapQueries.GetLinks(map, LilMapObjectRef.Entity(reserve.Id));
        Assert.True(links.Count == 1 && links[0].Kind == EnObjectLinkKind.Bound
          && new[] { links[0].A, links[0].B }.Contains(LilMapObjectRef.Feature(climb.Id)), $"Seed {seed}: clearance links {string.Join(", ", links)}.");

        // Assert: No other entity, body or surface, reaches those cells.
        foreach (var entity in Entities(map).Where(entity => entity.Kind != EnEntityKind.Reserve))
          Assert.False(Footprint(map, entity).Cells().Any(expected.Contains),
            $"Seed {seed}: the {climb.Kind} clearance {expected} is reached by {ItemOf(map, entity).Key} (footprint {Footprint(map, entity)}).");
      }

      // Assert: Both kinds were seen.
      Assert.True(climbs.SetEquals([EnFeatureKind.Stairs, EnFeatureKind.Ladder]), $"Climbs seen: {string.Join(", ", climbs)}.");
    }

    [Theory]
    [InlineData(DebugKeys.Wardrobe)]
    [InlineData(DebugKeys.Bookcase)]
    public void ItemWithClearance_HasFrontClearance(string key)
    {
      var item = Items.Single(candidate => candidate.Key == key);
      var found = 0;
      foreach (var seed in Enumerable.Range(0, 100))
      {
        // Arrange: A completed map.
        var map = CompletedWorld(seed).Map;

        // Act: Its items (wardrobes or bookcases) and their clearances.
        var placed = EntitiesOf(map, item);
        var clearances = Reservations(map, ItemClearanceStart(key));
        found += placed.Count;

        // Assert: One clearance per item, covering the two cells in front of it (rows 0–1), free of bodies. Two
        // items in an L may share their front cell; each then has its own clearance there.
        Assert.True(clearances.Count == placed.Count, $"Seed {seed}: {placed.Count} {key}s, {clearances.Count} clearances.");
        Assert.True(clearances.All(entity => entity is { Kind: EnEntityKind.Reserve, Mount: EnMount.None }),
          $"Seed {seed}: a clearance is no unmounted reservation.");
        var fronts = placed.Select(wardrobe =>
        {
          var forward = Vector3.Transform(Vector3.UnitY, wardrobe.Rotation);
          var front = new LilPoint(wardrobe.Anchor.X + (int)MathF.Round(forward.X), wardrobe.Anchor.Y + (int)MathF.Round(forward.Y), wardrobe.Anchor.Z);
          return new LilBox(front, new LilPoint(1, 1, 2));
        }).OrderBy(box => box.ToString(), StringComparer.Ordinal).ToList();
        var footprints = clearances.Select(entity => Footprint(map, entity)).OrderBy(box => box.ToString(), StringComparer.Ordinal).ToList();
        Assert.True(fronts.SequenceEqual(footprints), $"Seed {seed}: fronts {string.Join(", ", fronts)}, clearances {string.Join(", ", footprints)}.");
        foreach (var front in fronts) AssertNoBodyIn(map, front, $"Seed {seed}: the {key} clearance");
      }

      // Assert: The seeds placed the item at all.
      Assert.True(found > 0, $"No seed placed a {key}.");
    }

    [Theory]
    [InlineData(DebugKeys.Wardrobe)]
    [InlineData(DebugKeys.Bookcase)]
    public void ItemWithClearance_IsBoundToItsOwnClearance(string key)
    {
      var item = Items.Single(candidate => candidate.Key == key);
      ItemDef[] withClearance = [Wardrobe, Bookcase];
      var found = 0;
      foreach (var seed in Enumerable.Range(0, 100))
      {
        // Arrange: A completed map.
        var map = CompletedWorld(seed).Map;

        foreach (var owner in EntitiesOf(map, item))
        {
          found++;

          // Act: The item's links.
          var links = LevelMapQueries.GetLinks(map, LilMapObjectRef.Entity(owner.Id));

          // Assert: Exactly one Bound link, item first, to its own clearance whose only link it is.
          Assert.True(links.Count == 1, $"Seed {seed}: {key} {owner.Id} has {links.Count} links.");
          var link = links[0];
          Assert.True(link.Kind == EnObjectLinkKind.Bound && link.A == LilMapObjectRef.Entity(owner.Id) && link.B.Kind == EnMapObjectKind.Entity,
            $"Seed {seed}: {key} {owner.Id} link {link}.");
          var clearance = map.Entities[link.B.Id - 1];
          Assert.True(KeyOf(map, clearance).StartsWith(ItemClearanceStart(key), StringComparison.Ordinal), $"Seed {seed}: {key} {owner.Id} is bound to entity {clearance.Id}, not its clearance.");
          Assert.True(LevelMapQueries.GetLinks(map, LilMapObjectRef.Entity(clearance.Id)).Count == 1,
            $"Seed {seed}: clearance {clearance.Id} has more than one link.");
        }

        // Assert: No other bound link between entities than those of items with clearances; the rest bind the climb and the doors.
        var bound = MapObjects.Live(map.ObjectLinks).Where(link => link.Kind == EnObjectLinkKind.Bound).ToList();
        var linked = bound.Count(link => link.A.Kind == EnMapObjectKind.Entity && link.B.Kind == EnMapObjectKind.Entity);
        Assert.True(linked == EntitiesOf(map, withClearance).Count,
          $"Seed {seed}: {linked} links for {EntitiesOf(map, withClearance).Count} items with clearances.");
        Assert.True(bound.Count - linked == bound.Count(link => link.A.Kind is EnMapObjectKind.Feature or EnMapObjectKind.Opening || link.B.Kind == EnMapObjectKind.Feature),
          $"Seed {seed}: a bound link joins neither two entities nor the climb nor a door.");
      }

      // Assert: The seeds placed the item at all.
      Assert.True(found > 0, $"No seed placed a {key}.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RemovingWardrobeOrItsClearance_RemovesBoth(bool removeWardrobe)
    {
      // Arrange: The first seed with a wardrobe, and a fresh editor on its map.
      var (seed, map) = Enumerable.Range(0, 100).Select(seed => (seed, CompletedWorld(seed).Map)).First(pair => EntitiesOf(pair.Map, Wardrobe).Count > 0);
      var wardrobe = EntitiesOf(map, Wardrobe)[0];
      var clearanceId = LevelMapQueries.GetLinks(map, LilMapObjectRef.Entity(wardrobe.Id))[0].B.Id;
      var editor = new LevelMapEditor(map, seed);

      // Act: Remove one end.
      var removed = editor.RemoveEntity(removeWardrobe ? wardrobe.Id : clearanceId);

      // Assert: Both are gone, nothing else.
      Assert.Equal(new[] { wardrobe.Id, clearanceId }.Order().Select(LilMapObjectRef.Entity), removed);
      Assert.True(map.Entities[clearanceId - 1].Removed && wardrobe.Removed, $"Seed {seed}: the wardrobe or its clearance is still live.");
    }
  }

  #endregion

  #region Walking paths

  /// <summary>Path reservations: they join the doors and the climb and hold no other body.</summary>
  public sealed class PathTests
  {
    [Fact]
    public void Paths_JoinEveryDoorAndTheClimbApproach()
    {
      var (joined, climbs) = (0, 0);
      foreach (var seed in Enumerable.Range(0, 60))
      {
        // Arrange: A furnished hand-made room; its targets are the doors' clearance cells and the climb's approach.
        var (map, layout) = FurnishedRoom(6 + seed % 3, 5 + seed % 2, seed);
        var targets = layout.Doors.Select(door => ClearanceCell(layout, door)).ToList();
        if (layout.Climb is { } climb)
        {
          targets.Add(climb.Approach);
          climbs++;
        }
        if (targets.Count < 2) continue;

        // Act: Walk from the first target over the floor cells the path reservations cover.
        var cells = Paths(map).SelectMany(path => Footprint(map, path).Cells().Where(cell => cell.Z == layout.Room.Min.Z)).ToHashSet();
        var reached = new HashSet<LilPoint> { targets[0] };
        var queue = new Queue<LilPoint>(reached);
        while (queue.Count > 0)
        {
          var cell = queue.Dequeue();
          foreach (var dir in new[] { EnDir.N, EnDir.E, EnDir.S, EnDir.W })
          {
            var (dx, dy) = dir.GetOffset();
            var next = new LilPoint(cell.X + dx, cell.Y + dy, cell.Z);
            if (cells.Contains(next) && reached.Add(next)) queue.Enqueue(next);
          }
        }

        // Assert: Every target is reached.
        var missed = targets.Where(target => !reached.Contains(target)).ToList();
        Assert.True(missed.Count == 0, $"Seed {seed}: targets {string.Join(", ", missed)} not joined; path cells {string.Join(", ", cells)}.");
        joined++;
      }

      // Assert: The sweep joined rooms, some with a climb.
      Assert.True(joined > 0 && climbs > 0, $"{joined} rooms joined, {climbs} with a climb.");
    }

    [Fact]
    public void Paths_HoldNoOtherBody()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: A completed map.
        var map = CompletedWorld(seed).Map;

        // Act/Assert: No body but a reservation reaches a path's cells.
        foreach (var path in Paths(map)) AssertNoBodyIn(map, Footprint(map, path), $"Seed {seed}: path {path.Id} ({KeyOf(map, path)})");
      }
    }

    [Fact]
    public void Paths_AreReservationsOfTheirSize()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: A completed map.
        var map = CompletedWorld(seed).Map;

        foreach (var path in Paths(map))
        {
          // Act: The footprint's size.
          var footprint = Footprint(map, path);
          var length = Math.Max(footprint.Size.X, footprint.Size.Y);

          // Assert: A one-cell-wide reservation whose key names its length and height.
          Assert.True(path.Kind == EnEntityKind.Reserve && Math.Min(footprint.Size.X, footprint.Size.Y) == 1
            && KeyOf(map, path) == PathKeeper.TypeKey(DebugKeys.EntityPrefix, length, footprint.Size.Z),
            $"Seed {seed}: {path.Kind} {KeyOf(map, path)} over {footprint}.");
        }
      }
    }
  }

  #endregion

  #region Lights

  /// <summary>Lamps: how many, their keys, and the fallback when no wall lamp fits.</summary>
  public sealed class LightTests
  {
    [Fact]
    public void Lights_AtLeastOneAndSecondHasDifferentKey()
    {
      var twoLights = 0;
      var keysSeen = new HashSet<ItemDef>();
      foreach (var seed in Enumerable.Range(0, 100))
      {
        // Arrange/Act: The lamps of a completed map.
        var map = CompletedWorld(seed).Map;
        var lamps = EntitiesOf(map, [.. Lamps]).Select(entity => ItemOf(map, entity)).ToList();

        // Assert: One or two lamps, with different keys.
        Assert.True(lamps.Count is 1 or 2, $"Seed {seed}: {lamps.Count} lamps.");
        Assert.True(lamps.Distinct().Count() == lamps.Count, $"Seed {seed}: lamps {string.Join(", ", lamps.Select(lamp => lamp.Key))}.");
        if (lamps.Count == 2) twoLights++;
        keysSeen.UnionWith(lamps);
      }

      // Assert: Over the seeds, some rooms have two lights and every lamp key appears.
      Assert.True(twoLights > 0, "No seed had a second light.");
      Assert.True(keysSeen.Count == Lamps.Count, $"Lamp keys seen: {string.Join(", ", keysSeen.Select(lamp => lamp.Key))}.");
    }

    [Fact]
    public void Lights_FallBackWhenChosenKeyCannotFit()
    {
      foreach (var seed in Enumerable.Range(0, 30))
      {
        // Arrange: A 4 × 4 room with a window on every free wall column of the window row, so no wall lamp fits.
        var (map, _) = FurnishedRoom(4, 4, seed, (editor, layout) =>
        {
          var space = editor.Map.Spaces[0];
          foreach (var column in WallColumns(layout.Room))
          {
            var wall = column.Wall;
            var z = layout.Room.Min.Z + WindowRow;
            var cell = wall.Axis == EnDimension.X ? new LilPoint(wall.Plane, column.U, z) : new LilPoint(column.U, wall.Plane, z);
            if (space.GetFace(new LilFaceRef(cell, wall.Axis)).Opening != 0) continue;
            editor.AddOpening(new LilOpeningSpec
            {
              SpaceId = space.Id, Rect = new LilFaceRect(wall.Axis, wall.Plane, column.U, z, 1, 1), Kind = EnOpeningKind.Window,
              Inset = new LilInset(WindowFrameWidth, WindowFrameWidth, WindowFrameWidth, WindowFrameWidth), PassableFrom = EnOpeningPass.Both,
            });
          }
        });

        // Act: The lamps.
        var lamps = EntitiesOf(map, [.. Lamps]).Select(entity => ItemOf(map, entity)).ToList();

        // Assert: Still a light, and never a wall lamp.
        Assert.True(lamps.Count > 0, $"Seed {seed}: no light.");
        Assert.True(!lamps.Contains(LampWall), $"Seed {seed}: a wall lamp despite windows on every column.");
      }
    }
  }

  #endregion

  #region Guaranteed furniture

  /// <summary>The floor furniture every room gets, even a crowded one.</summary>
  public sealed class GuaranteedFurnitureTests
  {
    /// <summary>The floor furniture items.</summary>
    private static readonly ItemDef[] Furniture = [Chair, Table, Wardrobe, Bookcase];

    [Fact]
    public void FloorFurnitureWeights_AreChairTableWardrobeBookcaseFromPropWeights()
    {
      // Act: The furniture, by the types' occupancy.
      var furniture = FloorFurniture(item => TypeOf(item).Occupancy);

      // Assert: Derived from PropWeights, in its order, with its weights.
      Assert.True(furniture.SequenceEqual([(Chair, 3), (Table, 2), (Wardrobe, 1), (Bookcase, 1)]),
        $"Weights: {string.Join(", ", furniture.Select(entry => $"{entry.Item.Key} {entry.Weight}"))}.");
    }

    [Fact]
    public void Furnish_EverySeed_FirstPropIsFloorFurniture()
    {
      foreach (var seed in Enumerable.Range(0, 200))
      {
        // Arrange/Act: A completed world.
        var map = CompletedWorld(seed).Map;

        // Assert: The first prop (right after the spawn) is floor furniture.
        var first = Entities(map).First(entity => entity.Kind == EnEntityKind.Prop);
        Assert.True(Furniture.Contains(ItemOf(map, first)), $"Seed {seed}: first prop is {ItemOf(map, first).Key}.");
      }
    }

    [Fact]
    public void Furnish_CrowdedRoom_FurnitureTakesLastFreeCell()
    {
      foreach (var seed in Enumerable.Range(0, 200))
      {
        // Arrange: A 4 × 4 room with a test block on every floor cell except the spawn's center cell, the door
        // clearance cell and one corner away from both (so only a one-cell item fits, in that corner).
        LilPoint? corner = null;
        var (map, _) = FurnishedRoom(4, 4, seed, (editor, layout) =>
        {
          var room = layout.Room;
          var spawn = new LilPoint(room.Min.X + 1, room.Min.Y + 1, room.Min.Z);
          var clearance = ClearanceCell(layout, Assert.Single(layout.Doors));
          corner = new[] { new LilPoint(0, 0, 0), new LilPoint(3, 0, 0), new LilPoint(0, 3, 0), new LilPoint(3, 3, 0) }
            .First(cell => Math.Abs(cell.X - clearance.X) + Math.Abs(cell.Y - clearance.Y) > 1);
          var block = TestMaps.EntityType(editor, "test.block");
          foreach (var cell in new LilBox(room.Min, new LilPoint(room.Size.X, room.Size.Y, 1)).Cells())
          {
            if (cell == spawn || cell == clearance || cell == corner) continue;
            editor.AddEntity(new LilEntitySpec
            {
              Kind = EnEntityKind.Marker, Type = block, SpaceId = 1, Anchor = cell, Position = new Vector3(cell.X + 0.5f, cell.Y + 0.5f, cell.Z),
            });
          }
        });

        // Act: The floor furniture (by type key: the test blocks are no debug item).
        var keys = Furniture.Select(item => item.Key).ToHashSet();
        var furniture = Entities(map).Where(entity => keys.Contains(map.Strings[map.EntityTypes[entity.Type].Key])).ToList();

        // Assert: Exactly one piece, covering the free corner.
        Assert.True(furniture.Count == 1 && Footprint(map, furniture[0]).Contains(corner!.Value),
          $"Seed {seed}: {furniture.Count} pieces, first at {(furniture.Count > 0 ? Footprint(map, furniture[0]).ToString() : "-")}, corner {corner}.");

        // Assert: Never a wardrobe or bookcase (the blocks fill the cells in front of the corner), and its clearance is not left
        // behind either: the item and its reservation are placed together or not at all.
        Assert.True(EntitiesOf(map, Wardrobe, Bookcase).Count == 0, $"Seed {seed}: a wardrobe or bookcase stands in the corner with its front blocked.");
        Assert.True(Reservations(map, ItemClearanceStart()).Count == 0, $"Seed {seed}: a clearance was left without its item.");
      }
    }
  }

  #endregion

  #region Collision

  /// <summary>Every placed entity fits where it stands.</summary>
  public sealed class CollisionTests
  {
    [Fact]
    public void PlacedEntities_HaveNoConflicts()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: A completed world.
        var world = CompletedWorld(seed);
        foreach (var entity in world.Map.Entities.Where(entity => !entity.Removed))
        {
          // Act: Remove the entity from a copy and ask whether it would fit again (removing a support removes what it
          // carries too, so the support is asked alone).
          var copy = WorldCopy.Copy(world)!;
          var editor = new LevelMapEditor(copy.Map, seed);
          editor.RemoveEntity(entity.Id);
          var issues = editor.FindEntityConflicts(new LilEntitySpec
          {
            Kind = entity.Kind, Type = entity.Type, SpaceId = entity.SpaceId, Position = entity.Position, Rotation = entity.Rotation,
            Anchor = entity.Anchor, Mount = entity.Mount, PoiId = entity.PoiId, Support = entity.Support,
          });

          // Assert: Nothing else holds its slots and it breaks no placement rule.
          Assert.True(issues.Count == 0,
            $"Seed {seed}, entity {entity.Id} ({KeyOf(world.Map, entity)}): {string.Join("; ", issues.Select(issue => issue.Message))}");
        }
      }
    }
  }

  #endregion

  #region Props

  /// <summary>The prop budget: floor area and the wall item cap.</summary>
  public sealed class PropTests
  {
    /// <summary>Floor props (not lamps, not wall items).</summary>
    private static readonly ItemDef[] FloorProps = PropWeights.Select(entry => entry.Item).Where(item => item.Placement != EnItemPlacement.Wall).ToArray();

    /// <summary>Wall items.</summary>
    private static readonly ItemDef[] WallItems = PropWeights.Select(entry => entry.Item).Where(item => item.Placement == EnItemPlacement.Wall).ToArray();

    [Theory]
    [InlineData(4, 2, 4, 4)]
    [InlineData(8, 8, 16, 8)]
    public void PropArea_WithinBounds(int size, int minArea, int maxArea, int wallCap)
    {
      var areas = new HashSet<int>();
      var mixes = new HashSet<string>();
      foreach (var seed in Seeds)
      {
        // Arrange/Act: A furnished square room.
        var (map, _) = FurnishedRoom(size, size, seed);
        var floorProps = EntitiesOf(map, FloorProps).Select(entity => ItemOf(map, entity)).ToList();
        var area = floorProps.Sum(item => FloorArea(TypeOf(item)));
        // A group of small pictures on one face counts once.
        var wallEntities = EntitiesOf(map, WallItems);
        var wallItems = wallEntities.Count(entity => ItemOf(map, entity) != Picture)
          + wallEntities.Where(entity => ItemOf(map, entity) == Picture).Select(entity => (entity.Anchor, entity.Mount)).Distinct().Count();

        // Assert: The floor area is within the budget; wall items within their cap.
        Assert.True(area >= minArea && area <= maxArea, $"Size {size}, seed {seed}: area {area}, expected {minArea}..{maxArea}.");
        Assert.True(wallItems <= wallCap, $"Size {size}, seed {seed}: {wallItems} wall items, cap {wallCap}.");
        areas.Add(area);
        mixes.Add(string.Join(",", floorProps.Select(item => item.Key).OrderBy(key => key, StringComparer.Ordinal)));
      }

      // Assert: Both the area and the mix vary over the seeds.
      Assert.True(areas.Count > 1, $"Size {size}: always area {string.Join(", ", areas)}.");
      Assert.True(mixes.Count > 1, $"Size {size}: always the props {string.Join(" | ", mixes)}.");
    }

    [Fact]
    public void PropBudget_Formulas()
    {
      // Arrange/Act/Assert: Minimum and maximum area by floor cells.
      foreach (var (cells, min, max) in new[] { (16, 2, 4), (25, 3, 6), (64, 8, 16), (1, 1, 1) })
        Assert.True((MinPropArea(cells), MaxPropArea(cells)) == (min, max),
          $"{cells} cells: {MinPropArea(cells)}..{MaxPropArea(cells)}, expected {min}..{max}.");

      // Assert: Floor area per item, and the wall item cap of a 4 × 4 room.
      Assert.True((FloorArea(TypeOf(Chair)), FloorArea(TypeOf(Table)), FloorArea(TypeOf(Carpet)), FloorArea(TypeOf(Wardrobe))) == (1, 2, 4, 1),
        $"Areas: chair {FloorArea(TypeOf(Chair))}, table {FloorArea(TypeOf(Table))}, carpet {FloorArea(TypeOf(Carpet))}, wardrobe {FloorArea(TypeOf(Wardrobe))}.");
      Assert.True(WallItemCap(new LilBox(new LilPoint(0, 0, 0), new LilPoint(4, 4, 3))) == 4, "Wall item cap of a 4 × 4 room.");
    }
  }

  #endregion

  #region Drawn placement

  /// <summary>
  /// Where entities are drawn: small pictures in groups on one face, wall items centered, furniture and surface items
  /// drawn clear of walls, slabs and frames, rooms far from the origin, and the carpet's inner box.
  /// </summary>
  public sealed class ExactPlacementTests
  {
    /// <summary>Room sizes swept.</summary>
    private static readonly (int X, int Y)[] Sizes = [(5, 5), (8, 8)];

    /// <summary>Seeds swept.</summary>
    private static readonly long[] ManySeeds = Enumerable.Range(0, 40).Select(seed => (long)seed).ToArray();

    /// <summary>Most seeds of a sweep that has to meet something, see <see cref="SweepSeeds"/>.</summary>
    private const int MostSeeds = 1000;

    [Fact]
    public void Pictures_SomeFaceHoldsSeveral_NoneMoreThanTheMax()
    {
      var most = 0;
      foreach (var seed in SweepSeeds.Until(ManySeeds.Length, MostSeeds, () => most >= 2))
        foreach (var (sizeX, sizeY) in Sizes)
        {
          // Arrange/Act: A furnished room; its pictures by wall face (anchor and mount).
          var (map, _) = FurnishedRoom(sizeX, sizeY, seed);
          var byFace = EntitiesOf(map, Picture).GroupBy(entity => (entity.Anchor, entity.Mount)).Select(group => group.Count()).ToList();

          // Assert: No face holds more than the group allows.
          Assert.True(byFace.All(count => count <= MaxPicturesPerFace), $"{sizeX} × {sizeY}, seed {seed}: pictures per face {string.Join(", ", byFace)}.");
          most = Math.Max(most, byFace.DefaultIfEmpty().Max());
        }

      // Assert: Some face holds more than one.
      Assert.True(most >= 2, $"At most {most} pictures on one face over the sweep.");
    }

    [Fact]
    public void Bodies_KeepTheContactDistanceFromEveryWindowBesideThem()
    {
      var beside = 0;
      foreach (var seed in SweepSeeds.Until(ManySeeds.Length, MostSeeds, () => beside > 0))
        foreach (var (sizeX, sizeY) in Sizes)
        {
          // Arrange: A furnished room, its windows and everything with a body.
          var (map, _) = FurnishedRoom(sizeX, sizeY, seed);
          var windows = map.Openings.Where(opening => !opening.Removed && opening.Kind == EnOpeningKind.Window).ToList();
          foreach (var entity in Entities(map))
          {
            var type = map.EntityTypes[entity.Type];
            if ((type.Occupancy & EnOccupancy.Body) == 0) continue;
            var root = entity;
            while (root.Support != 0) root = map.Entities[root.Support - 1];
            var (min, max) = DrawnFit.DrawnBox(map, entity, type, root);
            foreach (var window in windows)
            {
              // Act: Its drawn distance from the window's frame, when it is beside the window: a narrow one leaves wall at its sides.
              var rect = window.Rect;
              if (OpeningOutline.Of(window) is not { } outline) throw new InvalidOperationException($"Window {window.Id} has no valid outline.");
              var isX = rect.Axis == EnDimension.X;
              var (low, high) = isX ? (min.Y, max.Y) : (min.X, max.X);
              if (MathF.Min(high, outline.MaxU) - MathF.Max(low, outline.MinU) <= MapTolerances.PositionEpsilon
                || MathF.Min(max.Z, outline.MaxV) - MathF.Max(min.Z, outline.MinV) <= MapTolerances.PositionEpsilon) continue;
              var half = DrawnFit.HalfDepth(map, map.Spaces[entity.SpaceId - 1].GetFace(rect.GetFace(rect.MinU, rect.MinV)));
              var gap = MathF.Max(rect.Plane - half - (isX ? max.X : max.Y), (isX ? min.X : min.Y) - rect.Plane - half);

              // Assert: More than the contact distance.
              Assert.True(gap > MapTolerances.WallContactDistance,
                $"{sizeX} × {sizeY}, seed {seed}: {KeyOf(map, entity)} {entity.Id} is {gap} m from window {rect}.");
              if (gap < 1f) beside++;
            }
          }
        }

      // Assert: The sweep had bodies before windows.
      Assert.True(beside > 0, "Nothing stood before a window.");
    }

    [Fact]
    public void LampsPaintingsAndClocks_HangInTheMiddleOfTheirWallFace()
    {
      var seen = new HashSet<(string Item, EnMount Mount)>();
      foreach (var seed in SweepSeeds.Until(ManySeeds.Length, MostSeeds, () => seen.Count == 3 * 4))
        foreach (var (sizeX, sizeY) in Sizes)
        {
          // Arrange/Act: A furnished room.
          var (map, _) = FurnishedRoom(sizeX, sizeY, seed);

          foreach (var entity in EntitiesOf(map, LampWall, Painting, WallClock))
          {
            // Assert: The middle of the item is the middle of its cell along the wall and in height.
            var (along, cell) = AlongWall(entity);
            var what = $"{sizeX} × {sizeY}, seed {seed}: {ItemOf(map, entity).Key} {entity.Id} on {entity.Mount} at {entity.Position}";
            Assert.True(MathF.Abs(along - (cell + 0.5f)) <= Tolerance && MathF.Abs(entity.Position.Z - (entity.Anchor.Z + 0.5f)) <= Tolerance,
              $"{what}, not centered in {entity.Anchor}.");
            seen.Add((ItemOf(map, entity).Key, entity.Mount));
          }
        }

      // Assert: The sweep had each of them on each wall.
      Assert.True(seen.Count == 3 * 4, $"Seen: {string.Join(", ", seen)}.");
    }

    [Fact]
    public void Pictures_StayClearOfTheOpeningBesideThem_AndMayReachPastTheirCell()
    {
      var half = (TypeOf(Picture).Box.Max.X - TypeOf(Picture).Box.Min.X) / 2;
      var kept = new HashSet<(EnMount Mount, int Step)>();
      var reaching = new HashSet<(EnMount Mount, int Step)>();
      foreach (var seed in SweepSeeds.Until(ManySeeds.Length, MostSeeds, () => kept.Count == 4 * 2 && reaching.Count == 4 * 2))
        foreach (var (sizeX, sizeY) in Sizes)
        {
          // Arrange/Act: A furnished room.
          var (map, layout) = FurnishedRoom(sizeX, sizeY, seed);

          foreach (var entity in EntitiesOf(map, Picture))
          {
            var (along, cell) = AlongWall(entity);
            foreach (var step in new[] { -1, 1 })
            {
              // The distance from the picture's end to the cell's edge on this side; negative when it reaches past.
              var gap = step < 0 ? along - half - cell : cell + 1 - (along + half);
              var next = entity.Mount is EnMount.XMinus or EnMount.XPlus ? entity.Anchor with { Y = cell + step } : entity.Anchor with { X = cell + step };
              var (face, side) = FaceAddressing.FaceOf(next, entity.Mount);
              var opening = map.Spaces[0].GetFace(face).Opening;
              var room = opening != 0 && OpeningOutline.InFace(map, face, opening, side) is { } taken
                ? step < 0 ? cell - taken.MaxU : taken.MinU - (cell + 1) : 0f;

              // Assert: It ends at or before the frame of a door or window in the next cell.
              var what = $"{sizeX} × {sizeY}, seed {seed}: picture {entity.Id} on {entity.Mount} at {entity.Position}, opening {opening} at {next}";
              Assert.True(opening == 0 || gap + room >= -MapTolerances.PositionEpsilon, $"{what}: reaches {-gap - room} m over it.");
              if (opening != 0) kept.Add((entity.Mount, step));
              else if (gap < -MapTolerances.PositionEpsilon && layout.Room.Contains(next)) reaching.Add((entity.Mount, step));
            }
          }
        }

      // Assert: The sweep had both cases on every wall, at both ends.
      Assert.True(kept.Count == 4 * 2, $"Beside an opening: {string.Join(", ", kept)}.");
      Assert.True(reaching.Count == 4 * 2, $"Past the cell's edge: {string.Join(", ", reaching)}.");
    }

    [Fact]
    public void FurnitureByTheThickWall_IsDrawnClearOfIt_AndSomeReachesIntoTheNextCell()
    {
      var reaching = 0;
      foreach (var seed in SweepSeeds.Until(ManySeeds.Length, MostSeeds, () => reaching > 0))
        foreach (var (sizeX, sizeY) in Sizes)
        {
          // Arrange/Act: A furnished room and its validation.
          var (map, _) = FurnishedRoom(sizeX, sizeY, seed);
          var issues = new MapValidator(map, CnfValidMapOpt.Default with { Enabled = true }).Validate().Issues;

          // Assert: Nothing is drawn into a wall.
          var hits = issues.Where(issue => issue.Code == EnIssueCode.MapEntityHitsBoundary).ToList();
          Assert.True(hits.Count == 0, $"{sizeX} × {sizeY}, seed {seed}: {string.Join(" | ", hits.Select(issue => issue.Message))}");
          // A 1.6 × 0.8 m table covers 2 cells; drawn off a wall, its piece may reach past them (its cells stay).
          reaching += EntitiesOf(map, Table).Count(entity => ReachesPastItsCells(map, entity));
        }

      // Assert: Some tables were drawn into the next cells.
      Assert.True(reaching > 0, "No table reached into the next cell over the sweep.");
    }

    [Fact]
    public void SurfaceItems_AreDrawnClearOfEveryWallAndSlab()
    {
      var moved = new HashSet<string>();
      bool MovedAll() => new[] { Picture, Painting, Carpet }.All(item => moved.Contains(item.Key));
      foreach (var seed in SweepSeeds.Until(ManySeeds.Length, MostSeeds, () => MovedAll()))
        foreach (var (sizeX, sizeY) in Sizes)
        {
          // Arrange/Act: A furnished room, and the surfaces of its walls, floor and ceiling.
          var (map, layout) = FurnishedRoom(sizeX, sizeY, seed);
          var room = layout.Room;
          float Half(EnDimension axis, bool isPlus) =>
            layout.ThickWall.Axis == axis && layout.ThickWall.IsPlus == isPlus ? ThickWallThickness / 2 : WallThickness / 2;
          var low = new Vector3(room.Min.X + Half(EnDimension.X, false), room.Min.Y + Half(EnDimension.Y, false), room.Min.Z + SlabThickness / 2);
          var high = new Vector3(room.Max.X - Half(EnDimension.X, true), room.Max.Y - Half(EnDimension.Y, true), room.Max.Z - SlabThickness / 2);

          foreach (var entity in EntitiesOf(map, Picture, Painting, WallClock, Carpet))
          {
            // Assert: Drawn between them, with nothing under or in a wall.
            var (min, max) = DrawnFit.DrawnBox(map, entity, map.EntityTypes[entity.Type], entity);
            const float epsilon = MapTolerances.PositionEpsilon;
            Assert.True(min.X >= low.X - epsilon && min.Y >= low.Y - epsilon && min.Z >= low.Z - epsilon
              && max.X <= high.X + epsilon && max.Y <= high.Y + epsilon && max.Z <= high.Z + epsilon,
              $"{sizeX} × {sizeY}, seed {seed}: {ItemOf(map, entity).Key} {entity.Id} drawn {min}..{max}, room {low}..{high}.");
            var shift = DrawnFit.Of(map, entity).Shift;
            if (Enumerable.Count([shift.X, shift.Y, shift.Z], component => component != 0f) > 1) moved.Add(ItemOf(map, entity).Key);
          }
        }

      // Assert: The sweep had pictures, paintings and carpets moved on more than one axis (off a wall beside them too).
      Assert.True(MovedAll(), $"Moved: {string.Join(", ", moved)}.");
    }

    [Fact]
    public void DrawnEntities_AreClearOfEveryFrame()
    {
      var touching = new HashSet<string>();
      foreach (var seed in SweepSeeds.Until(ManySeeds.Length, MostSeeds, () => touching.Contains(Picture.Key)))
        foreach (var (sizeX, sizeY) in Sizes)
        {
          // Arrange/Act: A furnished room and the boxes of its door and window frames.
          var (map, _) = FurnishedRoom(sizeX, sizeY, seed);
          var frames = map.Openings.Where(opening => opening.FrameProtrusion > 0f).Select(opening => FrameBoxes.Of(map, opening)).ToList();

          foreach (var entity in Entities(map).Where(entity => entity.Kind != EnEntityKind.Reserve))
          {
            var type = map.EntityTypes[entity.Type];
            if (type.Occupancy == EnOccupancy.None) continue;
            var root = entity;
            while (root.Support != 0) root = map.Entities[root.Support - 1];
            var (min, max) = DrawnFit.DrawnBox(map, entity, type, root);
            foreach (var (frameMin, frameMax) in frames)
            {
              // Assert: Not drawn into the frame.
              Assert.False(FrameBoxes.Overlap(min, max, frameMin, frameMax),
                $"{sizeX} × {sizeY}, seed {seed}: {KeyOf(map, entity)} {entity.Id} drawn {min}..{max} in the frame {frameMin}..{frameMax}.");
              var slack = new Vector3(2 * MapTolerances.PositionEpsilon);
              if (FrameBoxes.Overlap(min - slack, max + slack, frameMin, frameMax)) touching.Add(KeyOf(map, entity));
            }
          }
        }

      // Assert: The sweep had pictures that end exactly at a frame, so the frames were in the way.
      Assert.True(touching.Contains(Picture.Key), $"Touching a frame: {string.Join(", ", touching)}.");
    }

    [Theory]
    [InlineData(1000, -1000, 0)]
    [InlineData(4000, -4000, 100)]
    [InlineData(8180, -8190, 8180)]
    public void RoomsFarFromTheOrigin_AreFurnishedAndValid(int x, int y, int z)
    {
      var carpets = 0;
      foreach (var (sizeX, sizeY) in Sizes)
        foreach (var seed in ManySeeds.Take(20))
        {
          // Arrange/Act: A furnished room where floats are coarse: up to 0.5 mm apart at the edge of the map.
          var (map, _) = FurnishedRoom(sizeX, sizeY, seed, origin: new LilPoint(x, y, z));
          var issues = new MapValidator(map, CnfValidMapOpt.Default with { Enabled = true }).Validate().Issues;

          // Assert: What the builder placed there is valid, so rounding never counts as clipping.
          Assert.True(issues.Count == 0, $"({x}, {y}, {z}), {sizeX} × {sizeY}, seed {seed}: {string.Join(" | ", issues.Select(issue => issue.Message))}.");
          carpets += EntitiesOf(map, Carpet).Count();
        }

      // Assert: Carpets were placed there too.
      Assert.True(carpets > 0, "No carpet in any room.");
    }

    [Fact]
    public void Carpet_MayGoUnderTheThickestWallOnEachSide_OtherItemsMayNot()
    {
      // Arrange/Act: The entity types of a furnished room.
      var (map, _) = FurnishedRoom(8, 8, 1);

      foreach (var type in map.EntityTypes.Skip(1))
      {
        // Assert: Only the carpet's inner box is smaller than its box, by half the thick wall on X and Y.
        var key = map.Strings[type.Key];
        var clip = key == Carpet.Key ? new Vector3(ThickWallThickness / 2, ThickWallThickness / 2, 0f) : Vector3.Zero;
        Assert.True(type.InnerBox.Min == type.Box.Min + clip && type.InnerBox.Max == type.Box.Max - clip, $"{key}: inner {type.InnerBox}.");
      }
    }

    /// <summary>A wall item's position along its wall, and its cell's coordinate on that axis.</summary>
    private static (float Along, int Cell) AlongWall(LilEntity entity) => entity.Mount is EnMount.XMinus or EnMount.XPlus
      ? (entity.Position.Y, entity.Anchor.Y)
      : (entity.Position.X, entity.Anchor.X);

    /// <summary>Whether an entity's drawn box reaches past its footprint, by more than the position tolerance.</summary>
    private static bool ReachesPastItsCells(LilMap map, LilEntity entity)
    {
      var type = map.EntityTypes[entity.Type];
      var cells = Footprint(map, entity);
      var (min, max) = DrawnFit.DrawnBox(map, entity, type, entity);
      const float epsilon = MapTolerances.PositionEpsilon;
      return min.X < cells.Min.X - epsilon || min.Y < cells.Min.Y - epsilon
        || max.X > cells.Max.X + epsilon || max.Y > cells.Max.Y + epsilon;
    }
  }

  #endregion

  #region Placement rules

  /// <summary>Mount, anchor and rotation rules of each placement kind.</summary>
  public sealed class PlacementTests
  {
    [Fact]
    public void Placement_FollowsMountRules()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: A completed map.
        var map = CompletedWorld(seed).Map;
        var room = Room(map);

        foreach (var entity in Entities(map))
        {
          // Act: The entity's item.
          var item = ItemOf(map, entity);
          var what = $"Seed {seed}, {item.Key} at {entity.Anchor} ({entity.Mount})";

          // Assert: Anchor in the room, and the rules of its placement.
          Assert.True(room.Contains(entity.Anchor), $"{what}: anchor outside room {room}.");
          switch (item.Placement)
          {
            case EnItemPlacement.Floor:
              // The spawn turns in 45° steps (checked by the spawn tests); other floor items in quarter turns.
              var turnOk = item == Spawn || IsQuarterTurn(entity.Rotation);
              Assert.True(entity.Mount == EnMount.Floor && entity.Anchor.Z == room.Min.Z && turnOk,
                $"{what}: rotation {entity.Rotation}.");
              break;
            case EnItemPlacement.WallFloor:
              var (min, max) = EntityFootprint.WorldBox(entity, map.EntityTypes[entity.Type]);
              var flush = MathF.Abs(min.X - room.Min.X) <= Tolerance || MathF.Abs(max.X - room.Max.X) <= Tolerance
                || MathF.Abs(min.Y - room.Min.Y) <= Tolerance || MathF.Abs(max.Y - room.Max.Y) <= Tolerance;
              Assert.True(entity.Mount == EnMount.Floor && flush && IsQuarterTurn(entity.Rotation), $"{what}: box {min}..{max}.");
              break;
            case EnItemPlacement.Wall:
              var onWall = entity.Mount switch
              {
                EnMount.XMinus => entity.Anchor.X == room.Min.X,
                EnMount.XPlus => entity.Anchor.X == room.Max.X - 1,
                EnMount.YMinus => entity.Anchor.Y == room.Min.Y,
                EnMount.YPlus => entity.Anchor.Y == room.Max.Y - 1,
                _ => false,
              };
              Assert.True(onWall && entity.Anchor.Z == room.Min.Z + WindowRow, $"{what}: not on the window row of its wall.");
              Assert.True(Near(Vector3.Transform(Vector3.UnitY, entity.Rotation), InwardNormal(entity.Mount)),
                $"{what}: faces {Vector3.Transform(Vector3.UnitY, entity.Rotation)}.");
              break;
            case EnItemPlacement.Ceiling:
              Assert.True(entity.Mount == EnMount.Ceiling && entity.Anchor.Z == room.Max.Z - 1, $"{what}: not in the top layer.");
              break;
            case EnItemPlacement.OnSurface:
              Assert.True(entity.Mount == EnMount.None && entity.Support != 0, $"{what}: support {entity.Support}.");
              var support = map.Entities[entity.Support - 1];
              Assert.True(TypeOf(ItemOf(map, support)).Surfaces.Count > 0 && Footprint(map, support).Contains(entity.Anchor),
                $"{what}: support {ItemOf(map, support).Key} with footprint {Footprint(map, support)}.");
              break;
          }
          Assert.True((item.Placement == EnItemPlacement.OnSurface) == (entity.Support != 0), $"{what}: support {entity.Support}.");
        }
      }
    }

    [Fact]
    public void FreeStandingItems_AreCenteredInTheirCells_TurnedEveryWay_AndReachEveryWall()
    {
      // Arrange: What is seen over many rooms of 6 × 5 cells.
      const int sizeX = 6, sizeY = 5;
      var directions = new HashSet<(int X, int Y)>();
      var (columns, rows) = (new HashSet<int>(), new HashSet<int>());

      for (long seed = 0; seed < 40; seed++)
      {
        // Act: Furnish a room.
        var (map, _) = FurnishedRoom(sizeX, sizeY, seed);

        foreach (var entity in Entities(map))
        {
          var item = ItemOf(map, entity);
          if (item.Placement != EnItemPlacement.Floor || item == Spawn) continue;

          // Assert: The turned box has the same distance from both ends of the cells it spans, on both axes.
          var (cells, (min, max)) = (Footprint(map, entity), EntityFootprint.WorldBox(entity, map.EntityTypes[entity.Type]));
          Assert.True(MathF.Abs(min.X - cells.Min.X - (cells.Max.X - max.X)) <= Tolerance && MathF.Abs(min.Y - cells.Min.Y - (cells.Max.Y - max.Y)) <= Tolerance,
            $"Seed {seed}, {item.Key}: box {min}..{max} in cells {cells}.");
          Assert.True(cells.Size.X == (int)MathF.Ceiling(max.X - min.X - Tolerance) && cells.Size.Y == (int)MathF.Ceiling(max.Y - min.Y - Tolerance),
            $"Seed {seed}, {item.Key}: box {min}..{max} spans more cells than it needs: {cells}.");

          var forward = Vector3.Transform(Vector3.UnitY, entity.Rotation);
          directions.Add(((int)MathF.Round(forward.X), (int)MathF.Round(forward.Y)));
          foreach (var cell in cells.Cells())
          {
            columns.Add(cell.X);
            rows.Add(cell.Y);
          }
        }
      }

      // Assert: All four quarter turns, and every column and row of the room.
      Assert.True(directions.SetEquals([(0, 1), (0, -1), (1, 0), (-1, 0)]), $"Directions: {string.Join(", ", directions)}.");
      Assert.True(columns.SetEquals(Enumerable.Range(0, sizeX)) && rows.SetEquals(Enumerable.Range(0, sizeY)),
        $"Columns {string.Join(", ", columns.Order())}; rows {string.Join(", ", rows.Order())}.");
    }
  }

  #endregion

  #region Surface items

  /// <summary>Items carried on tables, bookcases and books: poses, counts, piles, twist and overhang.</summary>
  public sealed class SurfaceItemTests
  {
    /// <summary>Seeds swept by the surface item tests (bookcases are rarer than tables).</summary>
    private static readonly long[] ManySeeds = Enumerable.Range(0, 100).Select(seed => (long)seed).ToArray();

    /// <summary>Most seeds of a sweep that has to meet something, see <see cref="SweepSeeds"/>.</summary>
    private const int MostSeeds = 1000;

    /// <summary>Where a carried entity stands: its support, the surface's index there, and its turned height.</summary>
    private sealed record Standing(LilEntity Support, int Surface, float Height);

    /// <summary>
    /// The surface a carried entity stands on: the one whose bottom its turned bounds rest at, with its center inside
    /// in plan; −1 as surface when none.
    /// </summary>
    private static Standing StandingOf(LilMap map, LilEntity entity)
    {
      var support = map.Entities[entity.Support - 1];
      var surfaces = map.EntityTypes[support.Type].Surfaces;
      var inverse = Quaternion.Inverse(support.Rotation);
      var local = Vector3.Transform(entity.Position - support.Position, inverse);
      var (min, max) = StackingRules.TurnedBounds(map.EntityTypes[entity.Type], Quaternion.Concatenate(entity.Rotation, inverse));
      var center = local + (min + max) / 2;
      var index = Enumerable.Range(0, surfaces.Count).FirstOrDefault(i =>
        MathF.Abs(local.Z + min.Z - surfaces[i].Min.Z) <= Tolerance
        && center.X >= surfaces[i].Min.X && center.X <= surfaces[i].Max.X && center.Y >= surfaces[i].Min.Y && center.Y <= surfaces[i].Max.Y, -1);
      return new Standing(support, index, max.Z - min.Z);
    }

    /// <summary>Key of a book only <see cref="WithSecondBook"/> has.</summary>
    private const string SecondBook = "debug.ent.book.second";

    /// <summary>The debug catalog with a second, thinner book.</summary>
    /// <param name="tags">Tags of that book.</param>
    private static ThmCatalog WithSecondBook(params string[] tags) => CatalogWith(assets => assets[SecondBook] = assets[DebugKeys.Book] with
    {
      Tags = tags, Box = assets[DebugKeys.Book].Box! with { Max = new Vector3(0.125f, 0.09f, 0.02f) },
      Surfaces = [new ThmSurface { Min = new Vector3(-0.125f, -0.09f, 0.02f), Max = new Vector3(0.125f, 0.09f, 0.02f) }],
    });

    [Fact]
    public void SurfaceItems_AreTheTaggedDebugEntities_InKeyOrder()
    {
      // Arrange: The debug catalog, and others with one more book.
      var tagged = WithSecondBook(DebugKeys.OriginTag, AssetRules.TabletopTag);
      var untagged = WithSecondBook(DebugKeys.OriginTag);
      var ofAnotherTheme = WithSecondBook("o.other", AssetRules.TabletopTag);

      // Act
      static string[] KeysOf(ThmCatalog catalog) => PlaceholderFurnishing.SurfaceItems(catalog).Select(item => item.Key).ToArray();

      // Assert: Only the tagged book of the debug theme joins the two items of the debug catalog.
      Assert.Equal([DebugKeys.Book, DebugKeys.Vase], KeysOf(DebugThemeCatalog.Shared));
      Assert.Equal([DebugKeys.Book, SecondBook, DebugKeys.Vase], KeysOf(tagged));
      Assert.Equal([DebugKeys.Book, DebugKeys.Vase], KeysOf(untagged));
      Assert.Equal([DebugKeys.Book, DebugKeys.Vase], KeysOf(ofAnotherTheme));
      Assert.True(PlaceholderFurnishing.SurfaceItems(tagged).All(item => item.Placement == EnItemPlacement.OnSurface), "Surface items are placed on surfaces.");
    }

    [Fact]
    public void Furnish_WithMoreTaggedItems_PlacesEveryOne()
    {
      // Arrange
      var catalog = WithSecondBook(DebugKeys.OriginTag, AssetRules.TabletopTag);
      var placed = new Dictionary<string, int>();

      // Act: Furnish rooms, and count what is carried.
      foreach (var seed in ManySeeds)
      {
        var (map, _) = FurnishedRoom(6, 6, seed, catalog: catalog);
        foreach (var entity in Entities(map).Where(entity => entity.Support != 0))
        {
          var key = KeyOf(map, entity);
          placed[key] = placed.GetValueOrDefault(key) + 1;
          Assert.True(StandingOf(map, entity).Surface >= 0, $"Seed {seed}: {key} stands on no surface.");
        }
      }

      // Assert: Each of the three is there.
      Assert.True(placed.Keys.ToHashSet().SetEquals([DebugKeys.Book, SecondBook, DebugKeys.Vase]), $"Placed: {string.Join(", ", placed)}.");
    }

    [Fact]
    public void Furnish_WithoutTaggedItems_LeavesSurfacesBare()
    {
      // Arrange: A catalog without book and vase.
      var catalog = CatalogWith(assets =>
      {
        assets.Remove(DebugKeys.Book);
        assets.Remove(DebugKeys.Vase);
      });

      foreach (var seed in Seeds)
      {
        // Act
        var (map, _) = FurnishedRoom(6, 6, seed, catalog: catalog);

        // Assert: Furnished, but nothing is carried.
        Assert.True(Entities(map).Count > 1, $"Seed {seed}: the room is empty.");
        Assert.True(Entities(map).All(entity => entity.Support == 0), $"Seed {seed}: something is carried.");
      }
    }

    [Fact]
    public void SurfaceItems_StandOnTheirSurfacesInValidPoses()
    {
      foreach (var seed in ManySeeds)
      {
        // Arrange: A completed map.
        var map = CompletedWorld(seed).Map;

        foreach (var entity in EntitiesOf(map, [.. SurfaceItems]))
        {
          // Act: Where it stands.
          var item = ItemOf(map, entity);
          var what = $"Seed {seed}, {item.Key} {entity.Id}";
          var standing = StandingOf(map, entity);

          // Assert: On a surface of a live table, bookcase or book, in a valid pose (which includes the compartments below),
          // fitting under a compartment's top.
          Assert.True(!standing.Support.Removed && ItemOf(map, standing.Support) is var support && (support == Table || support == Bookcase || support == Book),
            $"{what}: support {standing.Support.Id} ({ItemOf(map, standing.Support).Key}).");
          Assert.True(standing.Surface >= 0, $"{what}: on no surface of its support.");
          var surface = map.EntityTypes[standing.Support.Type].Surfaces[standing.Surface];
          Assert.True(surface.IsOpenAbove || standing.Height <= surface.Max.Z - surface.Min.Z + Tolerance,
            $"{what}: {standing.Height} m high in a {surface.Max.Z - surface.Min.Z} m compartment.");
          var problem = StackingRules.PoseProblem(map, entity, map.EntityTypes[entity.Type], standing.Support, map.EntityTypes[standing.Support.Type]);
          Assert.True(problem == null, $"{what}: {problem}");
          Assert.True(item != Vase || surface.IsOpenAbove, $"{what}: a vase in a compartment.");
        }
      }
    }

    [Fact]
    public void SurfaceItems_AtMostMaxPerSurface_AndVaried()
    {
      var (onTables, inCompartments, onBookcaseTops, onBooks, lying, standingBooks, vases, bareSurfaces, fullSurfaces, surfaces) =
        (0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
      foreach (var seed in SweepSeeds.Until(ManySeeds.Length, MostSeeds, () => onTables > 0 && inCompartments > 0 && onBookcaseTops > 0
        && onBooks > 0 && lying > 0 && standingBooks > 0 && vases > 0))
      {
        // Arrange: A completed map.
        var map = CompletedWorld(seed).Map;

        // Act: Carried items per support surface.
        var carried = EntitiesOf(map, [.. SurfaceItems]).Select(entity => (Entity: entity, Standing: StandingOf(map, entity))).ToList();
        var perSurface = carried.GroupBy(pair => (pair.Standing.Support.Id, pair.Standing.Surface)).ToDictionary(group => group.Key, group => group.Count());

        // Assert: No surface holds more than the maximum.
        Assert.True(perSurface.Values.All(count => count <= MaxItemsPerSurface),
          $"Seed {seed}: {string.Join(", ", perSurface.Select(pair => $"{pair.Key} {pair.Value}"))}.");

        foreach (var (entity, standing) in carried)
        {
          var support = ItemOf(map, standing.Support);
          if (support == Table) onTables++;
          else if (support == Book) onBooks++;
          else if (map.EntityTypes[standing.Support.Type].Surfaces[standing.Surface].IsOpenAbove) onBookcaseTops++;
          else inCompartments++;
          if (ItemOf(map, entity) == Vase) vases++;
          else if (standing.Height > TypeOf(Book).Box.Max.Z + Tolerance) standingBooks++;
          else lying++;
        }
        var supports = EntitiesOf(map, Table, Bookcase);
        surfaces += supports.Sum(support => TypeOf(ItemOf(map, support)).Surfaces.Count);
        bareSurfaces += supports.Sum(support =>
          Enumerable.Range(0, TypeOf(ItemOf(map, support)).Surfaces.Count).Count(index => !perSurface.ContainsKey((support.Id, index))));
        fullSurfaces += perSurface.Values.Count(count => count == MaxItemsPerSurface); // a book's cover gets one item at most
      }

      // Assert: Across seeds, items stand on tables, bookcase tops and in compartments; books both lie and stand; vases
      // appear; and some surfaces stay bare.
      Assert.True(onTables > 0 && inCompartments > 0 && onBookcaseTops > 0 && onBooks > 0,
        $"On tables {onTables}, in compartments {inCompartments}, on bookcase tops {onBookcaseTops}, on books {onBooks}.");
      Assert.True(lying > 0 && standingBooks > 0 && vases > 0, $"Books lying {lying}, standing {standingBooks}; vases {vases}.");
      // Assert: Each item is only a chance, so about a quarter of the surfaces stay bare and about a quarter are full
      // (somewhat fewer full: a spot may be taken); the bounds leave room for both.
      Assert.True(bareSurfaces >= surfaces * 0.15 && fullSurfaces <= surfaces * 0.4,
        $"{bareSurfaces} bare and {fullSurfaces} full of {surfaces} surfaces.");
    }

    [Fact]
    public void Piles_OnTablesAndInCompartments_NoDeeperThanMax_OnlyOnLyingBooks()
    {
      var (onTableFurniture, inCompartmentFurniture, deepest) = (0, 0, 0);
      foreach (var seed in SweepSeeds.Until(ManySeeds.Length, MostSeeds,
        () => onTableFurniture > 0 && inCompartmentFurniture > 0 && deepest >= MaxPileDepth))
      {
        // Arrange: A completed map.
        var map = CompletedWorld(seed).Map;

        foreach (var entity in EntitiesOf(map, [.. SurfaceItems]).Where(entity => ItemOf(map, map.Entities[entity.Support - 1]) == Book))
        {
          // Act: The pile below the item: its depth above the furniture, the furniture and the surface it stands on.
          var depth = 1;
          var bottom = entity;
          while (ItemOf(map, map.Entities[bottom.Support - 1]) == Book)
          {
            bottom = map.Entities[bottom.Support - 1];
            depth++;
          }
          var what = $"Seed {seed}, {ItemOf(map, entity).Key} {entity.Id}";
          var book = map.Entities[entity.Support - 1];

          // Assert: No deeper than the maximum; on a lying book (resting on its Bottom).
          Assert.True(depth <= MaxPileDepth, $"{what}: {depth} items deep.");
          Assert.True(SupportFrame.RestingFace(map, book) == EnRestFaces.Bottom, $"{what}: its book {book.Id} doesn't lie.");
          deepest = Math.Max(deepest, depth);
          var furniture = ItemOf(map, map.Entities[bottom.Support - 1]);
          var seat = StandingOf(map, bottom);
          if (furniture == Table) onTableFurniture++;
          else if (!map.EntityTypes[seat.Support.Type].Surfaces[seat.Surface].IsOpenAbove) inCompartmentFurniture++;
        }
      }

      // Assert: Across seeds, piles grow on tables and in compartments, some to the maximum depth.
      Assert.True(onTableFurniture > 0 && inCompartmentFurniture > 0 && deepest >= MaxPileDepth,
        $"Pile items on tables {onTableFurniture}, in compartments {inCompartmentFurniture}; deepest {deepest}.");
    }

    [Fact]
    public void SurfaceItems_AcrossSeeds_SomeAreTwisted_SomeOverhang_AllWithinTheLimits()
    {
      const float twistTolerance = 1e-3f;
      var (twisted, overhanging) = (0, 0);
      foreach (var seed in SweepSeeds.Until(ManySeeds.Length, MostSeeds, () => twisted > 0 && overhanging > 0))
      {
        // Arrange: A completed map.
        var map = CompletedWorld(seed).Map;

        foreach (var entity in EntitiesOf(map, [.. SurfaceItems]))
        {
          // Act: The item's turn and box in its support's rest frame, and the surface it stands on.
          var support = map.Entities[entity.Support - 1];
          var frame = SupportFrame.Frame(support, SupportFrame.RestingFace(map, support));
          var toFrame = Quaternion.Inverse(frame);
          var relative = Quaternion.Concatenate(entity.Rotation, toFrame);
          var what = $"Seed {seed}, {ItemOf(map, entity).Key} {entity.Id}";

          // The twist off the nearest quarter turn, from the item's most level local axis.
          var horizontal = new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ }.Select(axis => Vector3.Transform(axis, relative))
            .OrderBy(axis => MathF.Abs(axis.Z)).First();
          var angle = MathF.Atan2(horizontal.Y, horizontal.X);
          var offQuarter = MathF.Abs(MathF.IEEERemainder(angle, MathF.PI / 2));
          if (offQuarter > twistTolerance) twisted++;

          var standing = StandingOf(map, entity);
          var surface = map.EntityTypes[support.Type].Surfaces[standing.Surface];
          var (surfaceMin, surfaceMax) = SupportFrame.SurfaceBounds(surface);
          var local = Vector3.Transform(entity.Position - support.Position, toFrame);
          var (min, max) = StackingRules.TurnedBounds(map.EntityTypes[entity.Type], relative);
          var isOut = local.X + min.X < surfaceMin.X - Tolerance || local.X + max.X > surfaceMax.X + Tolerance
            || local.Y + min.Y < surfaceMin.Y - Tolerance || local.Y + max.Y > surfaceMax.Y + Tolerance;
          if (isOut) overhanging++;

          // Assert: The twist stays within its maximum; only open surfaces are overhung.
          Assert.True(offQuarter <= MaxSurfaceItemTwist + twistTolerance, $"{what}: twisted {offQuarter} rad.");
          Assert.True(!isOut || surface.IsOpenAbove, $"{what}: pokes out of a compartment.");
        }
      }

      // Assert: Across seeds, items are twisted and some reach past an edge.
      Assert.True(twisted > 0 && overhanging > 0, $"Twisted {twisted}, overhanging {overhanging}.");
    }

    [Fact]
    public void CompletedMap_WithSurfaceItems_ValidatesClean()
    {
      foreach (var seed in Seeds)
      {
        // Arrange/Act: A completed map, validated.
        var result = new MapValidator(CompletedWorld(seed).Map, CnfValidMapOpt.Default with { Enabled = true }).Validate();

        // Assert: Neither errors nor warnings.
        Assert.True(result.Success && result.Issues.Count == 0,
          $"Seed {seed}: {string.Join("; ", result.Issues.Select(issue => $"{issue.Severity} {issue.Code}: {issue.Message}"))}");
      }
    }

    [Fact]
    public void RemovingSupport_RemovesWhatItCarries()
    {
      // Arrange: The first seed with a carried item, and a fresh editor on its map.
      var (seed, map) = ManySeeds.Select(seed => (seed, CompletedWorld(seed).Map)).First(pair => EntitiesOf(pair.Map, [.. SurfaceItems]).Count > 0);
      var carried = EntitiesOf(map, [.. SurfaceItems])[0];
      var supportId = carried.Support;
      var editor = new LevelMapEditor(map, seed);

      // Act: Remove its support.
      editor.RemoveEntity(supportId);

      // Assert: Every item it carried is gone too.
      Assert.True(map.Entities.Where(entity => entity.Support == supportId).All(entity => entity.Removed),
        $"Seed {seed}: support {supportId} left items behind.");
    }
  }

  #endregion

  #region Weighted pick

  /// <summary>The weighted pick: determinism, zero weights and invalid weights.</summary>
  public sealed class PickWeightedTests
  {
    /// <summary>Entries with one zero weight.</summary>
    private static readonly (string Item, int Weight)[] Entries = [("a", 3), ("zero", 0), ("b", 1), ("c", 2)];

    [Fact]
    public void PickWeighted_SameSeed_SameSequence()
    {
      // Arrange: Two generators with the same seed.
      var (first, second) = (new SeededRandom(7), new SeededRandom(7));

      // Act: 50 picks each.
      var a = Enumerable.Range(0, 50).Select(_ => PickWeighted(first, Entries)).ToList();
      var b = Enumerable.Range(0, 50).Select(_ => PickWeighted(second, Entries)).ToList();

      // Assert: Identical.
      Assert.True(a.SequenceEqual(b), "Same seed should give the same picks.");
    }

    [Fact]
    public void PickWeighted_ManyDraws_EveryWeightedEntryAppearsAndZeroNever()
    {
      // Arrange: A generator.
      var random = new SeededRandom(1);

      // Act: 1000 picks.
      var picked = Enumerable.Range(0, 1000).Select(_ => PickWeighted(random, Entries)).ToHashSet();

      // Assert: a, b and c appear; the zero-weight entry never does.
      Assert.True(picked.SetEquals(["a", "b", "c"]), $"Picked: {string.Join(", ", picked)}.");
    }

    [Fact]
    public void PickWeighted_InvalidWeights_Throws()
    {
      // Arrange/Act/Assert: All-zero and negative weights are refused.
      Assert.Throws<ArgumentException>(() => PickWeighted(new SeededRandom(1), new[] { ("a", 0) }));
      Assert.Throws<ArgumentException>(() => PickWeighted(new SeededRandom(1), new[] { ("a", 2), ("b", -1) }));
    }
  }

  #endregion
}
