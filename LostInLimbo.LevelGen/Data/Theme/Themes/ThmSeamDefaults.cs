namespace LostInLimbo.LevelGen.Data.Theme.Themes;

/// <summary>Default seams, by asset key.</summary>
/// <remarks>
/// <para>
/// The first three cover an edge where two surfaces in one plane look different. One piece covers one edge: 1 m long, never
/// scaled. Its local X runs along the edge, local +Y points away from the surface, and its pivot is on the surface at the
/// edge's lower end, midway between the two looks. Material 0 is that of the surface at its −Z side, 1 at its +Z side.
/// </para>
/// <para>
/// A threshold is scaled along all three axes to fill the gap below a door: its model is 1 m wide along X, 1 m deep around
/// local Y = 0 and 1 m high, with its pivot at the lower −X end. Material 0 is that of the floor at its −Y side, 1 at its +Y side.
/// </para>
/// </remarks>
public sealed record ThmSeamDefaults
{
  /// <summary>Between two floors; null for none.</summary>
  public string? Floor { get; init; }

  /// <summary>Between two stretches of wall; null for none.</summary>
  public string? Wall { get; init; }

  /// <summary>Between two ceilings; null for none.</summary>
  public string? Ceiling { get; init; }

  /// <summary>Under doors whose frame has no lower edge; null for none: a door of the theme then shows a stand-in there.</summary>
  public string? Threshold { get; init; }
}
