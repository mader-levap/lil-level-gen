using System;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// Small things at sinks: soap, a cup and a can of shaving foam on them, detergent in the cabinet below them. Each sink draws for itself. Deterministic for the same map and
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

  /// <summary>Role of a can of shaving foam.</summary>
  public const string ShavingFoam = "t.shavingfoam";

  /// <summary>Put things on and below each sink, where they fit. Call it after everything else that stands there.</summary>
  /// <param name="planner">Planner of the area.</param>
  /// <param name="hasOwnThings">Whether people keep things of their own here: cups, and shaving foam where the home has such a thing.</param>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static void Place(PlacementPlanner planner, bool hasOwnThings)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    var hasFoam = hasOwnThings && planner.Candidates([ShavingFoam]).Count > 0;
    foreach (var (sink, asset) in planner.Find(BathroomFixtures.Sink))
    {
      if (asset.Surfaces.Any(IsOnTop) && planner.Random.NextBool(planner.Tuning.SoapChance)) planner.StandFirst(sink, Soap);
      if (hasOwnThings && asset.Surfaces.Any(IsOnTop) && planner.Random.NextBool(planner.Tuning.CupChance)) planner.StandFirst(sink, Cup);
      if (!asset.Surfaces.All(IsOnTop) && planner.Random.NextBool(planner.Tuning.DetergentChance)) planner.StandFirst(sink, Detergent, isInside: true);
      if (hasFoam && asset.Surfaces.Any(IsOnTop) && planner.Random.NextBool(planner.Tuning.ShavingFoamChance)) planner.StandFirst(sink, ShavingFoam);
    }

    static bool IsOnTop(Data.Theme.Assets.ThmSurface surface) => surface.Max.Z <= surface.Min.Z;
  }
}
