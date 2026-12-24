namespace LostInLimbo.LevelGen.Data.Theme.En;

/// <summary>Where a piece of an opening stands in the depth of its wall or slab.</summary>
public enum EnOpeningPlace : byte
{
  /// <summary>Centered in the wall.</summary>
  Middle = 0,
  /// <summary>On the wall's surface on the opening's front side, facing away from the wall.</summary>
  Front = 1,
  /// <summary>On the wall's surface on the opening's back side, facing away from the wall.</summary>
  Back = 2,
  /// <summary>From surface to surface: the only place where a piece is scaled in depth. For components only.</summary>
  Through = 3,
}
