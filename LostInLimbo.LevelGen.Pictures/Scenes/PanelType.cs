using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;

namespace LostInLimbo.LevelGen.Pictures.Scenes;

/// <summary>
/// A kind of wall or slab in a scene. Keys are the placeholder room's, so the editor app draws a scene's map like a
/// generated level; the editor takes thickness from the map, not from the key. Thicknesses need not be the placeholder
/// room's. Finishes don't belong to the type: a scene gives each side the finish of what lies there (see <see cref="Scene"/>).
/// </summary>
/// <param name="Key">Key of its boundary type; one thickness per key in a map, and used for walls or for slabs, not both.</param>
/// <param name="Thickness">Thickness, meters.</param>
internal sealed record PanelType(string Key, float Thickness)
{
  /// <summary>An outer wall, 0.5 m.</summary>
  public static readonly PanelType Wall = new(PlaceholderRoom.ThickWallKey, 0.5f);

  /// <summary>A thin wall, 0.2 m.</summary>
  public static readonly PanelType ThinWall = new(PlaceholderRoom.WallKey, 0.2f);

  /// <summary>A floor or roof, 0.4 m.</summary>
  public static readonly PanelType Slab = new(PlaceholderRoom.SlabKey, 0.4f);
}
