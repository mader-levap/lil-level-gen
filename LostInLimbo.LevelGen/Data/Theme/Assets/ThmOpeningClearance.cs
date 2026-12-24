namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// How deep the space on both sides of an opening is kept clear, in meters, over the cells of its clear area and rounded up to
/// whole cells. It shrinks where there is no room.
/// </summary>
public sealed record ThmOpeningClearance
{
  /// <summary>Depth on the opening's front side; 0 for none.</summary>
  public float Front { get; init; }

  /// <summary>Depth on the opening's back side; 0 for none.</summary>
  public float Back { get; init; }
}
