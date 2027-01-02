namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>What settles on a surface when it wears out (<see cref="ThmWearSet.Deposit"/>), such as grime or limescale.</summary>
public sealed record ThmWearDeposit
{
  /// <summary>How worn the surface has to be before anything settles; at least 0 and below 1.</summary>
  public float Start { get; init; }

  /// <summary>Share that is covered in the end, 0 to 1.</summary>
  public float Share { get; init; }

  /// <summary>How soft its edges are, above 0 and up to 1: 0.01 for sharp ones, 1 for a mere tinge.</summary>
  public float Softness { get; init; } = 0.3f;

  /// <summary>How much it hides the surface, 0 to 1.</summary>
  public float Opacity { get; init; }

  /// <summary>Its color, <c>#rrggbb</c>.</summary>
  public string Color { get; init; } = "#000000";

  /// <summary>Its roughness, 0 to 1.</summary>
  public float Roughness { get; init; } = 1f;
}
