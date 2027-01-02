using System;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// Small things at sinks: soap and a cup on them, detergent in the cabinet below them. Each sink draws for itself. Deterministic for the same map and
/// random sequence.
/// </summary>
internal static class SinkThings
{
  /// <summary>Role of soap of any kind: a bar or a bottle.</summary>
  public const string Soap = "t.soap";

  /// <summary>Role of a cup.</summary>
  public const string Cup = "t.cup";

  /// <summary>Role of detergent.</summary>
  public const string Detergent = "t.detergent";

  /// <summary>Put things on and below each sink, where they fit. Call it after everything else that stands there.</summary>
  /// <param name="planner">Planner of the area.</param>
  /// <param name="hasCups">Whether people keep their cups here.</param>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static void Place(PlacementPlanner planner, bool hasCups)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    foreach (var (sink, asset) in planner.Find(BathroomFixtures.Sink))
    {
      if (asset.Surfaces.Any(IsOnTop) && planner.Random.NextBool(planner.Tuning.SoapChance)) PutFirst(planner, sink, Soap, isInside: false);
      if (hasCups && asset.Surfaces.Any(IsOnTop) && planner.Random.NextBool(planner.Tuning.CupChance)) PutFirst(planner, sink, Cup, isInside: false);
      if (!asset.Surfaces.All(IsOnTop) && planner.Random.NextBool(planner.Tuning.DetergentChance)) PutFirst(planner, sink, Detergent, isInside: true);
    }

    static bool IsOnTop(Data.Theme.Assets.ThmSurface surface) => surface.Max.Z <= surface.Min.Z;
  }

  /// <summary>Put the first thing of a role that fits, drawn by weight.</summary>
  private static void PutFirst(PlacementPlanner planner, LilEntity sink, string role, bool isInside)
  {
    foreach (var thing in planner.Choose([role]))
      if (planner.StandOn(sink, thing, isInside) is not null) return;
  }
}
