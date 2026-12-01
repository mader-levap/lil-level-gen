using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Data.Edit.Map;

/// <summary>
/// Input of <see cref="Api.Editor.LevelMapEditor.AddBoundaryType"/>: the caller-set fields of a
/// <see cref="LilBoundaryType"/>. The editor interns <see cref="Key"/> and assigns the table index.
/// </summary>
/// <remarks>
/// <see cref="Key"/> is the entry's identity: adding the same key again with identical fields returns
/// the existing index, with different fields it is rejected.
/// </remarks>
public sealed record LilBoundaryTypeSpec
{
  /// <summary>Semantic key, e.g. "wall.interior"; non-empty.</summary>
  public string Key { get; init; } = "";

  /// <summary>Family: what it is; never <see cref="EnBoundaryKind.None"/> (reserved for entry 0).</summary>
  public EnBoundaryKind Kind { get; init; }

  /// <summary>Behaviour: what it blocks and whether things can hang on it.</summary>
  public EnBoundaryFlags Flags { get; init; }

  /// <summary>Thickness in metres, centred on the grid plane; finite, greater than 0 and less than 1.</summary>
  public float Thickness { get; init; }
}
