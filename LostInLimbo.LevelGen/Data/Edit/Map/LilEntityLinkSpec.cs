using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Data.Edit.Map;

/// <summary>
/// Input of <see cref="Api.Editor.LevelMapEditor.AddEntityLink"/>: the caller-set fields of a new
/// <see cref="LilEntityLink"/>. The editor sets the id.
/// </summary>
public sealed record LilEntityLinkSpec
{
  /// <summary>Kind of link; defined and not <see cref="EnEntityLinkKind.None"/>.</summary>
  public EnEntityLinkKind Kind { get; init; }

  /// <summary>Id of the first live entity (by convention the owner).</summary>
  public int EntityA { get; init; }

  /// <summary>Id of the second live entity; not <see cref="EntityA"/>.</summary>
  public int EntityB { get; init; }
}
