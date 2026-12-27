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

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// Furnishes one area during one step: picks assets by role, finds places for them and adds them with the space they keep clear.
/// Everything a room's parts place goes through it, so all of them respect doors, paths, kept spots and each other. Deterministic
/// for the same map and random sequence.
/// </summary>
internal sealed class PlacementPlanner
{
  /// <summary>Beginning of the type keys of what an item keeps clear.</summary>
  private const string ClearancePrefix = "reserve.clearance.";

  /// <summary>Beginning of the type keys of what an opening keeps clear.</summary>
  private const string OpeningClearancePrefix = ClearancePrefix + "cells.";

  /// <summary>Size along X and Y no asset reaches, for queries that only limit the height, meters.</summary>
  private const float AnyWidth = 1000f;

  /// <summary>Context of the step.</summary>
  private readonly MapBuildContext _context;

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
  }

  /// <summary>The area.</summary>
  public AreaBrief Brief { get; }

  /// <summary>Tuning of the area's builder.</summary>
  public RoomTuning Tuning { get; }

  /// <summary>Its floor as it is now.</summary>
  public LayoutRoom Room { get; }

  /// <summary>Context of the step.</summary>
  public MapBuildContext Context => _context;

  /// <summary>Editor of the map.</summary>
  public LevelMapEditor Editor => _context.Editor;

  /// <summary>Space of the area.</summary>
  public int SpaceId => Brief.Area.SpaceId;

  /// <summary>The live space of the area.</summary>
  private LilSpace Space => _context.Map.Spaces[SpaceId - 1];

  #region Choosing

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
    if (ThemeSelector.Pick(candidates, _context.Random) is not { } drawn) return [];
    return
    [
      drawn,
      .. candidates.Where(candidate => candidate.Key != drawn.Key)
        .OrderByDescending(candidate => FloorArea(candidate.Entry)).ThenBy(candidate => candidate.Key, StringComparer.Ordinal),
    ];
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
    var size = asset.BoxMax!.Value - asset.BoxMin!.Value;
    return size.X * size.Y;
  }

  #endregion

  #region Placing

  /// <summary>Whether the map takes an item at a place, with all it keeps clear.</summary>
  /// <param name="place">The place.</param>
  /// <returns>True when nothing forbids it.</returns>
  public bool Accepts(LayoutPlace place) => Reserve(place.Item.Key, SpecOf(place)) is not null;

  /// <summary>Find a place for a single piece of furniture and put it there.</summary>
  /// <param name="choice">What it may be, the first choice first.</param>
  /// <returns>Id of the entity; null when nothing fits.</returns>
  public int? PlaceAtWall(IReadOnlyList<LayoutItem> choice)
  {
    var place = new FixtureLayout(Room, Tuning.LayoutTries, _context.Random, Accepts).Find([choice])[0];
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

  /// <summary>Put an item somewhere and bind what it keeps clear to it. Its asset names the type.</summary>
  /// <param name="key">Key of the asset.</param>
  /// <param name="spec">Where it goes; type and space are set here.</param>
  /// <returns>Id of the entity; null when the map refuses it, or when something could no longer be reached.</returns>
  public int? Add(string key, LilEntitySpec spec)
  {
    spec = spec with { SpaceId = SpaceId, Type = CatalogEntries.AddEntityType(Editor, _context.Catalog, key) };
    if (Reserve(key, spec) is not { } reservations || !KeepsAccess(spec)) return null;

    var id = Editor.AddEntity(spec);
    foreach (var reservation in reservations)
      Editor.AddLink(new LilObjectLinkSpec
      {
        Kind = EnObjectLinkKind.Bound, A = LilMapObjectRef.Entity(id), B = LilMapObjectRef.Entity(Editor.AddEntity(reservation)),
      });
    foreach (var cell in FloorCellsOf(Editor.Map.Entities[id - 1]))
      if (Editor.IsVolumeHeld(SpaceId, cell)) Room.Held.Add(cell);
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

  /// <summary>The middle of every wall face over a floor cell, in random order.</summary>
  /// <returns>The spots.</returns>
  public IReadOnlyList<WallSpot> ShuffledWallSpots()
  {
    var spots = new List<WallSpot>();
    foreach (var cell in Room.Floor)
      foreach (var wall in WallFrame.Walls)
        if (Room.WallDepth(cell, wall) is not null) spots.Add(new WallSpot(wall, cell, DrawnFit.Get(cell, WallFrame.Along(wall)) + 0.5f));
    _context.Random.Shuffle(spots);
    return spots;
  }

  /// <summary>Whether something can hang on the wall over an item: a wall without an opening, one cell above the floor's.</summary>
  /// <param name="place">Where the item stands.</param>
  /// <returns>True when the wall is free of openings over its whole width.</returns>
  public bool HasWallAbove(LayoutPlace place)
  {
    foreach (var cell in place.Cells)
    {
      var above = cell.Move(EnDimension.Z, 1);
      if (Room.WallDepth(cell, place.Wall) is null) continue; // only the cells at the wall
      if (!Brief.Cells.Contains(above) || !MapRules.HasSupport(_context.Map, Space, above, place.Wall)
        || Space.GetFace(FaceAddressing.FaceOf(above, place.Wall).Face).Opening != 0) return false;
    }
    return true;
  }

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
  private IReadOnlyList<LilPoint> CellsOf(LilEntitySpec spec) => EntityFootprint.Cells(
    new LilEntity { Position = spec.Position, Rotation = spec.Rotation, Anchor = spec.Anchor, Mount = spec.Mount }, _context.Map.EntityTypes[spec.Type])
    .Cells().ToArray();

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
  public ThmAsset? AssetOf(LilEntity entity) =>
    _context.Catalog.Assets.Assets.TryGetValue(_context.Map.Strings[TypeOf(entity).Key], out var asset) ? asset : null;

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
  public IEnumerable<LilEntity> LiveEntities() =>
    _context.Map.Entities.Where(entity => !entity.Removed && entity.SpaceId == SpaceId && Brief.Cells.Contains(entity.Anchor)).ToList();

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
    foreach (var cell in cells) Room.Reachable.Add([cell]);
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
