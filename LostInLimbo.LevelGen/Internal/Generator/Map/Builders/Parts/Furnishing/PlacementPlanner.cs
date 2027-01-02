using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// Furnishes one area during one step: picks assets by role, finds places for them and adds them with the space they keep clear.
/// Everything a room's parts place goes through it, so all of them respect doors, paths, kept spots and each other. Deterministic
/// for the same map and random sequence.
/// </summary>
/// <remarks>
/// A planner may work on one patch of a large room only (<see cref="ForPatch"/>). It then sees that patch as a small room of its own, so
/// its work doesn't grow with the whole room, and the planner of the whole room learns what it places.
/// </remarks>
internal sealed class PlacementPlanner
{
  /// <summary>Beginning of the type keys of what an item keeps clear.</summary>
  private const string ClearancePrefix = "reserve.clearance.";

  /// <summary>Beginning of the type keys of what an opening keeps clear.</summary>
  private const string OpeningClearancePrefix = Clearances.OpeningKeyPrefix;

  /// <summary>Places tried for something on a piece of furniture before it is left out.</summary>
  private const int StandTries = 8;

  /// <summary>Size along X and Y no asset reaches, for queries that only limit the height, meters.</summary>
  private const float AnyWidth = 1000f;

  /// <summary>Context of the step.</summary>
  private readonly MapBuildContext _context;

  /// <summary>The planner of the whole area; null for that one itself.</summary>
  private readonly PlacementPlanner? _whole;

  /// <summary>Whether things that can't be done without stand in even rows.</summary>
  private readonly bool _isRegular;

  /// <summary>Lines in the area where things may stand without a wall.</summary>
  private readonly IReadOnlyList<FreeLine> _lines;

  /// <summary>Orders drawn before, by the keys drawn from, so the same models come again; null to draw anew each time.</summary>
  private readonly Dictionary<string, IReadOnlyList<ThmCandidate<ThmAsset>>>? _looks;

  /// <summary>Ids of the entities by the column of their anchor, kept by the planner of the whole area; null until a patch needs it.</summary>
  private Dictionary<(int X, int Y), List<int>>? _byColumn;

  /// <summary>Read the area as it is now.</summary>
  /// <param name="context">Context of the step.</param>
  /// <param name="brief">The area.</param>
  /// <param name="tuning">Tuning of its builder.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public PlacementPlanner(MapBuildContext context, AreaBrief brief, RoomTuning tuning)
  {
    _context = context ?? throw new ArgumentNullException(nameof(context));
    Brief = brief ?? throw new ArgumentNullException(nameof(brief));
    Tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
    Random = context.Random;

    var floor = brief.Cells.Cells().Where(IsFloorCell).ToArray();
    Room = new LayoutRoom(floor, WallDepth, EntriesOf(brief, floor));
    foreach (var cell in floor)
      if (Editor.IsVolumeHeld(SpaceId, cell)) Room.Held.Add(cell);
    foreach (var entity in LiveEntities())
    {
      if (entity.Kind == EnEntityKind.Poi) Room.Reachable.Add(Around(EntityFootprint.Cells(entity, TypeOf(entity))));
      if (entity.Kind == EnEntityKind.Reserve && IsItemClearance(TypeOf(entity))) KeepInReach(FloorCellsOf(entity));
    }
    Room.ForgetUnreachable();
    _lines = MiddleLines(floor);
  }

  /// <summary>Plan one patch of a large room.</summary>
  private PlacementPlanner(PlacementPlanner whole, RoomPatch patch, SeededRandom random,
    Dictionary<string, IReadOnlyList<ThmCandidate<ThmAsset>>>? looks, bool isRegular)
  {
    _isRegular = isRegular;
    (_context, _whole, Brief, Tuning, Random, _looks, _lines) = (whole._context, whole, whole.Brief, whole.Tuning, random, looks, [patch.Middle]);
    var room = whole.Room;
    var floor = patch.Block.Concat(patch.Lanes).ToArray();
    // The lanes are joined outside the patch, so the player may come from any of them.
    Room = new LayoutRoom(floor, room.WallDepth, [.. patch.Lanes, .. room.Entries.Where(patch.Block.Contains)], patch.Lanes);
    foreach (var cell in floor)
    {
      if (room.Held.Contains(cell)) Room.Held.Add(cell);
      if (room.Kept.Contains(cell)) Room.Kept.Add(cell);
    }
    foreach (var group in room.Reachable)
      if (group.Any(patch.Block.Contains)) Room.Reachable.Add(group);
    Room.ForgetUnreachable();
  }

  /// <summary>Plan one patch of the area as a small room of its own. Things placed there are known here at once, but not the other way round.</summary>
  /// <param name="patch">A patch of this planner's room.</param>
  /// <param name="random">Draws for the patch.</param>
  /// <param name="looks">Shared by patches that get the same models; null when each draws its own.</param>
  /// <param name="isRegular">Whether its fixtures (<see cref="Lay"/>) stand in even rows.</param>
  /// <returns>The planner.</returns>
  /// <exception cref="InvalidOperationException">This planner works on a patch itself.</exception>
  public PlacementPlanner ForPatch(RoomPatch patch, SeededRandom random, Dictionary<string, IReadOnlyList<ThmCandidate<ThmAsset>>>? looks = null,
    bool isRegular = false)
  {
    if (_whole is not null) throw new InvalidOperationException("A patch has no patches.");
    if (_byColumn is null)
    {
      _byColumn = [];
      foreach (var entity in LiveEntities()) AddToColumn(entity);
    }
    return new PlacementPlanner(this, patch, random, looks, isRegular);
  }

  /// <summary>The area.</summary>
  public AreaBrief Brief { get; }

  /// <summary>Tuning of the area's builder.</summary>
  public RoomTuning Tuning { get; }

  /// <summary>
  /// How spacious the area is for its kind, from 0 to 1; its builder sets it. A patch isn't spacious: it is furnished like a room of the usual size.
  /// </summary>
  public float Spaciousness { get; set; }

  /// <summary>Its floor as it is now.</summary>
  public LayoutRoom Room { get; }

  /// <summary>Context of the step.</summary>
  public MapBuildContext Context => _context;

  /// <summary>Draws for everything planned here.</summary>
  public SeededRandom Random { get; }

  /// <summary>Editor of the map.</summary>
  public LevelMapEditor Editor => _context.Editor;

  /// <summary>Space of the area.</summary>
  public int SpaceId => Brief.Area.SpaceId;

  /// <summary>The live space of the area.</summary>
  private LilSpace Space => _context.Map.Spaces[SpaceId - 1];

  #region Choosing

  /// <summary>Draw whether something comes that is more frequent in spacious rooms.</summary>
  /// <param name="chance">Its chance.</param>
  /// <returns>Whether it comes.</returns>
  public bool Draws(ChanceRange chance) => Random.NextBool(chance.At(Spaciousness));

  /// <summary>
  /// The assets for a role that suit the area: one drawn by weight, then the others, the largest first.
  /// </summary>
  /// <param name="require">Tags they must have.</param>
  /// <param name="maxBox">Size of the largest box that fits; null for any that isn't higher than the room.</param>
  /// <returns>The assets; empty when the theme has none.</returns>
  public IReadOnlyList<ThmCandidate<ThmAsset>> Choose(IReadOnlyList<string> require, Vector3? maxBox = null) => FirstDrawn(Candidates(require, maxBox));

  /// <summary>The assets for a role that suit the area.</summary>
  /// <param name="require">Tags they must have.</param>
  /// <param name="maxBox">Size of the largest box that fits; null for any that isn't higher than the room.</param>
  /// <returns>The assets by key; empty when the theme has none.</returns>
  public IReadOnlyList<ThmCandidate<ThmAsset>> Candidates(IReadOnlyList<string> require, Vector3? maxBox = null) => _context.Themes.Candidates(new ThmQuery
  {
    Kind = EnThmAssetKind.Entity, Path = Brief.Path?.Path, AreaTags = Brief.Tags, Degeneration = Brief.Degeneration, Require = require,
    MaxBox = maxBox ?? new Vector3(AnyWidth, AnyWidth, FreeHeight),
  });

  /// <summary>Draw one of several candidates by weight and put it first; the others follow, the largest first.</summary>
  /// <param name="candidates">The candidates.</param>
  /// <returns>All of them in the new order.</returns>
  public IReadOnlyList<ThmCandidate<ThmAsset>> FirstDrawn(IReadOnlyList<ThmCandidate<ThmAsset>> candidates)
  {
    var known = _looks is null ? "" : string.Join("|", candidates.Select(candidate => candidate.Key));
    if (_looks is not null && _looks.TryGetValue(known, out var before)) return before;
    if (ThemeSelector.Pick(candidates, Random) is not { } drawn) return [];
    IReadOnlyList<ThmCandidate<ThmAsset>> order =
    [
      drawn,
      .. candidates.Where(candidate => candidate.Key != drawn.Key)
        .OrderByDescending(candidate => FloorArea(candidate.Entry)).ThenBy(candidate => candidate.Key, StringComparer.Ordinal),
    ];
    _looks?.Add(known, order);
    return order;
  }

  /// <summary>The height between floor and ceiling where the room is highest, meters.</summary>
  public float FreeHeight => Room.Floor.Count == 0 ? 0f : Room.Floor.Max(HeightAt);

  /// <summary>The height between floor and ceiling over a floor cell, meters.</summary>
  /// <param name="cell">The floor cell.</param>
  /// <returns>The height.</returns>
  public float HeightAt(LilPoint cell)
  {
    var top = TopCell(cell);
    return top.Z + 1 - cell.Z - HalfDepth(top, EnMount.Ceiling) - HalfDepth(cell, EnMount.Floor);
  }

  /// <summary>The highest cell of the room over a floor cell without a slab between.</summary>
  /// <param name="cell">The floor cell.</param>
  /// <returns>The cell.</returns>
  public LilPoint TopCell(LilPoint cell)
  {
    var top = cell;
    while (!Blocks(top, EnMount.Ceiling) && top.Move(EnDimension.Z, 1) is var next && Brief.Cells.Contains(next)
      && Space.GetCell(next).Fill == EnCellFill.Empty) top = next;
    return top;
  }

  /// <summary>Size of an asset seen from above, square meters.</summary>
  private static float FloorArea(ThmAsset asset)
  {
    var size = asset.Box!.Max - asset.Box.Min;
    return size.X * size.Y;
  }

  #endregion

  #region Placing

  /// <summary>Whether the map takes an item at a place, with all it keeps clear.</summary>
  /// <param name="place">The place.</param>
  /// <returns>True when nothing forbids it.</returns>
  public bool Accepts(LayoutPlace place) => Reserve(place.Item.Key, SpecOf(place)) is not null;

  /// <summary>
  /// Find places for things the area can't do without, together: at walls, and back to back in the middle where the walls don't suffice.
  /// </summary>
  /// <param name="fixtures">The things, the most important first; for each what it may be, the first choice first.</param>
  /// <param name="accepts">Refuses places the map doesn't take, at least those <see cref="Accepts"/> does.</param>
  /// <returns>One entry per thing: its place, or null when there is none.</returns>
  public IReadOnlyList<LayoutPlace?> Lay(IReadOnlyList<IReadOnlyList<LayoutItem>> fixtures, Func<LayoutPlace, bool> accepts) =>
    new FixtureLayout(Room, Tuning.LayoutTries, _isRegular ? null : Random, accepts, _lines, _isRegular).Find(fixtures);

  /// <summary>
  /// Find a place at a wall for a single piece of furniture and put it there. In a patch of a large room, where there may be no wall, the
  /// middle of the patch will do as well.
  /// </summary>
  /// <param name="choice">What it may be, the first choice first.</param>
  /// <param name="suits">Refuses further places, besides those the map doesn't take; null for none.</param>
  /// <returns>Id of the entity; null when nothing fits.</returns>
  public int? PlaceAtWall(IReadOnlyList<LayoutItem> choice, Func<LayoutPlace, bool>? suits = null)
  {
    Func<LayoutPlace, bool> accepts = suits is null ? Accepts : place => suits(place) && Accepts(place);
    var place = new FixtureLayout(Room, Tuning.LayoutTries, Random, accepts, _whole is null ? null : _lines).Find([choice])[0];
    return place is null ? null : Add(place);
  }

  /// <summary>Put an item at a place and bind what it keeps clear to it.</summary>
  /// <param name="place">The place.</param>
  /// <returns>Id of the entity; null when the map refuses it.</returns>
  public int? Add(LayoutPlace place)
  {
    if (Add(place.Item.Key, SpecOf(place)) is not { } id) return null;
    KeepInReach(place.Front);
    return id;
  }

  /// <summary>
  /// Put an item somewhere and bind what it keeps clear to it. Its asset names the type; where that has versions for walls, the one for the walls it touches
  /// there does.
  /// </summary>
  /// <param name="key">Key of the asset.</param>
  /// <param name="spec">Where it goes; type and space are set here.</param>
  /// <returns>Id of the entity; null when the map refuses it, or when something could no longer be reached.</returns>
  public int? Add(string key, LilEntitySpec spec)
  {
    spec = spec with { SpaceId = SpaceId, Type = CatalogEntries.AddEntityType(Editor, _context.Catalog, key) };
    if (_context.Themes.Versions.HasVersions(key))
    {
      // No version takes more space than its base, which the place was found with, so it suits every version.
      key = _context.Themes.Versions.For(key, WallContact.SidesOf(_context.Map, EntityOf(spec)));
      spec = spec with { Type = CatalogEntries.AddEntityType(Editor, _context.Catalog, key) };
    }
    if (Reserve(key, spec) is not { } reservations || !KeepsAccess(spec)) return null;

    var id = Editor.AddEntity(spec);
    foreach (var reservation in reservations)
      Editor.AddLink(new LilObjectLinkSpec
      {
        Kind = EnObjectLinkKind.Bound, A = LilMapObjectRef.Entity(id), B = LilMapObjectRef.Entity(Editor.AddEntity(reservation)),
      });
    var entity = Editor.Map.Entities[id - 1];
    foreach (var cell in FloorCellsOf(entity))
      if (Editor.IsVolumeHeld(SpaceId, cell))
      {
        Room.Held.Add(cell);
        _whole?.Room.Held.Add(cell);
      }
    (_whole ?? this).AddToColumn(entity);
    return id;
  }

  /// <summary>Hang an item on a wall.</summary>
  /// <param name="key">Key of the asset; its pivot is in the middle of its back.</param>
  /// <param name="wall">Side of the room the wall is on.</param>
  /// <param name="floorCell">A floor cell at the wall.</param>
  /// <param name="along">Middle of the item along the wall, meters.</param>
  /// <param name="height">Middle of the item above the floor's plane, meters.</param>
  /// <returns>Id of the entity; null when the map refuses it.</returns>
  public int? Hang(string key, EnMount wall, LilPoint floorCell, float along, float height)
  {
    var position = WallFrame.Point(wall, WallFrame.Plane(floorCell, wall), along, floorCell.Z + height);
    var anchor = new LilPoint(floorCell.X, floorCell.Y, (int)MathF.Floor(position.Z));
    anchor = anchor.Move(WallFrame.Along(wall), (int)MathF.Floor(along) - DrawnFit.Get(anchor, WallFrame.Along(wall)));
    if (!Brief.Cells.Contains(anchor) || !MapRules.HasSupport(_context.Map, Space, anchor, wall)) return null;
    return Add(key, new LilEntitySpec { Kind = EnEntityKind.Prop, Position = position, Rotation = WallFrame.Rotation(wall), Anchor = anchor, Mount = wall });
  }

  /// <summary>Hang an item on the first of some spots that takes it.</summary>
  /// <param name="choice">What it may be, the first choice first.</param>
  /// <param name="spots">The spots in the order to try them.</param>
  /// <param name="height">Middle of the item above the floor's plane, meters.</param>
  /// <returns>Id of the entity; null when nothing fits.</returns>
  public int? HangAtFirst(IReadOnlyList<ThmCandidate<ThmAsset>> choice, IReadOnlyList<WallSpot> spots, float height)
  {
    foreach (var candidate in choice)
      foreach (var spot in spots)
        if (Hang(candidate.Key, spot.Wall, spot.Cell, spot.Along, height) is { } id) return id;
    return null;
  }

  /// <summary>Stand a small item somewhere on a piece of furniture or in it, and all of it on one surface, which is picked at random.</summary>
  /// <param name="support">The furniture.</param>
  /// <param name="item">The item; it has to be able to rest on its bottom.</param>
  /// <param name="isInside">Whether it goes into a compartment, such as the inside of a cabinet, instead of on a surface that is open above.</param>
  /// <param name="isFacingMiddle">
  /// Whether its front faces the middle of all surfaces on that side of the furniture, e.g. the inside of a tray from its rim; where there is no room for
  /// that, it stands a quarter turn to it. Otherwise it is turned like the furniture.
  /// </param>
  /// <returns>Id of the entity; null when no surface is large and free enough.</returns>
  public int? StandOn(LilEntity support, ThmCandidate<ThmAsset> item, bool isInside = false, bool isFacingMiddle = false)
  {
    var face = SupportFrame.RestingFace(_context.Map, support);
    if (face == EnRestFaces.None) return null;
    var (box, type, frame) = (item.Entry.Box!, TypeOf(support), SupportFrame.Frame(support, face));
    var cells = EntityFootprint.Cells(support, type);
    var surfaces = Enumerable.Range(0, type.Surfaces.Count).Where(index => type.Surfaces[index].Face == face && type.Surfaces[index].IsOpenAbove != isInside).ToList();
    Random.Shuffle(surfaces);
    foreach (var index in surfaces)
    {
      if (Editor.FindSurfaceHeadroom(support.Id, index) < box.Max.Z - box.Min.Z) continue;
      var bounds = SupportFrame.SurfaceBounds(type.Surfaces[index]);
      if (!isFacingMiddle)
      {
        if (StandWithin(bounds, box.Min, box.Max, frame) is { } id) return id;
        continue;
      }
      var facing = QuarterTurnsToMiddle(type, face, bounds);
      foreach (var quarters in new[] { facing, facing + 1 })
      {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, quarters * MathF.PI / 2);
        var (turnedMin, turnedMax) = StackingRules.TurnedBounds(box.Min, box.Max, turn);
        if (StandWithin(bounds, turnedMin, turnedMax, frame * turn) is { } id) return id;
      }
    }
    return null;

    // Tries random places on one surface. The box is that of the item, turned as it is to stand, in the frame of the surface.
    int? StandWithin((Vector3 Min, Vector3 Max) bounds, Vector3 boxMin, Vector3 boxMax, Quaternion rotation)
    {
      var (low, free) = (bounds.Min - boxMin, bounds.Max - bounds.Min - (boxMax - boxMin));
      if (free.X < 0 || free.Y < 0) return null;
      for (var attempt = 0; attempt < StandTries; attempt++)
      {
        var place = new Vector3(low.X + Random.NextFloat(0f, free.X), low.Y + Random.NextFloat(0f, free.Y), low.Z);
        var position = support.Position + Vector3.Transform(place, frame);
        var spec = new LilEntitySpec
        {
          Kind = EnEntityKind.Prop, Position = position, Rotation = rotation, Anchor = SurfacePlacing.SurfaceAnchor(position, cells), Mount = EnMount.None,
          Support = support.Id,
        };
        if (Add(item.Key, spec) is { } id) return id;
      }
      return null;
    }
  }

  /// <summary>
  /// How many quarter turns, counterclockwise from above, make the front (+Y) of something on a surface face the middle of all surfaces on the same side
  /// of the furniture.
  /// </summary>
  /// <param name="type">Type of the furniture.</param>
  /// <param name="face">Side of the furniture the surfaces are on.</param>
  /// <param name="bounds">Bounds of the surface, in the frame of that side.</param>
  /// <returns>0 to 3; 0 for a surface in the middle.</returns>
  private static int QuarterTurnsToMiddle(LilEntityType type, EnRestFaces face, (Vector3 Min, Vector3 Max) bounds)
  {
    var all = type.Surfaces.Where(surface => surface.Face == face).Select(SupportFrame.SurfaceBounds).ToList();
    var (min, max) = (all.Select(other => other.Min).Aggregate(Vector3.Min), all.Select(other => other.Max).Aggregate(Vector3.Max));
    var way = (min + max - bounds.Min - bounds.Max) / 2;
    if (MathF.Abs(way.X) > MathF.Abs(way.Y) + MapTolerances.PositionEpsilon) return way.X > 0 ? 3 : 1;
    return way.Y < -MapTolerances.PositionEpsilon ? 2 : 0;
  }

  /// <summary>Stand the first small item of a role that fits somewhere on a piece of furniture or in it (<see cref="StandOn"/>), drawn by weight.</summary>
  /// <param name="support">The furniture.</param>
  /// <param name="role">Tag that the item must have.</param>
  /// <param name="isInside">Whether it goes into a compartment instead of on a surface that is open above.</param>
  /// <param name="isFacingMiddle">Whether its front faces the middle of the furniture, or stands a quarter turn to it, instead of being turned like it.</param>
  /// <returns>Id of the entity; null when the area has no such asset, or none fits.</returns>
  public int? StandFirst(LilEntity support, string role, bool isInside = false, bool isFacingMiddle = false)
  {
    foreach (var item in Choose([role]))
      if (StandOn(support, item, isInside, isFacingMiddle) is { } id) return id;
    return null;
  }

  /// <summary>Put something at a place where an entity holds it, e.g. a roll of paper on its bar: drawn among the assets with the tag that the place takes.</summary>
  /// <param name="support">The entity that is to hold it.</param>
  /// <param name="hold">Index of the place (<see cref="ThmAsset.Holds"/>).</param>
  /// <param name="role">Another tag that it must have, where the place takes things of several kinds; null for any of them.</param>
  /// <returns>Id of the held entity; null when the area has no such asset, or there is no room for it.</returns>
  /// <exception cref="ArgumentOutOfRangeException">The entity has no such place.</exception>
  public int? PutInHold(LilEntity support, int hold, string? role = null)
  {
    if (AssetOf(support) is not { } holder || hold < 0 || hold >= holder.Holds.Count) throw new ArgumentOutOfRangeException(nameof(hold), hold, "The entity has no such hold.");
    if (Choose(role is null ? [holder.Holds[hold].Takes] : [holder.Holds[hold].Takes, role]) is not [var item, ..]) return null;
    return Add(item.Key, new LilEntitySpec
    {
      Kind = EnEntityKind.Prop, Position = StackingRules.HoldPosition(support, holder.Holds[hold].Position), Rotation = support.Rotation, Anchor = support.Anchor,
      Mount = EnMount.None, Support = support.Id, Hold = hold,
    });
  }

  /// <summary>The middle of every wall face over a floor cell, in random order.</summary>
  /// <returns>The spots.</returns>
  public IReadOnlyList<WallSpot> ShuffledWallSpots()
  {
    var spots = new List<WallSpot>();
    foreach (var cell in Room.Floor)
      foreach (var wall in WallFrame.Walls)
        if (Room.WallDepth(cell, wall) is not null) spots.Add(new WallSpot(wall, cell, DrawnFit.Get(cell, WallFrame.Along(wall)) + 0.5f));
    Random.Shuffle(spots);
    return spots;
  }

  /// <summary>
  /// The places for something wider than a cell, in random order: the middle of every wall face over a floor cell, and between every two
  /// such faces side by side.
  /// </summary>
  /// <returns>The spots.</returns>
  public IReadOnlyList<WallSpot> ShuffledWideWallSpots()
  {
    var spots = new List<WallSpot>();
    foreach (var cell in Room.Floor)
      foreach (var wall in WallFrame.Walls)
      {
        if (Room.WallDepth(cell, wall) is null) continue;
        var (axis, next) = (WallFrame.Along(wall), cell.Move(WallFrame.Along(wall), 1));
        spots.Add(new WallSpot(wall, cell, DrawnFit.Get(cell, axis) + 0.5f));
        if (Room.IsFloor(next) && Room.WallDepth(next, wall) is not null) spots.Add(new WallSpot(wall, cell, DrawnFit.Get(next, axis)));
      }
    Random.Shuffle(spots);
    return spots;
  }

  /// <summary>Whether the wall over the middle of an item has room for something: wall all behind it, and no opening there.</summary>
  /// <param name="place">Where the item stands.</param>
  /// <param name="choice">What is to hang there; one that fits is enough.</param>
  /// <param name="height">Middle of what hangs there above the floor's plane, meters.</param>
  /// <returns>True when one of them has wall behind it.</returns>
  public bool HasWallAbove(LayoutPlace place, IReadOnlyList<ThmCandidate<ThmAsset>> choice, float height)
  {
    if (place.IsFree) return false;
    var pivot = WallFrame.Point(place.Wall, WallFrame.Plane(place.Anchor, place.Wall), DrawnFit.Get(place.Position, WallFrame.Along(place.Wall)),
      place.Anchor.Z + height);
    foreach (var cell in place.Cells)
      if (Room.WallDepth(cell, place.Wall) is not null)
        return choice.Any(candidate => HasWallBehind(cell, place.Wall, pivot, candidate.Entry));
    return false;
  }

  /// <summary>Whether something hung on a wall has wall behind all of it, outside every opening.</summary>
  /// <param name="floorCell">A floor cell at the wall.</param>
  /// <param name="wall">Side of the room the wall is on.</param>
  /// <param name="pivot">Pivot of the thing; only its place along the wall and its height count.</param>
  /// <param name="asset">The thing.</param>
  private bool HasWallBehind(LilPoint floorCell, EnMount wall, Vector3 pivot, ThmAsset asset)
  {
    const float epsilon = MapTolerances.PositionEpsilon;
    var along = WallFrame.Along(wall);
    var (a, b) = (pivot + WallFrame.Turn(wall, asset.Box!.Min), pivot + WallFrame.Turn(wall, asset.Box!.Max));
    var (min, max) = (Vector3.Min(a, b), Vector3.Max(a, b));
    for (var z = (int)MathF.Floor(min.Z + epsilon); z < max.Z - epsilon; z++)
      for (var u = (int)MathF.Floor(DrawnFit.Get(min, along) + epsilon); u < DrawnFit.Get(max, along) - epsilon; u++)
      {
        var cell = new LilPoint(floorCell.X, floorCell.Y, z).Move(along, u - DrawnFit.Get(floorCell, along));
        if (!IsWallBehind(cell, wall, min, max)) return false;
      }
    return true;
  }

  /// <summary>Whether a cell of the area has a wall at a side, and a box in front of it is beside the wall's opening if there is one.</summary>
  private bool IsWallBehind(LilPoint cell, EnMount wall, Vector3 min, Vector3 max) =>
    Brief.Cells.Contains(cell) && WallContact.IsWallBehind(_context.Map, Space, cell, wall, min, max);

  /// <summary>The entity spec of an item at a place; its type is added to the map.</summary>
  private LilEntitySpec SpecOf(LayoutPlace place) => new()
  {
    Kind = EnEntityKind.Prop, Type = CatalogEntries.AddEntityType(Editor, _context.Catalog, place.Item.Key), SpaceId = SpaceId,
    Position = place.Position, Rotation = place.Rotation, Anchor = place.Anchor, Mount = EnMount.Floor,
  };

  /// <summary>
  /// What an item keeps clear, or null when the item or some of that doesn't fit. The map wouldn't notice when an item asks for a kept
  /// spot to be clear, since reservations never conflict with each other, nor when something flat on a wall reaches into one.
  /// </summary>
  private IReadOnlyList<LilEntitySpec>? Reserve(string key, LilEntitySpec spec)
  {
    if (Clearances.Of(Editor, _context.Catalog, spec, key) is not { } reservations) return null;
    if (Room.Kept.Count > 0 && CellsOf(spec).Any(IsOverKept)) return null;
    foreach (var reservation in reservations)
      if (Editor.FindEntityConflicts(reservation).Count > 0 || CellsOf(reservation).Any(IsOverKept)) return null;
    return Editor.FindEntityConflicts(spec).Count > 0 ? null : reservations;
  }

  /// <summary>Whether a cell belongs to the column over a kept spot that somebody standing there needs.</summary>
  private bool IsOverKept(LilPoint cell)
  {
    for (var height = 0; height < PathKeeper.ClearanceHeight; height++)
      if (Room.Kept.Contains(cell.Move(EnDimension.Z, -height))) return true;
    return false;
  }

  /// <summary>Whether everything stays in reach when an item that isn't in the map yet takes its cells.</summary>
  private bool KeepsAccess(LilEntitySpec spec)
  {
    if ((_context.Map.EntityTypes[spec.Type].Occupancy & EnOccupancy.Body) == 0 || spec.Support != 0) return true;
    var cells = CellsOf(spec);
    if (!cells.Any(cell => Room.IsFloor(cell) && !Room.Held.Contains(cell))) return true;
    return !cells.Any(cell => Room.Entries.Contains(cell) || Room.Kept.Contains(cell))
      && Room.KeepsAccess(Room.Reach(cell => LayoutRoom.Contains(cells, cell)));
  }

  /// <summary>The cells an entity to be added covers.</summary>
  private IReadOnlyList<LilPoint> CellsOf(LilEntitySpec spec) =>
    EntityFootprint.Cells(EntityOf(spec), _context.Map.EntityTypes[spec.Type]).Cells().ToArray();

  /// <summary>An entity as it would be in the map, to ask about its place.</summary>
  private static LilEntity EntityOf(LilEntitySpec spec) => new()
  {
    Kind = spec.Kind, Type = spec.Type, SpaceId = spec.SpaceId, Position = spec.Position, Rotation = spec.Rotation, Anchor = spec.Anchor, Mount = spec.Mount,
    Support = spec.Support, Hold = spec.Hold,
  };

  #endregion

  #region What stands there

  /// <summary>The furniture of the area whose asset has a tag, by id.</summary>
  /// <param name="role">The tag.</param>
  /// <returns>The entities, each with its asset.</returns>
  public IReadOnlyList<(LilEntity Entity, ThmAsset Asset)> Find(string role)
  {
    var found = new List<(LilEntity, ThmAsset)>();
    foreach (var entity in LiveEntities())
      if (entity.Kind == EnEntityKind.Prop && AssetOf(entity) is { } asset && asset.Tags.Contains(role)) found.Add((entity, asset));
    return found;
  }

  /// <summary>The asset of an entity.</summary>
  /// <param name="entity">The entity.</param>
  /// <returns>The asset; null when its type names none.</returns>
  public ThmAsset? AssetOf(LilEntity entity) => _context.Catalog.Assets.Assets.TryGetValue(KeyOf(entity), out var asset) ? asset : null;

  /// <summary>Key of an entity's type, which is that of its asset if it has one.</summary>
  /// <param name="entity">The entity.</param>
  /// <returns>The key.</returns>
  public string KeyOf(LilEntity entity) => _context.Map.Strings[TypeOf(entity).Key];

  /// <summary>Key of the asset to place for another entity like one: as <see cref="KeyOf"/>, but without the version for the walls around that one.</summary>
  /// <param name="entity">The entity.</param>
  /// <returns>The key.</returns>
  public string ModelOf(LilEntity entity) => _context.Themes.Versions.BaseOf(KeyOf(entity));

  /// <summary>The wall behind an item that stands or hangs at one.</summary>
  /// <param name="entity">The item; its front is its local +Y.</param>
  /// <returns>Side of the room the wall is on; null when there is none behind it.</returns>
  public EnMount? WallBehind(LilEntity entity)
  {
    var front = Vector3.Transform(Vector3.UnitY, entity.Rotation);
    foreach (var wall in WallFrame.Walls)
      if (Vector3.Dot(front, DrawnFit.Outward(wall)) < -1 + MapTolerances.RotationEpsilon && Blocks(entity.Anchor, wall)) return wall;
    return null;
  }

  /// <summary>The live entities of the area, by id.</summary>
  /// <returns>The entities.</returns>
  public IEnumerable<LilEntity> LiveEntities()
  {
    var entities = _whole?._byColumn is { } columns
      ? Room.Floor.SelectMany(cell => columns.TryGetValue((cell.X, cell.Y), out var ids) ? ids : []).OrderBy(id => id)
        .Select(id => _context.Map.Entities[id - 1])
      : _context.Map.Entities;
    return entities.Where(entity => !entity.Removed && entity.SpaceId == SpaceId && Brief.Cells.Contains(entity.Anchor)).ToList();
  }

  /// <summary>Note an entity for the patches.</summary>
  private void AddToColumn(LilEntity entity)
  {
    if (_byColumn is null) return;
    var column = (entity.Anchor.X, entity.Anchor.Y);
    if (!_byColumn.TryGetValue(column, out var ids)) _byColumn.Add(column, ids = []);
    ids.Add(entity.Id);
  }

  /// <summary>The floor cells an entity covers.</summary>
  /// <param name="entity">The entity.</param>
  /// <returns>The cells.</returns>
  public IReadOnlyList<LilPoint> FloorCellsOf(LilEntity entity) => EntityFootprint.Cells(entity, TypeOf(entity)).Cells().Where(Room.IsFloor).ToArray();

  /// <summary>The floor cells from which an item can be used: what it keeps clear, otherwise those around it.</summary>
  /// <param name="entity">The item.</param>
  /// <returns>The cells.</returns>
  public IReadOnlyList<LilPoint> UseCells(LilEntity entity)
  {
    var front = new List<LilPoint>();
    foreach (var link in _context.Map.ObjectLinks)
    {
      if (link.Removed || link.Kind != EnObjectLinkKind.Bound || link.A != LilMapObjectRef.Entity(entity.Id) || link.B.Kind != EnMapObjectKind.Entity) continue;
      var other = _context.Map.Entities[link.B.Id - 1];
      if (other.Kind == EnEntityKind.Reserve && (TypeOf(other).Occupancy & EnOccupancy.Body) != 0) front.AddRange(FloorCellsOf(other));
    }
    return front.Count > 0 ? front : Around(EntityFootprint.Cells(entity, TypeOf(entity)));
  }

  /// <summary>The type of an entity.</summary>
  private LilEntityType TypeOf(LilEntity entity) => _context.Map.EntityTypes[entity.Type];

  /// <summary>Whether a type keeps the floor in front of an item clear.</summary>
  private bool IsItemClearance(LilEntityType type) => (type.Occupancy & EnOccupancy.Body) != 0
    && _context.Map.Strings[type.Key] is var key
    && key.StartsWith(ClearancePrefix, StringComparison.Ordinal) && !key.StartsWith(OpeningClearancePrefix, StringComparison.Ordinal);

  /// <summary>Every one of these cells has to stay in reach.</summary>
  private void KeepInReach(IReadOnlyList<LilPoint> cells)
  {
    foreach (var cell in cells)
    {
      Room.Reachable.Add([cell]);
      _whole?.Room.Reachable.Add([cell]);
    }
  }

  /// <summary>The floor cells beside a box of cells, on its lowest layer.</summary>
  private IReadOnlyList<LilPoint> Around(LilBox box)
  {
    var around = new List<LilPoint>();
    foreach (var cell in box.Cells())
      foreach (var side in WallFrame.Walls)
        if (cell.Z == box.Min.Z && LayoutRoom.Beside(cell, side) is var next && !box.Contains(next) && Room.IsFloor(next)
          && Room.WallDepth(cell, side) is null && !around.Contains(next)) around.Add(next);
    return around;
  }

  #endregion

  #region Reading the room

  /// <summary>Whether somebody can stand in a cell: empty, with a floor.</summary>
  private bool IsFloorCell(LilPoint cell)
  {
    if (Space.GetCell(cell).Fill != EnCellFill.Empty) return false;
    var below = cell.Move(EnDimension.Z, -1);
    return LevelMapQueries.BlocksMovement(_context.Map, SpaceId, new LilFaceRef(cell, EnDimension.Z))
      || (CoordinateLimits.IsCellInLimits(below) && Space.GetCell(below).Fill == EnCellFill.Solid);
  }

  /// <summary>The lines through the middle of the box around some cells.</summary>
  private static IReadOnlyList<FreeLine> MiddleLines(IReadOnlyList<LilPoint> floor) => floor.Count == 0 ? [] :
  [
    new FreeLine(EnDimension.X, (floor.Min(cell => cell.X) + floor.Max(cell => cell.X) + 1) / 2),
    new FreeLine(EnDimension.Y, (floor.Min(cell => cell.Y) + floor.Max(cell => cell.Y) + 1) / 2),
  ];

  /// <summary>How far the wall at a side of a cell reaches into it, its opening's frame included; null without a wall.</summary>
  private float? WallDepth(LilPoint cell, EnMount side) => Blocks(cell, side) ? HalfDepth(cell, side) : null;

  /// <summary>Whether a side of a cell has a wall or slab, whatever opening cuts it.</summary>
  private bool Blocks(LilPoint cell, EnMount side) =>
    (_context.Map.BoundaryTypes[Space.GetFace(FaceAddressing.FaceOf(cell, side).Face).BoundaryType].Flags & EnBoundaryFlags.BlocksMovement) != 0;

  /// <summary>How far what is at a side of a cell reaches into it, meters.</summary>
  private float HalfDepth(LilPoint cell, EnMount side) => DrawnFit.HalfDepth(_context.Map, Space.GetFace(FaceAddressing.FaceOf(cell, side).Face));

  /// <summary>
  /// The floor cells where the area is entered: inside its doors and other openings one can walk through, and where a passage without an
  /// opening arrives. An open border counts with one cell in its middle. An area without any, such as a room too low for a door, is taken
  /// as entered opposite its outer wall.
  /// </summary>
  private IReadOnlyList<LilPoint> EntriesOf(AreaBrief brief, IReadOnlyList<LilPoint> floor)
  {
    var onFloor = new HashSet<LilPoint>(floor);
    var entries = brief.Envelope.Where(face => face.OpeningId > 0 && face.Face.Axis != EnDimension.Z
        && _context.Map.Openings[face.OpeningId - 1].Kind is EnOpeningKind.Doorway or EnOpeningKind.Arch or EnOpeningKind.Hole)
      .Select(face => face.Face.GetCell(face.Inside)).Where(onFloor.Contains).ToList();
    foreach (var passage in brief.Passages)
    {
      var cells = passage.Cells.Where(onFloor.Contains).ToList();
      if (cells.Count > 0 && passage.Passage.OpeningIds.Count == 0) entries.AddRange(passage.IsAnyCellEnough ? [cells[cells.Count / 2]] : cells);
    }
    if (entries.Count > 0) return entries.Distinct().ToArray();

    var free = floor.Where(cell => !Editor.IsVolumeHeld(SpaceId, cell)).ToList();
    var opposite = free.Where(cell => brief.Facades.Any(facade => Blocks(cell, OppositeSide(facade)))).ToList();
    return [.. (opposite.Count > 0 ? opposite : free).Take(1)];

    static EnMount OppositeSide(LilFacade facade) => facade.Rect.Axis == EnDimension.X
      ? facade.Front == EnFaceSide.A ? EnMount.XPlus : EnMount.XMinus
      : facade.Front == EnFaceSide.A ? EnMount.YPlus : EnMount.YMinus;
  }

  #endregion
}
