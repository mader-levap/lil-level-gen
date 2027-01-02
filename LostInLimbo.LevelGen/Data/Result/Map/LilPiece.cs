using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// One mesh the consumer should place: an asset key and a transform. Output layer generated
/// from the geometry; nothing references pieces, so they have no id and are deleted, not tombstoned.
/// </summary>
public sealed record LilPiece
{
  /// <summary>Asset key (string id), e.g. "home.wall.plaster.straight"; always set.</summary>
  public int AssetKey { get; set; }

  /// <summary>Look of the asset: 0 its base look, i ≥ 1 its variant i − 1.</summary>
  public int Variant { get; set; }

  /// <summary>Id of the space the piece lies in.</summary>
  public int SpaceId { get; set; }

  /// <summary>Position in the space's frame, meters.</summary>
  public Vector3 Position { get; set; }

  /// <summary>Rotation; a unit quaternion. Defaults to <see cref="Quaternion.Identity"/>.</summary>
  public Quaternion Rotation { get; set; } = Quaternion.Identity;

  /// <summary>Scale per axis, all &gt; 0; 1 unless the asset allows stretching. Defaults to <see cref="Vector3.One"/>.</summary>
  public Vector3 Scale { get; set; } = Vector3.One;

  /// <summary>Geometry element it was generated from.</summary>
  public LilPieceSource Source { get; set; }

  /// <summary>
  /// Materials for the slots of its asset that read from the piece; all 0 (none) for assets with materials of their own.
  /// </summary>
  public LilPieceMaterials Materials { get; set; }

  /// <summary>
  /// Decides which color the piece gets for a material that names a color set (<see cref="Api.Map.MaterialColorSets.ColorOf"/>), and which
  /// picture for one that names a texture set (<see cref="Api.Map.MaterialTextureSets.TextureOf"/>). Pieces with the same number get the same of
  /// a set, such as all in one room; 0 when none of its asset's own materials names a set, or no area decides.
  /// </summary>
  public int SetSeed { get; set; }

  /// <summary>
  /// Sides of the piece's box, per local axis, that need not be drawn. Filled in by realization; default
  /// <see cref="EnPieceSides.None"/>: draw everything. Only two sorts of pieces have any:
  /// <list type="bullet">
  /// <item>fillers: sides that other geometry covers completely;</item>
  /// <item>panels, half panels and wall fill, whose box is their rect by the thickness they stand for, local Y across the wall:
  /// always the four narrow sides, since those that can be seen are pieces of their own, and a large side that other geometry
  /// covers. A half panel has one large side, at local +Y.</item>
  /// </list>
  /// Which way local +Y points follows from <see cref="Rotation"/>.
  /// </summary>
  public EnPieceSides HiddenSides { get; set; }
}

/// <summary>
/// Geometry element a <see cref="LilPiece"/> was generated from. Each kind uses only its own field:
/// <see cref="Box"/> iff <see cref="EnPieceSource.Cells"/>, <see cref="Rect"/> iff
/// <see cref="EnPieceSource.Faces"/>, <see cref="Id"/> iff opening, feature or entity.
/// </summary>
/// <param name="Kind">Kind of source.</param>
/// <param name="Box">Cells it covers (kind <see cref="EnPieceSource.Cells"/>), in the piece's space.</param>
/// <param name="Rect">Faces it covers (kind <see cref="EnPieceSource.Faces"/>), in the piece's space.</param>
/// <param name="Id">Id of the source opening, feature or entity; 0 otherwise.</param>
public readonly record struct LilPieceSource(EnPieceSource Kind, LilBox? Box, LilFaceRect? Rect, int Id);
