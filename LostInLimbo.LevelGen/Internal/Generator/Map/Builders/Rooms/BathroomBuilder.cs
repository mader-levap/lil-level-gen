using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;

/// <summary>
/// A bathroom: toilet, sink, and a bath or a shower; with the tag <see cref="WashingTag"/> also a washing machine, in a large one of a rich
/// home sometimes a bidet, and with <see cref="GrandTag"/> large on purpose. See <see cref="RoomBuilder"/>.
/// </summary>
internal sealed class BathroomBuilder(RoomTuning tuning) : RoomBuilder(tuning)
{
  /// <summary>Its registered name.</summary>
  public const string BuilderName = "room.bathroom";

  /// <summary>Area tag of the one room of a home where the washing machine stands.</summary>
  public const string WashingTag = "m.washing";

  /// <summary>Area tag of a bathroom that is large on purpose, as in a mansion.</summary>
  public const string GrandTag = "m.grand";

  /// <summary>Area tag of a bathroom that several homes share, so nobody leaves personal things in it.</summary>
  public const string SharedTag = "m.shared";

  /// <summary>Role of a laundry basket.</summary>
  private const string LaundryBasket = "t.laundrybasket";

  /// <summary>Usual size in cells.</summary>
  private static readonly LilPoint UsualSize = new(2, 3, 3);

  /// <summary>Usual size in cells of one with the tag <see cref="GrandTag"/>.</summary>
  private static readonly LilPoint GrandSize = new(4, 4, 3);

  /// <inheritdoc/>
  public override string Name => BuilderName;

  /// <inheritdoc/>
  protected override IReadOnlyList<string> Tags { get; } = ["f.bathroom", "s.room"];

  /// <inheritdoc/>
  protected override IReadOnlyList<PossibleTag> PossibleTags => [new(WashingTag, Tuning.WashingChance)];

  /// <inheritdoc/>
  public override RoomDemand Demand(MapBuildContext context, DemandRequest request) => new()
  {
    Smallest = BathroomFixtures.SmallestSize(context, request, true, Tuning), Preferred = UsualFloorOf(request.Tags),
    Windows = EnWindowWish.High, WindowChance = Tuning.BathroomWindowChance,
  };

  /// <inheritdoc/>
  protected override LilPoint? UsualFloor => UsualSize;

  /// <inheritdoc/>
  protected override LilPoint? UsualFloorOf(IReadOnlyList<string> tags) => tags.Contains(GrandTag) ? GrandSize : UsualSize;

  /// <inheritdoc/>
  protected override bool PrefersSpots => true;

  /// <inheritdoc/>
  protected override int NeededKinds => 3;

  /// <inheritdoc/>
  protected override IReadOnlyList<bool> PlaceNeeded(PlacementPlanner planner, int? kind) => BathroomFixtures.Place(planner, true, kind);

  /// <inheritdoc/>
  protected override void Furnish(PlacementPlanner planner)
  {
    BathroomFixtures.HangMirrors(planner); // before anything else takes the wall over a sink
    if (planner.Brief.Tags.Contains(WashingTag)) PlaceAtWall(planner, BathroomFixtures.WashingMachine);
    BathroomFixtures.PlaceBidet(planner);
  }

  /// <inheritdoc/>
  protected override void Complete(PlacementPlanner planner)
  {
    BathroomFixtures.HangPaper(planner);
    Heat(planner);
    BathroomFixtures.HangLargeMirror(planner); // before small things take the walls
    if (planner.Draws(Tuning.ExtraChance)) BathroomFixtures.HangCabinet(planner);
    if (planner.Draws(Tuning.ExtraChance)) PlaceAtWall(planner, LaundryBasket);
    if (planner.Draws(Tuning.ExtraChance)) BathroomFixtures.HangAnywhere(planner, isShelf: true);
    // Second pieces, only when every first one has had its turn.
    if (planner.Draws(Tuning.SecondPieceChance)) BathroomFixtures.HangAnother(planner, isShelf: false);
    if (planner.Draws(Tuning.SecondPieceChance)) PlaceAnother(planner, LaundryBasket);
    if (planner.Draws(Tuning.SecondPieceChance)) BathroomFixtures.HangAnother(planner, isShelf: true);
    if (planner.Draws(Tuning.MatChance)) BathroomMats.LayAtToilets(planner);
    if (planner.Draws(Tuning.MatChance)) BathroomMats.LayAtBath(planner);
    // Nothing is drawn without a bidet, so those rooms don't change with it.
    if (planner.Find(BathroomFixtures.Bidet).Count > 0 && planner.Draws(Tuning.MatChance)) BathroomMats.LayAtBidets(planner);
    BathroomFixtures.StandPaper(planner);
    var isShared = planner.Brief.Tags.Contains(SharedTag);
    SinkThings.Place(planner, hasOwnThings: !isShared);
    if (!isShared) ShowerThings.Place(planner); // nobody leaves their soap in a shower of several homes
  }

  /// <inheritdoc/>
  protected override void CompleteMore(PlacementPlanner planner)
  {
    if (planner.Draws(Tuning.ExtraChance)) Radiators.PlaceTowelRail(planner);
    if (planner.Draws(Tuning.ExtraChance)) PlaceAtWall(planner, LaundryBasket);
    if (planner.Draws(Tuning.ExtraChance)) BathroomFixtures.HangAnywhere(planner, planner.Random.NextBool(0.5f));
  }

  /// <summary>Hang a radiator or a towel rail, seldom both. Without a radiator there is always a rail, if a wall has room for it.</summary>
  private void Heat(PlacementPlanner planner)
  {
    var hasRadiator = planner.Draws(Tuning.BathRadiatorChance) && Radiators.PlaceBathRadiator(planner) is not null;
    if (!hasRadiator || planner.Draws(Tuning.TowelRailBesideRadiatorChance)) Radiators.PlaceTowelRail(planner);
  }

  /// <summary>Place one piece of furniture of a role, if it fits.</summary>
  private static void PlaceAtWall(PlacementPlanner planner, string role) =>
    planner.PlaceAtWall(planner.Choose([role]).Select(candidate => LayoutItem.Of(candidate.Key, candidate.Entry)).ToList());

  /// <summary>Place a second piece of furniture of a role, the same model as the first, if there is a first and it fits.</summary>
  private static void PlaceAnother(PlacementPlanner planner, string role)
  {
    if (planner.Find(role) is [var (first, asset), ..]) planner.PlaceAtWall([LayoutItem.Of(planner.ModelOf(first), asset)]);
  }
}
