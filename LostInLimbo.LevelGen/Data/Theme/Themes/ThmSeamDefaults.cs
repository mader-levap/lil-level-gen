using System.Collections.Generic;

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
/// One whose slots take both materials continues the two floors; where these differ, the floor seam lies across it. One with a
/// material of its own is the transition itself and gets none.
/// </para>
/// </remarks>
public sealed record ThmSeamDefaults
{
  /// <summary>
  /// Names no asset but says that there is no threshold, here and in <see cref="Assets.ThmAsset.Threshold"/>, where null would take one
  /// from elsewhere. Case doesn't count. No asset may have this key.
  /// </summary>
  public const string NoThreshold = "none";

  /// <summary>Between two floors; null for none.</summary>
  public string? Floor { get; init; }

  /// <summary>Between two stretches of wall; null for none.</summary>
  public string? Wall { get; init; }

  /// <summary>Between two ceilings; null for none.</summary>
  public string? Ceiling { get; init; }

  /// <summary>
  /// Under doors whose frame has no lower edge and whose asset names no threshold of its own. Null takes the earlier level's;
  /// <see cref="NoThreshold"/> says there is none, whatever an earlier level names. Without one the floors meet under the door as if
  /// no door stood there: with the floor seam where they differ. A small gap between them and the door stays open.
  /// </summary>
  public string? Threshold { get; init; }

  /// <summary>
  /// Tags of materials that need no seam among themselves, e.g. <c>t.tile</c>: two surfaces whose materials both have one of them
  /// meet without one, on floors, walls and ceilings. Only within one zone, and when their panels are the same; where two zones meet,
  /// there always is a seam. Null takes the earlier level's list; a list replaces it as a whole, so an empty one allows none.
  /// </summary>
  public IReadOnlyList<string>? Seamless { get; init; }
}
