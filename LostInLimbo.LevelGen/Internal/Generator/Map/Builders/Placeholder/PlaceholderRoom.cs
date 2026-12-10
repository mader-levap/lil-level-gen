using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;

/// <summary>
/// Geometry of the placeholder room: the debug boundary type and finish tables, the closed shell (floor slab,
/// ceiling slab, four walls) and its openings (one or two doorways, at least one window).
/// </summary>
/// <remarks>
/// <para>
/// Faces lie on the planes bounding the room box (cells, inclusive min, exclusive max). Side A of a face looks
/// towards minus, so the room-side finish is side B on the floor and on the minus walls, and side A on the ceiling
/// and on the plus walls. Walls are listed in the fixed order −X, +X, −Y, +Y; wall columns ascend along U.
/// </para>
/// <para>
/// Random draws, in order: the doors (<see cref="PickDoors"/>), one window roll per remaining wall column, then the
/// fallback window if no roll succeeded, then one join roll per pair of windows in neighbouring columns of one wall (a
/// joined pair is part of one wide window: <see cref="EnObjectLinkKind.Joined"/>). Deterministic for the same room and
/// random sequence.
/// </para>
/// <para>
/// Doors never take the first or last column of a wall (a corner). A room at least <see cref="SecondDoorMinSize"/>
/// cells in X and Y may get a second door, on another wall than the first. Openings never overlap: doors use rows 0–1,
/// windows row 1 only, windows skip each door's column and the columns beside it on its wall, and a column gets at
/// most one window.
/// </para>
/// </remarks>
internal static class PlaceholderRoom
{
  #region Constants

  /// <summary>Key of the wall boundary type.</summary>
  public const string WallKey = "debug.geo.wall";

  /// <summary>Key of the slab boundary type (floor and ceiling).</summary>
  public const string SlabKey = "debug.geo.slab";

  /// <summary>Wall thickness, in metres.</summary>
  public const float WallThickness = 0.15f;

  /// <summary>Slab thickness, in metres.</summary>
  public const float SlabThickness = 0.2f;

  /// <summary>Flags of both boundary types.</summary>
  public const EnBoundaryFlags ShellFlags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;

  /// <summary>Finish of the walls' room side.</summary>
  public const string WallpaperKey = "debug.fin.wallpaper";

  /// <summary>Finish of the ceiling's room side.</summary>
  public const string CeilingKey = "debug.fin.ceiling";

  /// <summary>Finish of the floor's room side.</summary>
  public const string FloorKey = "debug.fin.floor.wood";

  /// <summary>Finish of the ceiling's top side.</summary>
  public const string RoofKey = "debug.fin.roof";

  /// <summary>Finish of the walls' outer side and the floor's underside.</summary>
  public const string FacadeKey = "debug.fin.facade";

  /// <summary>Chance of a window on each wall column except the door's and those beside it.</summary>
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

  /// <summary>
  /// Door inset at the sides and the top, in metres. The bottom inset is the threshold (<see cref="DoorThreshold"/>).
  /// </summary>
  public const float DoorInset = 0.1f;

  /// <summary>Height of the door threshold above floors of the same height on both sides, in metres.</summary>
  public const float ThresholdLift = 0.015f;

  /// <summary>Largest difference of two floor tops still counted as the same height, in metres.</summary>
  public const float FloorMatchTolerance = 0.001f;

  /// <summary>Row of the windows above the floor (a 1 m sill).</summary>
  public const int WindowRow = 1;

  /// <summary>Window inset on every side, in metres.</summary>
  public const float WindowInset = 0.05f;

  /// <summary>Chance that two windows in neighbouring columns of one wall are joined into one wide window.</summary>
  public const float JoinChance = 0.7f;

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
  internal sealed record RoomLayout(LilBox Room, IReadOnlyList<WallColumn> Doors);

  /// <summary>Indices of the debug table entries.</summary>
  private sealed record Tables(ushort Wall, ushort Slab, ushort Wallpaper, ushort Ceiling, ushort Floor, ushort Roof, ushort Facade);

  #endregion

  /// <summary>
  /// Build the room's geometry around the cells of <paramref name="inside"/>.
  /// </summary>
  /// <param name="context">Step context (editor and random).</param>
  /// <param name="inside">The room area; its bounds are the room box.</param>
  /// <returns>The room box and the doors' columns.</returns>
  /// <exception cref="InvalidOperationException">The area owns no cells.</exception>
  public static RoomLayout Build(MapBuildContext context, LilMapArea inside)
  {
    if (inside.Bounds is not { } room) throw new InvalidOperationException($"Area {inside.Id} owns no cells.");
    var editor = context.Editor;
    var tables = AddTables(editor);
    BuildShell(editor, inside.SpaceId, room, tables);

    var doors = PickDoors(context.Random, room, Walls(room));
    foreach (var door in doors) AddDoor(context, inside.SpaceId, room, door);
    var candidates = WallColumns(room).Where(column => !doors.Any(door => IsAtOrBesideDoor(column, door))).ToList();
    var columns = PickWindowColumns(context.Random, candidates, WindowChance);
    var windows = columns.Select(column => AddWindow(editor, inside.SpaceId, room, column)).ToList();
    foreach (var index in PickJoins(context.Random, columns, JoinChance))
    {
      editor.AddLink(new LilObjectLinkSpec
      {
        Kind = EnObjectLinkKind.Joined, A = LilMapObjectRef.Opening(windows[index]), B = LilMapObjectRef.Opening(windows[index + 1]),
      });
    }
    return new RoomLayout(room, doors);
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
    if (columns.Count == 0) throw new InvalidOperationException($"Wall {wall} has no column for a door away from the corners.");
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
  /// Pick which neighbouring windows are joined: one roll with <paramref name="chance"/> per pair of consecutive
  /// columns on the same wall whose U differs by 1, in order. A run of three or more windows rolls per pair, so it may
  /// become one wide window, several, or a mix. Deterministic for the same random sequence.
  /// </summary>
  /// <param name="random">Random generator.</param>
  /// <param name="columns">Window columns in wall order, U ascending (as <see cref="PickWindowColumns"/> returns them).</param>
  /// <param name="chance">Chance of each roll, 0 to 1.</param>
  /// <returns>Indices <c>i</c> such that columns <c>i</c> and <c>i + 1</c> are joined, ascending.</returns>
  internal static IReadOnlyList<int> PickJoins(SeededRandom random, IReadOnlyList<WallColumn> columns, float chance)
  {
    var joins = new List<int>();
    for (var index = 0; index + 1 < columns.Count; index++)
    {
      var (current, next) = (columns[index], columns[index + 1]);
      if (current.Wall == next.Wall && next.U == current.U + 1 && random.NextBool(chance)) joins.Add(index);
    }
    return joins;
  }

  /// <summary>
  /// Whether a column is the door's column or within <see cref="DoorWindowGap"/> columns of it on the same wall.
  /// Columns on another wall never count, even at a corner.
  /// </summary>
  /// <param name="column">The column to test.</param>
  /// <param name="door">The door's column.</param>
  /// <returns>True when no window may go on <paramref name="column"/>.</returns>
  internal static bool IsAtOrBesideDoor(WallColumn column, WallColumn door) =>
    column.Wall == door.Wall && Math.Abs(column.U - door.U) <= DoorWindowGap;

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

  /// <summary>Add (or find) the debug boundary types and finishes.</summary>
  private static Tables AddTables(LevelMapEditor editor)
  {
    var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = WallKey, Kind = EnBoundaryKind.Wall, Flags = ShellFlags, Thickness = WallThickness });
    var slab = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = SlabKey, Kind = EnBoundaryKind.Slab, Flags = ShellFlags, Thickness = SlabThickness });
    return new Tables(wall, slab, editor.AddFinish(WallpaperKey), editor.AddFinish(CeilingKey), editor.AddFinish(FloorKey),
      editor.AddFinish(RoofKey), editor.AddFinish(FacadeKey));
  }

  /// <summary>Floor, ceiling and the four walls.</summary>
  private static void BuildShell(LevelMapEditor editor, int spaceId, LilBox room, Tables tables)
  {
    // Slabs: U = X, V = Y.
    editor.FillFaces(spaceId, new LilFaceRect(EnDimension.Z, room.Min.Z, room.Min.X, room.Min.Y, room.Size.X, room.Size.Y),
      new LilFace(tables.Slab, tables.Facade, tables.Floor, 0));
    editor.FillFaces(spaceId, new LilFaceRect(EnDimension.Z, room.Min.Z + room.Size.Z, room.Min.X, room.Min.Y, room.Size.X, room.Size.Y),
      new LilFace(tables.Slab, tables.Ceiling, tables.Roof, 0));

    // Walls: U along the wall, V = Z; the room is on side B of a minus wall and side A of a plus wall.
    foreach (var wall in Walls(room))
    {
      var face = wall.IsPlus
        ? new LilFace(tables.Wall, tables.Wallpaper, tables.Facade, 0)
        : new LilFace(tables.Wall, tables.Facade, tables.Wallpaper, 0);
      editor.FillFaces(spaceId, new LilFaceRect(wall.Axis, wall.Plane, wall.MinU, room.Min.Z, wall.SizeU, room.Size.Z), face);
    }
  }

  /// <summary>One doorway on a wall column, rows 0–1. No random draws.</summary>
  private static void AddDoor(MapBuildContext context, int spaceId, LilBox room, WallColumn column)
  {
    var wall = column.Wall;
    var rect = new LilFaceRect(wall.Axis, wall.Plane, column.U, room.Min.Z, DoorWidth, DoorHeight);
    var map = context.Editor.Map;
    context.Editor.AddOpening(new LilOpeningSpec
    {
      SpaceId = spaceId,
      Rect = rect,
      Kind = EnOpeningKind.Doorway,
      Inset = new LilInset(DoorInset, DoorThreshold(map, map.Spaces[spaceId - 1], rect), DoorInset, DoorInset),
      PassableFrom = EnOpeningPass.Both,
    });
  }

  /// <summary>
  /// Bottom inset (threshold height) of a door on a wall, from the floors of the cells in front of and behind its
  /// bottom row. Both floors at the same height (within <see cref="FloorMatchTolerance"/>): <see cref="ThresholdLift"/>
  /// above them. Different heights: halfway between them. One side without a floor: that side is ignored. No floor
  /// on either side: 0. Deterministic; reads the map only.
  /// </summary>
  /// <remarks>
  /// A floor is the boundary on a cell's floor face; its top is its plane plus half its thickness (slabs are centred
  /// on their plane). A side's height is its highest floor top along the bottom row.
  /// </remarks>
  /// <param name="map">The map, for boundary thicknesses.</param>
  /// <param name="space">The door's space.</param>
  /// <param name="rect">The door's rect on a wall (axis X or Y; V is Z).</param>
  /// <returns>The bottom inset, in metres above the rect's bottom edge; never negative.</returns>
  internal static float DoorThreshold(LilMap map, LilSpace space, LilFaceRect rect)
  {
    var front = FloorTop(map, space, rect.GetCells(EnFaceSide.A), rect.MinV);
    var back = FloorTop(map, space, rect.GetCells(EnFaceSide.B), rect.MinV);
    float height;
    if (front is { } a && back is { } b)
      height = MathF.Abs(a - b) <= FloorMatchTolerance ? MathF.Max(a, b) + ThresholdLift : (a + b) / 2;
    else if ((front ?? back) is { } only)
      height = only + ThresholdLift;
    else
      return 0f;
    return MathF.Max(0f, height);
  }

  /// <summary>
  /// Highest floor top of the cells of a box on row <paramref name="z"/>, relative to <paramref name="z"/>; null when
  /// none of them has a floor.
  /// </summary>
  private static float? FloorTop(LilMap map, LilSpace space, LilBox cells, int z)
  {
    float? top = null;
    foreach (var cell in cells.Cells())
    {
      if (cell.Z != z) continue;
      var face = space.GetFace(FaceAddressing.FaceOf(cell, EnMount.Floor).Face);
      if (face.BoundaryType == 0) continue;
      var height = map.BoundaryTypes[face.BoundaryType].Thickness / 2;
      top = top is { } best ? MathF.Max(best, height) : height;
    }
    return top;
  }

  /// <summary>One 1×1 window on <see cref="WindowRow"/> of a column; returns its id.</summary>
  private static int AddWindow(LevelMapEditor editor, int spaceId, LilBox room, WallColumn column) =>
    editor.AddOpening(new LilOpeningSpec
    {
      SpaceId = spaceId,
      Rect = new LilFaceRect(column.Wall.Axis, column.Wall.Plane, column.U, room.Min.Z + WindowRow, 1, 1),
      Kind = EnOpeningKind.Window,
      Inset = new LilInset(WindowInset, WindowInset, WindowInset, WindowInset),
      PassableFrom = EnOpeningPass.Both,
    });
}
