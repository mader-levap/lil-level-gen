using System;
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

  /// <summary>How far a dressing stands out of the wall's surface, meters: its model stands on it with its back, facing away.</summary>
  /// <param name="dressing">The dressing drawn.</param>
  /// <returns>How far its box reaches along +Y; 0 without a box.</returns>
  public static float DressingDepth(ThmAsset dressing) => dressing.Box is { } box ? MathF.Max(box.Max.Y, 0f) : 0f;

  /// <summary>How far a chosen dressing stands out of the wall's surface, by the part or twin that is really drawn there.</summary>
  /// <param name="assets">Assets by key.</param>
  /// <param name="chosen">Key of the chosen dressing.</param>
  /// <param name="joined">Sides on which the opening is joined to others.</param>
  /// <param name="isTurned">Whether the opening's own asset is turned round.</param>
  /// <param name="isBack">Whether the dressing is on the opening's back, where it is turned the other way.</param>
  /// <param name="isMirrored">Whether the opening is mirrored.</param>
  /// <returns>The depth in meters; 0 for an asset not in the table.</returns>
  public static float DressingDepth(IReadOnlyDictionary<string, ThmAsset> assets, string chosen, JoinedSides joined, bool isTurned, bool isBack, bool isMirrored) =>
    assets.TryGetValue(Standing(assets, chosen, joined, isTurned != isBack, isMirrored), out var drawn) ? DressingDepth(drawn) : 0f;

  /// <summary>An asset's frame as it lies in the opening's plane: turned round, its left and right swap.</summary>
  /// <param name="frame">The frame as seen from the opening's front.</param>
  /// <param name="isTurned">Whether the asset is turned round.</param>
  /// <returns>The frame's widths along the plane's U and V.</returns>
  public static LilInset FrameInPlane(LilInset frame, bool isTurned) => isTurned ? new LilInset(frame.MaxU, frame.MinV, frame.MinU, frame.MaxV) : frame;
}
