using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// Places the points of interest of an area. First it keeps floor cells for them, with a way there, so the furniture leaves them room;
/// after the furniture it puts the POIs there, or on furniture in reach. Deterministic for the same map and random sequence.
/// </summary>
/// <remarks>
/// Start and exit get a cell each and stay on the floor. All others share one cell, or as many as they need; each goes on a piece of
/// furniture when one in reach has room for it. When the room has too few cells, the exit takes in some or all of the others.
/// </remarks>
internal sealed class PoiPlacer
{
  /// <summary>Type key of a kept cell, before its height in cells.</summary>
  public const string KeyPrefix = "reserve.poi.z";

  /// <summary>The planner of the area.</summary>
  private readonly PlacementPlanner _planner;

  /// <summary>The kept cells with what goes there and the reservation that keeps each.</summary>
  private readonly List<(LilPoint Cell, IReadOnlyList<Marker> Markers, int ReservationId)> _spots = [];

  /// <summary>A POI with the asset that stands for it.</summary>
  private sealed record Marker(LilPoi Poi, string Key, ThmAsset Asset)
  {
    /// <summary>Size of its box, meters.</summary>
    public Vector3 Size => Asset.Box!.Max - Asset.Box.Min;

    /// <summary>Whether it has to stand on the floor in a cell of its own.</summary>
    public bool NeedsFloor => Poi.Type is EnPoiType.Start or EnPoiType.Exit;
  }

  /// <summary>Prepare an area.</summary>
  /// <param name="planner">Its planner.</param>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public PoiPlacer(PlacementPlanner planner) => _planner = planner ?? throw new ArgumentNullException(nameof(planner));

  #region Keeping cells

  /// <summary>
  /// Keep cells for all POIs of the area and a path to each. Fails the run (<see cref="MapBuildContext.Fail"/>) when there is no
  /// way to give each a place.
  /// </summary>
  /// <returns>Whether every POI has a place; true for an area without POIs.</returns>
  public bool Keep()
  {
    var markers = new List<Marker>();
    foreach (var (poi, _) in _planner.Brief.Pois)
    {
      var tag = TagOf(poi.Type);
      if (_planner.Choose([tag]) is not [var picked, ..])
      {
        _planner.Context.Fail(Invariant($"Area {_planner.Brief.Area.Id} can't hold a POI of type {poi.Type}: its theme has no asset '{tag}' that fits."));
        return false;
      }
      markers.Add(new Marker(poi, picked.Key, picked.Entry));
    }
    if (markers.Count == 0) return true;

    if (TryKeepAll(markers)) return true;
    if (_planner.Room.Lanes.Count > 0)
    {
      // POIs matter more than the lanes of a large room.
      _planner.Room.Lanes.Clear();
      if (TryKeepAll(markers)) return true;
    }
    _planner.Context.Fail(Invariant($"Area {_planner.Brief.Area.Id} has no room for its {markers.Count} POIs."));
    return false;
  }

  /// <summary>Keep cells in the best way there is, and a path to each; false when there is none.</summary>
  private bool TryKeepAll(List<Marker> markers)
  {
    foreach (var groups in Arrangements(markers))
    {
      if (!TryKeep(groups)) continue;
      KeepPaths();
      return true;
    }
    return false;
  }

  /// <summary>
  /// The ways to share cells, the best first: start and exit alone and the others together, spread over more cells only when they
  /// don't fit into one; then the same with as many of the others as possible beside the exit, or the start without one.
  /// </summary>
  private static IEnumerable<IReadOnlyList<IReadOnlyList<Marker>>> Arrangements(List<Marker> markers)
  {
    var alone = markers.Where(marker => marker.NeedsFloor).OrderByDescending(marker => marker.Poi.Type).ToList();
    var others = markers.Where(marker => !marker.NeedsFloor).ToList();
    for (var perCell = others.Count; perCell > 0; perCell--)
      yield return [.. alone.Select(marker => new[] { marker }), .. Chunks(others, perCell)];
    if (others.Count == 0) yield return alone.Select(marker => new[] { marker }).ToArray();
    if (alone.Count == 0) yield break;
    for (var beside = others.Count; beside > 0; beside--)
      for (var perCell = Math.Max(1, others.Count - beside); perCell > 0; perCell--)
        yield return
        [
          [alone[0], .. others.Take(beside)], .. alone.Skip(1).Select(marker => new[] { marker }), .. Chunks(others.Skip(beside).ToList(), perCell),
        ];
  }

  /// <summary>Cut a list into parts of a size; the last may be shorter.</summary>
  private static IEnumerable<IReadOnlyList<Marker>> Chunks(IReadOnlyList<Marker> markers, int size)
  {
    for (var index = 0; index < markers.Count; index += size) yield return markers.Skip(index).Take(size).ToList();
  }

  /// <summary>Keep a cell for each group; false, with nothing kept, when that is impossible.</summary>
  private bool TryKeep(IReadOnlyList<IReadOnlyList<Marker>> groups)
  {
    foreach (var group in groups)
    {
      if (PickCell(group) is not { } cell)
      {
        Release();
        return false;
      }
      _spots.Add((cell, group, _planner.Editor.AddEntity(KeepingSpec(cell, HeightOf(cell)))));
      _planner.Room.Kept.Add(cell);
      _planner.Room.Held.Add(cell);
    }
    return true;
  }

  /// <summary>
  /// The cell for a group: one all of it fits into, that a walker can get beside, and that cuts off as few others as possible. In a small
  /// room it is close to the entrance, otherwise anywhere.
  /// </summary>
  private LilPoint? PickCell(IReadOnlyList<Marker> group)
  {
    var room = _planner.Room;
    var steps = room.Reach();
    var cells = room.Floor.Where(cell => steps.ContainsKey(cell) && !room.Entries.Contains(cell) && !room.Lanes.Contains(cell)).ToList();
    _planner.Context.Random.Shuffle(cells);
    if (room.Floor.Count <= _planner.Tuning.SmallRoomCells) cells = cells.OrderBy(cell => steps[cell]).ToList();

    (LilPoint Cell, int Lost)? best = null;
    foreach (var cell in cells)
    {
      var reach = room.Reach(other => other == cell);
      if (!room.KeepsAccess(reach) || !_spots.Append((Cell: cell, Markers: group, 0)).All(spot => Neighbors(spot.Cell).Any(reach.ContainsKey))) continue;
      var lost = steps.Count - 1 - reach.Count;
      if (best is { } known && known.Lost <= lost) continue;
      if (_planner.Editor.FindEntityConflicts(KeepingSpec(cell, HeightOf(cell))).Count > 0 || Arrange(cell, group) is null) continue;
      best = (cell, lost);
      if (lost == 0) break;
    }
    return best?.Cell;
  }

  /// <summary>Reserve ways from the entrances to beside every kept cell.</summary>
  private void KeepPaths()
  {
    var room = _planner.Room;
    foreach (var spot in _spots)
    {
      var steps = room.Reach();
      var beside = Neighbors(spot.Cell).Where(steps.ContainsKey).ToList();
      room.Reachable.Add(beside);
      if (beside.Count == 0) continue;
      var target = beside.OrderBy(cell => steps[cell]).First();
      PathKeeper.Join(_planner.Editor, _planner.Brief.Area.Id, [.. room.Entries, target], "", extendsExisting: true, avoided: room.Kept);
    }
  }

  /// <summary>Give the kept cells back.</summary>
  private void Release()
  {
    foreach (var (cell, _, id) in _spots)
    {
      _planner.Editor.RemoveEntity(id);
      _planner.Room.Kept.Remove(cell);
      _planner.Room.Held.Remove(cell);
    }
    _spots.Clear();
  }

  /// <summary>Height of a kept cell's column, cells: as high as a walker's, or the room's.</summary>
  private int HeightOf(LilPoint cell) => Math.Min(PathKeeper.ClearanceHeight, _planner.TopCell(cell).Z - cell.Z + 1);

  /// <summary>The reservation of a cell; its box claims the volume and no faces.</summary>
  private LilEntitySpec KeepingSpec(LilPoint cell, int height)
  {
    var inset = new Vector3(PathKeeper.Inset);
    return new LilEntitySpec
    {
      Kind = EnEntityKind.Reserve,
      Type = _planner.Editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = Invariant($"{KeyPrefix}{height}"), Box = new(inset, new Vector3(1, 1, height) - inset), Occupancy = EnOccupancy.Body,
      }),
      SpaceId = _planner.SpaceId, Position = DrawnFit.ToVector(cell), Anchor = cell, Mount = EnMount.None,
    };
  }

  /// <summary>The floor cells one step away.</summary>
  private IEnumerable<LilPoint> Neighbors(LilPoint cell) =>
    WallFrame.Walls.Where(side => _planner.Room.WallDepth(cell, side) is null).Select(side => LayoutRoom.Beside(cell, side)).Where(_planner.Room.IsFloor);

  #endregion

  #region Placing

  /// <summary>
  /// Put every POI in its place and give the kept cells back. Call after <see cref="Keep"/> succeeded and the furniture stands.
  /// </summary>
  public void Place()
  {
    var spots = _spots.ToList();
    Release();
    var isAlone = spots.Sum(spot => spot.Markers.Count(marker => !marker.NeedsFloor)) == 1;
    foreach (var (cell, markers, _) in spots)
    {
      // Those on the floor first, then the rest of the cell is as empty as when it was checked.
      var onFloor = markers.Where(marker => marker.NeedsFloor || !TryPutOnFurniture(marker, isAlone)).ToList();
      if (onFloor.Count == 0) continue;
      var specs = Arrange(cell, onFloor) ?? throw new InvalidOperationException(Invariant($"The cell kept for POIs at {cell} is no longer free."));
      foreach (var spec in specs) _planner.Editor.AddEntity(spec);
      _planner.Room.Held.Add(cell);
    }
  }

  /// <summary>
  /// Put a POI on some furniture in reach: in the middle of a surface when it is the only one, otherwise from a corner on, so that the
  /// others fit beside it.
  /// </summary>
  private bool TryPutOnFurniture(Marker marker, bool isAlone)
  {
    var (editor, map) = (_planner.Editor, _planner.Context.Map);
    var type = CatalogEntries.AddEntityType(editor, _planner.Context.Catalog, marker.Key);
    if (!map.EntityTypes[type].RestFaces.HasFlag(EnRestFaces.Bottom)) return false;

    var reach = _planner.Room.Reach();
    var tops = new List<(LilEntity Support, int Surface)>();
    foreach (var entity in _planner.LiveEntities())
    {
      if (entity.Kind != EnEntityKind.Prop || map.EntityTypes[entity.Type].Surfaces is not { Count: > 0 } surfaces) continue;
      if (!_planner.UseCells(entity).Any(reach.ContainsKey)) continue;
      var asset = _planner.AssetOf(entity);
      var hasDoors = asset is { MovingParts.Count: > 0 }; // behind them nobody would see it
      var face = SupportFrame.RestingFace(map, entity);
      for (var index = 0; index < surfaces.Count; index++)
      {
        // The type has the surfaces of its asset in the same order.
        if (asset is not null && !asset.Surfaces[index].AllowPoi) continue;
        if (surfaces[index].Face == face && (surfaces[index].IsOpenAbove || !hasDoors) && IsLowEnough(entity, surfaces[index])) tops.Add((entity, index));
      }
    }
    _planner.Context.Random.Shuffle(tops);
    foreach (var (support, index) in tops)
    {
      if (editor.FindSurfaceHeadroom(support.Id, index) < marker.Size.Z) continue;
      foreach (var spec in SpotsOn(support, map.EntityTypes[support.Type].Surfaces[index], marker, type, isAlone))
      {
        if (editor.FindEntityConflicts(spec).Count > 0) continue;
        editor.AddEntity(spec);
        return true;
      }
    }
    return false;
  }

  /// <summary>Whether somebody standing beside a piece of furniture reaches one of its surfaces.</summary>
  private bool IsLowEnough(LilEntity support, LilEntitySurface surface)
  {
    var height = (support.Position + Vector3.Transform(SupportFrame.SurfaceBounds(surface).Min, SupportFrame.Frame(support, surface.Face))).Z;
    var floor = _planner.UseCells(support).Min(cell => cell.Z);
    return height - floor <= _planner.Tuning.ReachHeight + MapTolerances.PositionEpsilon;
  }

  /// <summary>Places for a POI on a surface: as many beside each other as fit, and its middle, first or last.</summary>
  private IEnumerable<LilEntitySpec> SpotsOn(LilEntity support, LilEntitySurface surface, Marker marker, ushort type, bool startsInMiddle)
  {
    var (min, max) = SupportFrame.SurfaceBounds(surface);
    var frame = SupportFrame.Frame(support, surface.Face);
    var cells = EntityFootprint.Cells(support, _planner.Context.Map.EntityTypes[support.Type]);
    var (boxMin, size) = (marker.Asset.Box!.Min, marker.Size);
    var middle = new Vector2((min.X + max.X) / 2, (min.Y + max.Y) / 2);
    var row = Steps(min.X, max.X, size.X).SelectMany(_ => Steps(min.Y, max.Y, size.Y), (x, y) => new Vector2(x, y));
    foreach (var point in startsInMiddle ? row.Prepend(middle) : row.Append(middle))
    {
      var local = new Vector3(point.X - size.X / 2 - boxMin.X, point.Y - size.Y / 2 - boxMin.Y, min.Z - boxMin.Z);
      var position = support.Position + Vector3.Transform(local, frame);
      yield return Spec(marker, type, position, SurfacePlacing.SurfaceAnchor(position, cells)) with { Rotation = frame, Support = support.Id };
    }

    static IEnumerable<float> Steps(float from, float to, float size)
    {
      for (var middle = from + size / 2; middle + size / 2 <= to + MapTolerances.PositionEpsilon; middle += size) yield return middle;
    }
  }

  /// <summary>
  /// Places for some POIs side by side in one cell, or null when they don't fit: the first in a corner, or in the middle when it is
  /// alone, and each further one where there is room left.
  /// </summary>
  private IReadOnlyList<LilEntitySpec>? Arrange(LilPoint cell, IReadOnlyList<Marker> markers)
  {
    var editor = _planner.Editor;
    var taken = new List<(Vector2 Min, Vector2 Max)>();
    var specs = new List<LilEntitySpec>();
    foreach (var marker in markers)
    {
      var type = CatalogEntries.AddEntityType(editor, _planner.Context.Catalog, marker.Key);
      var free = markers.Count == 1 ? [new Vector2(0.5f, 0.5f)] : Corners(cell, marker.Size);
      var half = new Vector2(marker.Size.X, marker.Size.Y) / 2;
      var found = false;
      foreach (var point in free)
      {
        var spec = Spec(marker, type, new Vector3(cell.X + point.X, cell.Y + point.Y, cell.Z), cell) with { Mount = EnMount.Floor };
        if (taken.Any(box => LayoutPlace.Overlaps(box, (point - half, point + half))) || editor.FindEntityConflicts(spec).Count > 0) continue;
        specs.Add(spec);
        taken.Add((point - half, point + half));
        found = true;
        break;
      }
      if (!found) return null;
    }
    return specs;

    // Rows of its own size between the walls, from every corner, so that what is left over stays in one piece.
    IReadOnlyList<Vector2> Corners(LilPoint at, Vector3 size)
    {
      var (x, y) = (Along(EnMount.XMinus, EnMount.XPlus, size.X), Along(EnMount.YMinus, EnMount.YPlus, size.Y));
      return y.SelectMany(_ => x, (row, column) => new Vector2(column, row)).ToList();

      List<float> Along(EnMount low, EnMount high, float length)
      {
        var (from, to) = (_planner.Room.WallDepth(at, low) ?? 0f, 1f - (_planner.Room.WallDepth(at, high) ?? 0f));
        var middles = new List<float>();
        for (var middle = from + length / 2; middle + length / 2 <= to + MapTolerances.PositionEpsilon; middle += length) middles.Add(middle);
        middles.Add(to - length / 2);
        return middles;
      }
    }
  }

  /// <summary>The entity of a POI.</summary>
  private LilEntitySpec Spec(Marker marker, ushort type, Vector3 position, LilPoint anchor) => new()
  {
    Kind = EnEntityKind.Poi, PoiId = marker.Poi.Id, Type = type, SpaceId = _planner.SpaceId, Position = position, Anchor = anchor, Mount = EnMount.None,
  };

  #endregion

  /// <summary>The tag of the assets for a type of POI.</summary>
  /// <param name="type">The type.</param>
  /// <returns>The tag.</returns>
  /// <exception cref="ArgumentOutOfRangeException">Not a type.</exception>
  public static string TagOf(EnPoiType type) => type switch
  {
    EnPoiType.Start => "g.poi.start",
    EnPoiType.Exit => "g.poi.exit",
    EnPoiType.Goal => "g.poi.goal",
    EnPoiType.OptionalGoal => "g.poi.optional",
    EnPoiType.Solution => "g.poi.solution",
    _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown type of POI."),
  };
}
