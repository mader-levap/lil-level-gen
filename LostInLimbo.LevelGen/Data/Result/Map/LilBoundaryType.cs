using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// One kind of structural boundary: what it is, how it behaves, how thick. Faces refer to it by
/// index (<see cref="LilFace.BoundaryType"/>). Semantic, not a mesh name; theme data maps
/// <see cref="Key"/> to assets.
/// </summary>
/// <remarks>
/// Entry 0 of <see cref="LilMap.BoundaryTypes"/> is the fixed "no boundary" entry (kind
/// <see cref="EnBoundaryKind.None"/>, key 0). Every other entry has a non-zero key, unique in the table.
/// </remarks>
public sealed record LilBoundaryType
{
  /// <summary>Index in <see cref="LilMap.BoundaryTypes"/>.</summary>
  public ushort Id { get; set; }

  /// <summary>Family: what it is.</summary>
  public EnBoundaryKind Kind { get; set; }

  /// <summary>Behaviour: what it blocks and whether things can hang on it.</summary>
  public EnBoundaryFlags Flags { get; set; }

  /// <summary>Thickness in metres, centred on the grid plane (all kinds, slabs too).</summary>
  public float Thickness { get; set; }

  /// <summary>Semantic key (index into <see cref="LilMap.Strings"/>), e.g. "wall.interior"; the entry's identity.</summary>
  public int Key { get; set; }
}
