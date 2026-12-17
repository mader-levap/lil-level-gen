namespace LostInLimbo.LevelGen.Pictures.Scenes;

/// <summary>A kind of wall or slab in a scene.</summary>
/// <param name="Key">Key of its boundary type, unique in a scene.</param>
/// <param name="Thickness">Thickness, metres.</param>
/// <param name="FinishMinus">Finish of the side toward minus (a slab's bottom); a name the palette knows.</param>
/// <param name="FinishPlus">Finish of the side toward plus (a slab's top).</param>
internal sealed record PanelType(string Key, float Thickness, string FinishMinus, string FinishPlus)
{
  /// <summary>Finish of walls.</summary>
  public const string WallFinish = "wall";

  /// <summary>Finish of a slab's bottom, the ceiling.</summary>
  public const string SlabBottomFinish = "slab.bottom";

  /// <summary>Finish of a slab's top, the floor or roof surface.</summary>
  public const string SlabTopFinish = "slab.top";

  /// <summary>An outer wall, 0.5 m.</summary>
  public static readonly PanelType Wall = new("wall", 0.5f, WallFinish, WallFinish);

  /// <summary>A thin wall, 0.2 m.</summary>
  public static readonly PanelType ThinWall = new("wall.thin", 0.2f, WallFinish, WallFinish);

  /// <summary>A floor or roof, 0.4 m.</summary>
  public static readonly PanelType Slab = new("slab", 0.4f, SlabBottomFinish, SlabTopFinish);

  /// <summary>A thin floor or roof, 0.2 m.</summary>
  public static readonly PanelType ThinSlab = new("slab.thin", 0.2f, SlabBottomFinish, SlabTopFinish);
}
