using System;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelGen.Api.Map;

/// <summary>
/// How materials wear out. The parameter <see cref="WearParameter"/> of a material is the key of a wear set (<see cref="ThmAssets.WearSets"/>). Pure and
/// deterministic.
/// </summary>
public static class MaterialWearSets
{
  /// <summary>Parameter of a material that names its wear set. Without it, the material stays new.</summary>
  public const string WearParameter = "wear";

  /// <summary>The wear set a material names.</summary>
  /// <param name="material">The material.</param>
  /// <returns>Key of the set, which may not exist; null when the material names none.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="material"/> is null.</exception>
  public static string? SetOf(ThmMaterial material)
  {
    if (material is null) throw new ArgumentNullException(nameof(material));
    return material.Params.TryGetValue(WearParameter, out var text) ? text : null;
  }
}
