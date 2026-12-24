using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>On which sides an opening is joined to a neighbor, so that it is a part of a wide opening.</summary>
/// <param name="Min">Whether it is at its minimum-U side.</param>
/// <param name="Max">Whether it is at its maximum-U side.</param>
internal readonly record struct JoinedSides(bool Min, bool Max)
{
  /// <summary>Whether it is joined at all.</summary>
  public bool Any => Min || Max;

  /// <summary>The joined sides of every live opening with a live, sound <see cref="EnObjectLinkKind.Joined"/> link.</summary>
  /// <param name="map">The map.</param>
  /// <returns>The sides by opening id; openings without such a link are absent.</returns>
  public static Dictionary<int, JoinedSides> In(LilMap map)
  {
    var sides = new Dictionary<int, JoinedSides>();
    foreach (var link in MapObjects.Live(map.ObjectLinks))
    {
      if (link.Kind != EnObjectLinkKind.Joined) continue;
      if (ObjectLinkRules.GetLive(map, link.A) is not LilOpening a || ObjectLinkRules.GetLive(map, link.B) is not LilOpening b) continue;
      if (ObjectLinkRules.JoinedProblem(a, b) is not null) continue;
      var (low, high) = a.Rect.MinU < b.Rect.MinU ? (a, b) : (b, a);
      sides[low.Id] = (sides.TryGetValue(low.Id, out var lowSides) ? lowSides : default) with { Max = true };
      sides[high.Id] = (sides.TryGetValue(high.Id, out var highSides) ? highSides : default) with { Min = true };
    }
    return sides;
  }
}
