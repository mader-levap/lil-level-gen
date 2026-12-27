using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Builds one room alone, with walls, windows and an entrance, but nothing in it.</summary>
/// <param name="tags">Tags of the room.</param>
/// <param name="demand">What it asks for.</param>
/// <param name="tuning">Tuning; none: that of real levels.</param>
/// <param name="possible">Tags it has by chance.</param>
internal sealed class EmptyRoomBuilder(IReadOnlyList<string> tags, RoomDemand demand, MapBuilderTuning? tuning = null,
  IReadOnlyList<PossibleTag>? possible = null) : AMapBuilder
{
  /// <summary>A living room, whose windows are large and dressed.</summary>
  public static EmptyRoomBuilder Living { get; } =
    new(["f.living", "s.room"], new RoomDemand { Preferred = new(4, 5, 3), Windows = EnWindowWish.Large, WindowDressing = ["t.curtains", "t.blinds"] });

  /// <summary>A bathroom with a bare window under the ceiling.</summary>
  public static EmptyRoomBuilder Bathroom { get; } =
    new(["f.bathroom", "s.room"], new RoomDemand { Smallest = new(2, 2, 3), Preferred = new(2, 3, 3), Windows = EnWindowWish.High });

  /// <summary>The last question it was asked.</summary>
  public DemandRequest? Asked { get; private set; }

  /// <inheritdoc/>
  public override string Name => "room.empty";

  /// <inheritdoc/>
  public override RoomDemand Demand(MapBuildContext context, DemandRequest request)
  {
    Asked = request;
    return demand;
  }

  /// <inheritdoc/>
  public override void BuildRoot(MapBuildContext context) => StandaloneStart.Room(context, this, tags, tuning ?? MapBuilderTuning.Default, possible);

  /// <inheritdoc/>
  public override void ExpandArea(MapBuildContext context, LilMapArea area) => context.Editor.FinalizeArea(area.Id);
}
