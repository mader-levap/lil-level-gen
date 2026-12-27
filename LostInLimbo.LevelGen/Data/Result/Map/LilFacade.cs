using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// One straight outer wall of a building (see <see cref="LilMapArea.Facades"/>): where it stands, which side is outside,
/// and how it is divided into bays. Windows and balconies are placed by bays, so they line up over all storeys.
/// </summary>
public sealed record LilFacade
{
  /// <summary>Faces of the wall, over its whole length and height; a wall, so its axis is X or Y.</summary>
  public LilFaceRect Rect { get; set; }

  /// <summary>Outer side: the one that looks away from the building.</summary>
  public EnFaceSide Front { get; set; }

  /// <summary>
  /// Widths of the bays in cells, along U from <see cref="LilFaceRect.MinU"/>: each 2 or 3, together the wall's whole length.
  /// The same on every storey. Empty = no bays, so no windows (a blank wall, or one shared with another building).
  /// </summary>
  public List<int> Bays { get; set; } = new();
}
