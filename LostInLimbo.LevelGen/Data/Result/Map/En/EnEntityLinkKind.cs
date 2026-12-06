namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>
/// Kind of a link between two entities: what the link means and how the map editor treats it. Stored in map data as
/// one byte.
/// </summary>
public enum EnEntityLinkKind : byte
{
  /// <summary>No kind; never valid on a link.</summary>
  None = 0,
  /// <summary>
  /// The two entities exist only together (a wardrobe and the clearance in front of it): removing either removes the
  /// other, and through further <see cref="Bound"/> links everything connected to it. Symmetric: the order of the ends
  /// carries no meaning.
  /// </summary>
  Bound = 1,
}
