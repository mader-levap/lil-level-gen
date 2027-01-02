using System.Collections.Generic;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>An asset key ready to be written into pieces. <see cref="PieceAssets"/> makes one object per key.</summary>
/// <param name="KeyId">String id of the key.</param>
/// <param name="Key">The key.</param>
/// <param name="Asset">The asset; null when the catalog lacks it.</param>
internal sealed record PieceAsset(int KeyId, string Key, ThmAsset? Asset);

/// <summary>
/// Looks up assets and materials for one realization and remembers them. Keys and materials a map lacks are added to its
/// tables; a generated map has them all from the start.
/// </summary>
internal sealed class PieceAssets
{
  /// <summary>Editor of the map.</summary>
  private readonly LevelMapEditor _editor;

  /// <summary>The catalog.</summary>
  private readonly ThmCatalog _catalog;

  /// <summary>Assets looked up so far, by key.</summary>
  private readonly Dictionary<string, PieceAsset> _assets = new();

  /// <summary>Create for a map and a catalog.</summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="catalog">The catalog.</param>
  public PieceAssets(LevelMapEditor editor, ThmCatalog catalog)
  {
    (_editor, _catalog) = (editor, catalog);
    Missing = Of(DebugKeys.Missing);
  }

  /// <summary>What stands in for an asset that is missing or doesn't fit.</summary>
  public PieceAsset Missing { get; }

  /// <summary>An opening or dressing as it stands: a part or twin of the chosen one (<see cref="OpeningParts.Standing"/>).</summary>
  /// <param name="chosen">The chosen asset.</param>
  /// <param name="joined">Sides on which the opening is joined to others.</param>
  /// <param name="isTurned">Whether the asset is turned round.</param>
  /// <param name="isMirrored">Whether the opening is mirrored.</param>
  /// <returns>The asset.</returns>
  public PieceAsset Standing(PieceAsset chosen, JoinedSides joined, bool isTurned, bool isMirrored) =>
    Of(OpeningParts.Standing(_catalog.Assets.Assets, chosen.Key, joined, isTurned, isMirrored));

  /// <summary>An asset by its key.</summary>
  /// <param name="key">The key.</param>
  /// <returns>The asset, the same object for the same key.</returns>
  public PieceAsset Of(string key)
  {
    if (_assets.TryGetValue(key, out var known)) return known;
    var asset = new PieceAsset(_editor.Intern(key), key, _catalog.Assets.Assets.TryGetValue(key, out var found) ? found : null);
    _assets.Add(key, asset);
    return asset;
  }

  /// <summary>
  /// Whether a material that an asset itself names has a color set (<see cref="MaterialColorSets"/>) or a texture set
  /// (<see cref="MaterialTextureSets"/>). Moving parts of an entity count as the
  /// entity itself: they have no pieces of their own.
  /// </summary>
  /// <param name="asset">The asset.</param>
  /// <param name="look">Its look.</param>
  /// <returns>False also for an asset the catalog lacks.</returns>
  public bool UsesSet(PieceAsset asset, int look)
  {
    if (_catalog.Assets.ColorSets.Count + _catalog.Assets.TextureSets.Count == 0 || asset.Asset is not { } found) return false;
    if (NamesSet(found, look)) return true;
    foreach (var part in found.MovingParts)
      if (_catalog.Assets.Assets.TryGetValue(part.Asset, out var moving) && NamesSet(moving, PieceVariants.Shared(moving, look))) return true;
    return false;
  }

  /// <summary>Whether a slot of an asset names a material with a color or texture set, or its look does instead.</summary>
  private bool NamesSet(ThmAsset asset, int look)
  {
    var replaced = look > 0 && look <= asset.Variants.Count ? asset.Variants[look - 1].Materials : null;
    foreach (var slot in asset.MaterialSlots)
    {
      if (replaced == null || !replaced.TryGetValue(slot.Slot, out var key)) key = slot.Material;
      if (key == null || !_catalog.Assets.Materials.TryGetValue(key, out var material)) continue;
      if (MaterialColorSets.SetOf(material) != null || MaterialTextureSets.SetOf(material) != null) return true;
    }
    return false;
  }

  /// <summary>An asset by its string id.</summary>
  /// <param name="keyId">Id in the map's string table.</param>
  /// <returns>The asset.</returns>
  public PieceAsset Of(int keyId) => Of(_editor.Map.Strings[keyId]);

  /// <summary>An asset by its key, or none.</summary>
  /// <param name="key">The key; null for none.</param>
  /// <returns>The asset; null for none.</returns>
  public PieceAsset? OfOptional(string? key) => key is null ? null : Of(key);

  /// <summary>Index of a material in the map's finishes.</summary>
  /// <param name="key">Key of the material.</param>
  /// <returns>The index.</returns>
  public ushort FinishOf(string key) => _editor.AddFinish(key);

  /// <summary>Tags of a material.</summary>
  /// <param name="finish">Its index in the map's finishes; 0 for none.</param>
  /// <returns>The tags; empty for none and for a material the catalog lacks.</returns>
  public IReadOnlyList<string> TagsOf(ushort finish) =>
    finish != 0 && _catalog.Assets.Materials.TryGetValue(_editor.Map.Strings[_editor.Map.Finishes[finish].Key], out var material) ? material.Tags : [];
}
