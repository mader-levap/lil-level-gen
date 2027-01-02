using System;
using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>A piece to be added, without its space and source.</summary>
/// <param name="KeyId">String id of its asset key.</param>
/// <param name="Variant">Its look.</param>
/// <param name="Position">Position, meters.</param>
/// <param name="Rotation">Rotation.</param>
/// <param name="Scale">Scale.</param>
/// <param name="Materials">Its materials.</param>
/// <param name="SetSeed">Decides what it gets from color and texture sets; 0 for none.</param>
internal readonly record struct PieceData(int KeyId, int Variant, Vector3 Position, Quaternion Rotation, Vector3 Scale, LilPieceMaterials Materials,
  int SetSeed = 0);

/// <summary>
/// What the parts of one realization share: the map, what changed in it, and how its areas, faces and openings look. Looks
/// are remembered, so nothing but pieces may change meanwhile.
/// </summary>
internal sealed class PieceContext
{
  /// <summary>
  /// Depth of what stands in for a missing flat piece, and the least depth and width of anything that has a thickness, meters.
  /// </summary>
  public const float MinDepth = 0.01f;

  /// <summary>Looks of the faces by space id.</summary>
  private readonly Dictionary<int, FaceLooks> _faces = new();

  /// <summary>Layouts of openings by id.</summary>
  private readonly Dictionary<int, OpeningLayout> _layouts = new();

  /// <summary>Sides on which openings are joined; null until needed.</summary>
  private Dictionary<int, JoinedSides>? _joined;

  /// <summary>Create for a map.</summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="themes">Resolves the theme paths of the world's catalog.</param>
  /// <param name="dirty">What changed since the last realization.</param>
  public PieceContext(LevelMapEditor editor, ThemeResolver themes, DirtyChunks dirty)
  {
    (Editor, Dirty) = (editor, dirty);
    Assets = new PieceAssets(editor, themes.Catalog);
    Areas = new AreaLooks(editor.Map, themes, Assets);
    Variants = new PieceVariants(themes.Catalog.Degeneration);
    Alternatives = new PartAlternatives(themes.Catalog.Assets.Assets, Variants, themes.Catalog.Degeneration);
  }

  /// <summary>Editor of the map.</summary>
  public LevelMapEditor Editor { get; }

  /// <summary>The map.</summary>
  public LilMap Map => Editor.Map;

  /// <summary>What changed since the last realization.</summary>
  public DirtyChunks Dirty { get; }

  /// <summary>Finds assets and materials.</summary>
  public PieceAssets Assets { get; }

  /// <summary>Looks of the areas.</summary>
  public AreaLooks Areas { get; }

  /// <summary>Draws the looks of assets.</summary>
  public PieceVariants Variants { get; }

  /// <summary>Draws which of its alternatives a component of an opening is.</summary>
  public PartAlternatives Alternatives { get; }

  /// <summary>Looks of the faces of a space.</summary>
  /// <param name="spaceId">Id of a live space.</param>
  /// <returns>The looks, the same object every time.</returns>
  public FaceLooks FacesOf(int spaceId)
  {
    if (!_faces.TryGetValue(spaceId, out var faces)) _faces.Add(spaceId, faces = new FaceLooks(Map, Map.Spaces[spaceId - 1], Areas));
    return faces;
  }

  /// <summary>Layout of an opening.</summary>
  /// <param name="opening">A live opening.</param>
  /// <returns>Its layout, the same object every time.</returns>
  public OpeningLayout LayoutOf(LilOpening opening)
  {
    if (_layouts.TryGetValue(opening.Id, out var known)) return known;
    _joined ??= JoinedSides.In(Map);
    var layout = OpeningLayout.Of(this, opening, _joined.TryGetValue(opening.Id, out var joined) ? joined : default);
    _layouts.Add(opening.Id, layout);
    return layout;
  }

  /// <summary>The look of a placed asset.</summary>
  /// <param name="asset">The asset.</param>
  /// <param name="scope">The area that decides; null for none.</param>
  /// <param name="source">Tells pieces of one area apart, for assets that differ from piece to piece.</param>
  /// <returns>Number of the look; 0, the base look, without an area or for an asset the catalog lacks.</returns>
  public int LookOf(PieceAsset asset, LookScope? scope, long source) =>
    asset.Asset is { } found && scope is not null ? Variants.Of(asset.Key, found, scope, source) : 0;

  /// <summary>
  /// The number that decides what a piece gets from color and texture sets (<see cref="LilPiece.SetSeed"/>). It doesn't depend on the asset, so
  /// different things in one area get the same color of a set.
  /// </summary>
  /// <param name="asset">The asset of the piece.</param>
  /// <param name="look">Its look.</param>
  /// <param name="scope">The area that decides; null for none.</param>
  /// <param name="source">Tells pieces of one area apart, where they don't share their colors and pictures.</param>
  /// <param name="variants">Whether they do; null for what the asset says.</param>
  /// <returns>The number; 0 without an area, and for an asset whose own materials name no set.</returns>
  public int SetSeedOf(PieceAsset asset, int look, LookScope? scope, long source, EnVariantScope? variants = null) =>
    scope is not null && asset.Asset is { } found && Assets.UsesSet(asset, look) ? PieceVariants.SetSeed(scope, variants ?? found.VariantScope, source) : 0;

  /// <summary>Lay a panel that shows one side, stretched over a rectangle.</summary>
  /// <param name="normal">Normal of its plane.</param>
  /// <param name="toward">The side it is seen from.</param>
  /// <param name="n">Coordinate of its surface along the normal, meters.</param>
  /// <param name="span">The rectangle.</param>
  /// <param name="asset">The panel; null for what stands in for a missing one.</param>
  /// <param name="scope">The area that decides its look; null for none.</param>
  /// <param name="source">Tells it apart from other panels of the area.</param>
  /// <param name="material">Its material.</param>
  /// <returns>The piece.</returns>
  public PieceData HalfPanel(EnDimension normal, EnFaceSide toward, float n, PlaneSpan span, PieceAsset? asset, LookScope? scope, long source,
    ushort material)
  {
    var isTurned = PanelFrame.IsTurned(normal, toward);
    var used = asset ?? Assets.Missing;
    // A model stands on its surface at its own depth; the stand-in is a unit box, scaled to be thin.
    var depth = ReferenceEquals(used, Assets.Missing) ? MinDepth : 1f;
    return new PieceData(used.KeyId, LookOf(used, scope, source), PanelFrame.Corner(normal, isTurned, n, span), PanelFrame.Rotation(normal, isTurned),
      new Vector3(span.SizeU, depth, span.SizeV), new LilPieceMaterials(material, 0, 0));
  }

  /// <summary>
  /// Add a piece to the map; none when its position lies beyond the coordinate limits. That happens on the outer surface of a
  /// boundary on the outermost plane of a space, where no cell is that one could see it from.
  /// </summary>
  /// <param name="piece">The piece.</param>
  /// <param name="spaceId">Id of its space.</param>
  /// <param name="source">What it is made from.</param>
  public void Add(PieceData piece, int spaceId, LilPieceSource source)
  {
    if (!CoordinateLimits.IsPositionInLimits(piece.Position)) return;
    Editor.AddPiece(piece.KeyId, piece.Variant, spaceId, piece.Position, piece.Rotation, piece.Scale, source, piece.Materials, piece.SetSeed);
  }

  #region Sources

  /// <summary>Number that tells a side of a face apart from all others.</summary>
  /// <param name="spaceId">Id of its space.</param>
  /// <param name="at">Address of the face.</param>
  /// <param name="side">The side.</param>
  /// <returns>The number.</returns>
  public static long SourceOf(int spaceId, LilFaceRef at, EnFaceSide side) =>
    SeedDerivation.Derive(SeedDerivation.Derive(spaceId, at.Cell.X, at.Cell.Y), at.Cell.Z, 2 * (int)at.Axis + (int)side);

  /// <summary>Number that tells a part of a map object apart from its other parts.</summary>
  /// <param name="id">Id of the object.</param>
  /// <param name="part">Number of the part.</param>
  /// <returns>The number.</returns>
  public static long SourceOf(int id, int part) => SeedDerivation.Derive(id, part);

  /// <summary>Number that tells a part of a piece apart from those of others, by where the piece is.</summary>
  /// <param name="spaceId">Id of its space.</param>
  /// <param name="position">Position of the piece.</param>
  /// <param name="part">Number of the part.</param>
  /// <returns>The number.</returns>
  public static long SourceOf(int spaceId, Vector3 position, int part) => SeedDerivation.Derive(
    SeedDerivation.Derive(spaceId, BitConverter.SingleToInt32Bits(position.X), BitConverter.SingleToInt32Bits(position.Y)),
    BitConverter.SingleToInt32Bits(position.Z), part);

  #endregion
}
