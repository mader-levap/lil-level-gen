using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;

/// <summary>A separate toilet: toilet and a small sink, sometimes with a cabinet or a shelf, more often when it is larger than
/// usual, and sometimes with a mat or a spare roll of paper. Mostly there is soap. See <see cref="RoomBuilder"/>.</summary>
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
  protected override bool PrefersSpots => true;

  /// <inheritdoc/>
  protected override int NeededKinds => 2;

  /// <inheritdoc/>
  protected override IReadOnlyList<bool> PlaceNeeded(PlacementPlanner planner, int? kind) => BathroomFixtures.Place(planner, false, kind);

  /// <inheritdoc/>
  protected override void Furnish(PlacementPlanner planner) => BathroomFixtures.HangMirrors(planner);

  /// <inheritdoc/>
  protected override void Complete(PlacementPlanner planner)
  {
    BathroomFixtures.HangPaper(planner);
    BathroomFixtures.HangLargeMirror(planner); // before small things take the walls
    var isShelf = planner.Random.NextBool(0.5f);
    if (planner.Draws(Tuning.ToiletExtraChance))
    {
      // Over a high cistern there is no room, and sometimes the mirror is in the way.
      var hangs = isShelf ? BathroomFixtures.HangShelf(planner) : BathroomFixtures.HangCabinet(planner);
      if (!hangs) BathroomFixtures.HangAnywhere(planner, isShelf);
    }
    // A larger one may have the other of the two as well.
    if (planner.Draws(Tuning.SecondPieceChance)) BathroomFixtures.HangAnywhere(planner, !isShelf);
    if (planner.Draws(Tuning.MatChance)) BathroomMats.LayAtToilets(planner);
    BathroomFixtures.StandPaper(planner);
    SinkThings.Place(planner, hasOwnThings: false);
  }

  /// <inheritdoc/>
  protected override void CompleteMore(PlacementPlanner planner)
  {
    if (planner.Draws(Tuning.ToiletExtraChance)) BathroomFixtures.HangAnywhere(planner, planner.Random.NextBool(0.5f));
  }
}
