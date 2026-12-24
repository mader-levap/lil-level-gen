using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>
/// Which asset stands in for a chosen one in a joined row or a mirrored opening; the same for openings and what dresses them.
/// Pure and deterministic.
/// </summary>
/// <remarks>
/// A row follows its model: the left part is at the model's −X end, which is the row's maximum-U end when it is turned round. A
/// mirrored row is the mirror image of the whole: each end takes the mirrored twin of the opposite part, the middle its own; a
/// row with a part that has no twin stays as it is.
/// </remarks>
internal static class OpeningParts
{
  /// <summary>The asset drawn for a chosen one.</summary>
  /// <param name="assets">Finds assets.</param>
  /// <param name="chosen">The chosen asset.</param>
  /// <param name="joined">Sides on which the opening is joined to others.</param>
  /// <param name="isTurned">Whether the asset is turned round.</param>
  /// <param name="isMirrored">Whether the opening is mirrored.</param>
  /// <returns>One of the asset's parts, a mirrored twin, or the asset itself.</returns>
  public static PieceAsset Standing(PieceAssets assets, PieceAsset chosen, JoinedSides joined, bool isTurned, bool isMirrored)
  {
    if (joined.Any && chosen.Asset?.Parts is { } parts)
    {
      if (isMirrored && TwinsOf(assets, parts) is { } twins) parts = twins;
      if (joined is { Min: true, Max: true }) return assets.Of(parts.Middle);
      return assets.Of(joined.Max != isTurned ? parts.Left : parts.Right);
    }
    return isMirrored && chosen.Asset?.Mirror is { } twin ? assets.Of(twin) : chosen;
  }

  /// <summary>The parts of the mirror image of a row; null when a part has no twin.</summary>
  private static ThmOpeningParts? TwinsOf(PieceAssets assets, ThmOpeningParts parts) =>
    assets.Of(parts.Left).Asset?.Mirror is { } left && assets.Of(parts.Middle).Asset?.Mirror is { } middle
      && assets.Of(parts.Right).Asset?.Mirror is { } right
      ? new ThmOpeningParts { Left = right, Middle = middle, Right = left }
      : null;
}
