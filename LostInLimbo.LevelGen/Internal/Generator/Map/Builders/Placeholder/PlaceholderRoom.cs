using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;

/// <summary>
/// Geometry of the placeholder room, from the debug assets of the catalog: the boundary type and finish tables, the closed shell (floor slab,
/// ceiling slab, four walls, one of them thick), its openings (one or two doorways, at least one window; some with a padlock or
/// curtains) and at most one way onto the roof (stairs, or else a ladder with a hole above it).
/// </summary>
/// <remarks>
/// <para>
/// Faces lie on the planes bounding the room box (cells, inclusive min, exclusive max). Side A of a face looks
/// toward minus, so the room-side finish is side B on the floor and on the minus walls, and side A on the ceiling
/// and on the plus walls. Walls are listed in the fixed order −X, +X, −Y, +Y; wall columns ascend along U.
/// </para>
/// <para>
/// Random draws, in order: the thick wall (one draw over <see cref="Walls"/>, <see cref="DebugKeys.ThickWall"/>; the
/// other three are <see cref="DebugKeys.Wall"/>); the doors (<see cref="PickDoors"/>); one padlock roll per door; the way onto the roof
/// (<see cref="AddClimb"/>); one window roll per remaining wall column, then the fallback window if no roll succeeded,
/// then one join roll per pair of joinable windows in neighboring columns of one wall (a joined pair is part of one wide window:
/// <see cref="EnObjectLinkKind.Joined"/>); then one curtain roll per window, a wide one counting as one
/// (<see cref="PickCurtains"/>). The windows are added after these rolls, since the clear area of a joined one is that of
/// its part in the row. Deterministic for the same room and random sequence.
/// </para>
/// <para>
/// Doors never take the first or last column of a wall (a corner). A room at least <see cref="SecondDoorMinSize"/>
/// cells in X and Y may get a second door, on another wall than the first. Openings never overlap: doors use rows 0–1,
/// windows row 1 only, windows skip each door's column and the columns beside it on its wall, and a column gets at
/// most one window. Beside a corner, where the wall across leaves too little of the column, the window is the narrow one,
/// which is never joined. It stands in the middle of what is left, or beside the window in the next column if there is one, so that
/// no strip of wall is left between their frames. The fronts of doors and windows look outside. A door comes with the reservations its asset asks for
/// on both sides, bound to it.
/// </para>
/// <para>
/// Curtains hang on the room's side of a window. A padlock hangs outside, where a door's leaf is flush with the wall; in the room it
/// would hang on the wall's surface, away from the leaf. It is only a look: this builder doesn't read the graph, so there is no key
/// for a lock (<see cref="LilOpening.Locks"/> stays empty).
/// </para>
/// <para>
/// A room with a side of at least <see cref="StairsMinRoomLength"/> rolls <see cref="StairsChance"/> for a straight
/// staircase onto the roof, 1 cell wide less what the walls take of it (<see cref="FeatureSizing"/>), as long as
/// <see cref="StairRules"/> needs for the room's rise, along a wall with a landing before it and the cell under its
/// arrival after it. A room without stairs, at least <see cref="LadderMinRoomSize"/> in X and Y, rolls
/// <see cref="LadderChance"/> for a ladder on a wall up to a <see cref="EnOpeningKind.Hole"/> in the roof, bound to it.
/// Neither stands beside an opening or in a door's clearance cell, and windows skip the walls beside them
/// (<see cref="RoomClimb.Reserved"/>).
/// </para>
/// </remarks>
internal static class PlaceholderRoom
{
  #region Constants

  /// <summary>Chance of a window on each wall column, except at and beside a door and beside the way onto the roof.</summary>
  public const float WindowChance = 0.35f;

  /// <summary>Columns on each side of the door, on its wall, that get no window.</summary>
  public const int DoorWindowGap = 1;

  /// <summary>Door width, in faces.</summary>
  public const int DoorWidth = 1;

  /// <summary>Door height, in faces (rows 0 and 1).</summary>
  public const int DoorHeight = 2;

  /// <summary>Columns at each end of a wall (at the room's corners) that get no door.</summary>
  public const int DoorCornerGap = 1;

  /// <summary>Smallest room size in X and in Y, in cells (inclusive), that may get a second door.</summary>
  public const int SecondDoorMinSize = 7;

  /// <summary>Chance of a second door in a room that allows one (<see cref="AllowsSecondDoor"/>).</summary>
  public const float SecondDoorChance = 0.2f;

  /// <summary>Row of the windows above the floor (a 1 m sill).</summary>
  public const int WindowRow = 1;

  /// <summary>Chance that two windows in neighboring columns of one wall are joined into one wide window.</summary>
  public const float JoinChance = 0.7f;

  /// <summary>Chance of curtains on a window; a wide window of joined ones counts as one.</summary>
  public const float CurtainChance = 0.25f;

  /// <summary>Chance of a padlock on a door.</summary>
  public const float LockChance = 0.25f;

  /// <summary>Chance of stairs onto the roof in a room that has room for them.</summary>
  public const float StairsChance = 0.5f;

  /// <summary>Width of the stairs, in cells.</summary>
  public const int StairsWidth = 1;

  /// <summary>Chance of a ladder onto the roof in a room without stairs, at least <see cref="LadderMinRoomSize"/> in X and Y.</summary>
  public const float LadderChance = 0.5f;

  /// <summary>Width of the ladder across its rails, meters.</summary>
  public const float LadderWidth = 0.45f;

  /// <summary>Depth of the ladder from the wall's surface to its rails' front, the gap behind it included, meters.</summary>
  public const float LadderDepth = 0.15f;

  /// <summary>Smallest room size in X and in Y, in cells (inclusive), that may get a ladder.</summary>
  public const int LadderMinRoomSize = 5;

  /// <summary>
  /// Length of the stairs, in cells: what <see cref="StairRules"/> needs for a straight flight up the room's height
  /// (its floor and roof are the same slab, so the rise is the height): 5 for 3 m.
  /// </summary>
  public static int StairsLength => StairRules.RequiredLength(EnFeatureShape.Straight, MapBuilderPlaceholder.InsideHeight, StairsWidth);

  /// <summary>Smallest room side, in cells, that may hold the stairs: the landing, the stairs and the cell under their arrival (7).</summary>
  public static int StairsMinRoomLength => StairsLength + 2;

  #endregion

  #region Catalog entries

  /// <summary>Boundary types of the shell, in the order they are added to the map.</summary>
  public static readonly IReadOnlyList<string> BoundaryTypes = [DebugKeys.Wall, DebugKeys.ThickWall, DebugKeys.Slab];

  /// <summary>Finishes of the shell (materials of the catalog), in the order they are added to the map.</summary>
  public static readonly IReadOnlyList<string> Finishes =
    [DebugKeys.Wallpaper, DebugKeys.Ceiling, DebugKeys.WoodFloor, DebugKeys.Roof, DebugKeys.Facade, DebugKeys.Fundament];

  /// <summary>Windows, in the order they are tried.</summary>
  private static readonly IReadOnlyList<string> WindowAssets = [DebugKeys.Window, DebugKeys.NarrowWindow];

  /// <summary>Doors and windows, in the order their keys are added to the map.</summary>
  public static readonly IReadOnlyList<string> OpeningAssets = [DebugKeys.Door, .. WindowAssets];

  /// <summary>What doors and windows are dressed with, in the order the keys are added to the map.</summary>
  public static readonly IReadOnlyList<string> DressingAssets = [DebugKeys.Lock, DebugKeys.Curtain];

  #endregion

  #region Types

  /// <summary>One wall of the room: its plane and the U range of its columns; V is always Z.</summary>
  /// <param name="Axis">Normal of the wall plane (X or Y).</param>
  /// <param name="Plane">Plane coordinate.</param>
  /// <param name="MinU">First column (U).</param>
  /// <param name="SizeU">Number of columns.</param>
  /// <param name="IsPlus">Whether it is the plus wall of its axis (room on side A).</param>
  internal readonly record struct RoomWall(EnDimension Axis, int Plane, int MinU, int SizeU, bool IsPlus);

  /// <summary>One column of a wall.</summary>
  /// <param name="Wall">The wall.</param>
  /// <param name="U">Column coordinate along the wall's U.</param>
  internal readonly record struct WallColumn(RoomWall Wall, int U);

  /// <summary>What furnishing needs to know about a built room.</summary>
  /// <param name="Room">Room box (cells, inclusive min, exclusive max).</param>
  /// <param name="Doors">The doors' wall columns (rows 0–1): one or two, in placement order, each on its own wall.</param>
  /// <param name="Climb">The way onto the roof, or null.</param>
  /// <param name="ThickWall">The wall of type <see cref="DebugKeys.ThickWall"/>.</param>
  internal sealed record RoomLayout(LilBox Room, IReadOnlyList<WallColumn> Doors, RoomClimb? Climb, RoomWall ThickWall);

  /// <summary>The way onto the roof: stairs or a ladder.</summary>
  /// <param name="Kind"><see cref="EnFeatureKind.Stairs"/> or <see cref="EnFeatureKind.Ladder"/>.</param>
  /// <param name="FeatureId">Id of the feature.</param>
  /// <param name="Reserved">
  /// Room cells kept clear for it, the room's height: the stairs' cells in the room and their landing, or the ladder's
  /// column alone (a ladder is thin and stands against its cell's wall side, so a climber fits in its cell; the path to
  /// <paramref name="Approach"/> keeps the cell in front clear).
  /// </param>
  /// <param name="Along">The direction the stairs climb in, or the direction away from the wall for a ladder.</param>
  /// <param name="Approach">The floor cell one steps on from: the stairs' landing, or the ladder's approach; a path target.</param>
  internal sealed record RoomClimb(EnFeatureKind Kind, int FeatureId, LilBox Reserved, EnDir Along, LilPoint Approach);

  /// <summary>A spot for the stairs: on a wall, from a first column, climbing toward +U or −U.</summary>
  /// <param name="Wall">The wall the stairs run along.</param>
  /// <param name="FirstU">The stairs' first column (lowest U).</param>
  /// <param name="ClimbsToPlusU">Whether they climb toward +U (landing before <paramref name="FirstU"/>) or −U.</param>
  internal readonly record struct StairsSpot(RoomWall Wall, int FirstU, bool ClimbsToPlusU);

  /// <summary>Indices of the debug table entries.</summary>
  private sealed record Tables(
    ushort Wall, ushort ThickWall, ushort Slab, ushort Wallpaper, ushort Ceiling, ushort Floor, ushort Roof, ushort Facade, ushort Fundament);

  #endregion

  /// <summary>
  /// Build the room's geometry around the cells of <paramref name="inside"/>.
  /// </summary>
  /// <param name="context">Step context (editor and random).</param>
  /// <param name="inside">The room area; its bounds are the room box.</param>
  /// <returns>The room box, the doors' columns, the way onto the roof and the thick wall.</returns>
  /// <exception cref="InvalidOperationException">The area owns no cells.</exception>
  public static RoomLayout Build(MapBuildContext context, LilMapArea inside)
  {
    if (inside.Bounds is not { } room) throw new InvalidOperationException(Invariant($"Area {inside.Id} owns no cells."));
    var editor = context.Editor;
    var tables = AddTables(editor, context.Catalog);
    var walls = Walls(room);
    var thickWall = walls[context.Random.NextInt(walls.Count)];
    BuildShell(editor, inside.SpaceId, room, tables, thickWall);

    var doors = PickDoors(context.Random, room, Walls(room));
    var hasLock = doors.Select(_ => context.Random.NextBool(LockChance)).ToList();
    for (var index = 0; index < doors.Count; index++) AddDoor(context, inside.SpaceId, room, doors[index], hasLock[index]);
    var climb = AddClimb(context, inside.SpaceId, room, doors);
    var candidates = WallColumns(room)
      .Where(column => !doors.Any(door => IsAtOrBesideDoor(column, door)) && !IsBesideClimb(column, room, climb)).ToList();
    var columns = PickWindowColumns(context.Random, candidates, WindowChance);
    AddWindows(context, inside.SpaceId, room, columns);
    return new RoomLayout(room, doors, climb, thickWall);
  }

  /// <summary>
  /// Pick the doors: the first on a random wall (one draw), at a random door column of it (one draw); then, only when
  /// the room allows a second door (<see cref="AllowsSecondDoor"/>), one roll with <see cref="SecondDoorChance"/>,
  /// and on success a random wall of the other three (in <paramref name="walls"/> order) and a random door column of
  /// it. Deterministic for the same room and random sequence.
  /// </summary>
  /// <param name="random">Random generator.</param>
  /// <param name="room">Room box.</param>
  /// <param name="walls">The room's walls, in <see cref="Walls"/> order.</param>
  /// <returns>One or two door columns, in placement order, on different walls.</returns>
  internal static IReadOnlyList<WallColumn> PickDoors(SeededRandom random, LilBox room, IReadOnlyList<RoomWall> walls)
  {
    var first = walls[random.NextInt(walls.Count)];
    var doors = new List<WallColumn> { PickDoorColumn(random, first) };
    if (AllowsSecondDoor(room) && random.NextBool(SecondDoorChance))
    {
      var others = walls.Where(wall => wall != first).ToList();
      doors.Add(PickDoorColumn(random, others[random.NextInt(others.Count)]));
    }
    return doors;
  }

  /// <summary>Whether a room may get a second door: at least <see cref="SecondDoorMinSize"/> cells in both X and Y.</summary>
  /// <param name="room">Room box.</param>
  /// <returns>True when a second door may be rolled.</returns>
  internal static bool AllowsSecondDoor(LilBox room) => room.Size.X >= SecondDoorMinSize && room.Size.Y >= SecondDoorMinSize;

  /// <summary>
  /// The columns of a wall a door may take: all except <see cref="DoorCornerGap"/> columns at each end, U ascending.
  /// Empty for a wall too short to have any.
  /// </summary>
  /// <param name="wall">The wall.</param>
  /// <returns>The door columns.</returns>
  internal static IReadOnlyList<WallColumn> DoorColumns(RoomWall wall) =>
    Enumerable.Range(wall.MinU + DoorCornerGap, Math.Max(0, wall.SizeU - 2 * DoorCornerGap)).Select(u => new WallColumn(wall, u)).ToList();

  /// <summary>One random door column of a wall (one draw).</summary>
  /// <exception cref="InvalidOperationException">The wall is too short for a door away from the corners.</exception>
  private static WallColumn PickDoorColumn(SeededRandom random, RoomWall wall)
  {
    var columns = DoorColumns(wall);
    if (columns.Count == 0) throw new InvalidOperationException(Invariant($"Wall {wall} has no column for a door away from the corners."));
    return columns[random.NextInt(columns.Count)];
  }

  /// <summary>
  /// Pick window columns: one roll with <paramref name="chance"/> per candidate, in order; if none succeeds, one
  /// candidate chosen uniformly. Deterministic for the same random sequence.
  /// </summary>
  /// <typeparam name="T">Candidate type.</typeparam>
  /// <param name="random">Random generator.</param>
  /// <param name="candidates">Candidates, in a fixed order.</param>
  /// <param name="chance">Chance of each roll, 0 to 1.</param>
  /// <returns>The picked candidates in candidate order; empty only when there are no candidates.</returns>
  internal static IReadOnlyList<T> PickWindowColumns<T>(SeededRandom random, IReadOnlyList<T> candidates, float chance)
  {
    var picked = candidates.Where(_ => random.NextBool(chance)).ToList();
    if (picked.Count == 0 && candidates.Count > 0) picked.Add(candidates[random.NextInt(candidates.Count)]);
    return picked;
  }

  /// <summary>
  /// Pick which neighboring windows are joined: one roll with <paramref name="chance"/> per pair of consecutive
  /// columns on the same wall whose U differs by 1 and whose windows can both be joined, in order. A run of three or more windows rolls per pair, so it may
  /// become one wide window, several, or a mix. Deterministic for the same random sequence.
  /// </summary>
  /// <param name="random">Random generator.</param>
  /// <param name="columns">Window columns in wall order, U ascending (as <see cref="PickWindowColumns"/> returns them).</param>
  /// <param name="canJoin">Per column, whether its window can be part of a row; other pairs make no roll.</param>
  /// <param name="chance">Chance of each roll, 0 to 1.</param>
  /// <returns>Indices <c>i</c> such that columns <c>i</c> and <c>i + 1</c> are joined, ascending.</returns>
  internal static IReadOnlyList<int> PickJoins(SeededRandom random, IReadOnlyList<WallColumn> columns, IReadOnlyList<bool> canJoin, float chance)
  {
    var joins = new List<int>();
    for (var index = 0; index + 1 < columns.Count; index++)
    {
      var isPair = AreNeighbors(columns[index], columns[index + 1]) && canJoin[index] && canJoin[index + 1];
      if (isPair && random.NextBool(chance)) joins.Add(index);
    }
    return joins;
  }

  /// <summary>
  /// Pick the windows with curtains: one roll with <paramref name="chance"/> per row of joined windows, in order; a window that is
  /// not joined is a row of its own. Deterministic for the same random sequence.
  /// </summary>
  /// <param name="random">Random generator.</param>
  /// <param name="count">Number of windows.</param>
  /// <param name="joins">Indices <c>i</c> such that windows <c>i</c> and <c>i + 1</c> are joined (as <see cref="PickJoins"/> returns them).</param>
  /// <param name="chance">Chance of each roll, 0 to 1.</param>
  /// <returns>Per window, whether it has curtains; the same for all of a row.</returns>
  internal static IReadOnlyList<bool> PickCurtains(SeededRandom random, int count, IReadOnlyList<int> joins, float chance)
  {
    var curtains = new List<bool>(count);
    for (var index = 0; index < count; index++) curtains.Add(joins.Contains(index - 1) ? curtains[index - 1] : random.NextBool(chance));
    return curtains;
  }

  /// <summary>Whether a column directly follows another one along U on the same wall.</summary>
  private static bool AreNeighbors(WallColumn low, WallColumn high) => low.Wall == high.Wall && high.U == low.U + 1;

  /// <summary>
  /// Whether a column is the door's column or within <see cref="DoorWindowGap"/> columns of it on the same wall.
  /// Columns on another wall never count, even at a corner.
  /// </summary>
  /// <param name="column">The column to test.</param>
  /// <param name="door">The door's column.</param>
  /// <returns>True when no window may go on <paramref name="column"/>.</returns>
  internal static bool IsAtOrBesideDoor(WallColumn column, WallColumn door) =>
    column.Wall == door.Wall && Math.Abs(column.U - door.U) <= DoorWindowGap;

  #region Climb

  /// <summary>
  /// The way onto the roof: in a room with a side of at least <see cref="StairsMinRoomLength"/>, one roll with
  /// <see cref="StairsChance"/>, then one draw among <see cref="StairsSpots"/>; without stairs, in a room at least
  /// <see cref="LadderMinRoomSize"/> in X and Y, one roll with <see cref="LadderChance"/>, then one draw among
  /// <see cref="LadderSpots"/>. No draw where nothing is rolled or no spot is free.
  /// </summary>
  /// <returns>The climb, or null.</returns>
  private static RoomClimb? AddClimb(MapBuildContext context, int spaceId, LilBox room, IReadOnlyList<WallColumn> doors)
  {
    if (Math.Max(room.Size.X, room.Size.Y) >= StairsMinRoomLength && context.Random.NextBool(StairsChance))
    {
      var spots = StairsSpots(context.Editor, spaceId, room, doors);
      if (spots.Count > 0) return AddStairs(context.Editor, spaceId, room, spots[context.Random.NextInt(spots.Count)]);
    }
    if (room.Size.X >= LadderMinRoomSize && room.Size.Y >= LadderMinRoomSize && context.Random.NextBool(LadderChance))
    {
      var spots = LadderSpots(context.Editor, spaceId, room, doors);
      if (spots.Count > 0) return AddLadder(context.Editor, spaceId, room, spots[context.Random.NextInt(spots.Count)]);
    }
    return null;
  }

  /// <summary>
  /// Free spots for the stairs: per wall (in <see cref="Walls"/> order) at least <see cref="StairsMinRoomLength"/> long,
  /// per first column (ascending), climbing toward +U, then −U. The wall beside the stairs has no opening on any row,
  /// and neither the stairs' bottom row nor their landing is a door's clearance cell. A spot the editor would refuse
  /// (<see cref="LevelMapEditor.FindFeatureConflicts"/>) is skipped.
  /// </summary>
  /// <param name="editor">The map editor.</param>
  /// <param name="spaceId">The room's space.</param>
  /// <param name="room">Room box.</param>
  /// <param name="doors">The doors' columns.</param>
  /// <returns>The spots, in a fixed order.</returns>
  internal static IReadOnlyList<StairsSpot> StairsSpots(LevelMapEditor editor, int spaceId, LilBox room, IReadOnlyList<WallColumn> doors)
  {
    var space = editor.Map.Spaces[spaceId - 1];
    var clearances = doors.Select(door => CellBeside(door, room.Min.Z)).ToList();
    var length = StairsLength;
    var spots = new List<StairsSpot>();
    foreach (var wall in Walls(room))
    {
      for (var start = wall.MinU; start + length + 2 <= wall.MinU + wall.SizeU; start++)
      {
        var firstU = start + 1;
        if (Enumerable.Range(firstU, length).Any(u => HasOpening(space, room, new WallColumn(wall, u)))) continue;
        foreach (var climbsToPlusU in new[] { true, false })
        {
          var spot = new StairsSpot(wall, firstU, climbsToPlusU);
          var floorCells = StairsReserved(spot, room);
          if (!clearances.Any(cell => floorCells.Contains(cell)) && editor.FindFeatureConflicts(StairsSpec(editor, spaceId, room, spot)).Count == 0)
            spots.Add(spot);
        }
      }
    }
    return spots;
  }

  /// <summary>
  /// Free spots for the ladder: every wall column (in <see cref="WallColumns"/> order) without an opening on any row,
  /// whose room cell and approach (the next cell toward the room) are no door's clearance cell. A spot the editor
  /// would refuse (<see cref="LevelMapEditor.FindFeatureConflicts"/>) is skipped.
  /// </summary>
  /// <param name="editor">The map editor.</param>
  /// <param name="spaceId">The room's space.</param>
  /// <param name="room">Room box.</param>
  /// <param name="doors">The doors' columns.</param>
  /// <returns>The spots, in a fixed order.</returns>
  internal static IReadOnlyList<WallColumn> LadderSpots(LevelMapEditor editor, int spaceId, LilBox room, IReadOnlyList<WallColumn> doors)
  {
    var space = editor.Map.Spaces[spaceId - 1];
    var clearances = doors.Select(door => CellBeside(door, room.Min.Z)).ToList();
    return WallColumns(room)
      .Where(column => !HasOpening(space, room, column)
        && !clearances.Any(cell => cell == CellBeside(column, room.Min.Z) || cell == LadderApproach(column, room))
        && editor.FindFeatureConflicts(LadderSpec(spaceId, room, column)).Count == 0)
      .ToList();
  }

  /// <summary>
  /// The stairs at a spot: a Straight flight whose box reaches from the floor to the layer above the roof (the hole), as
  /// wide as the walls beside it leave of its cells (<see cref="FeatureSizing.StairsBetweenWalls"/>).
  /// </summary>
  private static LilFeatureSpec StairsSpec(LevelMapEditor editor, int spaceId, LilBox room, StairsSpot spot)
  {
    var box = Run(spot.Wall, spot.FirstU, StairsLength, room.Min.Z, room.Size.Z + 1);
    var direction = UDirection(spot.Wall, spot.ClimbsToPlusU);
    var outer = FeatureSizing.StairsBetweenWalls(editor.Map, spaceId, box, direction);
    return new LilFeatureSpec
    {
      SpaceId = spaceId, Kind = EnFeatureKind.Stairs, Box = box, Direction = direction, Shape = EnFeatureShape.Straight,
      OuterMin = outer?.Min, OuterMax = outer?.Max,
    };
  }

  /// <summary>Add the stairs at a spot (<see cref="StairsSpec"/>).</summary>
  private static RoomClimb AddStairs(LevelMapEditor editor, int spaceId, LilBox room, StairsSpot spot)
  {
    var spec = StairsSpec(editor, spaceId, room, spot);
    var (box, direction) = (spec.Box, spec.Direction!.Value);
    var id = editor.AddFeature(spec);
    var lower = StairRules.Ends(box, direction, EnFeatureShape.Straight).Lower.Min;
    var (dx, dy) = direction.GetOffset();
    return new RoomClimb(EnFeatureKind.Stairs, id, StairsReserved(spot, room), direction, new LilPoint(lower.X - dx, lower.Y - dy, lower.Z));
  }

  /// <summary>The ladder on a wall column: the room's height, hung on the wall, <see cref="LadderWidth"/> × <see cref="LadderDepth"/>.</summary>
  private static LilFeatureSpec LadderSpec(int spaceId, LilBox room, WallColumn column)
  {
    var box = new LilBox(CellBeside(column, room.Min.Z), new LilPoint(1, 1, room.Size.Z));
    var mount = WallMount(column.Wall);
    var (outerMin, outerMax) = FeatureSizing.LadderOnWall(box, mount, LadderWidth, LadderDepth);
    return new LilFeatureSpec
    {
      SpaceId = spaceId, Kind = EnFeatureKind.Ladder, Box = box, Mount = mount, OuterMin = outerMin, OuterMax = outerMax,
    };
  }

  /// <summary>Add the ladder on a wall column (<see cref="LadderSpec"/>), and the hole above it in the roof, bound to it.</summary>
  private static RoomClimb AddLadder(LevelMapEditor editor, int spaceId, LilBox room, WallColumn column)
  {
    var cell = CellBeside(column, room.Min.Z);
    var id = editor.AddFeature(LadderSpec(spaceId, room, column));
    var hole = editor.AddOpening(new LilOpeningSpec
    {
      SpaceId = spaceId, Rect = new LilFaceRect(EnDimension.Z, room.Max.Z, cell.X, cell.Y, 1, 1), Kind = EnOpeningKind.Hole,
      PassableFrom = EnOpeningPass.Both,
    });
    editor.AddLink(new LilObjectLinkSpec { Kind = EnObjectLinkKind.Bound, A = LilMapObjectRef.Feature(id), B = LilMapObjectRef.Opening(hole) });
    return new RoomClimb(EnFeatureKind.Ladder, id, new LilBox(cell, new LilPoint(1, 1, room.Size.Z)), Inward(column.Wall), LadderApproach(column, room));
  }

  /// <summary>The stairs' room cells and their landing, the room's height.</summary>
  private static LilBox StairsReserved(StairsSpot spot, LilBox room) =>
    Run(spot.Wall, spot.ClimbsToPlusU ? spot.FirstU - 1 : spot.FirstU, StairsLength + 1, room.Min.Z, room.Size.Z);

  /// <summary>A ladder's approach: the floor cell in front of its column, one cell toward the room.</summary>
  private static LilPoint LadderApproach(WallColumn column, LilBox room)
  {
    var cell = CellBeside(column, room.Min.Z);
    var (ix, iy) = Inward(column.Wall).GetOffset();
    return new LilPoint(cell.X + ix, cell.Y + iy, cell.Z);
  }

  /// <summary>Whether a wall column's room cell, on the window row, lies in the climb's reserved cells.</summary>
  private static bool IsBesideClimb(WallColumn column, LilBox room, RoomClimb? climb) =>
    climb is not null && climb.Reserved.Contains(CellBeside(column, room.Min.Z + WindowRow));

  /// <summary>Whether a wall column has an opening on any row of the room.</summary>
  private static bool HasOpening(LilSpace space, LilBox room, WallColumn column)
  {
    for (var z = room.Min.Z; z < room.Max.Z; z++)
    {
      var (face, _) = FaceAddressing.FaceOf(CellBeside(column, z), WallMount(column.Wall));
      if (space.GetFace(face).Opening != 0) return true;
    }
    return false;
  }

  /// <summary>Room cells beside a wall: from a column, a number of columns along it, from a layer, a number of layers.</summary>
  private static LilBox Run(RoomWall wall, int firstU, int columns, int z, int layers)
  {
    var min = CellBeside(new WallColumn(wall, firstU), z);
    return new LilBox(min, wall.Axis == EnDimension.X ? new LilPoint(1, columns, layers) : new LilPoint(columns, 1, layers));
  }

  /// <summary>The direction along a wall's U: +U or −U (north or south along an X wall, east or west along a Y wall).</summary>
  private static EnDir UDirection(RoomWall wall, bool towardPlus) => wall.Axis == EnDimension.X
    ? (towardPlus ? EnDir.N : EnDir.S)
    : (towardPlus ? EnDir.E : EnDir.W);

  /// <summary>The direction from a wall into the room.</summary>
  internal static EnDir Inward(RoomWall wall) => wall.Axis == EnDimension.X
    ? (wall.IsPlus ? EnDir.W : EnDir.E)
    : (wall.IsPlus ? EnDir.S : EnDir.N);

  /// <summary>The face of a room cell that a wall is: the cell's mount toward the wall.</summary>
  internal static EnMount WallMount(RoomWall wall) => wall.Axis == EnDimension.X
    ? (wall.IsPlus ? EnMount.XPlus : EnMount.XMinus)
    : (wall.IsPlus ? EnMount.YPlus : EnMount.YMinus);

  /// <summary>The room cell beside a wall column, at a height.</summary>
  /// <param name="column">The column.</param>
  /// <param name="z">The layer.</param>
  /// <returns>The cell.</returns>
  internal static LilPoint CellBeside(WallColumn column, int z)
  {
    var wall = column.Wall;
    var inner = wall.IsPlus ? wall.Plane - 1 : wall.Plane;
    return wall.Axis == EnDimension.X ? new LilPoint(inner, column.U, z) : new LilPoint(column.U, inner, z);
  }

  #endregion

  /// <summary>The four walls of a room box, in the order −X, +X, −Y, +Y.</summary>
  /// <param name="room">Room box.</param>
  /// <returns>The walls.</returns>
  internal static IReadOnlyList<RoomWall> Walls(LilBox room) =>
  [
    new(EnDimension.X, room.Min.X, room.Min.Y, room.Size.Y, IsPlus: false),
    new(EnDimension.X, room.Min.X + room.Size.X, room.Min.Y, room.Size.Y, IsPlus: true),
    new(EnDimension.Y, room.Min.Y, room.Min.X, room.Size.X, IsPlus: false),
    new(EnDimension.Y, room.Min.Y + room.Size.Y, room.Min.X, room.Size.X, IsPlus: true),
  ];

  /// <summary>Every wall column of a room box: walls in <see cref="Walls"/> order, columns ascending.</summary>
  /// <param name="room">Room box.</param>
  /// <returns>The columns.</returns>
  internal static IReadOnlyList<WallColumn> WallColumns(LilBox room) =>
    Walls(room).SelectMany(wall => Enumerable.Range(wall.MinU, wall.SizeU).Select(u => new WallColumn(wall, u))).ToList();

  /// <summary>Add (or find) the boundary types and finishes of the shell, and the keys of the doors and windows and their dressings.</summary>
  private static Tables AddTables(LevelMapEditor editor, ThmCatalog catalog)
  {
    foreach (var asset in OpeningAssets.Concat(DressingAssets)) CatalogEntries.AddAsset(editor, catalog, asset);
    // By key, so that only entries of the lists can be used.
    var types = BoundaryTypes.ToDictionary(key => key, key => CatalogEntries.AddBoundaryType(editor, catalog, key));
    var finishes = Finishes.ToDictionary(key => key, key => CatalogEntries.AddFinish(editor, catalog, key));
    return new Tables(types[DebugKeys.Wall], types[DebugKeys.ThickWall], types[DebugKeys.Slab], finishes[DebugKeys.Wallpaper],
      finishes[DebugKeys.Ceiling], finishes[DebugKeys.WoodFloor], finishes[DebugKeys.Roof], finishes[DebugKeys.Facade],
      finishes[DebugKeys.Fundament]);
  }

  /// <summary>Floor, ceiling and the four walls, one of them thick.</summary>
  private static void BuildShell(LevelMapEditor editor, int spaceId, LilBox room, Tables tables, RoomWall thickWall)
  {
    // Slabs: U = X, V = Y.
    editor.FillFaces(spaceId, new LilFaceRect(EnDimension.Z, room.Min.Z, room.Min.X, room.Min.Y, room.Size.X, room.Size.Y),
      new LilFace(tables.Slab, tables.Fundament, tables.Floor, 0));
    editor.FillFaces(spaceId, new LilFaceRect(EnDimension.Z, room.Min.Z + room.Size.Z, room.Min.X, room.Min.Y, room.Size.X, room.Size.Y),
      new LilFace(tables.Slab, tables.Ceiling, tables.Roof, 0));

    // Walls: U along the wall, V = Z; the room is on side B of a minus wall and side A of a plus wall.
    foreach (var wall in Walls(room))
    {
      var type = wall == thickWall ? tables.ThickWall : tables.Wall;
      var face = wall.IsPlus
        ? new LilFace(type, tables.Wallpaper, tables.Facade, 0)
        : new LilFace(type, tables.Facade, tables.Wallpaper, 0);
      editor.FillFaces(spaceId, new LilFaceRect(wall.Axis, wall.Plane, wall.MinU, room.Min.Z, wall.SizeU, room.Size.Z), face);
    }
  }

  #region Openings

  /// <summary>
  /// One doorway on a wall column, rows 0–1, with or without a padlock outside, and with the reservations its asset asks for on both
  /// sides, bound to it so that removing the door removes them. No random draws.
  /// </summary>
  /// <exception cref="InvalidOperationException">The door doesn't fit the column (cannot happen away from the corners).</exception>
  private static void AddDoor(MapBuildContext context, int spaceId, LilBox room, WallColumn column, bool hasLock)
  {
    var editor = context.Editor;
    var rect = new LilFaceRect(column.Wall.Axis, column.Wall.Plane, column.U, room.Min.Z, DoorWidth, DoorHeight);
    var spec = OpeningSpec(context, spaceId, rect, EnOpeningKind.Doorway, DebugKeys.Door, OuterSide(column.Wall))
      ?? throw new InvalidOperationException(Invariant($"The door doesn't fit column {column}."));
    if (hasLock)
      spec = spec with { DressingFront = DressingKey(context, DebugKeys.Lock), DressingFrontDepth = DressingDepth(context, DebugKeys.Lock, spec, default, isBack: false) };
    var reservations = Clearances.Of(editor, context.Catalog, spec, DebugKeys.Door, spec.Front);
    var door = LilMapObjectRef.Opening(editor.AddOpening(spec));
    foreach (var reservation in reservations)
      editor.AddLink(new LilObjectLinkSpec { Kind = EnObjectLinkKind.Bound, A = door, B = LilMapObjectRef.Entity(editor.AddEntity(reservation)) });
  }

  /// <summary>
  /// One 1×1 window on <see cref="WindowRow"/> of each column, some joined to their neighbors: one join roll per pair of joinable
  /// ones (<see cref="PickJoins"/>). Then one curtain roll per wide or single window (<see cref="PickCurtains"/>).
  /// </summary>
  /// <exception cref="InvalidOperationException">No window fits a column (cannot happen with the walls of this room).</exception>
  private static void AddWindows(MapBuildContext context, int spaceId, LilBox room, IReadOnlyList<WallColumn> columns)
  {
    var editor = context.Editor;
    var keys = columns.Select(column => WindowAssets.FirstOrDefault(key => WindowSpec(column, key, default) is not null) ?? throw NoFit(column)).ToList();
    var joins = PickJoins(context.Random, columns, keys.Select(key => context.Catalog.Assets.Assets[key].Parts is not null).ToList(), JoinChance);
    var curtains = PickCurtains(context.Random, columns.Count, joins, CurtainChance);

    // Columns ascend along U, so the next one is at the maximum-U side.
    var ids = columns.Select((column, index) =>
    {
      var joined = new JoinedSides(Min: joins.Contains(index - 1), Max: joins.Contains(index));
      var beside = new JoinedSides(Min: index > 0 && AreNeighbors(columns[index - 1], column), Max: index + 1 < columns.Count && AreNeighbors(column, columns[index + 1]));
      var spec = WindowSpec(column, keys[index], joined, AlignToward(joined.Min != joined.Max ? joined : beside)) ?? throw NoFit(column);
      return editor.AddOpening(!curtains[index] ? spec : spec with
      {
        DressingBack = DressingKey(context, DebugKeys.Curtain), DressingBackDepth = DressingDepth(context, DebugKeys.Curtain, spec, joined, isBack: true),
      });
    }).ToList();
    foreach (var index in joins)
      editor.AddLink(new LilObjectLinkSpec { Kind = EnObjectLinkKind.Joined, A = LilMapObjectRef.Opening(ids[index]), B = LilMapObjectRef.Opening(ids[index + 1]) });

    LilOpeningSpec? WindowSpec(WallColumn column, string key, JoinedSides joined, EnOpeningAlign alignU = EnOpeningAlign.Middle) => OpeningSpec(context, spaceId,
      new LilFaceRect(column.Wall.Axis, column.Wall.Plane, column.U, room.Min.Z + WindowRow, 1, 1), EnOpeningKind.Window, key, OuterSide(column.Wall), joined, alignU);

    static EnOpeningAlign AlignToward(JoinedSides sides) => sides.Min == sides.Max ? EnOpeningAlign.Middle : sides.Min ? EnOpeningAlign.Min : EnOpeningAlign.Max;

    static InvalidOperationException NoFit(WallColumn column) => new(Invariant($"No window fits column {column}."));
  }

  /// <summary>
  /// An opening of an asset in a wall, standing where the asset's size and the boundaries around leave it; null when it doesn't fit.
  /// In a joined row the size is that of the part that stands there.
  /// </summary>
  private static LilOpeningSpec? OpeningSpec(MapBuildContext context, int spaceId, LilFaceRect rect, EnOpeningKind kind, string assetKey, EnFaceSide front,
    JoinedSides joined = default, EnOpeningAlign alignU = EnOpeningAlign.Middle)
  {
    var map = context.Editor.Map;
    var space = map.Spaces[spaceId - 1];
    var isTurned = PanelFrame.IsTurned(rect.Axis, front);
    var drawnKey = OpeningParts.Standing(context.Catalog.Assets.Assets, assetKey, joined, isTurned, isMirrored: false);
    var asset = CatalogEntries.Find(context.Catalog, drawnKey, EnThmAssetKind.Opening);
    var boundary = map.BoundaryTypes[space.GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType];
    var slot = new OpeningSlot(kind, boundary.Kind, boundary.Thickness, rect.SizeU, rect.SizeV, OpeningMargins.Of(map, space, rect, kind));
    if (OpeningFit.Place(context.Catalog.Assets.Assets, asset, slot, alignU, turned: isTurned) is not { } inset) return null;
    return new LilOpeningSpec
    {
      SpaceId = spaceId, Rect = rect, Kind = kind, Inset = inset, FrameProtrusion = asset.FrameProtrusion, PassableFrom = EnOpeningPass.Both,
      Asset = KeyTable.SpellingIn(context.Catalog.Assets.Assets, assetKey), Front = front,
    };
  }

  /// <summary>Key of a dressing (<see cref="DressingAssets"/>), spelled as in the catalog.</summary>
  private static string DressingKey(MapBuildContext context, string key) => KeyTable.SpellingIn(context.Catalog.Assets.Assets, key);

  /// <summary>How far a dressing stands out of the wall on one side of an opening, in a joined row the part that stands there.</summary>
  private static float DressingDepth(MapBuildContext context, string key, LilOpeningSpec opening, JoinedSides joined, bool isBack) =>
    OpeningParts.DressingDepth(context.Catalog.Assets.Assets, key, joined, PanelFrame.IsTurned(opening.Rect.Axis, opening.Front), isBack, opening.Mirrored);

  /// <summary>The side of a wall away from the room.</summary>
  internal static EnFaceSide OuterSide(RoomWall wall) => wall.IsPlus ? EnFaceSide.B : EnFaceSide.A;

  #endregion
}
