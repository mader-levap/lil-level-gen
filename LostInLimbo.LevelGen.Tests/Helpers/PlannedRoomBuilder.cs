using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Builds one room alone, with walls, windows and an entrance, and lets a test furnish it.</summary>
/// <param name="zone">Zone of the theme, and what the room is for.</param>
/// <param name="windows">Windows it has.</param>
/// <param name="furnish">Furnishes it.</param>
/// <param name="tuning">Tuning; none: that of real levels.</param>
internal sealed class PlannedRoomBuilder(string zone, EnWindowWish windows, Action<PlacementPlanner> furnish, RoomTuning? tuning = null) : AMapBuilder
{
  /// <summary>Tuning of the room.</summary>
  private readonly RoomTuning _tuning = tuning ?? RoomTuning.Default;

  /// <inheritdoc/>
  public override string Name => "room.planned";

  /// <inheritdoc/>
  public override RoomDemand Demand(MapBuildContext context, DemandRequest request) => new() { Preferred = new(3, 4, 3), Windows = windows };

  /// <inheritdoc/>
  public override void BuildRoot(MapBuildContext context) => StandaloneStart.Room(context, this, [$"f.{zone}", "s.room"], _tuning.Shared);

  /// <inheritdoc/>
  public override void ExpandArea(MapBuildContext context, LilMapArea area)
  {
    furnish(NewPlanner(context, area));
    if (context.Failure is null) context.Editor.FinalizeArea(area.Id);
  }

  /// <summary>A planner that reads the room as it is now.</summary>
  /// <param name="context">Context of the step.</param>
  /// <param name="area">The room.</param>
  public PlacementPlanner NewPlanner(MapBuildContext context, LilMapArea area) => new(context, AreaBriefs.Read(context, area), _tuning);
}
