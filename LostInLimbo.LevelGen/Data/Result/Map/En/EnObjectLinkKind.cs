namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>
/// Kind of a link between two map objects: what the link means and how the map editor, the validator and realization
/// treat it. Stored in map data as one byte.
/// </summary>
public enum EnObjectLinkKind : byte
{
  /// <summary>No kind; never valid on a link.</summary>
  None = 0,
  /// <summary>
  /// The two objects exist only together (a wardrobe and the clearance in front of it): removing either removes the
  /// other, and through further <see cref="Bound"/> links everything connected to it, whatever its kind. Any two
  /// objects. Symmetric: the order of the ends carries no meaning.
  /// </summary>
  Bound = 1,
  /// <summary>
  /// Two neighbouring openings of the same kind form one wider opening (two windows become one wide window). Both ends
  /// are openings in one space, on the same plane and rows, touching along U. Symmetric. Removing one end removes only
  /// the link: the other opening stays and is realized on its own.
  /// </summary>
  Joined = 2,
}
