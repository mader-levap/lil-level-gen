using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;

/// <summary>
/// A bathroom: toilet, sink, and a bath or a shower; with the tag <see cref="WashingTag"/> also a washing machine. See
/// <see cref="RoomBuilder"/>.
/// </summary>
internal sealed class BathroomBuilder(RoomTuning tuning) : RoomBuilder(tuning)
{
  /// <summary>Its registered name.</summary>
  public const string BuilderName = "room.bathroom";

  /// <summary>Area tag of the one room of a home where the washing machine stands.</summary>
  public const string WashingTag = "m.washing";

  /// <summary>Role of a laundry basket.</summary>
  private const string LaundryBasket = "t.laundrybasket";

  /// <summary>Role of a small shelf on a wall.</summary>
  private const string WallShelf = "t.wallshelf";

  /// <summary>Height of the middle of a wall shelf above the floor's plane, meters.</summary>
  private const float ShelfHeight = 1.5f;

  /// <summary>Usual size in cells.</summary>
  private static readonly LilPoint UsualSize = new(2, 3, 3);

  /// <inheritdoc/>
  public override string Name => BuilderName;

  /// <inheritdoc/>
  protected override IReadOnlyList<string> Tags { get; } = ["f.bathroom", "s.room"];

  /// <inheritdoc/>
  public override RoomDemand Demand(MapBuildContext context, DemandRequest request) => new()
  {
    Smallest = BathroomFixtures.SmallestSize(context, request, true, Tuning), Preferred = UsualSize,
    Windows = EnWindowWish.High, WindowChance = Tuning.BathroomWindowChance,
  };

  /// <inheritdoc/>
  protected override LilPoint? UsualFloor => UsualSize;

  /// <inheritdoc/>
  protected override int NeededKinds => 3;

  /// <inheritdoc/>
  protected override IReadOnlyList<bool> PlaceNeeded(PlacementPlanner planner, int? kind) => BathroomFixtures.Place(planner, true, kind);

  /// <inheritdoc/>
  protected override void Furnish(PlacementPlanner planner)
  {
    BathroomFixtures.HangMirrors(planner); // before anything else takes the wall over a sink
    Radiators.PlaceTowelRail(planner);
    if (planner.Brief.Tags.Contains(WashingTag)) PlaceAtWall(planner, BathroomFixtures.WashingMachine);
  }

  /// <inheritdoc/>
  protected override void Complete(PlacementPlanner planner)
  {
    BathroomFixtures.HangPaper(planner);
    var random = planner.Random;
    if (random.NextBool(Tuning.ExtraChance)) BathroomFixtures.HangCabinet(planner);
    if (random.NextBool(Tuning.ExtraChance)) PlaceAtWall(planner, LaundryBasket);
    if (random.NextBool(Tuning.ExtraChance)) planner.HangAtFirst(planner.Choose([WallShelf]), planner.ShuffledWallSpots(), ShelfHeight);
  }

  /// <summary>Place one piece of furniture of a role, if it fits.</summary>
  private static void PlaceAtWall(PlacementPlanner planner, string role) =>
    planner.PlaceAtWall(planner.Choose([role]).Select(candidate => LayoutItem.Of(candidate.Key, candidate.Entry)).ToList());
}
