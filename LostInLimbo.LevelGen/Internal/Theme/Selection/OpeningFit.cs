using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Theme.Selection;

/// <summary>Whether an opening asset fits a place in a wall or slab, and where it stands in it. Pure and deterministic.</summary>
/// <remarks>
/// <para>An asset fits when all of these hold, lengths within <see cref="MapTolerances.PositionEpsilon"/>:</para>
/// <list type="bullet">
/// <item>it can be the opening's kind in the boundary's kind;</item>
/// <item>its outline (clear area and frame) fits in the rect, inside the margins;</item>
/// <item>nothing stands out of the wall by more than <see cref="ThmAsset.FrameProtrusion"/> on either side: its own model and
/// every component not standing <see cref="EnOpeningPlace.Through"/> the wall are at most as deep as the wall and twice the
/// protrusion;</item>
/// <item>the pieces standing on the outline (its own model, and components without an anchor) don't overlap in depth. Leaves
/// have an anchor and stand inside the clear area, so they don't count.</item>
/// </list>
/// </remarks>
internal static class OpeningFit
{
  /// <summary>Whether an opening asset fits a slot.</summary>
  /// <param name="assets">Assets by key, for the components.</param>
  /// <param name="asset">The opening asset.</param>
  /// <param name="slot">The slot.</param>
  /// <returns>True when it fits.</returns>
  public static bool Fits(IReadOnlyDictionary<string, ThmAsset> assets, ThmAsset asset, OpeningSlot slot) =>
    AssetRules.FitsOpening(asset, slot.Kind, slot.Boundary)
    && FreeSpace(asset, slot) is { } free
    && free.U >= -MapTolerances.PositionEpsilon && free.V >= -MapTolerances.PositionEpsilon
    && FitsDepth(assets, asset, slot.Thickness);

  /// <summary>Where an opening asset stands in a slot, as the insets of its clear area.</summary>
  /// <param name="assets">Assets by key, for the components.</param>
  /// <param name="asset">The opening asset.</param>
  /// <param name="slot">The slot.</param>
  /// <param name="alignU">Where it stands along U.</param>
  /// <param name="alignV">Where it stands along V; null for the usual place: at the bottom for a doorway or arch, otherwise centered.</param>
  /// <param name="turned">Whether the model is turned round, so its −X end is at the slot's maximum-U end; swaps the frame's left and right.</param>
  /// <returns>The insets, leaving exactly the asset's clear size; null when it doesn't fit.</returns>
  /// <exception cref="ArgumentOutOfRangeException">An alignment isn't a defined value.</exception>
  public static LilInset? Place(IReadOnlyDictionary<string, ThmAsset> assets, ThmAsset asset, OpeningSlot slot,
    EnOpeningAlign alignU = EnOpeningAlign.Middle, EnOpeningAlign? alignV = null, bool turned = false)
  {
    var shareU = ShareBefore(alignU);
    var shareV = ShareBefore(alignV ?? (slot.Kind is EnOpeningKind.Doorway or EnOpeningKind.Arch ? EnOpeningAlign.Min : EnOpeningAlign.Middle));
    if (!Fits(assets, asset, slot) || FreeSpace(asset, slot) is not { } free) return null;

    var (clear, frame) = (asset.Clear!.Value, asset.Frame!.Value);
    var (minU, maxU) = Insets(slot.SizeU, slot.Margins.MinU, turned ? frame.MaxU : frame.MinU, clear.Width, free.U, shareU);
    var (minV, maxV) = Insets(slot.SizeV, slot.Margins.MinV, frame.MinV, clear.Height, free.V, shareV);
    return new LilInset(minU, minV, maxU, maxV);
  }

  /// <summary>Insets along one axis: the margin, a share of the free space and the frame before the clear length, the rest after it.</summary>
  private static (float Min, float Max) Insets(int size, float margin, float frame, float clear, float free, float share)
  {
    var min = margin + MathF.Max(0f, free) * share + frame;
    return (min, MathF.Max(0f, size - min - clear));
  }

  /// <summary>Share of the free space before the outline.</summary>
  private static float ShareBefore(EnOpeningAlign align) => align switch
  {
    EnOpeningAlign.Middle => 0.5f,
    EnOpeningAlign.Min => 0f,
    EnOpeningAlign.Max => 1f,
    _ => throw new ArgumentOutOfRangeException(nameof(align), align, "Unknown EnOpeningAlign value."),
  };

  /// <summary>Space the outline leaves between the margins, below 0 when it is too large; null without a clear size or frame.</summary>
  private static (float U, float V)? FreeSpace(ThmAsset asset, OpeningSlot slot)
  {
    if (asset.Clear is not { } clear || asset.Frame is not { } frame) return null;
    var margins = slot.Margins;
    return (slot.SizeU - margins.MinU - margins.MaxU - frame.MinU - clear.Width - frame.MaxU,
      slot.SizeV - margins.MinV - margins.MaxV - frame.MinV - clear.Height - frame.MaxV);
  }

  /// <summary>Whether every piece fits the wall's depth and those on the outline don't overlap.</summary>
  /// <param name="assets">Assets by key, for the components.</param>
  /// <param name="asset">The opening asset.</param>
  /// <param name="thickness">Thickness of the wall or slab, meters.</param>
  /// <returns>True when they fit; false when a depth is unknown.</returns>
  public static bool FitsDepth(IReadOnlyDictionary<string, ThmAsset> assets, ThmAsset asset, float thickness)
  {
    if (asset.Depth is not { } ownDepth) return false;
    var room = thickness + 2 * asset.FrameProtrusion;
    if (ownDepth > room + MapTolerances.PositionEpsilon) return false;

    var onOutline = new List<(float Min, float Max)> { DepthRange(asset.Place, ownDepth, room) };
    foreach (var component in asset.Components)
    {
      if (component.Place == EnOpeningPlace.Through) continue;
      if (DeepestOf(assets, component) is not { } depth) return false;
      if (depth > room + MapTolerances.PositionEpsilon) return false;
      if (component.Anchor != null) continue;

      var range = DepthRange(component.Place, depth, room);
      foreach (var other in onOutline)
        if (MathF.Min(range.Max, other.Max) - MathF.Max(range.Min, other.Min) > MapTolerances.PositionEpsilon) return false;
      onOutline.Add(range);
    }
    return true;
  }

  /// <summary>Depth of the deepest asset a component may be, so that whichever is drawn fits; null when one is unknown.</summary>
  private static float? DeepestOf(IReadOnlyDictionary<string, ThmAsset> assets, ThmOpeningComponent component)
  {
    var deepest = 0f;
    foreach (var key in component.GetAssets())
    {
      if (!assets.TryGetValue(key, out var part) || part.Depth is not { } depth) return null;
      deepest = MathF.Max(deepest, depth);
    }
    return deepest;
  }

  /// <summary>What a piece takes of the depth it may use, measured from the front.</summary>
  private static (float Min, float Max) DepthRange(EnOpeningPlace place, float depth, float room) => place switch
  {
    EnOpeningPlace.Front => (0f, depth),
    EnOpeningPlace.Back => (room - depth, room),
    _ => ((room - depth) / 2, (room + depth) / 2),
  };
}
