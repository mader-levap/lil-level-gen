namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>How a surface itself changes when it wears out (<see cref="ThmWearSet.Age"/>), such as plastic that turns yellow.</summary>
public sealed record ThmWearAge
{
  /// <summary>Color that the surface is multiplied by in the end, <c>#rrggbb</c>; white for no change.</summary>
  public string Color { get; init; } = "#FFFFFF";

  /// <summary>How much rougher the surface is in the end, 0 to 1.</summary>
  public float Roughness { get; init; }
}
