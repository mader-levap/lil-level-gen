namespace LostInLimbo.LevelGen.Data.Utils.Geometry;

/// <summary>
/// One of a cell's six faces, or nothing. Names what something hangs on (entities, ladders, ropes);
/// the side used is always the one facing the cell itself (see <see cref="FaceAddressing.FaceOf"/>).
/// </summary>
public enum EnMount : byte
{
  /// <summary>Not mounted (free-standing or hanging free).</summary>
  None = 0,
  /// <summary>The cell's floor: its −Z face.</summary>
  Floor = 1,
  /// <summary>The cell's ceiling: its +Z face.</summary>
  Ceiling = 2,
  /// <summary>The cell's −X face.</summary>
  XMinus = 3,
  /// <summary>The cell's +X face.</summary>
  XPlus = 4,
  /// <summary>The cell's −Y face.</summary>
  YMinus = 5,
  /// <summary>The cell's +Y face.</summary>
  YPlus = 6,
}
