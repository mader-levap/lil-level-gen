using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelGen.Internal.Status;

/// <summary>
/// Rules about <see cref="EnGenResult"/> values shared by the generator and the API layer.
/// </summary>
internal static class EnGenResultExtensions
{
  /// <summary>
  /// Checks whether a run with this result exposes its world: only the stable terminal states
  /// <see cref="EnGenResult.Paused"/> (partial world), <see cref="EnGenResult.Finished"/>
  /// (complete world) and <see cref="EnGenResult.ValidationError"/> (the rejected graph or map, for
  /// debugging) do. Every other result hides the world.
  /// </summary>
  /// <param name="result">Result to check.</param>
  /// <returns>True when a world is paired with the status.</returns>
  public static bool CarriesWorld(this EnGenResult result)
  {
    return result is EnGenResult.Paused or EnGenResult.Finished or EnGenResult.ValidationError;
  }
}
