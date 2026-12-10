using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using static LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder.PlaceholderFurnishing;
using static LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder.PlaceholderRoom;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Placeholder;

/// <summary>
/// Tests the placeholder room's entities: types, spawn, door clearance, lights, props and their placement rules.
/// </summary>
public sealed class PlaceholderFurnishingTests
{
  #region Helpers

  /// <summary>Seeds swept by most tests.</summary>
  private static readonly long[] Seeds = Enumerable.Range(0, 20).Select(seed => (long)seed).ToArray();

  /// <summary>Tolerance of vector comparisons.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>A completed placeholder world for a world seed.</summary>
  private static LilWorld CompletedWorld(long seed)
  {
    var world = new LilWorld();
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
    Action<LevelMapEditor, RoomLayout>? beforeFurnish = null)
  {
    var map = new LilMap();
    var context = new MapBuildContext(map, CnfLevelGeneration.Default, new LilStats(), seed);
    var editor = context.Editor;
    var spaceId = editor.AddSpace();
    var areaId = editor.AddArea(new LilAreaSpec { SpaceId = spaceId, Tags = [MapBuilderPlaceholder.InsideTag] });
    editor.FillOwners(spaceId, new LilBox(new LilPoint(0, 0, 0), new LilPoint(sizeX, sizeY, MapBuilderPlaceholder.InsideHeight)), areaId);
    var inside = map.Areas[areaId - 1];
    var layout = PlaceholderRoom.Build(context, inside);
    PlaceholderFurnishing.Reserve(context, inside, layout);
    beforeFurnish?.Invoke(editor, layout);
    PlaceholderFurnishing.Furnish(context, inside);
    return (map, layout);
  }

  /// <summary>Live entities.</summary>
  private static List<LilEntity> Entities(LilMap map) => map.Entities.Where(entity => !entity.Removed).ToList();

  /// <summary>The item definition of an entity, by its type key.</summary>
  private static ItemDef ItemOf(LilMap map, LilEntity entity)
  {
    var key = map.Strings[map.EntityTypes[entity.Type].Key];
    return Items.Single(item => item.FullKey == key);
  }

  /// <summary>Live entities of an item (by type key, so entities of other types are fine).</summary>
  private static List<LilEntity> EntitiesOf(LilMap map, params ItemDef[] items) =>
    Entities(map).Where(entity => items.Any(item => item.FullKey == map.Strings[map.EntityTypes[entity.Type].Key])).ToList();

  /// <summary>Footprint of an entity.</summary>
  private static LilBox Footprint(LilMap map, LilEntity entity) => EntityFootprint.Cells(entity, map.EntityTypes[entity.Type]);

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

  public sealed class TypeTests
  {
    [Fact]
    public void Types_AreTheTwelveDebugEntries()
    {
      // Arrange: A completed map.
      var map = CompletedWorld(0).Map;

      // Act: The debug entity types by key.
      var types = map.EntityTypes.Skip(1).ToDictionary(type => map.Strings[type.Key]);

      // Assert: Exactly the twelve items, with their boxes and occupancy.
      Assert.True(types.Count == 12, $"Types: {string.Join(", ", types.Keys)}.");
      foreach (var item in Items)
      {
        Assert.True(types.TryGetValue(item.FullKey, out var type), $"Missing type {item.FullKey}.");
        Assert.True((type!.BoxMin, type.BoxMax, type.Occupancy) == (item.BoxMin, item.BoxMax, item.Occupancy),
          $"{item.FullKey}: {type.BoxMin}..{type.BoxMax} {type.Occupancy}.");
      }
    }

    [Fact]
    public void Boxes_FollowPivotRules()
    {
      // Arrange/Act/Assert: Floor items pivot at the bottom centre, wall items at the back centre, the ceiling lamp at the
      // top centre; the clearance fills its two cells inset 0.15 m.
      Assert.True((Table.BoxMin, Table.BoxMax) == (new Vector3(-0.8f, -0.4f, 0), new Vector3(0.8f, 0.4f, 0.75f)), "Table box.");
      Assert.True((Painting.BoxMin, Painting.BoxMax) == (new Vector3(-0.4f, 0, -0.3f), new Vector3(0.4f, 0.05f, 0.3f)), "Painting box.");
      Assert.True((LampCeiling.BoxMin, LampCeiling.BoxMax) == (new Vector3(-0.25f, -0.25f, -0.4f), new Vector3(0.25f, 0.25f, 0)), "Ceiling lamp box.");
      Assert.True(Near(DoorClearance.BoxMin, new Vector3(-0.35f, -0.35f, 0.15f)) && Near(DoorClearance.BoxMax, new Vector3(0.35f, 0.35f, 1.85f)),
        $"Clearance box {DoorClearance.BoxMin}..{DoorClearance.BoxMax}.");
      Assert.True(Items.All(item => item.FullKey.StartsWith("debug.ent.", StringComparison.Ordinal)), "Every key has the debug prefix.");
    }
  }

  #endregion

  #region Spawn

  public sealed class SpawnTests
  {
    [Fact]
    public void Spawn_IsAtCentreCell()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: A completed map.
        var map = CompletedWorld(seed).Map;
        var room = Room(map);

        // Act: The spawn entities.
        var spawns = Entities(map).Where(entity => entity.Kind == EnEntityKind.Spawn).ToList();

        // Assert: One spawn.start in the centre floor cell, at its centre, on the floor.
        var spawn = Assert.Single(spawns);
        var cell = new LilPoint(room.Min.X + (room.Size.X - 1) / 2, room.Min.Y + (room.Size.Y - 1) / 2, room.Min.Z);
        Assert.True(ItemOf(map, spawn) == Spawn, $"Seed {seed}: spawn type {ItemOf(map, spawn).Key}.");
        Assert.True(spawn.Anchor == cell, $"Seed {seed}: anchor {spawn.Anchor}, expected {cell} in room {room}.");
        Assert.True(Near(spawn.Position, new Vector3(cell.X + 0.5f, cell.Y + 0.5f, cell.Z)) && spawn.Mount == EnMount.Floor,
          $"Seed {seed}: position {spawn.Position}, mount {spawn.Mount}.");
      }
    }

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

  public sealed class ClearanceTests
  {
    [Fact]
    public void DoorClearance_IsReservedAndHoldsNoOtherBody()
    {
      foreach (var seed in Enumerable.Range(0, 50))
      {
        // Arrange: A completed map, and per door the two room cells in front of it.
        var map = CompletedWorld(seed).Map;
        var room = Room(map);
        var expected = map.Openings.Where(opening => !opening.Removed && opening.Kind == EnOpeningKind.Doorway).Select(opening =>
        {
          var door = opening.Rect;
          var isMinus = door.Plane == (door.Axis == EnDimension.X ? room.Min.X : room.Min.Y);
          var inner = isMinus ? door.Plane : door.Plane - 1;
          var floorCell = door.Axis == EnDimension.X ? new LilPoint(inner, door.MinU, room.Min.Z) : new LilPoint(door.MinU, inner, room.Min.Z);
          return new LilBox(floorCell, new LilPoint(1, 1, 2));
        }).ToList();

        // Act: The door clearances.
        var reserves = EntitiesOf(map, DoorClearance);

        // Assert: One door clearance per door, together covering exactly those cells; no non-reservation body's footprint reaches them.
        Assert.True(reserves.Count == expected.Count, $"Seed {seed}: {reserves.Count} door clearances for {expected.Count} doors.");
        Assert.True(reserves.All(reserve => reserve.Kind == EnEntityKind.Reserve), $"Seed {seed}: a door clearance is not a reservation.");
        var footprints = reserves.Select(reserve => Footprint(map, reserve)).ToHashSet();
        Assert.True(footprints.SetEquals(expected), $"Seed {seed}: footprints {string.Join(", ", footprints)}, expected {string.Join(", ", expected)}.");
        foreach (var box in expected) AssertNoBodyIn(map, box, $"Seed {seed}: the door clearance at {box}");
      }
    }

    [Fact]
    public void Wardrobe_HasFrontClearance()
    {
      var wardrobes = 0;
      foreach (var seed in Enumerable.Range(0, 100))
      {
        // Arrange: A completed map.
        var map = CompletedWorld(seed).Map;

        // Act: Its wardrobes and wardrobe clearances.
        var placed = EntitiesOf(map, Wardrobe);
        var clearances = EntitiesOf(map, WardrobeClearance);
        wardrobes += placed.Count;

        // Assert: One clearance per wardrobe, covering the two cells in front of it (rows 0–1), free of bodies. Two
        // wardrobes in an L may share their front cell; each then has its own clearance there.
        Assert.True(clearances.Count == placed.Count, $"Seed {seed}: {placed.Count} wardrobes, {clearances.Count} clearances.");
        Assert.True(clearances.All(entity => entity is { Kind: EnEntityKind.Reserve, Mount: EnMount.None }), $"Seed {seed}: a clearance is no unmounted reservation.");
        var fronts = placed.Select(wardrobe =>
        {
          var forward = Vector3.Transform(Vector3.UnitY, wardrobe.Rotation);
          var front = new LilPoint(wardrobe.Anchor.X + (int)MathF.Round(forward.X), wardrobe.Anchor.Y + (int)MathF.Round(forward.Y), wardrobe.Anchor.Z);
          return new LilBox(front, new LilPoint(1, 1, ClearanceRows));
        }).OrderBy(box => box.ToString(), StringComparer.Ordinal).ToList();
        var footprints = clearances.Select(entity => Footprint(map, entity)).OrderBy(box => box.ToString(), StringComparer.Ordinal).ToList();
        Assert.True(fronts.SequenceEqual(footprints), $"Seed {seed}: fronts {string.Join(", ", fronts)}, clearances {string.Join(", ", footprints)}.");
        foreach (var front in fronts) AssertNoBodyIn(map, front, $"Seed {seed}: the wardrobe clearance");
      }

      // Assert: The seeds placed wardrobes at all.
      Assert.True(wardrobes > 0, "No seed placed a wardrobe.");
    }

    [Fact]
    public void Wardrobe_IsBoundToItsOwnClearance()
    {
      var wardrobes = 0;
      foreach (var seed in Enumerable.Range(0, 100))
      {
        // Arrange: A completed map.
        var map = CompletedWorld(seed).Map;

        foreach (var wardrobe in EntitiesOf(map, Wardrobe))
        {
          wardrobes++;

          // Act: The wardrobe's links.
          var links = LevelMapQueries.GetLinks(map, LilMapObjectRef.Entity(wardrobe.Id));

          // Assert: Exactly one Bound link, wardrobe first, to a wardrobe clearance whose only link it is.
          Assert.True(links.Count == 1, $"Seed {seed}: wardrobe {wardrobe.Id} has {links.Count} links.");
          var link = links[0];
          Assert.True(link.Kind == EnObjectLinkKind.Bound && link.A == LilMapObjectRef.Entity(wardrobe.Id) && link.B.Kind == EnMapObjectKind.Entity, $"Seed {seed}: wardrobe {wardrobe.Id} link {link}.");
          var clearance = map.Entities[link.B.Id - 1];
          Assert.True(ItemOf(map, clearance) == WardrobeClearance, $"Seed {seed}: wardrobe {wardrobe.Id} is bound to entity {clearance.Id}, not a clearance.");
          Assert.True(LevelMapQueries.GetLinks(map, LilMapObjectRef.Entity(clearance.Id)).Count == 1, $"Seed {seed}: clearance {clearance.Id} has more than one link.");
        }

        // Assert: No other bound link.
        var linked = MapObjects.Live(map.ObjectLinks).Count(link => link.Kind == EnObjectLinkKind.Bound);
        Assert.True(linked == EntitiesOf(map, Wardrobe).Count, $"Seed {seed}: {linked} links for {EntitiesOf(map, Wardrobe).Count} wardrobes.");
      }

      // Assert: The seeds placed wardrobes at all.
      Assert.True(wardrobes > 0, "No seed placed a wardrobe.");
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

    /// <summary>Asserts no live non-reservation entity claiming <see cref="EnOccupancy.Body"/> reaches the cells.</summary>
    private static void AssertNoBodyIn(LilMap map, LilBox cells, string what)
    {
      foreach (var entity in Entities(map).Where(entity => entity.Kind != EnEntityKind.Reserve && (map.EntityTypes[entity.Type].Occupancy & EnOccupancy.Body) != 0))
        Assert.False(Footprint(map, entity).Cells().Any(cells.Contains),
          $"{what} {cells} is reached by {ItemOf(map, entity).Key} (footprint {Footprint(map, entity)}).");
    }
  }

  #endregion

  #region Lights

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
              Inset = new LilInset(WindowInset, WindowInset, WindowInset, WindowInset), PassableFrom = EnOpeningPass.Both,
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

  public sealed class GuaranteedFurnitureTests
  {
    /// <summary>The floor furniture items.</summary>
    private static readonly ItemDef[] Furniture = [Chair, Table, Wardrobe];

    [Fact]
    public void FloorFurnitureWeights_AreChairTableWardrobeFromPropWeights()
    {
      // Act/Assert: Derived from PropWeights, in its order, with its weights.
      Assert.True(FloorFurnitureWeights.SequenceEqual([(Chair, 3), (Table, 2), (Wardrobe, 1)]),
        $"Weights: {string.Join(", ", FloorFurnitureWeights.Select(entry => $"{entry.Item.Key} {entry.Weight}"))}.");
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
        // Arrange: A 4 × 4 room with a test block on every floor cell except the spawn's centre cell, the door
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
        var keys = Furniture.Select(item => item.FullKey).ToHashSet();
        var furniture = Entities(map).Where(entity => keys.Contains(map.Strings[map.EntityTypes[entity.Type].Key])).ToList();

        // Assert: Exactly one piece, covering the free corner.
        Assert.True(furniture.Count == 1 && Footprint(map, furniture[0]).Contains(corner!.Value),
          $"Seed {seed}: {furniture.Count} pieces, first at {(furniture.Count > 0 ? Footprint(map, furniture[0]).ToString() : "-")}, corner {corner}.");

        // Assert: Never a wardrobe (the blocks fill the cells in front of the corner), and its clearance is not left
        // behind either: the item and its reservation are placed together or not at all.
        Assert.True(EntitiesOf(map, Wardrobe).Count == 0, $"Seed {seed}: a wardrobe stands in the corner with its front blocked.");
        Assert.True(EntitiesOf(map, WardrobeClearance).Count == 0, $"Seed {seed}: a wardrobe clearance was left without its wardrobe.");
      }
    }
  }

  #endregion

  #region Collision

  public sealed class CollisionTests
  {
    [Fact]
    public void PlacedEntities_HaveNoConflicts()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: A completed world.
        var world = CompletedWorld(seed);
        foreach (var entity in Entities(world.Map))
        {
          // Act: Remove the entity from a copy and ask whether it would fit again.
          var copy = WorldCopy.Copy(world)!;
          var editor = new LevelMapEditor(copy.Map, seed);
          editor.RemoveEntity(entity.Id);
          var issues = editor.FindEntityConflicts(new LilEntitySpec
          {
            Kind = entity.Kind, Type = entity.Type, SpaceId = entity.SpaceId, Position = entity.Position, Rotation = entity.Rotation,
            Anchor = entity.Anchor, Mount = entity.Mount, PoiId = entity.PoiId,
          });

          // Assert: Nothing else holds its slots and it breaks no placement rule.
          Assert.True(issues.Count == 0,
            $"Seed {seed}, entity {entity.Id} ({ItemOf(world.Map, entity).Key}): {string.Join("; ", issues.Select(issue => issue.Message))}");
        }
      }
    }
  }

  #endregion

  #region Props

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
        var area = floorProps.Sum(FloorArea);
        var wallItems = EntitiesOf(map, WallItems).Count;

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
      Assert.True((FloorArea(Chair), FloorArea(Table), FloorArea(Carpet), FloorArea(Wardrobe)) == (1, 2, 4, 1),
        $"Areas: chair {FloorArea(Chair)}, table {FloorArea(Table)}, carpet {FloorArea(Carpet)}, wardrobe {FloorArea(Wardrobe)}.");
      Assert.True(WallItemCap(new LilBox(new LilPoint(0, 0, 0), new LilPoint(4, 4, 3))) == 4, "Wall item cap of a 4 × 4 room.");
    }
  }

  #endregion

  #region Placement rules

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
            case EnItemPlacement.Reserve:
              Assert.True(entity.Mount == EnMount.None, $"{what}: a reservation is not mounted.");
              break;
          }
        }
      }
    }
  }

  #endregion

  #region Weighted pick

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
