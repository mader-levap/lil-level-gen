using System;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Api.Theme;

/// <summary>
/// How much surfaces show of what should not be there, such as meat under the paint. For consumers that draw levels, so all of them
/// calculate it alike; the library itself doesn't use it. Pure and deterministic.
/// </summary>
/// <remarks>What corruption looks like is up to the consumer. Natural ageing is no part of it: see <c>LilMap.Wear</c>.</remarks>
public static class SurfaceCorruption
{
  /// <summary>
  /// The corruption at a degeneration: 0 up to <see cref="ThmDegeneration.StartCorruption"/>, 1 from
  /// <see cref="ThmDegeneration.FullCorruption"/> on, linear between them.
  /// </summary>
  /// <param name="data">Degeneration data of the level's catalog.</param>
  /// <param name="degeneration">
  /// Degeneration of the map or an area (<see cref="Map.LevelMapQueries.ResolveDegeneration"/>); finite and at least 0.
  /// </param>
  /// <returns>Corruption, 0 to 1.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="degeneration"/> is negative or not finite.</exception>
  public static float At(ThmDegeneration data, float degeneration)
  {
    if (data is null) throw new ArgumentNullException(nameof(data));
    return (float)DegenerationCurve.ShareBetween(data.StartCorruption, data.FullCorruption, degeneration);
  }
}
