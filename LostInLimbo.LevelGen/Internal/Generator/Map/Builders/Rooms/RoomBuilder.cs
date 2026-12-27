using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;

/// <summary>
/// Shared part of the builders of single rooms. A room has its walls, doors and windows already; its builder only furnishes it, in two
/// steps, and never splits it. It copes with any size and shape.
/// </summary>
/// <remarks>
/// <para>
/// First step: paths between the doors, cells kept for the POIs, what the room can't do without, the rest of the furniture, and at last
/// the POIs, so that they can stand on furniture. Second step: lamps, and what belongs to the furniture.
/// </para>
/// <para>What a room looks like follows from its theme path; no builder asks which theme or subtheme that is.</para>
/// </remarks>
internal abstract class RoomBuilder : AMapBuilder
{
  /// <summary>Steps a room takes.</summary>
  private const int Steps = 2;

  /// <summary>Create the builder.</summary>
  /// <param name="tuning">Its settings.</param>
  /// <exception cref="ArgumentNullException"><paramref name="tuning"/> is null.</exception>
  protected RoomBuilder(RoomTuning tuning) => Tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));

  /// <summary>Its settings.</summary>
  protected RoomTuning Tuning { get; }

  /// <summary>Tags of such a room when it is generated alone.</summary>
  protected abstract IReadOnlyList<string> Tags { get; }

  /// <summary>Place what the room can't do without, then its other furniture.</summary>
  /// <param name="planner">Planner of the room.</param>
  protected abstract void Furnish(PlacementPlanner planner);

  /// <summary>Add what belongs to the furniture, and small things.</summary>
  /// <param name="planner">Planner of the room, as the first step left it.</param>
  protected abstract void Complete(PlacementPlanner planner);

  /// <inheritdoc/>
  public sealed override void BuildRoot(MapBuildContext context) => StandaloneStart.Room(context, this, Tags, Tuning.Shared);

  /// <inheritdoc/>
  public sealed override int AreaSteps(MapBuildContext context, LilMapArea area) => Steps;

  /// <inheritdoc/>
  public sealed override void ExpandArea(MapBuildContext context, LilMapArea area)
  {
    if (context is null) throw new ArgumentNullException(nameof(context));
    if (area is null) throw new ArgumentNullException(nameof(area));
    var planner = new PlacementPlanner(context, AreaBriefs.Read(context, area), Tuning);
    if (area.Stage > 0)
    {
      Lighting.Place(planner);
      Complete(planner);
      context.Editor.FinalizeArea(area.Id);
      return;
    }

    PathKeeper.Join(context.Editor, area.Id, planner.Room.Entries, "", extendsExisting: true);
    var pois = new PoiPlacer(planner);
    if (!pois.Keep()) return; // the run has failed
    Furnish(planner);
    pois.Place();
    context.Editor.AdvanceArea(area.Id);
  }
}
