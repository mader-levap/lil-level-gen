namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>What a surface loses when it wears out (<see cref="ThmWearSet.Loss"/>), such as chips of paint, down to what is beneath.</summary>
public sealed record ThmWearLoss
{
  /// <summary>How worn the surface has to be before anything is lost; at least 0 and below 1.</summary>
  public float Start { get; init; }

  /// <summary>Share that is lost in the end, 0 to 1.</summary>
  public float Share { get; init; }

  /// <summary>How deep it goes, meters; below 0 it stands out instead, such as moss.</summary>
  public float Depth { get; init; }

  /// <summary>Average color of what is beneath, <c>#rrggbb</c>; required. It is drawn with an image; this is for calculating with it.</summary>
  public string Color { get; init; } = "";

  /// <summary>
  /// How much of what is beneath has the color of the surface itself, 0 to 1: for what is colored all the way through, where a scratch is only paler.
  /// </summary>
  public float OwnColor { get; init; }
}
