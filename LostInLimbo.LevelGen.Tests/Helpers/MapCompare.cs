using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Comparison of maps reached by different stop patterns (stepped versus full runs, incremental versus full
/// realization): those differ only in piece order, revisions and chunk stamps.
/// </summary>
internal static class MapCompare
{
  /// <summary>
  /// A deep copy of a map with pieces sorted by their text, revisions zeroed and chunk stamps dropped, so maps that
  /// hold the same content compare equal with <see cref="DeepAssert.Equal"/>.
  /// </summary>
  /// <param name="map">The map; not changed.</param>
  /// <returns>The normalized copy.</returns>
  public static LilMap Normalized(LilMap map)
  {
    var copy = WorldCopy.Copy(new LilWorld { Map = map })!.Map;
    copy.Pieces = [.. copy.Pieces.OrderBy(piece => piece.ToString(), StringComparer.Ordinal)];
    copy.Revision = 0;
    copy.RealizedRevision = 0;
    foreach (var space in copy.Spaces) space.ChunkRevisions.Clear();
    return copy;
  }

  /// <summary>Assert two maps hold the same content, ignoring piece order, revisions and chunk stamps.</summary>
  /// <param name="expected">Expected map.</param>
  /// <param name="actual">Actual map.</param>
  public static void EqualIgnoringOrderAndRevisions(LilMap expected, LilMap actual) =>
    DeepAssert.Equal(Normalized(expected), Normalized(actual));

  /// <summary>Chunks of live spaces stamped after the realized revision (stale pieces), as text; empty when none.</summary>
  /// <param name="map">The map.</param>
  /// <returns>"space:chunk" entries.</returns>
  public static IReadOnlyList<string> StaleChunks(LilMap map) =>
    map.Spaces.Where(space => !space.Removed)
      .SelectMany(space => space.ChunksChangedSince(map.RealizedRevision).Select(key => $"{space.Id}:{key}")).ToList();
}
