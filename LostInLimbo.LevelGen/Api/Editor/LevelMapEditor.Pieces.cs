using System;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Api.Editor;

/// <summary>Pieces (the realization output) and the realized flag.</summary>
public sealed partial class LevelMapEditor
{
  #region Pieces

  /// <summary>
  /// Append a piece. Pieces have no id; they are deleted with their source object or by <see cref="ClearPieces"/>.
  /// Does not touch <see cref="LilMap.Realized"/>: realization adds pieces, then calls <see cref="MarkRealized"/>.
  /// </summary>
  /// <param name="spec">The piece's fields.</param>
  /// <returns>Its index in <see cref="LilMap.Pieces"/>.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> or its key is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The key is empty; the variant is negative; the position is not finite or outside the coordinate limits; the
  /// rotation is not a finite unit quaternion; a scale component is not finite or not above 0; the source kind is
  /// undefined or its shape does not match the kind (box for <c>Cells</c>, rect for <c>Faces</c>, id for an opening,
  /// feature or entity), or its box or rect is invalid or outside the limits; the space or the source object does
  /// not exist or is removed.
  /// </exception>
  /// <exception cref="InvalidOperationException">The source object lies in another space.</exception>
  public int AddPiece(LilPieceSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    const string param = nameof(spec);
    CheckKey(spec.Key, param);
    if (spec.Variant < 0) throw new ArgumentException($"Variant {spec.Variant} is negative.", param);
    if (!CoordinateLimits.IsPositionInLimits(spec.Position))
      throw new ArgumentException($"Position {spec.Position} is not finite or outside the coordinate limits.", param);
    if (!MapRules.IsUnitRotation(spec.Rotation))
      throw new ArgumentException($"Rotation {spec.Rotation} is not a finite unit quaternion.", param);
    var scale = spec.Scale;
    if (!FloatChecks.IsFinite(scale) || scale.X <= 0 || scale.Y <= 0 || scale.Z <= 0)
      throw new ArgumentException($"Scale {scale} must be finite and above 0 on every axis.", param);
    GetLiveSpace(spec.SpaceId, param);
    CheckPieceSource(spec.Source, spec.SpaceId, param);

    var piece = new LilPiece
    {
      AssetKey = Intern(spec.Key), Variant = spec.Variant, SpaceId = spec.SpaceId, Position = spec.Position,
      Rotation = spec.Rotation, Scale = scale, Source = spec.Source,
    };
    Map.Pieces.Add(piece);
    TouchPiece(piece);
    return Map.Pieces.Count - 1;
  }

  /// <summary>Delete every piece and clear <see cref="LilMap.Realized"/>.</summary>
  public void ClearPieces()
  {
    foreach (var piece in Map.Pieces) TouchPiece(piece);
    Map.Pieces.Clear();
    Stale();
  }

  /// <summary>Set <see cref="LilMap.Realized"/>: the pieces now match the map. Called by realization when it finishes.</summary>
  public void MarkRealized() => Map.Realized = true;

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
      if (source.Id != 0) throw new ArgumentException($"A {source.Kind} source takes no id, got {source.Id}.", paramName);
      return;
    }

    var objectSpace = source.Kind switch
    {
      EnPieceSource.Opening => GetLive(Map.Openings, source.Id, "Opening", paramName).SpaceId,
      EnPieceSource.Feature => GetLive(Map.Features, source.Id, "Feature", paramName).SpaceId,
      _ => GetLive(Map.Entities, source.Id, "Entity", paramName).SpaceId,
    };
    if (objectSpace != spaceId)
      throw new InvalidOperationException($"{source.Kind} {source.Id} lies in space {objectSpace}, the piece in space {spaceId}.");
  }

  #endregion
}
