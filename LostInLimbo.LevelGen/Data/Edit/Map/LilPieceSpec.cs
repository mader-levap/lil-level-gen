using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Data.Edit.Map;

/// <summary>
/// Input of <see cref="Api.Editor.LevelMapEditor.AddPiece(LilPieceSpec)"/>: the fields of a <see cref="LilPiece"/>. The editor
/// interns <see cref="Key"/> into <see cref="LilPiece.AssetKey"/>.
/// </summary>
public sealed record LilPieceSpec
{
  /// <summary>Asset key, e.g. "debug.geo.wall"; non-empty.</summary>
  public string Key { get; init; } = "";

  /// <summary>Variant of the asset; ≥ 0.</summary>
  public int Variant { get; init; }

  /// <summary>Id of the live space the piece lies in.</summary>
  public int SpaceId { get; init; }

  /// <summary>Position in the space's frame, metres; finite and within the coordinate limits.</summary>
  public Vector3 Position { get; init; }

  /// <summary>Rotation; a finite unit quaternion.</summary>
  public Quaternion Rotation { get; init; } = Quaternion.Identity;

  /// <summary>Scale per axis; finite and &gt; 0 on every axis.</summary>
  public Vector3 Scale { get; init; } = Vector3.One;

  /// <summary>Geometry element it was generated from; its shape must match its kind (see <see cref="LilPieceSource"/>).</summary>
  public LilPieceSource Source { get; init; }

  /// <summary>Finishes of the piece's sides, per local axis; each 0 (none) or an index into the map's finishes.</summary>
  public LilPieceFinishes Finishes { get; init; }
}
