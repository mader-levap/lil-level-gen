using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;

/// <summary>
/// Placeholder builder: builds one hardcoded room for debugging and the first realization. It is standalone: it never
/// calls another builder, and real builders never call it. Completion and progress follow the default area rules.
/// </summary>
/// <remarks>
/// Root step: one space and the planned root area <c>outside</c> (tag <c>outside</c>), owning the box
/// <see cref="OutsideOrigin"/> + <see cref="OutsideSize"/> (cells, inclusive origin, exclusive end).
/// Expansion currently only finalizes the area. Deterministic.
/// </remarks>
internal sealed class MapBuilderPlaceholder : AMapBuilder
{
  /// <summary>Registered name of this builder.</summary>
  public const string BuilderName = "placeholder";

  /// <summary>Tag of the root area.</summary>
  public const string OutsideTag = "outside";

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
  /// <remarks>Stub: finalizes the area; the real <c>outside</c> expansion replaces it.</remarks>
  public override void ExpandArea(MapBuildContext context, LilMapArea area) => context.Editor.FinalizeArea(area.Id);
}
