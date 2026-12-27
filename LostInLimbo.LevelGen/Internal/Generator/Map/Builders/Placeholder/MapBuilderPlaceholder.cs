using System;
using System.Linq;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;

/// <summary>
/// Placeholder builder: builds one hardcoded room for debugging and the first realization. It is standalone: it never
/// calls another builder, and real builders never call it. Completion and progress follow the default area rules.
/// </summary>
/// <remarks>
/// <para>
/// Root step: one space and the planned root area <c>outside</c> (tag <see cref="OutsideTag"/>, theme <c>debug</c>), owning
/// <see cref="OutsideBox"/> (cells, inclusive origin, exclusive end).
/// </para>
/// <para>
/// Expanding <c>outside</c>: a planned child <c>inside</c> (tag <see cref="InsideTag"/>), X and Y sizes random in
/// [<see cref="InsideMinSize"/>, <see cref="InsideMaxSize"/>], height <see cref="InsideHeight"/>, centered in X/Y
/// (rounded down) on the bottom layer, so the X/Y margin is at least 1 cell; and a child <c>outside.rest</c>
/// (tag <see cref="RestTag"/>, zone <c>outdoors</c>, so the room's walls are outer walls) owning the rest of the box, finalized
/// at once.
/// </para>
/// <para>
/// <c>inside</c> takes two steps. First its shell, doors with their clearances, windows, some with a dressing, and way onto the roof
/// (<see cref="PlaceholderRoom"/>), then its other reservations, while the doors are known
/// (<see cref="PlaceholderFurnishing.Reserve"/>): the climb's clearance and the walking paths joining it and the doors; the area becomes building at
/// <see cref="GeometryBuiltStage"/>. Then the rest of its entities, which need only the room box
/// (<see cref="PlaceholderFurnishing.Furnish"/>); the area is finalized. Deterministic.
/// </para>
/// </remarks>
internal sealed class MapBuilderPlaceholder : AMapBuilder
{
  /// <summary>Registered name of this builder.</summary>
  public const string BuilderName = "placeholder";

  /// <summary>Tag of the root area.</summary>
  public const string OutsideTag = "s.outside";

  /// <summary>Tag of the room area.</summary>
  public const string InsideTag = "s.inside";

  /// <summary>Tag of the area owning the outside box except the room.</summary>
  public const string RestTag = "s.outside.rest";

  /// <summary>Priority of the room; above <see cref="RestPriority"/>, so the room wins the overlap.</summary>
  public const int InsidePriority = 1;

  /// <summary>Priority of the rest area.</summary>
  public const int RestPriority = 0;

  /// <summary>Smallest room size in X and Y, in cells (inclusive).</summary>
  public const int InsideMinSize = 4;

  /// <summary>Largest room size in X and Y, in cells (inclusive).</summary>
  public const int InsideMaxSize = 8;

  /// <summary>Room height, in cells.</summary>
  public const int InsideHeight = 3;

  /// <summary>Stage of a building <c>inside</c> whose geometry and reservations are built, but not its other entities.</summary>
  public const int GeometryBuiltStage = 1;

  /// <summary>Steps <c>inside</c> takes.</summary>
  private const int RoomSteps = GeometryBuiltStage + 1;

  /// <summary>
  /// Lowest cell of the root area's box; chosen so the box, and the centered room of every size it can hold, cross a
  /// chunk plane on each axis (x = 0, y = 0, z = 0).
  /// </summary>
  public static readonly LilPoint OutsideOrigin = new(-4, -6, -1);

  /// <summary>Size of the root area's box, in cells.</summary>
  public static readonly LilPoint OutsideSize = new(10, 10, 6);

  /// <summary>Box owned by the root area.</summary>
  public static LilBox OutsideBox => new(OutsideOrigin, OutsideSize);

  /// <summary>What <see cref="CatalogNeeds"/> gives, from the lists the room and its furnishing are built from.</summary>
  private static readonly CatalogNeeds Needs = new()
  {
    Themes = [DebugKeys.Theme],
    Zones = [(DebugKeys.Theme, DebugKeys.OutdoorsZone)],
    BoundaryTypes = PlaceholderRoom.BoundaryTypes,
    Materials = PlaceholderRoom.Finishes,
    Assets = PlaceholderRoom.OpeningAssets.Select(key => (key, EnThmAssetKind.Opening))
      .Concat(PlaceholderRoom.DressingAssets.Select(key => (key, EnThmAssetKind.Dressing)))
      .Concat(PlaceholderFurnishing.Items.Select(item => (item.Key, EnThmAssetKind.Entity))).ToArray(),
  };

  /// <inheritdoc/>
  public override string Name => BuilderName;

  /// <inheritdoc/>
  public override CatalogNeeds CatalogNeeds => Needs;

  /// <inheritdoc/>
  public override void BuildRoot(MapBuildContext context)
  {
    var editor = context.Editor;
    var spaceId = editor.AddSpace();
    var areaId = editor.AddArea(new LilAreaSpec { SpaceId = spaceId, Builder = BuilderName, Theme = DebugKeys.Theme, Tags = [OutsideTag] });
    editor.FillOwners(spaceId, OutsideBox, areaId);
  }

  /// <summary><c>inside</c> takes two steps (geometry, then entities); <c>outside</c> one.</summary>
  /// <param name="context">Context of the query.</param>
  /// <param name="area">Live area naming this builder.</param>
  /// <returns>2 for <c>inside</c>, otherwise 1.</returns>
  public override int AreaSteps(MapBuildContext context, LilMapArea area) => HasTag(context, area, InsideTag) ? RoomSteps : 1;

  /// <summary><c>outside</c> will get a room below it, which takes two steps.</summary>
  /// <param name="context">Context of the query.</param>
  /// <param name="area">Live area naming this builder.</param>
  /// <returns>2 for <c>outside</c>, otherwise 0.</returns>
  public override int StepsBelow(MapBuildContext context, LilMapArea area) => HasTag(context, area, OutsideTag) ? RoomSteps : 0;

  /// <inheritdoc/>
  /// <exception cref="InvalidOperationException">The area is neither <c>outside</c> nor <c>inside</c>.</exception>
  public override void ExpandArea(MapBuildContext context, LilMapArea area)
  {
    if (HasTag(context, area, OutsideTag)) ExpandOutside(context, area);
    else if (HasTag(context, area, InsideTag)) ExpandInside(context, area);
    else throw new InvalidOperationException(Invariant($"Area {area.Id} is not a placeholder area (no '{OutsideTag}' or '{InsideTag}' tag)."));
  }

  /// <summary>Split <c>outside</c> into the room and the finalized rest.</summary>
  /// <exception cref="InvalidOperationException">The area owns no cells.</exception>
  private static void ExpandOutside(MapBuildContext context, LilMapArea area)
  {
    if (area.Bounds is not { } box) throw new InvalidOperationException(Invariant($"Area {area.Id} owns no cells."));

    // Size first (X, then Y), so the random sequence is fixed.
    var sizeX = context.Random.NextIntInclusive(InsideMinSize, InsideMaxSize);
    var sizeY = context.Random.NextIntInclusive(InsideMinSize, InsideMaxSize);
    var insideBox = InsideBox(box, sizeX, sizeY);

    var editor = context.Editor;
    var insideId = editor.AddArea(new LilAreaSpec
    {
      SpaceId = area.SpaceId, ParentId = area.Id, Priority = InsidePriority, Builder = BuilderName, Tags = [InsideTag],
    });
    // Finalized at once and never expanded, so it names no builder.
    var restId = editor.AddArea(new LilAreaSpec
    {
      SpaceId = area.SpaceId, ParentId = area.Id, Priority = RestPriority, Zone = DebugKeys.OutdoorsZone, Tags = [RestTag],
    });
    editor.FillChildren(area.Id, [new LilOwnerClaim(restId, box), new LilOwnerClaim(insideId, insideBox)]);
    editor.FinalizeArea(restId);
  }

  /// <summary>
  /// The room box inside an outside box: centered in X/Y (rounded down), on the bottom layer, <see cref="InsideHeight"/> high.
  /// </summary>
  /// <param name="outside">The outside box.</param>
  /// <param name="sizeX">Room size in X, in cells.</param>
  /// <param name="sizeY">Room size in Y, in cells.</param>
  /// <returns>The room box.</returns>
  internal static LilBox InsideBox(LilBox outside, int sizeX, int sizeY) =>
    new(new LilPoint(outside.Min.X + (outside.Size.X - sizeX) / 2, outside.Min.Y + (outside.Size.Y - sizeY) / 2, outside.Min.Z),
      new LilPoint(sizeX, sizeY, InsideHeight));

  /// <summary>
  /// One step of the room: a planned room gets its geometry and reservations and advances to
  /// <see cref="GeometryBuiltStage"/>; a room at that stage gets its other entities and is finalized.
  /// </summary>
  /// <exception cref="InvalidOperationException">The room is at any other state or stage.</exception>
  private static void ExpandInside(MapBuildContext context, LilMapArea area)
  {
    if (area.State == EnAreaState.Planned)
    {
      var layout = PlaceholderRoom.Build(context, area);
      PlaceholderFurnishing.Reserve(context, area, layout);
      context.Editor.AdvanceArea(area.Id);
    }
    else if (area.State == EnAreaState.Building && area.Stage == GeometryBuiltStage)
    {
      PlaceholderFurnishing.Furnish(context, area);
      context.Editor.FinalizeArea(area.Id);
    }
    else
    {
      throw new InvalidOperationException(Invariant($"Room area {area.Id} is {area.State} at stage {area.Stage}; the placeholder builder cannot continue it."));
    }
  }

  /// <summary>Whether the area carries the tag.</summary>
  private static bool HasTag(MapBuildContext context, LilMapArea area, string tag) =>
    area.Tags.Any(id => context.Map.Strings[id] == tag);
}
