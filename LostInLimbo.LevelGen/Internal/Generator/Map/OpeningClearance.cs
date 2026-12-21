using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>An opening measured for its clear size, with its trims (<see cref="OpeningTrims"/>).</summary>
/// <param name="Opening">A live opening with a valid rect and inset.</param>
/// <param name="Trim">Its trims.</param>
internal readonly record struct ClearancePart(LilOpening Opening, OpeningTrim Trim);

/// <summary>
/// Clear size of openings: what is left of a rect for glass or for passing through. Pure and deterministic;
/// engine-neutral, so builders may use it as well as the validator.
/// </summary>
/// <remarks>
/// <para>
/// One opening's margin at each edge is the larger of its inset and its trim: a perpendicular wall or slab covering
/// more of the rect than the inset decides. Its clear size is the rect less those margins.
/// </para>
/// <para>
/// Openings joined by live, sound <see cref="EnObjectLinkKind.Joined"/> links are parts of one wider opening, a run,
/// ordered along U; an opening joined to nothing is a run of one. At a joint between two parts the insets don't count
/// (the parts have no jamb there), but a perpendicular boundary does: where either part is trimmed at the joint, the run
/// is split there. A run's clear width is its U length less the first part's min-U margin and the last part's max-U
/// margin; its clear height is the smallest over its parts (they share their rows).
/// </para>
/// <para>
/// Measured are live openings of a defined kind whose rect is valid and within limits and whose inset is valid for it;
/// others are left out, also from runs.
/// </para>
/// </remarks>
internal static class OpeningClearance
{
  /// <summary>Trims at a joint up to this (metres) don't split a run.</summary>
  private const float Epsilon = MapTolerances.PositionEpsilon;

  /// <summary>The runs of measured openings: parts in U order; runs ordered by their first part's id.</summary>
  /// <param name="map">The map; opening spaces must exist.</param>
  /// <returns>Every measured opening in exactly one run.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public static IReadOnlyList<IReadOnlyList<ClearancePart>> Runs(LilMap map)
  {
    if (map is null) throw new ArgumentNullException(nameof(map));
    var parts = new ClearancePart?[map.Openings.Count + 1];
    foreach (var opening in MapObjects.Live(map.Openings))
      if (IsMeasured(opening))
        parts[opening.Id] = new ClearancePart(opening, OpeningTrims.Of(map, map.Spaces[opening.SpaceId - 1], opening.Rect));

    // Neighbours along U from sound Joined links between measured openings.
    var next = new int[parts.Length];
    var previous = new int[parts.Length];
    foreach (var link in MapObjects.Live(map.ObjectLinks))
    {
      if (link.Kind != EnObjectLinkKind.Joined) continue;
      if (ObjectLinkRules.GetLive(map, link.A) is not LilOpening a || ObjectLinkRules.GetLive(map, link.B) is not LilOpening b) continue;
      if (parts[a.Id] is null || parts[b.Id] is null || ObjectLinkRules.JoinedProblem(a, b) is not null) continue;
      var (low, high) = a.Rect.MinU < b.Rect.MinU ? (a, b) : (b, a);
      next[low.Id] = high.Id;
      previous[high.Id] = low.Id;
    }

    // Chains from their min-U end, split where a part is trimmed at a joint.
    var runs = new List<IReadOnlyList<ClearancePart>>();
    for (var id = 1; id < parts.Length; id++)
    {
      if (parts[id] is null || previous[id] != 0) continue;
      var run = new List<ClearancePart>();
      for (var at = id; at != 0; at = next[at])
      {
        var part = parts[at]!.Value;
        if (run.Count > 0 && (run[run.Count - 1].Trim.MaxU > Epsilon || part.Trim.MinU > Epsilon))
        {
          runs.Add(run);
          run = new List<ClearancePart>();
        }
        run.Add(part);
      }
      runs.Add(run);
    }
    runs.Sort((x, y) => x[0].Opening.Id.CompareTo(y[0].Opening.Id));
    return runs;
  }

  /// <summary>The clear size of a run (see <see cref="OpeningClearance"/>).</summary>
  /// <param name="run">Parts in U order, touching along U and sharing their rows; at least one.</param>
  /// <returns>Clear width (along U) and height (along V), metres; may be negative when margins overlap.</returns>
  /// <exception cref="ArgumentException"><paramref name="run"/> is empty.</exception>
  public static (float Width, float Height) Of(IReadOnlyList<ClearancePart> run)
  {
    if (run is null || run.Count == 0) throw new ArgumentException("A run needs at least one part.", nameof(run));
    var (first, last) = (run[0], run[run.Count - 1]);
    var length = last.Opening.Rect.MaxU - first.Opening.Rect.MinU;
    var width = length - Margin(first.Opening.Inset.MinU, first.Trim.MinU) - Margin(last.Opening.Inset.MaxU, last.Trim.MaxU);
    var height = float.PositiveInfinity;
    foreach (var part in run)
    {
      var (inset, trim) = (part.Opening.Inset, part.Trim);
      height = MathF.Min(height, part.Opening.Rect.SizeV - Margin(inset.MinV, trim.MinV) - Margin(inset.MaxV, trim.MaxV));
    }
    return (width, height);
  }

  /// <summary>Whether an opening is measured: a defined kind, a valid rect within limits and a valid inset.</summary>
  /// <param name="opening">A live opening.</param>
  /// <returns><see langword="true"/> when the opening is measured.</returns>
  public static bool IsMeasured(LilOpening opening) =>
    Enum.IsDefined(typeof(EnOpeningKind), opening.Kind) && opening.Rect.IsValid && opening.Rect.IsWithinLimits
    && opening.Inset.IsValidFor(opening.Rect);

  /// <summary>An edge's margin: the larger of its inset and its trim.</summary>
  private static float Margin(float inset, float trim) => MathF.Max(inset, trim);
}
