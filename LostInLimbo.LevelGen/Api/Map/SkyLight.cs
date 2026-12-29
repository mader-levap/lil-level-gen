using System;
using System.Threading;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Light;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Api.Map;

/// <summary>
/// Calculates how much light of the sky reaches each cell of a space: much near a window, less farther into a room, hardly any behind
/// closed doors. Pure and deterministic; only reads the map, so any thread may call it on a published world. Nothing is stored in the
/// map: call it after a level is loaded, and again after its walls or openings changed.
/// </summary>
/// <remarks>
/// <para>
/// <b>What passes a face.</b> All light passes where no boundary blocks sight (open faces, railings, glass walls), none passes other
/// boundaries and solid cells. An opening lets through the share of its rect that is clear (<see cref="LilOpening.Inset"/>), and
/// one that is usually closed (doorway, hatch, vent) only a tenth of that, whatever its leaf looks like. Furniture, features and
/// curtains don't count.
/// </para>
/// <para>
/// <b>Free sky.</b> Cells outside of the space's bounds, and those with nothing above them up to the bounds, have 1. An opening above
/// is no free sky: it lets light in like any other.
/// </para>
/// <para>
/// <b>Every other cell</b> gets its light from its six neighbors. What doesn't pass a face comes back from it, less what the wall
/// swallows. So a room is the brighter the larger its windows are for its size, and a closed one gets nothing.
/// </para>
/// <para>
/// Cells that are joined to each other are calculated as one group, independently of all others: groups are parted by free sky and by
/// faces that nothing passes. Portals pass no light.
/// </para>
/// </remarks>
public static class SkyLight
{
  /// <summary>Most cells the bounds of a space may have, empty ones included.</summary>
  public const int MaxCells = 1 << 25;

  /// <summary>Calculate the light of one space.</summary>
  /// <param name="map">The map.</param>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="cancellationToken">Stops the calculation.</param>
  /// <returns>The light of every cell within the bounds of the space.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="spaceId"/> names no live space.</exception>
  /// <exception cref="ArgumentException">The bounds of the space are invalid or have more than <see cref="MaxCells"/> cells.</exception>
  /// <exception cref="InvalidOperationException">A face refers to a missing boundary type or opening.</exception>
  /// <exception cref="OperationCanceledException">The calculation was cancelled.</exception>
  public static LilSkyLight Calculate(LilMap map, int spaceId, CancellationToken cancellationToken = default)
  {
    if (map == null) throw new ArgumentNullException(nameof(map));
    if (spaceId < 1 || spaceId > map.Spaces.Count || map.Spaces[spaceId - 1].Removed)
      throw new ArgumentOutOfRangeException(nameof(spaceId), spaceId, "No live space with this id.");
    cancellationToken.ThrowIfCancellationRequested();

    var space = map.Spaces[spaceId - 1];
    if (space.Bounds is not { } bounds) return new LilSkyLight(default, Array.Empty<byte>(), Array.Empty<byte>());
    if (!bounds.IsWithinLimits) throw new ArgumentException(Invariant($"Space {spaceId} has invalid bounds {bounds}."), nameof(map));
    if (bounds.Volume > MaxCells)
      throw new ArgumentException(Invariant($"Space {spaceId} spans {bounds.Volume} cells, more than {MaxCells}."), nameof(map));

    var grid = SkyLightGrid.Read(map, space, bounds, cancellationToken);
    var light = SkyLightSpread.Spread(grid, cancellationToken);
    cancellationToken.ThrowIfCancellationRequested();
    return SkyLightValues.Finish(grid, light);
  }
}
