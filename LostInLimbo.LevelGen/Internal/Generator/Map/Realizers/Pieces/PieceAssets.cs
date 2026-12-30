using System.Collections.Generic;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Internal.Theme.Debug;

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
