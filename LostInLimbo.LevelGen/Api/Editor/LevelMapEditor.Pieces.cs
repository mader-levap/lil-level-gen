using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Serialization;
using LostInLimbo.LevelGen.Internal.Utils;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Api.Editor;

/// <summary>Pieces (the realization output) and the realized revision.</summary>
public sealed partial class LevelMapEditor
{
  #region Pieces

  /// <summary>
  /// Append a piece and stamp the chunk of its position. Pieces have no id; they are deleted with their source object,
  /// by <see cref="RemovePieces"/> or by <see cref="ClearPieces"/>. Realization adds pieces, then calls
  /// <see cref="MarkRealized"/>.
  /// </summary>
  /// <param name="spec">The piece's fields.</param>
  /// <returns>Its index in <see cref="LilMap.Pieces"/>.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> or its key is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The key is empty or has broken Unicode (an unpaired surrogate or U+FFFE);
  /// the variant is negative; the position is not finite or outside the coordinate limits; the
  /// rotation is not a finite unit quaternion; a scale component is not finite or not above 0; the source kind is
  /// undefined or its shape does not match the kind (box for <c>Cells</c>, rect for <c>Faces</c>, id for an opening,
  /// feature or entity), or its box or rect is invalid or outside the limits; a finish is not in the finish table;
  /// the hidden sides have undefined bits, or are set for a feature or entity source; the space or the source object does not exist or is removed.
  /// </exception>
  /// <exception cref="InvalidOperationException">The source object lies in another space.</exception>
  public int AddPiece(LilPieceSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    const string param = nameof(spec);
    CheckKey(spec.Key, param);
    CheckText(spec.Key, "Key", param);
    if (spec.Variant < 0) throw new ArgumentException(Invariant($"Variant {spec.Variant} is negative."), param);
    CheckPiece(spec.SpaceId, spec.Position, spec.Rotation, spec.Scale, spec.Source, spec.Materials, param);
    CheckHiddenSides(spec.HiddenSides, spec.Source.Kind, param);
    return AppendPiece(Intern(spec.Key), spec.Variant, spec.SpaceId, spec.Position, spec.Rotation, spec.Scale, spec.Source, spec.Materials,
      spec.SetSeed, spec.HiddenSides);
  }

  /// <summary>
  /// Append a piece whose key is already interned, and stamp the chunk of its position: as
  /// <see cref="AddPiece(LilPieceSpec)"/>, without a spec or a key lookup (for realization, which adds many pieces).
  /// </summary>
  /// <param name="keyId">String id of the asset key.</param>
  /// <param name="variant">Look of the asset; at least 0.</param>
  /// <param name="spaceId">Id of the live space the piece lies in.</param>
  /// <param name="position">Position, meters; finite and within the coordinate limits.</param>
  /// <param name="rotation">A finite unit quaternion.</param>
  /// <param name="scale">Scale per axis; finite and above 0.</param>
  /// <param name="source">Geometry element it was generated from.</param>
  /// <param name="materials">Materials; each in the finish table.</param>
  /// <param name="setSeed">Decides what it gets from color and texture sets; 0 for none.</param>
  /// <returns>Its index in <see cref="LilMap.Pieces"/>.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="keyId"/> is not a string id, or <paramref name="variant"/> is negative.</exception>
  /// <exception cref="ArgumentException">
  /// The key string is empty, or a field is invalid as for <see cref="AddPiece(LilPieceSpec)"/> (reported under
  /// <paramref name="source"/>).
  /// </exception>
  /// <exception cref="InvalidOperationException">The source object lies in another space.</exception>
  internal int AddPiece(int keyId, int variant, int spaceId, Vector3 position, Quaternion rotation, Vector3 scale, LilPieceSource source,
    LilPieceMaterials materials, int setSeed = 0)
  {
    if (keyId < 0 || keyId >= Map.Strings.Count)
      throw new ArgumentOutOfRangeException(nameof(keyId), keyId, Invariant($"Not a string id ({Map.Strings.Count} strings)."));
    if (variant < 0) throw new ArgumentOutOfRangeException(nameof(variant), variant, "The variant must be at least 0.");
    CheckKey(Map.Strings[keyId], nameof(keyId));
    CheckPiece(spaceId, position, rotation, scale, source, materials, nameof(source));
    return AppendPiece(keyId, variant, spaceId, position, rotation, scale, source, materials, setSeed, EnPieceSides.None);
  }

  /// <summary>Reject invalid piece fields other than the key and variant (see <see cref="AddPiece(LilPieceSpec)"/>).</summary>
  private void CheckPiece(int spaceId, Vector3 position, Quaternion rotation, Vector3 scale, LilPieceSource source, LilPieceMaterials materials,
    string param)
  {
    if (!CoordinateLimits.IsPositionInLimits(position))
      throw new ArgumentException(Invariant($"Position {position} is not finite or outside the coordinate limits."), param);
    if (!MapRules.IsUnitRotation(rotation))
      throw new ArgumentException(Invariant($"Rotation {MapText.Format(rotation)} is not a finite unit quaternion."), param);
    if (!FloatChecks.IsFinite(scale) || scale.X <= 0 || scale.Y <= 0 || scale.Z <= 0)
      throw new ArgumentException(Invariant($"Scale {scale} must be finite and above 0 on every axis."), param);
    CheckPieceFinish(materials.M0, param);
    CheckPieceFinish(materials.M1, param);
    CheckPieceFinish(materials.M2, param);
    GetLiveSpace(spaceId, param);
    CheckPieceSource(source, spaceId, param);
  }

  /// <summary>Reject a finish that is not in the finish table.</summary>
  private void CheckPieceFinish(ushort finish, string param)
  {
    if (finish >= Map.Finishes.Count)
      throw new ArgumentException(Invariant($"Finish {finish} is not in the finish table ({Map.Finishes.Count} entries)."), param);
  }

  /// <summary>Reject hidden sides with undefined bits, and any for a feature or entity, whose shape isn't its piece's box.</summary>
  private static void CheckHiddenSides(EnPieceSides sides, EnPieceSource source, string param)
  {
    if (sides == EnPieceSides.None) return;
    if (!EnumBytes<EnPieceSides>.HasOnlyDefinedBits((byte)sides)) throw new ArgumentException($"Hidden sides {(byte)sides} have undefined bits.", param);
    if (!MapRules.AllowsHiddenSides(source)) throw new ArgumentException($"A piece of kind {source} has no hidden sides, got {sides}.", param);
  }

  /// <summary>Append a checked piece and stamp the chunk of its position.</summary>
  /// <returns>Its index in <see cref="LilMap.Pieces"/>.</returns>
  private int AppendPiece(int keyId, int variant, int spaceId, Vector3 position, Quaternion rotation, Vector3 scale, LilPieceSource source,
    LilPieceMaterials materials, int setSeed, EnPieceSides hiddenSides)
  {
    var piece = new LilPiece
    {
      AssetKey = keyId, Variant = variant, SpaceId = spaceId, Position = position,
      Rotation = rotation, Scale = scale, Source = source, Materials = materials, SetSeed = setSeed, HiddenSides = hiddenSides,
    };
    Map.Pieces.Add(piece);
    TouchPiece(piece);
    return Map.Pieces.Count - 1;
  }

  /// <summary>
  /// Change which sides of a piece need not be drawn (<see cref="LilPiece.HiddenSides"/>). Stamps the chunk of its
  /// position only when they really change.
  /// </summary>
  /// <param name="index">Index in <see cref="LilMap.Pieces"/>.</param>
  /// <param name="sides">The hidden sides, per local axis.</param>
  /// <returns><see langword="true"/> when they changed.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not a piece's index.</exception>
  /// <exception cref="ArgumentException">
  /// <paramref name="sides"/> has undefined bits, or is set for a piece of a feature or entity.
  /// </exception>
  public bool SetPieceHiddenSides(int index, EnPieceSides sides)
  {
    if (index < 0 || index >= Map.Pieces.Count)
      throw new ArgumentOutOfRangeException(nameof(index), index, Invariant($"Not a piece index ({Map.Pieces.Count} pieces)."));
    var piece = Map.Pieces[index];
    CheckHiddenSides(sides, piece.Source.Kind, nameof(sides));
    if (piece.HiddenSides == sides) return false;
    piece.HiddenSides = sides;
    TouchPiece(piece);
    return true;
  }

  /// <summary>Delete every piece, stamping the chunk of each.</summary>
  public void ClearPieces() => RemovePieces(_ => true);

  /// <summary>Delete the pieces matching a predicate, keeping the others in order; stamps the chunk of each deleted piece.</summary>
  /// <param name="match">Selects the pieces to delete. Must not change the map.</param>
  /// <returns>The number of deleted pieces.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
  public int RemovePieces(Predicate<LilPiece> match)
  {
    if (match is null) throw new ArgumentNullException(nameof(match));
    return Map.Pieces.RemoveAll(piece =>
    {
      if (!match(piece)) return false;
      TouchPiece(piece);
      return true;
    });
  }

  /// <summary>
  /// Record that the pieces match the map: set <see cref="LilMap.RealizedRevision"/> to the current revision, then
  /// begin a new one. The pieces realization wrote are stamped at the realized revision, so they are not stale; every
  /// later write is newer, even without <see cref="BeginRevision"/>. Called by realization when it finishes.
  /// </summary>
  public void MarkRealized()
  {
    Map.RealizedRevision = Map.Revision;
    BeginRevision();
  }

  /// <summary>Reject a source whose shape does not match its kind, or whose object is missing or in another space.</summary>
  private void CheckPieceSource(LilPieceSource source, int spaceId, string paramName)
  {
    CheckDefined(source.Kind, "Piece source kind", paramName);
    var (needsBox, needsRect, needsId) = source.Kind switch
    {
      EnPieceSource.Cells => (true, false, false),
      EnPieceSource.Faces => (false, true, false),
      EnPieceSource.Opening or EnPieceSource.Feature or EnPieceSource.Entity => (false, false, true),
      _ => (false, false, false),
    };
    if (source.Box.HasValue != needsBox)
      throw new ArgumentException(needsBox ? "A Cells source needs a box." : $"A {source.Kind} source takes no box.", paramName);
    if (source.Rect.HasValue != needsRect)
      throw new ArgumentException(needsRect ? "A Faces source needs a rect." : $"A {source.Kind} source takes no rect.", paramName);
    if (source.Box is { } box) CheckBox(box, paramName, "Source box");
    if (source.Rect is { } rect) CheckRect(rect, paramName, "Source rect");
    if (!needsId)
    {
      if (source.Id != 0) throw new ArgumentException(Invariant($"A {source.Kind} source takes no id, got {source.Id}."), paramName);
      return;
    }

    var objectSpace = source.Kind switch
    {
      EnPieceSource.Opening => GetLive(Map.Openings, source.Id, "Opening", paramName).SpaceId,
      EnPieceSource.Feature => GetLive(Map.Features, source.Id, "Feature", paramName).SpaceId,
      _ => GetLive(Map.Entities, source.Id, "Entity", paramName).SpaceId,
    };
    if (objectSpace != spaceId)
      throw new InvalidOperationException(Invariant($"{source.Kind} {source.Id} lies in space {objectSpace}, the piece in space {spaceId}."));
  }

  #endregion
}
