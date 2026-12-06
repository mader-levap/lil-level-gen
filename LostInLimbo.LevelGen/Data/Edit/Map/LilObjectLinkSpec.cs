using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Data.Edit.Map;

/// <summary>
/// Input of <see cref="Api.Editor.LevelMapEditor.AddLink"/>: the caller-set fields of a new <see cref="LilObjectLink"/>.
/// The editor sets the id.
/// </summary>
public sealed record LilObjectLinkSpec
{
  /// <summary>Kind of link; defined and not <see cref="EnObjectLinkKind.None"/>.</summary>
  public EnObjectLinkKind Kind { get; init; }

  /// <summary>First live object (by convention the owner).</summary>
  public LilMapObjectRef A { get; init; }

  /// <summary>Second live object; not <see cref="A"/>.</summary>
  public LilMapObjectRef B { get; init; }
}
