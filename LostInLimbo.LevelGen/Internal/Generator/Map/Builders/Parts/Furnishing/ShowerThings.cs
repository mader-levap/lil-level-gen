using System;
using System.Linq;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// Small things in showers: a bottle of shower gel, or soap in homes that have no gel, and a bottle of shampoo in homes that have some. They stand on the rim
/// of a tray, where there is room only at a wall, as glass or a curtain stands on the other sides, or on the shelves of a cabin. Each shower draws for itself.
/// Deterministic for the same map and random sequence.
/// </summary>
internal static class ShowerThings
{
  /// <summary>Role of a shower tray.</summary>
  public const string Tray = "t.shower.tray";

  /// <summary>Role of a bottle of shower gel.</summary>
  public const string Gel = "t.showergel";

  /// <summary>Role of a bottle of shampoo.</summary>
  public const string Shampoo = "t.shampoo";

  /// <summary>Put things on the rim of each shower tray and on the shelves of each cabin, where they fit. Nothing is drawn without a shower. Call it after everything else that stands there.</summary>
  /// <param name="planner">Planner of the area.</param>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static void Place(PlacementPlanner planner)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    var role = planner.Candidates([Gel]).Count > 0 ? Gel : SinkThings.Soap;
    var hasShampoo = planner.Candidates([Shampoo]).Count > 0;
    foreach (var (shower, asset) in planner.Find(ShowerSet.Shower))
    {
      // The shelves of a cabin are compartments. What stands there is turned like the cabin, so its front is toward the door.
      var isTray = asset.Tags.Contains(Tray);
      if (planner.Random.NextBool(planner.Tuning.ShowerSoapChance)) planner.StandFirst(shower, role, isInside: !isTray, isFacingMiddle: isTray);
      if (hasShampoo && planner.Random.NextBool(planner.Tuning.ShampooChance)) planner.StandFirst(shower, Shampoo, isInside: !isTray, isFacingMiddle: isTray);
    }
  }
}
