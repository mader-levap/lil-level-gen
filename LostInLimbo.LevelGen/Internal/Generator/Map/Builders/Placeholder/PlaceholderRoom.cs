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
/// ceiling slab, four walls) and its openings (one doorway, at least one window).
/// </summary>
/// <remarks>
/// <para>
/// Faces lie on the planes bounding the room box (cells, inclusive min, exclusive max). Side A of a face looks
/// towards minus, so the room-side finish is side B on the floor and on the minus walls, and side A on the ceiling
/// and on the plus walls. Walls are listed in the fixed order −X, +X, −Y, +Y; wall columns ascend along U.
/// </para>
/// <para>
/// Random draws, in order: door wall, door column, one window roll per remaining wall column, then the fallback
/// window if no roll succeeded. Deterministic for the same room and random sequence. Openings never overlap: the
/// door uses rows 0–1, windows row 1 only, windows skip the door's column, and a column gets at most one window.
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

  /// <summary>Chance of a window on each wall column except the door's.</summary>
  public const float WindowChance = 0.35f;

  /// <summary>Door width, in faces.</summary>
  public const int DoorWidth = 1;

  /// <summary>Door height, in faces (rows 0 and 1).</summary>
  public const int DoorHeight = 2;

  /// <summary>Door inset at the sides and the top, in metres (none at the bottom).</summary>
  public const float DoorInset = 0.1f;

  /// <summary>Row of the windows above the floor (a 1 m sill).</summary>
  public const int WindowRow = 1;

  /// <summary>Window inset on every side, in metres.</summary>
  public const float WindowInset = 0.2f;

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
  /// <param name="Door">The door's wall column (rows 0–1).</param>
  internal sealed record RoomLayout(LilBox Room, WallColumn Door);

  /// <summary>Indices of the debug table entries.</summary>
  private sealed record Tables(ushort Wall, ushort Slab, ushort Wallpaper, ushort Ceiling, ushort Floor, ushort Roof, ushort Facade);

  #endregion

  /// <summary>
  /// Build the room's geometry around the cells of <paramref name="inside"/>.
  /// </summary>
  /// <param name="context">Step context (editor and random).</param>
  /// <param name="inside">The room area; its bounds are the room box.</param>
  /// <returns>The room box and the door's column.</returns>
  /// <exception cref="InvalidOperationException">The area owns no cells.</exception>
  public static RoomLayout Build(MapBuildContext context, LilMapArea inside)
  {
    if (inside.Bounds is not { } room) throw new InvalidOperationException($"Area {inside.Id} owns no cells.");
    var editor = context.Editor;
    var tables = AddTables(editor);
    BuildShell(editor, inside.SpaceId, room, tables);

    var walls = Walls(room);
    var door = AddDoor(context, inside.SpaceId, room, walls);
    var candidates = WallColumns(room).Where(column => column != door).ToList();
    foreach (var column in PickWindowColumns(context.Random, candidates, WindowChance))
      AddWindow(editor, inside.SpaceId, room, column);
    return new RoomLayout(room, door);
  }

  /// <summary>
  /// Read back the layout of a room built by <see cref="Build"/>: the room is the area's bounds, the door is the one
  /// live doorway of the area's space lying on a wall of the room, starting at the bottom row.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="inside">The room area.</param>
  /// <returns>The same layout <see cref="Build"/> returned.</returns>
  /// <exception cref="InvalidOperationException">The area owns no cells, or the room has no doorway or several.</exception>
  public static RoomLayout ReadLayout(LilMap map, LilMapArea inside)
  {
    if (inside.Bounds is not { } room) throw new InvalidOperationException($"Area {inside.Id} owns no cells.");
    var doors = new List<WallColumn>();
    foreach (var opening in map.Openings)
    {
      if (opening.Removed || opening.SpaceId != inside.SpaceId || opening.Kind != EnOpeningKind.Doorway) continue;
      var rect = opening.Rect;
      if (rect.MinV != room.Min.Z) continue;
      foreach (var wall in Walls(room))
        if (rect.Axis == wall.Axis && rect.Plane == wall.Plane && rect.MinU >= wall.MinU && rect.MinU < wall.MinU + wall.SizeU)
          doors.Add(new WallColumn(wall, rect.MinU));
    }
    if (doors.Count != 1)
      throw new InvalidOperationException($"Room area {inside.Id} has {doors.Count} doorways on its walls; expected exactly one.");
    return new RoomLayout(room, doors[0]);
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

  /// <summary>One doorway on a random wall column, rows 0–1.</summary>
  /// <returns>The door's column.</returns>
  private static WallColumn AddDoor(MapBuildContext context, int spaceId, LilBox room, IReadOnlyList<RoomWall> walls)
  {
    var wall = walls[context.Random.NextInt(walls.Count)];
    var column = new WallColumn(wall, wall.MinU + context.Random.NextInt(wall.SizeU));
    context.Editor.AddOpening(new LilOpeningSpec
    {
      SpaceId = spaceId,
      Rect = new LilFaceRect(wall.Axis, wall.Plane, column.U, room.Min.Z, DoorWidth, DoorHeight),
      Kind = EnOpeningKind.Doorway,
      Inset = new LilInset(DoorInset, 0f, DoorInset, DoorInset),
      PassableFrom = EnOpeningPass.Both,
    });
    return column;
  }

  /// <summary>One 1×1 window on <see cref="WindowRow"/> of a column.</summary>
  private static void AddWindow(LevelMapEditor editor, int spaceId, LilBox room, WallColumn column) =>
    editor.AddOpening(new LilOpeningSpec
    {
      SpaceId = spaceId,
      Rect = new LilFaceRect(column.Wall.Axis, column.Wall.Plane, column.U, room.Min.Z + WindowRow, 1, 1),
      Kind = EnOpeningKind.Window,
      Inset = new LilInset(WindowInset, WindowInset, WindowInset, WindowInset),
      PassableFrom = EnOpeningPass.Both,
    });
}
