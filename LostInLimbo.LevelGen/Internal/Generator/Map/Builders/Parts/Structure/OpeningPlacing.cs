using System;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;

/// <summary>
/// Puts an opening asset that is already chosen into a wall: where it stands, what it is dressed with, and what comes with it.
/// Which asset, and where, is up to the caller (<see cref="OpeningCutter"/>, the placeholder). Deterministic, without random draws.
/// </summary>
internal static class OpeningPlacing
{
  /// <summary>
  /// An opening of an asset, standing where the asset's size and the boundaries around leave it. In a joined row the size is that
  /// of the part that stands there. Passable from both sides, without a passage.
  /// </summary>
  /// <param name="map">The map, with the geometry around the opening in place.</param>
  /// <param name="catalog">The catalog.</param>
  /// <param name="spaceId">Space of the opening.</param>
  /// <param name="rect">Its faces; valid, all of one boundary type.</param>
  /// <param name="kind">Its kind.</param>
  /// <param name="assetKey">Key of the asset.</param>
  /// <param name="front">Side the asset's front looks toward.</param>
  /// <param name="joined">Sides on which it is joined to others.</param>
  /// <param name="alignU">Where it stands along U.</param>
  /// <param name="isMirrored">Whether the asset's mirrored twin is used.</param>
  /// <param name="alignV">Where it stands along V; null for the usual place of its kind.</param>
  /// <returns>The opening; null when the asset doesn't fit.</returns>
  /// <exception cref="ArgumentException">The catalog has no such opening asset.</exception>
  public static LilOpeningSpec? Fit(LilMap map, ThmCatalog catalog, int spaceId, LilFaceRect rect, EnOpeningKind kind, string assetKey, EnFaceSide front,
    JoinedSides joined = default, EnOpeningAlign alignU = EnOpeningAlign.Middle, bool isMirrored = false,
    EnOpeningAlign? alignV = null)
  {
    var (space, assets) = (map.Spaces[spaceId - 1], catalog.Assets.Assets);
    var isTurned = PanelFrame.IsTurned(rect.Axis, front);
    var asset = CatalogEntries.Find(catalog, OpeningParts.Standing(assets, assetKey, joined, isTurned, isMirrored), EnThmAssetKind.Opening);
    var boundary = map.BoundaryTypes[space.GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType];
    var slot = new OpeningSlot(kind, boundary.Kind, boundary.Thickness, rect.SizeU, rect.SizeV, OpeningMargins.Of(map, space, rect, kind));
    if (OpeningFit.Place(assets, asset, slot, alignU, alignV, isTurned) is not { } inset) return null;
    return new LilOpeningSpec
    {
      SpaceId = spaceId, Rect = rect, Kind = kind, Inset = inset, PassableFrom = EnOpeningPass.Both,
      Frame = OpeningParts.FrameInPlane(asset.Frame ?? default, isTurned), FrameProtrusion = asset.FrameProtrusion,
      Asset = KeyTable.SpellingIn(assets, assetKey), Front = front, Mirrored = isMirrored,
    };
  }

  /// <summary>Where an opening stands along U so that no wall is left between it and its neighbors.</summary>
  /// <param name="sides">Sides on which it has a neighbor.</param>
  /// <returns>Toward the only neighbor, otherwise the middle.</returns>
  public static EnOpeningAlign AlignToward(JoinedSides sides) =>
    sides.Min == sides.Max ? EnOpeningAlign.Middle : sides.Min ? EnOpeningAlign.Min : EnOpeningAlign.Max;

  /// <summary>Dress one side of an opening, with the depth of the part that stands there.</summary>
  /// <param name="catalog">The catalog.</param>
  /// <param name="opening">The opening to be added.</param>
  /// <param name="dressingKey">Key of the dressing asset.</param>
  /// <param name="isBack">Whether it hangs on the side away from the opening's front.</param>
  /// <param name="joined">Sides on which the opening is joined to others.</param>
  /// <returns>The opening with the dressing.</returns>
  public static LilOpeningSpec Dress(ThmCatalog catalog, LilOpeningSpec opening, string dressingKey, bool isBack, JoinedSides joined = default)
  {
    var assets = catalog.Assets.Assets;
    var isTurned = PanelFrame.IsTurned(opening.Rect.Axis, opening.Front);
    var depth = OpeningParts.DressingDepth(assets, dressingKey, joined, isTurned, isBack, opening.Mirrored);
    var key = KeyTable.SpellingIn(assets, dressingKey);
    return isBack ? opening with { DressingBack = key, DressingBackDepth = depth } : opening with { DressingFront = key, DressingFrontDepth = depth };
  }

  /// <summary>
  /// Add an opening with the reservations its asset asks for on both sides, bound to it so that removing the opening removes them.
  /// There is none on a side that is void. Also adds the keys of its assets and of all that may be realized for them.
  /// </summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="catalog">The catalog.</param>
  /// <param name="opening">The opening; it names its asset.</param>
  /// <returns>Id of the opening.</returns>
  /// <exception cref="ArgumentException">The catalog lacks an asset the opening names.</exception>
  /// <exception cref="InvalidOperationException">The editor refuses the opening or a reservation.</exception>
  public static int Add(LevelMapEditor editor, ThmCatalog catalog, LilOpeningSpec opening)
  {
    foreach (var key in new[] { opening.Asset, opening.DressingFront, opening.DressingBack })
      if (!string.IsNullOrEmpty(key)) CatalogEntries.AddAsset(editor, catalog, key);

    var reservations = Clearances.Of(editor, catalog, opening, opening.Asset ?? "", opening.Front);
    var id = editor.AddOpening(opening);
    foreach (var reservation in reservations)
      editor.AddLink(new LilObjectLinkSpec
      {
        Kind = EnObjectLinkKind.Bound, A = LilMapObjectRef.Opening(id), B = LilMapObjectRef.Entity(editor.AddEntity(reservation)),
      });
    return id;
  }

  /// <summary>Join two openings beside each other, so that they are parts of one wide opening.</summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="first">Id of one opening.</param>
  /// <param name="second">Id of the next one along U.</param>
  /// <exception cref="InvalidOperationException">They can't be joined.</exception>
  public static void Join(LevelMapEditor editor, int first, int second) =>
    editor.AddLink(new LilObjectLinkSpec { Kind = EnObjectLinkKind.Joined, A = LilMapObjectRef.Opening(first), B = LilMapObjectRef.Opening(second) });
}
