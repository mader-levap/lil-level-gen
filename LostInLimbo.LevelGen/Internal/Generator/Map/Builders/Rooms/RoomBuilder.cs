using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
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
/// <para>
/// A room far larger than usual is planned as a whole first (<see cref="LargeRoomPlan"/>): it may get dividing walls, and its furniture is
/// repeated all over it, or stands together somewhere, or spread out.
/// </para>
/// <para>
/// The larger an ordinary room is, the likelier are the things it can do without (<see cref="PlacementPlanner.Draws"/>), so it doesn't look
/// empty.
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

  /// <summary>Further tags that a parent gives to only some of these rooms; one generated alone has them by chance.</summary>
  protected virtual IReadOnlyList<PossibleTag> PossibleTags => [];

  /// <summary>
  /// Usual size of such a room in cells. One many times larger gets several sets of furniture or is left empty on purpose. Null for rooms that
  /// may be of any size, such as corridors.
  /// </summary>
  protected abstract LilPoint? UsualFloor { get; }

  /// <summary>How many kinds of things the room can't do without.</summary>
  protected abstract int NeededKinds { get; }

  /// <summary>Whether many small spotlights light such a room, where its look has them; an unnaturally large one never has them.</summary>
  protected virtual bool PrefersSpots => false;

  /// <summary>Place one set of what the room can't do without. In a large room this is asked for every patch.</summary>
  /// <param name="planner">Planner of the room or of a patch of it.</param>
  /// <param name="kind">Index of the only kind to place, below <see cref="NeededKinds"/>; null for one of each.</param>
  /// <returns>Whether each of them has a place, by kind; one entry when only one was asked for.</returns>
  protected abstract IReadOnlyList<bool> PlaceNeeded(PlacementPlanner planner, int? kind);

  /// <summary>Place the other furniture that goes with one set.</summary>
  /// <param name="planner">Planner of the room or of a patch of it.</param>
  protected abstract void Furnish(PlacementPlanner planner);

  /// <summary>Add what belongs to the furniture, and small things that go with one set.</summary>
  /// <param name="planner">Planner of the room or of a patch of it, as the first step left it.</param>
  protected abstract void Complete(PlacementPlanner planner);

  /// <inheritdoc/>
  public sealed override void BuildRoot(MapBuildContext context) => StandaloneStart.Room(context, this, Tags, Tuning.Shared, PossibleTags);

  /// <inheritdoc/>
  public sealed override int AreaSteps(MapBuildContext context, LilMapArea area) => Steps;

  /// <inheritdoc/>
  public sealed override void ExpandArea(MapBuildContext context, LilMapArea area)
  {
    if (context is null) throw new ArgumentNullException(nameof(context));
    if (area is null) throw new ArgumentNullException(nameof(area));
    var planner = new PlacementPlanner(context, AreaBriefs.Read(context, area), Tuning);
    var large = LargeRoomPlan.Of(planner.Room.Floor.Count, UsualFloor, area.Seed, Tuning.Large) is { } plan
      ? new LargeRoomFurnishing(plan, PlaceNeeded, NeededKinds) : null;
    if (large is null) planner.Spaciousness = Tuning.SpaciousnessOf(planner.Room.Floor.Count, UsualFloor);
    if (area.Stage > 0)
    {
      Lighting.Place(planner, PrefersSpots && large is null);
      if (large is null) Complete(planner);
      else large.Complete(planner, Complete);
      context.Editor.FinalizeArea(area.Id);
      return;
    }

    if (large is not null) planner = large.Prepare(planner);
    PathKeeper.Join(context.Editor, area.Id, planner.Room.Entries, "", extendsExisting: true);
    var pois = new PoiPlacer(planner);
    if (!pois.Keep()) return; // the run has failed
    var isPlaced = large?.Place(planner, Furnish) ?? PlaceNeeded(planner, null);
    context.Stats.FixturesLeftOut += isPlaced.Count(isThere => !isThere);
    if (large is null) Furnish(planner);
    pois.Place();
    context.Editor.AdvanceArea(area.Id);
  }
}
