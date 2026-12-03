using System;
using System.Linq;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;

/// <summary>
/// Placeholder builder: builds one hardcoded room for debugging and the first realization. It is standalone: it never
/// calls another builder, and real builders never call it. Completion and progress follow the default area rules.
/// </summary>
/// <remarks>
/// <para>
/// Root step: one space and the planned root area <c>outside</c> (tag <see cref="OutsideTag"/>), owning
/// <see cref="OutsideBox"/> (cells, inclusive origin, exclusive end).
/// </para>
/// <para>
/// Expanding <c>outside</c>: a planned child <c>inside</c> (tag <see cref="InsideTag"/>), X and Y sizes random in
/// [<see cref="InsideMinSize"/>, <see cref="InsideMaxSize"/>], height <see cref="InsideHeight"/>, centred in X/Y
/// (rounded down) on the bottom layer, so the X/Y margin is at least 1 cell; and a child <c>outside.rest</c>
/// (tag <see cref="RestTag"/>) owning the rest of the box, finalized at once.
/// </para>
/// <para>Expanding <c>inside</c>: currently only finalizes it. Deterministic.</para>
/// </remarks>
internal sealed class MapBuilderPlaceholder : AMapBuilder
{
  /// <summary>Registered name of this builder.</summary>
  public const string BuilderName = "placeholder";

  /// <summary>Tag of the root area.</summary>
  public const string OutsideTag = "outside";

  /// <summary>Tag of the room area.</summary>
  public const string InsideTag = "inside";

  /// <summary>Tag of the area owning the outside box except the room.</summary>
  public const string RestTag = "outside.rest";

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

  /// <summary>Lowest cell of the root area's box; chosen so the box crosses a chunk plane on each axis.</summary>
  public static readonly LilPoint OutsideOrigin = new(-3, -6, -1);

  /// <summary>Size of the root area's box, in cells.</summary>
  public static readonly LilPoint OutsideSize = new(10, 10, 6);

  /// <summary>Box owned by the root area.</summary>
  public static LilBox OutsideBox => new(OutsideOrigin, OutsideSize);

  /// <inheritdoc/>
  public override string Name => BuilderName;

  /// <inheritdoc/>
  public override void BuildRoot(MapBuildContext context)
  {
    var editor = context.Editor;
    var spaceId = editor.AddSpace();
    var areaId = editor.AddArea(new LilAreaSpec { SpaceId = spaceId, Builder = BuilderName, Tags = [OutsideTag] });
    editor.FillOwners(spaceId, OutsideBox, areaId);
  }

  /// <inheritdoc/>
  /// <exception cref="InvalidOperationException">The area is neither <c>outside</c> nor <c>inside</c>.</exception>
  public override void ExpandArea(MapBuildContext context, LilMapArea area)
  {
    if (HasTag(context, area, OutsideTag)) ExpandOutside(context, area);
    else if (HasTag(context, area, InsideTag)) ExpandInside(context, area);
    else throw new InvalidOperationException($"Area {area.Id} is not a placeholder area (no '{OutsideTag}' or '{InsideTag}' tag).");
  }

  /// <summary>Split <c>outside</c> into the room and the finalized rest.</summary>
  /// <exception cref="InvalidOperationException">The area owns no cells.</exception>
  private static void ExpandOutside(MapBuildContext context, LilMapArea area)
  {
    if (area.Bounds is not { } box) throw new InvalidOperationException($"Area {area.Id} owns no cells.");

    // Size first (X, then Y), so the random sequence is fixed.
    var sizeX = context.Random.NextIntInclusive(InsideMinSize, InsideMaxSize);
    var sizeY = context.Random.NextIntInclusive(InsideMinSize, InsideMaxSize);
    var insideBox = new LilBox(
      new LilPoint(box.Min.X + (box.Size.X - sizeX) / 2, box.Min.Y + (box.Size.Y - sizeY) / 2, box.Min.Z),
      new LilPoint(sizeX, sizeY, InsideHeight));

    var editor = context.Editor;
    var insideId = editor.AddArea(new LilAreaSpec
    {
      SpaceId = area.SpaceId, ParentId = area.Id, Priority = InsidePriority, Builder = BuilderName, Tags = [InsideTag],
    });
    // Finalized at once and never expanded, so it names no builder.
    var restId = editor.AddArea(new LilAreaSpec
    {
      SpaceId = area.SpaceId, ParentId = area.Id, Priority = RestPriority, Tags = [RestTag],
    });
    editor.FillChildren(area.Id, [new LilOwnerClaim(restId, box), new LilOwnerClaim(insideId, insideBox)]);
    editor.FinalizeArea(restId);
  }

  /// <summary>Fill the room. Stub: only finalizes it.</summary>
  private static void ExpandInside(MapBuildContext context, LilMapArea area) => context.Editor.FinalizeArea(area.Id);

  /// <summary>Whether the area carries the tag.</summary>
  private static bool HasTag(MapBuildContext context, LilMapArea area, string tag) =>
    area.Tags.Any(id => context.Map.Strings[id] == tag);
}
