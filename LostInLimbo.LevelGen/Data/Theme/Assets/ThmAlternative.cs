namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>Another asset that may stand in the place of a component's own one (<see cref="ThmOpeningComponent.Alternatives"/>).</summary>
public sealed record ThmAlternative
{
  /// <summary>
  /// Key of an <see cref="En.EnThmAssetKind.OpeningPart"/> asset; non-empty. It must fit wherever the component's own asset does, and
  /// go with every other component. Preferences for its tags change its weight, and the theme's knobs may exclude them.
  /// </summary>
  public string Asset { get; init; } = "";

  /// <summary>Weight in the draw, greater than 0. The component's own asset has weight 1.</summary>
  public float Weight { get; init; } = 1f;
}
