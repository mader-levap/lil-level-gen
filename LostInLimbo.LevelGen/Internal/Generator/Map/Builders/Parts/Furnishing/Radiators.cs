using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// Hangs what heats an area. Such an asset claims the wall it hangs on, so nothing is put against it later, but no floor: one can walk past.
/// Deterministic for the same map and random sequence.
/// </summary>
internal static class Radiators
{
  /// <summary>Role of a radiator.</summary>
  public const string Radiator = "t.radiator";

  /// <summary>Role of a towel rail.</summary>
  public const string TowelRail = "t.towelrail";

  /// <summary>Role of a radiator for bathrooms: tall and narrow, so it finds room between the fixtures.</summary>
  public const string BathRadiator = "t.radiator.bath";

  /// <summary>Space between the floor's plane and a radiator, meters; most of it is the slab.</summary>
  private const float RadiatorGap = 0.25f;

  /// <summary>Height of the lower end of a towel rail above the floor's plane, meters: above a sink or toilet.</summary>
  private const float TowelRailBottom = 1.05f;

  /// <summary>
  /// Hang one radiator under each window of an area, all alike. One that can't hang there goes on another wall, or is left out. An area without
  /// windows gets one on any wall.
  /// </summary>
  /// <param name="planner">Planner of the area.</param>
  /// <returns>Ids of the radiators.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static IReadOnlyList<int> Place(PlacementPlanner planner)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    var radiators = planner.Choose([Radiator]);
    var placed = new List<int>();
    if (radiators.Count == 0) return placed;

    var windows = WindowSpots(planner);
    var others = new Lazy<IReadOnlyList<WallSpot>>(planner.ShuffledWallSpots);
    for (var index = 0; index < Math.Max(windows.Count, 1); index++)
    {
      foreach (var radiator in radiators)
      {
        var height = RadiatorGap + (radiator.Entry.BoxMax!.Value.Z - radiator.Entry.BoxMin!.Value.Z) / 2;
        var id = index < windows.Count ? planner.HangAtFirst([radiator], [windows[index]], height) : null;
        id ??= planner.HangAtFirst([radiator], others.Value, height);
        if (id is null) continue;
        placed.Add(id.Value);
        radiators = [radiator];
        break;
      }
    }
    return placed;
  }

  /// <summary>Hang one towel rail on any free wall, above what stands on the floor.</summary>
  /// <param name="planner">Planner of the area.</param>
  /// <returns>Id of the rail; null when there is no place, or no such asset.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static int? PlaceTowelRail(PlacementPlanner planner) => HangOne(planner, TowelRail, TowelRailBottom);

  /// <summary>Hang one bathroom radiator on any free wall, low above the floor. Not every look has one.</summary>
  /// <param name="planner">Planner of the area.</param>
  /// <returns>Id of the radiator; null when there is no place, or no such asset.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static int? PlaceBathRadiator(PlacementPlanner planner) => HangOne(planner, BathRadiator, RadiatorGap);

  /// <summary>Hang one asset of a role on any free wall, its lower end at a height above the floor's plane.</summary>
  private static int? HangOne(PlacementPlanner planner, string role, float bottom)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    var spots = planner.ShuffledWallSpots();
    foreach (var asset in planner.Choose([role]))
      if (planner.HangAtFirst([asset], spots, bottom + (asset.Entry.BoxMax!.Value.Z - asset.Entry.BoxMin!.Value.Z) / 2) is { } id) return id;
    return null;
  }

  /// <summary>
  /// The middle of the wall under each window, by opening; one that isn't over a floor cell has none. Openings joined side by side are one
  /// window.
  /// </summary>
  private static IReadOnlyList<WallSpot> WindowSpots(PlacementPlanner planner)
  {
    var windows = planner.Brief.Envelope.Where(face => face.OpeningId > 0 && face.Face.Axis != EnDimension.Z)
      .GroupBy(face => face.OpeningId).Select(faces => (Opening: planner.Context.Map.Openings[faces.Key - 1], faces.First().Inside))
      .Where(window => window.Opening.Kind == EnOpeningKind.Window).OrderBy(window => window.Opening.Id).ToList();
    var spots = new List<WallSpot>();
    foreach (var (first, inside) in windows)
    {
      if (windows.Any(other => other.Inside == inside && IsJoined(other.Opening, first))) continue; // not the first of its row
      var last = first;
      while (windows.FirstOrDefault(other => other.Inside == inside && IsJoined(last, other.Opening)).Opening is { } next) last = next;

      var middle = (first.Rect.MinU + first.Inset.MinU + last.Rect.MaxU - last.Inset.MaxU) / 2;
      var below = first.Rect.GetFace((int)MathF.Floor(middle), first.Rect.MinV).GetCell(inside);
      while (planner.Brief.Cells.Contains(below) && !planner.Room.IsFloor(below)) below = below.Move(EnDimension.Z, -1);
      if (!planner.Room.IsFloor(below)) continue;
      var isX = first.Rect.Axis == EnDimension.X;
      var wall = inside == EnFaceSide.A ? isX ? EnMount.XPlus : EnMount.YPlus : isX ? EnMount.XMinus : EnMount.YMinus;
      spots.Add(new WallSpot(wall, below, middle));
    }
    return spots;

    // Side by side at one height without any wall between them.
    static bool IsJoined(LilOpening low, LilOpening high) => low.Rect.Axis == high.Rect.Axis && low.Rect.Plane == high.Rect.Plane
      && low.Rect.MaxU == high.Rect.MinU && low.Rect.MinV == high.Rect.MinV && low.Inset.MaxU <= 0 && high.Inset.MinU <= 0;
  }
}
