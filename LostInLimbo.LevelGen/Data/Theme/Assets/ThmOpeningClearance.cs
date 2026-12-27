namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// How deep the space on both sides of an opening is kept clear, in meters, measured from the wall's middle, as wide and high as
/// the opening with its frame. It stays 15 cm off the walls and slabs around it and shrinks where there is no room.
/// </summary>
public sealed record ThmOpeningClearance
{
  /// <summary>Depth on the opening's front side; 0 for none.</summary>
  public float Front { get; init; }

  /// <summary>Depth on the opening's back side; 0 for none.</summary>
  public float Back { get; init; }
}
