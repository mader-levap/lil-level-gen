namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// Asset keys of a row of openings joined into one wide opening. Each is a whole opening of the same kind, with its own frame
/// and components. All are required.
/// </summary>
public sealed record ThmOpeningParts
{
  /// <summary>The part at the model's −X end; non-empty.</summary>
  public string Left { get; init; } = "";

  /// <summary>Every part between the ends; non-empty.</summary>
  public string Middle { get; init; } = "";

  /// <summary>The part at the model's +X end; non-empty.</summary>
  public string Right { get; init; } = "";
}
