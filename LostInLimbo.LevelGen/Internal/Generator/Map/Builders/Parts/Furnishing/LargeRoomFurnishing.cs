using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// Furnishes an unnaturally large room as its plan says. What one set of furniture is, the room's builder decides; this only decides where
/// sets go and how many. Deterministic for the same map and plan.
/// </summary>
internal sealed class LargeRoomFurnishing
{
  /// <summary>Numbers of the independent random sequences; one per patch follows after the last.</summary>
  private const int DividerPart = 1, PatchPart = 2, CopyPart = 3, FirstPatchPart = 10;

  /// <summary>The plan.</summary>
  private readonly LargeRoomPlan _plan;

  /// <summary>Places one set, or one kind of it, and says what has a place.</summary>
  private readonly Func<PlacementPlanner, int?, IReadOnlyList<bool>> _placeNeeded;

  /// <summary>Number of kinds in a set.</summary>
  private readonly int _kinds;

  /// <summary>Prepare a room.</summary>
  /// <param name="plan">Its plan.</param>
  /// <param name="placeNeeded">Places one set of what the room needs, or only one kind of it, and says for each whether it has a place.</param>
  /// <param name="kinds">Number of kinds in a set; at least 1.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="kinds"/> is less than 1.</exception>
  public LargeRoomFurnishing(LargeRoomPlan plan, Func<PlacementPlanner, int?, IReadOnlyList<bool>> placeNeeded, int kinds)
  {
    _plan = plan ?? throw new ArgumentNullException(nameof(plan));
    _placeNeeded = placeNeeded ?? throw new ArgumentNullException(nameof(placeNeeded));
    if (kinds < 1) throw new ArgumentOutOfRangeException(nameof(kinds), kinds, "A set has at least one kind.");
    _kinds = kinds;
  }

  /// <summary>Put up the dividing walls, if the room gets any, and keep its lanes free. Comes before anything is placed.</summary>
  /// <param name="planner">Planner of the room.</param>
  /// <returns>A planner that knows the room as it is now.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public PlacementPlanner Prepare(PlacementPlanner planner)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    if (_plan.HasDividers)
    {
      DividerWriter.Write(planner, PatchesOf(planner.Room), _plan.RandomFor(DividerPart));
      planner = new PlacementPlanner(planner.Context, planner.Brief, planner.Tuning);
    }
    if (_plan.Style != EnLargeRoomStyle.Spread && PatchesOf(planner.Room) is { Patches.Count: > 0 } grid) planner.Room.Lanes.UnionWith(grid.Lanes);
    return planner;
  }

  /// <summary>Place the furniture.</summary>
  /// <param name="planner">Planner of the room.</param>
  /// <param name="furnish">Places what goes with one set.</param>
  /// <returns>Whether each kind of thing is somewhere in the room.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public IReadOnlyList<bool> Place(PlacementPlanner planner, Action<PlacementPlanner> furnish)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    if (furnish is null) throw new ArgumentNullException(nameof(furnish));
    var grid = PatchesOf(planner.Room);
    var isPlaced = new bool[_kinds];
    var random = _plan.RandomFor(PatchPart);
    var patches = _plan.Style switch
    {
      EnLargeRoomStyle.Spread => [],
      _ when planner.Room.Lanes.Count == 0 => [], // no patches, or something else needed the lanes
      EnLargeRoomStyle.Bunched => Neighbors(grid, random, random.NextIntInclusive(1, planner.Tuning.Large.MostBunched)),
      _ => Some(planner.Room, grid, random, random.NextFloat(planner.Tuning.Large.LeastFilled, 1f)),
    };
    if (patches.Count == 0)
    {
      isPlaced = [.. _placeNeeded(planner, null)];
      furnish(planner);
      return isPlaced;
    }

    // Too few patches for a row of each kind: whole sets instead.
    var hasRows = _plan.Style == EnLargeRoomStyle.Rows && grid.Patches.Count >= _kinds;
    var looks = _plan.Style == EnLargeRoomStyle.Copies || hasRows ? new Dictionary<string, IReadOnlyList<ThmCandidate<ThmAsset>>>() : null;
    foreach (var patch in patches)
    {
      var inPatch = planner.ForPatch(patch, looks is null ? RandomOf(grid, patch) : _plan.RandomFor(CopyPart), looks, hasRows);
      if (hasRows)
      {
        var kind = (grid.Rows >= _kinds ? patch.Row : patch.Row * grid.Columns + patch.Column) % _kinds;
        for (var count = 0; count < patch.Block.Count && _placeNeeded(inPatch, kind)[0]; count++) isPlaced[kind] = true;
      }
      else
      {
        var here = _placeNeeded(inPatch, null);
        for (var kind = 0; kind < _kinds; kind++) isPlaced[kind] |= here[kind];
      }
      furnish(inPatch);
    }
    for (var kind = 0; kind < _kinds; kind++)
      if (!isPlaced[kind]) isPlaced[kind] = _placeNeeded(planner, kind)[0];
    return isPlaced;
  }

  /// <summary>Add small things wherever there is furniture.</summary>
  /// <param name="planner">Planner of the room, as it is after <see cref="Place"/>.</param>
  /// <param name="complete">Adds what goes with one set.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public void Complete(PlacementPlanner planner, Action<PlacementPlanner> complete)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    if (complete is null) throw new ArgumentNullException(nameof(complete));
    var grid = PatchesOf(planner.Room);
    if (_plan.Style == EnLargeRoomStyle.Spread || grid.Patches.Count == 0)
    {
      complete(planner);
      return;
    }
    foreach (var patch in grid.Patches)
      if (patch.Block.Any(planner.Room.Held.Contains)) complete(planner.ForPatch(patch, RandomOf(grid, patch)));
  }

  /// <summary>The patches of the room; what stands in it doesn't change them.</summary>
  private RoomPatches PatchesOf(LayoutRoom room) => new(room, _plan.Usual, _plan.IsTurned);

  /// <summary>The random sequence of one patch.</summary>
  private SeededRandom RandomOf(RoomPatches grid, RoomPatch patch) => _plan.RandomFor(FirstPatchPart + patch.Row * grid.Columns + patch.Column);

  /// <summary>A part of the patches, at least one if there are any, row by row. Those at a dividing wall come first.</summary>
  private static IReadOnlyList<RoomPatch> Some(LayoutRoom room, RoomPatches grid, SeededRandom random, float share)
  {
    var patches = grid.Patches.ToList();
    random.Shuffle(patches);
    return patches.OrderBy(patch => patch.Block.Any(IsDivided) ? 0 : 1).Take((int)MathF.Ceiling(share * patches.Count))
      .OrderBy(patch => patch.Row).ThenBy(patch => patch.Column).ToList();

    bool IsDivided(LilPoint cell) => WallFrame.Walls.Any(side => room.WallDepth(cell, side) is not null && room.IsFloor(LayoutRoom.Beside(cell, side)));
  }

  /// <summary>A patch drawn by chance and those closest to it.</summary>
  private static IReadOnlyList<RoomPatch> Neighbors(RoomPatches grid, SeededRandom random, int count)
  {
    if (grid.Patches.Count == 0) return [];
    var first = random.Pick(grid.Patches);
    return grid.Patches.OrderBy(patch => Math.Abs(patch.Row - first.Row) + Math.Abs(patch.Column - first.Column)).Take(count).ToList();
  }
}
