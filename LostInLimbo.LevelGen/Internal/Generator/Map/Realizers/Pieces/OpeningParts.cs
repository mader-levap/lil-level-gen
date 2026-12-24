using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>
/// Which asset stands in for a chosen one in a joined row or a mirrored opening; the same for openings and what dresses them.
/// Works on catalog keys, so map checks may use it too. Pure and deterministic.
/// </summary>
/// <remarks>
/// A row follows its model: the left part is at the model's −X end, which is the row's maximum-U end when it is turned round. A
/// mirrored row is the mirror image of the whole: each end takes the mirrored twin of the opposite part, the middle its own; a
/// row with a part that has no twin stays as it is.
/// </remarks>
internal static class OpeningParts
{
  /// <summary>The asset drawn for a chosen one.</summary>
  /// <param name="assets">Assets by key.</param>
  /// <param name="chosen">Key of the chosen asset.</param>
  /// <param name="joined">Sides on which the opening is joined to others.</param>
  /// <param name="isTurned">Whether the asset is turned round.</param>
  /// <param name="isMirrored">Whether the opening is mirrored.</param>
  /// <returns>Key of one of the asset's parts, of a mirrored twin, or of the asset itself; not checked against the table.</returns>
  public static string Standing(IReadOnlyDictionary<string, ThmAsset> assets, string chosen, JoinedSides joined, bool isTurned, bool isMirrored)
  {
    assets.TryGetValue(chosen, out var asset);
    if (joined.Any && asset?.Parts is { } parts)
    {
      if (isMirrored && TwinsOf(assets, parts) is { } twins) parts = twins;
      if (joined is { Min: true, Max: true }) return parts.Middle;
      return joined.Max != isTurned ? parts.Left : parts.Right;
    }
    return isMirrored && asset?.Mirror is { } twin ? twin : chosen;
  }

  /// <summary>The parts of the mirror image of a row; null when a part has no twin.</summary>
  private static ThmOpeningParts? TwinsOf(IReadOnlyDictionary<string, ThmAsset> assets, ThmOpeningParts parts) =>
    TwinOf(assets, parts.Left) is { } left && TwinOf(assets, parts.Middle) is { } middle && TwinOf(assets, parts.Right) is { } right
      ? new ThmOpeningParts { Left = right, Middle = middle, Right = left }
      : null;

  /// <summary>Key of an asset's mirrored twin; null without one.</summary>
  private static string? TwinOf(IReadOnlyDictionary<string, ThmAsset> assets, string key) => assets.TryGetValue(key, out var asset) ? asset.Mirror : null;

  /// <summary>An asset's frame as it lies in the opening's plane: turned round, its left and right swap.</summary>
  /// <param name="frame">The frame as seen from the opening's front.</param>
  /// <param name="isTurned">Whether the asset is turned round.</param>
  /// <returns>The frame's widths along the plane's U and V.</returns>
  public static LilInset FrameInPlane(LilInset frame, bool isTurned) => isTurned ? new LilInset(frame.MaxU, frame.MinV, frame.MinU, frame.MaxV) : frame;
}
