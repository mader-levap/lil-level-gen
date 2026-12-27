using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;

/// <summary>A separate toilet: toilet and a small sink. See <see cref="RoomBuilder"/>.</summary>
internal sealed class ToiletBuilder(RoomTuning tuning) : RoomBuilder(tuning)
{
  /// <summary>Its registered name.</summary>
  public const string BuilderName = "room.toilet";

  /// <summary>Usual size in cells.</summary>
  private static readonly LilPoint UsualSize = new(1, 2, 3);

  /// <inheritdoc/>
  public override string Name => BuilderName;

  /// <inheritdoc/>
  protected override IReadOnlyList<string> Tags { get; } = ["f.toilet", "s.room"];

  /// <inheritdoc/>
  public override RoomDemand Demand(MapBuildContext context, DemandRequest request) => new()
  {
    Smallest = BathroomFixtures.SmallestSize(context, request, false, Tuning), Preferred = UsualSize,
  };

  /// <inheritdoc/>
  protected override LilPoint? UsualFloor => UsualSize;

  /// <inheritdoc/>
  protected override int NeededKinds => 2;

  /// <inheritdoc/>
  protected override IReadOnlyList<bool> PlaceNeeded(PlacementPlanner planner, int? kind) => BathroomFixtures.Place(planner, false, kind);

  /// <inheritdoc/>
  protected override void Furnish(PlacementPlanner planner) => BathroomFixtures.HangMirrors(planner);

  /// <inheritdoc/>
  protected override void Complete(PlacementPlanner planner) => BathroomFixtures.HangPaper(planner);
}
