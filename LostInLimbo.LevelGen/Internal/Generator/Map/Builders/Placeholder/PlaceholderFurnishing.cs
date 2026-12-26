using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using static LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder.PlaceholderRoom;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;

/// <summary>
/// Entities of the placeholder room, from the debug assets of the catalog: the entity types, the reservations
/// (<see cref="EnEntityKind.Reserve"/>) of the way onto the roof and the walking paths, the player spawn, one guaranteed piece of floor furniture,
/// one or two lights, props with the reservations some need in front of them, and small items on the furniture.
/// Every placement goes through the editor's collision rules, so entities never overlap, cross walls or cover openings.
/// </summary>
/// <remarks>
/// <para>
/// Two calls, one per builder step: <see cref="Reserve"/> right after the geometry, while the doors are known, then
/// <see cref="Furnish"/>, which needs only the room box, so nothing is read back from the map.
/// </para>
/// <para>
/// What an item is (its box, slots, surfaces, rest faces and clearances) comes from its asset; how it is placed and how often
/// is decided here. Floor items pivot at the bottom center, wall items at the back center, the ceiling lamp at the top center.
/// Floor items get a random quarter turn (the spawn: one of 8 compass directions) and are centered in the cells they
/// cover; wall-bound items turn so local +Y points into the room: −90° on the −X wall, +90° on +X, 0° on −Y, 180° on +Y.
/// </para>
/// <para>
/// Props are budgeted by floor area (cells their footprint covers): a random target between
/// <see cref="MinPropArea"/> and <see cref="MaxPropArea"/>; the guaranteed furniture counts toward it. Wall items take
/// no floor and are capped separately by <see cref="WallItemCap"/>.
/// </para>
/// <para>
/// An item whose asset asks for space in front of it (the wardrobe, the bookcase) comes with a reservation of it, so it can
/// be opened (<see cref="Clearances"/>). Per try the reservation is checked first, then the item; both are added only when both
/// fit, so neither is ever left without the other. Reservations may overlap other reservations (the door clearances); they
/// count no floor area and use no random draws.
/// </para>
/// <para>
/// Random draws, in order: the spawn facing; the furniture key (<see cref="FloorFurniture"/>) and the tries of it
/// and of its fallbacks; the first lamp key and its tries; the second-light roll, key and tries; the prop area target;
/// per prop pick, the weighted key, then its tries (for a placed picture, then its group: per further picture the roll,
/// then its tries); then per support with surfaces (in placement order), per surface, per item: the roll, then the item,
/// the rest face, the quarter turn, the twist and per try the spot (X, then Y), then, for a placed item with a surface
/// of the face it rests on, its pile: per level the roll, then the item as above. Each other try draws its candidate
/// (floor: quarter turn, then cell; wall: column, then the spot along it for a picture; ceiling: cell). Deterministic
/// for the same room and random sequence.
/// </para>
/// <para>
/// Small items (<see cref="SurfaceItems"/>, chosen by a tag in the catalog) are carried: they stand on a surface of a table or a bookcase, rest on one
/// of their rest faces whose height fits the surface's headroom, take the support's cell as anchor and claim no floor.
/// A lying book may get a pile on its cover, up to <see cref="MaxPileDepth"/> items above the furniture; a vase or a
/// standing book ends it, and so does the board above in a compartment (through the headroom). Items get a twist of up
/// to <see cref="MaxSurfaceItemTwist"/> and may overhang an open surface as far as
/// <see cref="StackingRules.MinContactFraction"/> allows; spots that overhang too far are refused tries.
/// </para>
/// </remarks>
internal static class PlaceholderFurnishing
{
  #region Constants

  /// <summary>Directions the spawn may face: compass directions, 360° / this apart about Z (8: 45° steps).</summary>
  public const int SpawnFacings = 8;

  /// <summary>Chance of a second light (with a different key than the first).</summary>
  public const float SecondLightChance = 0.15f;

  /// <summary>Floor cells per cell of the minimum prop area.</summary>
  public const int FloorCellsPerMinPropArea = 8;

  /// <summary>Floor cells per cell of the maximum prop area.</summary>
  public const int FloorCellsPerMaxPropArea = 4;

  /// <summary>Wall columns per allowed wall item (painting, wall clock, picture group).</summary>
  public const int WallColumnsPerWallItem = 4;

  /// <summary>Prop picks allowed per cell of the maximum prop area; ends the loop in a crowded room.</summary>
  public const int PicksPerAreaCell = 4;

  /// <summary>Random spots tried per placement before giving up.</summary>
  public const int PlacementTries = 20;

  /// <summary>Space between a climb's clearance and the ceiling, meters; above the contact distance, so it doesn't claim the ceiling.</summary>
  public const float ClearanceInset = 0.15f;

  /// <summary>Most items placed on one surface of a support.</summary>
  public const int MaxItemsPerSurface = 2;

  /// <summary>Chance of each of the <see cref="MaxItemsPerSurface"/> items of a surface, so surfaces are often bare.</summary>
  public const float SurfaceItemChance = 0.5f;

  /// <summary>Random spots tried per surface item before skipping it.</summary>
  public const int SurfaceItemTries = 6;

  /// <summary>
  /// Largest twist of a surface item on top of its quarter turn, radians (20°), either way, so items are not neatly
  /// aligned with their support.
  /// </summary>
  public const float MaxSurfaceItemTwist = 20f * MathF.PI / 180f;

  /// <summary>Most items in one pile on a piece of furniture, counting the one standing on the furniture.</summary>
  public const int MaxPileDepth = 3;

  /// <summary>Chance of one more item on top of a pile item that carries things (a lying book).</summary>
  public const float PileItemChance = 0.5f;

  /// <summary>Most small pictures (<see cref="Picture"/>) in one group on one wall face.</summary>
  public const int MaxPicturesPerFace = 3;

  /// <summary>Chance of each further picture of a group, after the first on a face.</summary>
  public const float PictureGroupChance = 0.5f;

  /// <summary>Half of a cell, in meters.</summary>
  private const float HalfCell = 0.5f;

  #endregion

  #region Item definitions

  /// <summary>How an item is placed.</summary>
  internal enum EnItemPlacement : byte
  {
    /// <summary>On the floor, centered in the cells it covers, random quarter turn.</summary>
    Floor,
    /// <summary>On the floor, back flush against a wall (wardrobe).</summary>
    WallFloor,
    /// <summary>On a wall, in the middle of a face of <see cref="WindowRow"/>, unless it <see cref="ItemDef.SlidesAlongWall"/>.</summary>
    Wall,
    /// <summary>On the ceiling, in the top layer.</summary>
    Ceiling,
    /// <summary>On a surface of a placed support (table, bookcase), by the surface step.</summary>
    OnSurface,
  }

  /// <summary>One item and how it is placed.</summary>
  /// <param name="Key">Key of its asset.</param>
  /// <param name="Placement">How it is placed.</param>
  /// <param name="Kind">Kind of its entities.</param>
  internal sealed record ItemDef(string Key, EnItemPlacement Placement, EnEntityKind Kind = EnEntityKind.Prop)
  {
    /// <summary>
    /// Whether a <see cref="EnItemPlacement.Wall"/> item hangs at a random spot along its wall face, so several fit on
    /// one; otherwise (the default) it hangs in the middle of the face.
    /// </summary>
    public bool SlidesAlongWall { get; init; }
  }

  /// <summary>The player spawn.</summary>
  public static readonly ItemDef Spawn = new(DebugKeys.Spawn, EnItemPlacement.Floor, EnEntityKind.Spawn);

  /// <summary>Standing lamp.</summary>
  public static readonly ItemDef LampStanding = new(DebugKeys.LampStanding, EnItemPlacement.Floor);

  /// <summary>Ceiling lamp.</summary>
  public static readonly ItemDef LampCeiling = new(DebugKeys.LampCeiling, EnItemPlacement.Ceiling);

  /// <summary>Wall lamp.</summary>
  public static readonly ItemDef LampWall = new(DebugKeys.LampWall, EnItemPlacement.Wall);

  /// <summary>Chair.</summary>
  public static readonly ItemDef Chair = new(DebugKeys.Chair, EnItemPlacement.Floor);

  /// <summary>Table.</summary>
  public static readonly ItemDef Table = new(DebugKeys.Table, EnItemPlacement.Floor);

  /// <summary>Wardrobe, against a wall.</summary>
  public static readonly ItemDef Wardrobe = new(DebugKeys.Wardrobe, EnItemPlacement.WallFloor);

  /// <summary>Bookcase, against a wall.</summary>
  public static readonly ItemDef Bookcase = new(DebugKeys.Bookcase, EnItemPlacement.WallFloor);

  /// <summary>Carpet.</summary>
  public static readonly ItemDef Carpet = new(DebugKeys.Carpet, EnItemPlacement.Floor);

  /// <summary>Wall clock.</summary>
  public static readonly ItemDef WallClock = new(DebugKeys.WallClock, EnItemPlacement.Wall);

  /// <summary>Painting.</summary>
  public static readonly ItemDef Painting = new(DebugKeys.Painting, EnItemPlacement.Wall);

  /// <summary>Small picture, hung in groups of up to <see cref="MaxPicturesPerFace"/> on one wall face.</summary>
  public static readonly ItemDef Picture = new(DebugKeys.Picture, EnItemPlacement.Wall) { SlidesAlongWall = true };

  /// <summary>Every item the catalog must have, in the order their types are added; those of <see cref="SurfaceItems"/> follow.</summary>
  public static readonly IReadOnlyList<ItemDef> Items =
    [Spawn, LampStanding, LampCeiling, LampWall, Chair, Table, Wardrobe, Carpet, WallClock, Painting, Bookcase, Picture];

  /// <summary>
  /// Items placed on surfaces, in pick order: every debug entity of the catalog tagged <see cref="AssetRules.TabletopTag"/>, by key.
  /// Each is as likely as the others. There may be none.
  /// </summary>
  /// <param name="catalog">The catalog.</param>
  /// <returns>The items.</returns>
  internal static IReadOnlyList<ItemDef> SurfaceItems(ThmCatalog catalog) =>
    catalog.Assets.Assets // enumerates in key order
      .Where(entry => entry.Value.Kind == EnThmAssetKind.Entity && entry.Value.Tags.Contains(DebugKeys.OriginTag) && entry.Value.Tags.Contains(AssetRules.TabletopTag))
      .Select(entry => new ItemDef(entry.Key, EnItemPlacement.OnSurface)).ToArray();

  /// <summary>The lights, in fallback order.</summary>
  public static readonly IReadOnlyList<ItemDef> Lamps = [LampStanding, LampCeiling, LampWall];

  /// <summary>Props and their pick weights, in a fixed order.</summary>
  public static readonly IReadOnlyList<(ItemDef Item, int Weight)> PropWeights =
    [(Chair, 3), (Table, 2), (Carpet, 2), (Painting, 2), (Wardrobe, 1), (WallClock, 1), (Bookcase, 1), (Picture, 2)];

  /// <summary>
  /// Floor furniture (floor or wall-floor props claiming Body volume) and their weights, taken from
  /// <see cref="PropWeights"/> in its order: the pick of the guaranteed furniture, and its fallback order.
  /// </summary>
  /// <param name="occupancyOf">Gives the slots an item claims.</param>
  /// <returns>The furniture and its weights.</returns>
  internal static IReadOnlyList<(ItemDef Item, int Weight)> FloorFurniture(Func<ItemDef, EnOccupancy> occupancyOf) =>
    PropWeights.Where(entry => entry.Item.Placement is EnItemPlacement.Floor or EnItemPlacement.WallFloor
      && (occupancyOf(entry.Item) & (EnOccupancy.Body | EnOccupancy.Surface)) == EnOccupancy.Body).ToList();

  /// <summary>
  /// The clearance of stairs: their room cells and their landing, a row of whole cells, 1 wide and
  /// <see cref="StairsLength"/> + 1 long (<see cref="ClimbClearance"/>).
  /// </summary>
  internal static LilEntityTypeSpec StairsClearance => ClimbClearance("reserve.clearance.stairs", StairsLength + 1);

  /// <summary>
  /// The clearance of a ladder: its column alone (<see cref="ClimbClearance"/>); a ladder is thin, so a climber fits in its
  /// cell, and the walking path keeps its approach clear.
  /// </summary>
  internal static LilEntityTypeSpec LadderClearance => ClimbClearance("reserve.clearance.ladder", 1);

  /// <summary>
  /// A climb's clearance: a row of whole cells, 1 wide and <paramref name="length"/> long along local +Y, from the
  /// floor to <see cref="ClearanceInset"/> under the ceiling; pivot at the bottom center. Its sides and bottom touch
  /// their cells' faces, so it also claims the walls and the floor beside it (no painting behind the steps, no carpet
  /// under them), but not the ceiling, where a ladder's hole is.
  /// </summary>
  private static LilEntityTypeSpec ClimbClearance(string key, int length) => new()
  {
    Key = DebugKeys.EntityPrefix + key, Occupancy = EnOccupancy.Body,
    BoxMin = new Vector3(-HalfCell, -length / 2f, 0), BoxMax = new Vector3(HalfCell, length / 2f, MapBuilderPlaceholder.InsideHeight - ClearanceInset),
  };

  #endregion

  #region Budget rules

  /// <summary>Minimum prop floor area for a room: one cell per <see cref="FloorCellsPerMinPropArea"/> floor cells, at least 1.</summary>
  /// <param name="floorCells">Floor cells of the room.</param>
  /// <returns>The minimum area, in cells.</returns>
  internal static int MinPropArea(int floorCells) => Math.Max(1, floorCells / FloorCellsPerMinPropArea);

  /// <summary>Maximum prop floor area: one cell per <see cref="FloorCellsPerMaxPropArea"/> floor cells, at least the minimum.</summary>
  /// <param name="floorCells">Floor cells of the room.</param>
  /// <returns>The maximum area, in cells.</returns>
  internal static int MaxPropArea(int floorCells) => Math.Max(MinPropArea(floorCells), floorCells / FloorCellsPerMaxPropArea);

  /// <summary>Floor cells an item covers when centered in its cells (any quarter turn): ceil(width) × ceil(depth).</summary>
  /// <param name="item">The item's type.</param>
  /// <returns>Its floor area, in cells.</returns>
  internal static int FloorArea(LilEntityType item)
  {
    var size = item.BoxMax - item.BoxMin;
    return CellsSpanned(size.X) * CellsSpanned(size.Y);
  }

  /// <summary>
  /// Most wall items (painting, wall clock, picture group) a room gets as props: one per <see cref="WallColumnsPerWallItem"/>
  /// wall columns. The pictures of a group count once.
  /// </summary>
  /// <param name="room">Room box.</param>
  /// <returns>The cap.</returns>
  internal static int WallItemCap(LilBox room) => WallColumns(room).Count / WallColumnsPerWallItem;

  /// <summary>
  /// Pick one entry with probability proportional to its weight: one draw in [0, total weight), mapped over the
  /// cumulative weights in list order. Deterministic for the same random sequence.
  /// </summary>
  /// <typeparam name="T">Entry type.</typeparam>
  /// <param name="random">Random generator.</param>
  /// <param name="entries">Entries and their non-negative weights, in a fixed order.</param>
  /// <returns>The picked entry.</returns>
  /// <exception cref="ArgumentException">A weight is negative, or the weights sum to zero.</exception>
  internal static T PickWeighted<T>(SeededRandom random, IReadOnlyList<(T Item, int Weight)> entries)
  {
    if (entries.Any(entry => entry.Weight < 0)) throw new ArgumentException("Weights must not be negative.", nameof(entries));
    var total = entries.Sum(entry => entry.Weight);
    if (total <= 0) throw new ArgumentException("Weights must sum to more than zero.", nameof(entries));
    var draw = random.NextInt(total);
    foreach (var (item, weight) in entries)
    {
      if (draw < weight) return item;
      draw -= weight;
    }
    throw new InvalidOperationException("Unreachable: the draw is below the total weight.");
  }

  /// <summary>The floor-layer room cell in front of a door.</summary>
  /// <param name="layout">The room and its doors.</param>
  /// <param name="door">One of the layout's doors.</param>
  /// <returns>The cell.</returns>
  internal static LilPoint ClearanceCell(RoomLayout layout, WallColumn door) => CellBeside(door, layout.Room.Min.Z);

  /// <summary>
  /// The rest faces of an item whose turned height fits a surface's headroom (within
  /// <see cref="MapTolerances.PositionEpsilon"/>), in flag order.
  /// </summary>
  /// <param name="item">The item's type.</param>
  /// <param name="headroom">Room above the surface, meters (<see cref="LevelMapEditor.FindSurfaceHeadroom"/>).</param>
  /// <returns>The faces; empty when the item fits in no pose.</returns>
  internal static List<EnRestFaces> FittingFaces(LilEntityType item, float headroom) =>
    StackingRules.Faces(item.RestFaces).Where(face =>
    {
      var (min, max) = StackingRules.TurnedBounds(item.BoxMin, item.BoxMax, StackingRules.RestRotation(face));
      return max.Z - min.Z <= headroom + MapTolerances.PositionEpsilon;
    }).ToList();

  /// <summary>
  /// The anchor of an item on a surface: the cell holding its position, clamped into the support's footprint, so the
  /// anchor stays the support's when the position lies on a cell's far plane (a top at a grid plane).
  /// </summary>
  /// <param name="position">The item's position, meters.</param>
  /// <param name="supportCells">The support's footprint, <c>[Min, Max)</c>.</param>
  /// <returns>A cell of the footprint.</returns>
  internal static LilPoint SurfaceAnchor(Vector3 position, LilBox supportCells)
  {
    static int Clamp(float value, int min, int maxExclusive) => Math.Min(Math.Max((int)MathF.Floor(value), min), maxExclusive - 1);
    return new LilPoint(Clamp(position.X, supportCells.Min.X, supportCells.Max.X), Clamp(position.Y, supportCells.Min.Y, supportCells.Max.Y),
      Clamp(position.Z, supportCells.Min.Z, supportCells.Max.Z));
  }

  /// <summary>
  /// Add the spawn on the free floor cell nearest the room's center cell (rounded down on an even side). Nearest counts cells
  /// along X plus along Y; further ties go by (Y, X). Free means no conflict, so the spawn stays off the walking paths.
  /// Turned 45°, its box stays inside its cell but comes close enough to a wall to claim its face (refused under a
  /// window); so a cell that refuses the drawn facing is tried facing north, where the box stays 0.2 m off the walls
  /// and fits any cell no reservation covers, except under a window whose wall is so thick that the window comes within the
  /// wall contact distance (here the thick wall, which also pushes the spawn off itself, see <see cref="DrawnFit"/>);
  /// elsewhere by that wall the 0.6 m spawn still stays in its cell. The reservations and those windows always leave
  /// such cells, so the spawn is always placed.
  /// </summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="spawn">The spawn's spec with its drawn rotation; position, anchor and mount are set here.</param>
  /// <param name="room">The room box; its floor is its lowest layer.</param>
  /// <returns>The spawn's id.</returns>
  /// <exception cref="InvalidOperationException">No floor cell is free (a bug: see above).</exception>
  internal static int PlaceSpawn(LevelMapEditor editor, LilEntitySpec spawn, LilBox room)
  {
    var center = new LilPoint(room.Min.X + (room.Size.X - 1) / 2, room.Min.Y + (room.Size.Y - 1) / 2, room.Min.Z);
    var cells =
      from y in Enumerable.Range(room.Min.Y, room.Size.Y)
      from x in Enumerable.Range(room.Min.X, room.Size.X)
      let cell = new LilPoint(x, y, room.Min.Z)
      orderby Math.Abs(x - center.X) + Math.Abs(y - center.Y), y, x
      select cell;
    foreach (var cell in cells)
    {
      foreach (var rotation in new[] { spawn.Rotation, Quaternion.Identity })
      {
        var spec = spawn with { Position = CellCenter(cell), Anchor = cell, Mount = EnMount.Floor, Rotation = rotation };
        if (editor.FindEntityConflicts(spec).Count == 0) return editor.AddEntity(spec);
      }
    }
    throw new InvalidOperationException("No floor cell is free for the spawn in the placeholder room.");
  }

  /// <summary>Center of a cell's floor.</summary>
  private static Vector3 CellCenter(LilPoint cell) => new(cell.X + HalfCell, cell.Y + HalfCell, cell.Z);

  /// <summary>Cells spanned by an extent when centered in whole cells.</summary>
  private static int CellsSpanned(float extent) => Math.Max(1, (int)MathF.Ceiling(extent - MapTolerances.PositionEpsilon));

  #endregion

  /// <summary>
  /// Reserve what the doors' own clearances (<see cref="PlaceholderRoom"/>) don't. For a way onto the roof, its clearance
  /// (<see cref="StairsClearance"/> or <see cref="LadderClearance"/>) over <see cref="RoomClimb.Reserved"/>, turned
  /// along <see cref="RoomClimb.Along"/>, anchored in the cell holding its center and bound to the feature. Then the
  /// walking paths (<see cref="PathKeeper"/>): the cells inside the doors in door order (the first is the root), then the
  /// climb's <see cref="RoomClimb.Approach"/>, are joined by reserved paths. No random draws.
  /// </summary>
  /// <param name="context">Step context (editor).</param>
  /// <param name="inside">The room area.</param>
  /// <param name="layout">The room box and doors, from <see cref="PlaceholderRoom.Build"/>.</param>
  /// <exception cref="InvalidOperationException">A path target could not be joined (cannot happen in an empty built room).</exception>
  public static void Reserve(MapBuildContext context, LilMapArea inside, RoomLayout layout)
  {
    var editor = context.Editor;
    if (layout.Climb is { } climb) ReserveClimb(editor, inside.SpaceId, climb);

    var targets = layout.Doors.Select(door => ClearanceCell(layout, door)).ToList();
    if (layout.Climb is { } way) targets.Add(way.Approach);
    var paths = PathKeeper.Join(editor, inside.Id, targets, DebugKeys.EntityPrefix);
    if (paths.Unjoined.Count > 0)
      throw new InvalidOperationException(Invariant($"Room {inside.Id}: no path to {string.Join(", ", paths.Unjoined)}."));
  }

  /// <summary>The clearance of a way onto the roof, bound to its feature.</summary>
  private static void ReserveClimb(LevelMapEditor editor, int spaceId, RoomClimb climb)
  {
    var clearance = climb.Kind == EnFeatureKind.Stairs ? StairsClearance : LadderClearance;
    var reserved = climb.Reserved;
    var center = new Vector3(reserved.Min.X + reserved.Size.X / 2f, reserved.Min.Y + reserved.Size.Y / 2f, reserved.Min.Z);
    var id = editor.AddEntity(new LilEntitySpec
    {
      Kind = EnEntityKind.Reserve, Type = editor.AddEntityType(clearance), SpaceId = spaceId, Position = center, Mount = EnMount.None,
      Anchor = new LilPoint((int)MathF.Floor(center.X), (int)MathF.Floor(center.Y), reserved.Min.Z), Rotation = MapRules.YawToward(climb.Along),
    });
    editor.AddLink(new LilObjectLinkSpec { Kind = EnObjectLinkKind.Bound, A = LilMapObjectRef.Entity(id), B = LilMapObjectRef.Feature(climb.FeatureId) });
  }

  /// <summary>
  /// Furnish a room whose doors are already reserved (<see cref="Reserve"/>): add the entity types, then the
  /// spawn, the guaranteed furniture, the lights, the props and the small items on the furniture.
  /// </summary>
  /// <param name="context">Step context (editor and random).</param>
  /// <param name="inside">The room area; its bounds are the room box.</param>
  /// <exception cref="InvalidOperationException">
  /// The area owns no cells, or the spawn, a piece of floor furniture or a light fits nowhere (cannot happen in a built room).
  /// </exception>
  public static void Furnish(MapBuildContext context, LilMapArea inside)
  {
    if (inside.Bounds is not { } room) throw new InvalidOperationException(Invariant($"Area {inside.Id} owns no cells."));
    new Furnisher(context, inside.SpaceId, room).Run();
  }

  /// <summary>State of one furnishing run.</summary>
  private sealed class Furnisher
  {
    /// <summary>Step context.</summary>
    private readonly MapBuildContext _context;

    /// <summary>Space of the room.</summary>
    private readonly int _spaceId;

    /// <summary>Room box.</summary>
    private readonly LilBox _room;

    /// <summary>Wall columns of the room, in <see cref="WallColumns"/> order.</summary>
    private readonly IReadOnlyList<WallColumn> _columns;

    /// <summary>Items placed on surfaces (<see cref="SurfaceItems"/>).</summary>
    private readonly IReadOnlyList<ItemDef> _surfaceItems;

    /// <summary>Entity type index of each item (lookup only).</summary>
    private readonly Dictionary<ItemDef, ushort> _types = new();

    /// <summary>Floor area (cells) of the guaranteed furniture; the props budget starts from it.</summary>
    private int _furnitureArea;

    /// <summary>Placed items with surfaces (entity id and item), in placement order.</summary>
    private readonly List<(int Id, ItemDef Item)> _supports = [];

    /// <summary>Creates the run.</summary>
    public Furnisher(MapBuildContext context, int spaceId, LilBox room)
    {
      _context = context;
      _spaceId = spaceId;
      _room = room;
      _columns = WallColumns(room);
      _surfaceItems = SurfaceItems(context.Catalog);
    }

    /// <summary>Room box.</summary>
    private LilBox Room => _room;

    /// <summary>An item's entity type.</summary>
    private LilEntityType TypeOf(ItemDef item) => _context.Editor.Map.EntityTypes[_types[item]];

    /// <summary>Random generator.</summary>
    private SeededRandom Random => _context.Random;

    /// <summary>Run every pass in order: types, spawn, guaranteed furniture, lights, props, surface items.</summary>
    public void Run()
    {
      foreach (var item in Items.Concat(_surfaceItems)) _types.Add(item, CatalogEntries.AddEntityType(_context.Editor, _context.Catalog, item.Key));
      AddSpawn();
      AddGuaranteedFurniture();
      AddLights();
      AddProps();
      AddSurfaceItems();
    }

    /// <summary>The spawn (<see cref="PlaceSpawn"/>), facing one of <see cref="SpawnFacings"/> random compass directions.</summary>
    private void AddSpawn()
    {
      var facing = Random.NextInt(SpawnFacings);
      var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, facing * 2 * MathF.PI / SpawnFacings);
      PlaceSpawn(_context.Editor, Spec(Spawn, Vector3.Zero, default, EnMount.Floor, rotation), Room);
    }

    /// <summary>
    /// One piece of floor furniture, before anything else crowds the floor: a key picked by
    /// <see cref="FloorFurniture"/>, then the other keys in list order, each with the usual random tries; if all
    /// fail, a chair at rotation 0 on the first free floor cell in (Y, X) order.
    /// </summary>
    /// <exception cref="InvalidOperationException">No floor cell is free (cannot happen in a built room).</exception>
    private void AddGuaranteedFurniture()
    {
      var furniture = FloorFurniture(item => TypeOf(item).Occupancy);
      var first = PickWeighted(Random, furniture);
      var placed = TryPlace(first) ? first
        : furniture.Select(entry => entry.Item).Where(item => item != first).FirstOrDefault(item => TryPlace(item));
      placed ??= ScanForChair() ? Chair : null;
      _furnitureArea = placed is null
        ? throw new InvalidOperationException("No floor furniture fits in the placeholder room.")
        : FloorArea(TypeOf(placed));
    }

    /// <summary>A chair at rotation 0 on the first floor cell (in (Y, X) order) where it has no conflicts.</summary>
    /// <returns>Whether it was placed.</returns>
    private bool ScanForChair()
    {
      var editor = _context.Editor;
      for (var y = Room.Min.Y; y < Room.Max.Y; y++)
      {
        for (var x = Room.Min.X; x < Room.Max.X; x++)
        {
          var cell = new LilPoint(x, y, Room.Min.Z);
          var spec = Spec(Chair, CellCenter(cell), cell, EnMount.Floor, Quaternion.Identity);
          if (editor.FindEntityConflicts(spec).Count > 0) continue;
          editor.AddEntity(spec);
          return true;
        }
      }
      return false;
    }

    /// <summary>One light (falling back through the other keys), sometimes a second one with another key.</summary>
    private void AddLights()
    {
      var first = Lamps[Random.NextInt(Lamps.Count)];
      var placed = TryPlace(first) ? first : Lamps.Where(lamp => lamp != first).FirstOrDefault(lamp => TryPlace(lamp));
      if (placed is null) throw new InvalidOperationException("No light fits in the placeholder room.");

      if (!Random.NextBool(SecondLightChance)) return;
      var others = Lamps.Where(lamp => lamp != placed).ToList();
      TryPlace(others[Random.NextInt(others.Count)]);
    }

    /// <summary>
    /// Props until the floor area target is reached (counting the guaranteed furniture) or the pick limit runs out.
    /// </summary>
    private void AddProps()
    {
      var floorCells = Room.Size.X * Room.Size.Y;
      var maxArea = MaxPropArea(floorCells);
      var target = Random.NextIntInclusive(MinPropArea(floorCells), maxArea);
      var wallCap = WallItemCap(Room);
      var (area, wallItems) = (_furnitureArea, 0);
      for (var pick = 0; pick < PicksPerAreaCell * maxArea && area < target; pick++)
      {
        var item = PickWeighted(Random, PropWeights);
        if (item.Placement == EnItemPlacement.Wall)
        {
          if (wallItems >= wallCap) continue;
          var placed = TryPlace(item, () => Candidate(item));
          if (placed == 0) continue;
          wallItems++;
          if (item == Picture) AddPictureGroup(placed);
          continue;
        }
        var itemArea = FloorArea(TypeOf(item));
        if (area + itemArea > maxArea) continue;
        if (TryPlace(item)) area += itemArea;
      }
    }

    /// <summary>Try random spots for an item (<see cref="Candidate"/>); see <see cref="TryPlace(ItemDef, Func{LilEntitySpec})"/>.</summary>
    /// <returns>Whether it was placed.</returns>
    private bool TryPlace(ItemDef item) => TryPlace(item, () => Candidate(item)) != 0;

    /// <summary>
    /// Try spots for an item; add it at the first that fits, with the reservations its asset asks for. Per try the
    /// reservations are checked first (a spot where one can't be held is refused), then the item; all are added
    /// (reservations first) only when all fit, and bound (<see cref="EnObjectLinkKind.Bound"/>, the item first) so removing
    /// any removes all. The editor draws an item
    /// off the walls (<see cref="DrawnFit"/>), so no try needs moving.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="candidate">Draws one candidate spot per try.</param>
    /// <returns>The item's id, or 0 when it wasn't placed. An item with surfaces is recorded as a support for the surface step.</returns>
    private int TryPlace(ItemDef item, Func<LilEntitySpec> candidate)
    {
      var editor = _context.Editor;
      for (var attempt = 0; attempt < PlacementTries; attempt++)
      {
        var spec = candidate();
        if (Clearances.Of(editor, _context.Catalog, spec, item.Key) is not { } reservations) continue;
        if (reservations.Any(reservation => editor.FindEntityConflicts(reservation).Count > 0)) continue;
        if (editor.FindEntityConflicts(spec).Count > 0) continue;
        var reservationIds = reservations.Select(editor.AddEntity).ToList();
        var itemId = editor.AddEntity(spec);
        foreach (var id in reservationIds)
          editor.AddLink(new LilObjectLinkSpec { Kind = EnObjectLinkKind.Bound, A = LilMapObjectRef.Entity(itemId), B = LilMapObjectRef.Entity(id) });
        if (TypeOf(item).Surfaces.Count > 0) _supports.Add((itemId, item));
        return itemId;
      }
      return 0;
    }

    /// <summary>
    /// More small pictures on the face of a placed one: up to <see cref="MaxPicturesPerFace"/> in all, each further one
    /// only with chance <see cref="PictureGroupChance"/>, at random spots along that face (<see cref="WallCandidate(ItemDef, WallColumn)"/>).
    /// </summary>
    /// <param name="firstId">Id of the group's first picture.</param>
    private void AddPictureGroup(int firstId)
    {
      var first = _context.Editor.Map.Entities[firstId - 1];
      var column = _columns.First(candidate => CellBeside(candidate, first.Anchor.Z) == first.Anchor && WallMount(candidate.Wall) == first.Mount);
      for (var extra = 1; extra < MaxPicturesPerFace; extra++)
      {
        if (!Random.NextBool(PictureGroupChance)) continue;
        TryPlace(Picture, () => WallCandidate(Picture, column));
      }
    }

    /// <summary>
    /// Small items on the surfaces of every placed support, in placement order, surface by surface (those of the face it
    /// rests on): up to <see cref="MaxItemsPerSurface"/> items, each only with chance <see cref="SurfaceItemChance"/>,
    /// picked by the surface's headroom (<see cref="LevelMapEditor.FindSurfaceHeadroom"/>, asked once per surface), each
    /// followed by its pile (<see cref="AddPile"/>). Outside the prop budget, since they take no floor.
    /// </summary>
    private void AddSurfaceItems()
    {
      var map = _context.Editor.Map;
      foreach (var (supportId, support) in _supports)
      {
        var face = SupportFrame.RestingFace(map, map.Entities[supportId - 1]);
        var surfaces = TypeOf(support).Surfaces;
        for (var index = 0; index < surfaces.Count; index++)
        {
          if (surfaces[index].Face != face) continue;
          var headroom = _context.Editor.FindSurfaceHeadroom(supportId, index);
          for (var slot = 0; slot < MaxItemsPerSurface; slot++)
          {
            if (!Random.NextBool(SurfaceItemChance)) continue;
            if (TryPlaceOnSurface(supportId, surfaces[index], headroom) is { } placed) AddPile(placed.Id, placed.Item);
          }
        }
      }
    }

    /// <summary>
    /// A pile on a placed item: while it has a surface of the face it rests on and the pile is under
    /// <see cref="MaxPileDepth"/> items, one more item with chance <see cref="PileItemChance"/> on its first such surface,
    /// picked by that surface's headroom. A failed roll or try, or an item carrying nothing, ends the pile.
    /// </summary>
    private void AddPile(int itemId, ItemDef item)
    {
      var map = _context.Editor.Map;
      for (var depth = 1; depth < MaxPileDepth; depth++)
      {
        var face = SupportFrame.RestingFace(map, map.Entities[itemId - 1]);
        var surfaces = TypeOf(item).Surfaces;
        var index = surfaces.ToList().FindIndex(surface => surface.Face == face);
        if (index < 0 || !Random.NextBool(PileItemChance)) return;
        var headroom = _context.Editor.FindSurfaceHeadroom(itemId, index);
        if (TryPlaceOnSurface(itemId, surfaces[index], headroom) is not { } placed) return;
        (itemId, item) = placed;
      }
    }

    /// <summary>
    /// One item on a surface of the face its support rests on: a random item among those that fit its headroom in some
    /// pose, a random rest face that fits, a random quarter turn and twist, then up to <see cref="SurfaceItemTries"/>
    /// random spots where its plan fits (on an open surface widened by the overhang
    /// <see cref="StackingRules.MinContactFraction"/> may allow), each tried through the editor's rules. Placed in the
    /// support's rest frame (<see cref="SupportFrame.Frame"/>). Null when no item fits the surface or no spot is free.
    /// </summary>
    /// <returns>The placed item's id and definition, or null.</returns>
    private (int Id, ItemDef Item)? TryPlaceOnSurface(int supportId, LilEntitySurface surface, float headroom)
    {
      var fitting = _surfaceItems.Where(item => FittingFaces(TypeOf(item), headroom).Count > 0).ToList();
      if (fitting.Count == 0) return null;
      var item = fitting[Random.NextInt(fitting.Count)];
      var type = TypeOf(item);
      var faces = FittingFaces(type, headroom);
      var face = faces[Random.NextInt(faces.Count)];
      var quarter = Random.NextInt(4) * MathF.PI / 2;
      var twist = Random.NextFloat(-MaxSurfaceItemTwist, MaxSurfaceItemTwist);
      var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, quarter + twist);
      var relative = Quaternion.Concatenate(StackingRules.RestRotation(face), turn); // rest face down, then the turn
      var (min, max) = StackingRules.TurnedBounds(type.BoxMin, type.BoxMax, relative);
      var (surfaceMin, surfaceMax) = SupportFrame.SurfaceBounds(surface);
      // Open surfaces: the box may reach past each edge by the share that may overhang (the rule decides per spot).
      var overhang = surface.IsOpenAbove ? 1f - StackingRules.MinContactFraction : 0f;
      var (reachX, reachY) = (overhang * (max.X - min.X), overhang * (max.Y - min.Y));
      var (freeX, freeY) = (surfaceMax.X - surfaceMin.X - (max.X - min.X) + 2 * reachX, surfaceMax.Y - surfaceMin.Y - (max.Y - min.Y) + 2 * reachY);
      if (freeX < 0 || freeY < 0) return null;

      var editor = _context.Editor;
      var support = editor.Map.Entities[supportId - 1];
      var frame = SupportFrame.Frame(support, surface.Face);
      var supportCells = Api.Map.EntityFootprint.Cells(support, editor.Map.EntityTypes[support.Type]);
      for (var attempt = 0; attempt < SurfaceItemTries; attempt++)
      {
        var local = new Vector3(surfaceMin.X - reachX + Random.NextFloat(0f, freeX) - min.X,
          surfaceMin.Y - reachY + Random.NextFloat(0f, freeY) - min.Y, surfaceMin.Z - min.Z);
        var position = support.Position + Vector3.Transform(local, frame);
        var anchor = SurfaceAnchor(position, supportCells);
        var spec = new LilEntitySpec
        {
          Kind = item.Kind, Type = _types[item], SpaceId = _spaceId, Position = position, Anchor = anchor,
          Mount = EnMount.None, Rotation = Quaternion.Normalize(Quaternion.Concatenate(relative, frame)), Support = supportId,
        };
        if (editor.FindEntityConflicts(spec).Count > 0) continue;
        return (editor.AddEntity(spec), item);
      }
      return null;
    }

    /// <summary>A random spot for an item.</summary>
    private LilEntitySpec Candidate(ItemDef item) => item.Placement switch
    {
      EnItemPlacement.Floor => FloorCandidate(item),
      EnItemPlacement.WallFloor => WallFloorCandidate(item),
      EnItemPlacement.Wall => WallCandidate(item),
      EnItemPlacement.Ceiling => CeilingCandidate(item),
      _ => throw new InvalidOperationException($"Item {item.Key} is not placed by random tries."),
    };

    /// <summary>Random quarter turn, then a random block of cells that holds it; centered in that block.</summary>
    private LilEntitySpec FloorCandidate(ItemDef item)
    {
      var quarter = Random.NextInt(4);
      var type = TypeOf(item);
      var size = type.BoxMax - type.BoxMin;
      var (spanX, spanY) = quarter % 2 == 0
        ? (CellsSpanned(size.X), CellsSpanned(size.Y))
        : (CellsSpanned(size.Y), CellsSpanned(size.X));
      var countX = Room.Size.X - spanX + 1;
      var countY = Room.Size.Y - spanY + 1;
      var index = Random.NextInt(countX * countY);
      var cell = new LilPoint(Room.Min.X + index % countX, Room.Min.Y + index / countX, Room.Min.Z);
      var position = new Vector3(cell.X + spanX / 2f, cell.Y + spanY / 2f, cell.Z);
      var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, quarter * MathF.PI / 2);
      return Spec(item, position, cell, EnMount.Floor, rotation);
    }

    /// <summary>Random wall column; the item stands on the floor beside it, back flush with the wall.</summary>
    private LilEntitySpec WallFloorCandidate(ItemDef item)
    {
      var column = _columns[Random.NextInt(_columns.Count)];
      var cell = CellBeside(column, Room.Min.Z);
      var type = TypeOf(item);
      var halfDepth = (type.BoxMax.Y - type.BoxMin.Y) / 2;
      return Spec(item, OnWall(column, cell.Z) + InwardNormal(column.Wall) * halfDepth, cell, EnMount.Floor, FacingRoom(column.Wall));
    }

    /// <summary>Random wall column; the item hangs on it (<see cref="WallCandidate(ItemDef, WallColumn)"/>).</summary>
    private LilEntitySpec WallCandidate(ItemDef item) => WallCandidate(item, _columns[Random.NextInt(_columns.Count)]);

    /// <summary>
    /// The item hung in the middle of a wall column's face in the window row. An item that <see cref="ItemDef.SlidesAlongWall"/>
    /// gets a random spot along the face instead (one draw), reaching past either edge by the share the mount contact rule
    /// (<see cref="StackingRules.MinContactFraction"/>) may allow; a spot over an opening is a refused try.
    /// </summary>
    private LilEntitySpec WallCandidate(ItemDef item, WallColumn column)
    {
      var cell = CellBeside(column, Room.Min.Z + WindowRow);
      var position = OnWall(column, cell.Z + HalfCell);
      if (item.SlidesAlongWall)
      {
        var type = TypeOf(item);
        var width = type.BoxMax.X - type.BoxMin.X;
        var reach = (1f - StackingRules.MinContactFraction) * width;
        var along = column.U - reach + width / 2 + Random.NextFloat(0f, 1f - width + 2 * reach);
        position = column.Wall.Axis == EnDimension.X ? position with { Y = along } : position with { X = along };
      }
      return Spec(item, position, cell, WallMount(column.Wall), FacingRoom(column.Wall));
    }

    /// <summary>Random top-layer cell; the item hangs from the center of its ceiling.</summary>
    private LilEntitySpec CeilingCandidate(ItemDef item)
    {
      var index = Random.NextInt(Room.Size.X * Room.Size.Y);
      var cell = new LilPoint(Room.Min.X + index % Room.Size.X, Room.Min.Y + index / Room.Size.X, Room.Min.Z + Room.Size.Z - 1);
      var position = CellCenter(cell) + new Vector3(0, 0, 1);
      return Spec(item, position, cell, EnMount.Ceiling, Quaternion.Identity);
    }

    /// <summary>The point on a wall column's plane at the column's center and a height.</summary>
    private static Vector3 OnWall(WallColumn column, float z)
    {
      var wall = column.Wall;
      return wall.Axis == EnDimension.X
        ? new Vector3(wall.Plane, column.U + HalfCell, z)
        : new Vector3(column.U + HalfCell, wall.Plane, z);
    }

    /// <summary>Unit normal of a wall pointing into the room.</summary>
    private static Vector3 InwardNormal(RoomWall wall)
    {
      var sign = wall.IsPlus ? -1 : 1;
      return wall.Axis == EnDimension.X ? new Vector3(sign, 0, 0) : new Vector3(0, sign, 0);
    }

    /// <summary>Rotation about Z turning local +Y into the room.</summary>
    private static Quaternion FacingRoom(RoomWall wall)
    {
      var angle = (wall.Axis, wall.IsPlus) switch
      {
        (EnDimension.X, false) => -MathF.PI / 2,
        (EnDimension.X, true) => MathF.PI / 2,
        (_, false) => 0f,
        _ => MathF.PI,
      };
      return Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle);
    }

    /// <summary>A spec for an item in the room's space.</summary>
    private LilEntitySpec Spec(ItemDef item, Vector3 position, LilPoint anchor, EnMount mount, Quaternion rotation) => new()
    {
      Kind = item.Kind, Type = _types[item], SpaceId = _spaceId, Position = position, Anchor = anchor, Mount = mount, Rotation = rotation,
    };
  }
}
