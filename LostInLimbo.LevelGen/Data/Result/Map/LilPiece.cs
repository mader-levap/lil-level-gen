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

  /// <summary>Variant of the asset; ≥ 0.</summary>
  public int Variant { get; set; }

  /// <summary>Id of the space the piece lies in.</summary>
  public int SpaceId { get; set; }

  /// <summary>Position in the space's frame, metres.</summary>
  public Vector3 Position { get; set; }

  /// <summary>Rotation; a unit quaternion. Defaults to <see cref="Quaternion.Identity"/>.</summary>
  public Quaternion Rotation { get; set; } = Quaternion.Identity;

  /// <summary>Scale per axis, all &gt; 0; 1 unless the asset allows stretching. Defaults to <see cref="Vector3.One"/>.</summary>
  public Vector3 Scale { get; set; } = Vector3.One;

  /// <summary>Geometry element it was generated from.</summary>
  public LilPieceSource Source { get; set; }

  /// <summary>
  /// Finishes of the piece's sides, per local axis; all 0 (none) for pieces that take their colours from their source.
  /// </summary>
  public LilPieceFinishes Finishes { get; set; }

  /// <summary>
  /// Sides of the piece's box, per local axis, that other geometry covers completely, so they need not be drawn. A hint,
  /// filled in by realization: a consumer that draws every side draws too much, but nothing wrong. Default
  /// <see cref="EnPieceSides.None"/>: draw everything. Always none for features and entities. A panel's box is its face
  /// rect by its boundary's thickness, local Y being across it. Which way local +Y points follows from
  /// <see cref="Rotation"/>: with the placeholder realizer to side B on Y faces, but to side A on X and Z faces.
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
