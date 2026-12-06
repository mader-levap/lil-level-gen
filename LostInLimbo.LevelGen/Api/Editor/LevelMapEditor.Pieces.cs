using System;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Utils;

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
  /// The key is empty; the variant is negative; the position is not finite or outside the coordinate limits; the
  /// rotation is not a finite unit quaternion; a scale component is not finite or not above 0; the source kind is
  /// undefined or its shape does not match the kind (box for <c>Cells</c>, rect for <c>Faces</c>, id for an opening,
  /// feature or entity), or its box or rect is invalid or outside the limits; a finish is not in the finish table;
  /// the space or the source object does not exist or is removed.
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
    foreach (var finish in new[] { spec.Finishes.X, spec.Finishes.Y, spec.Finishes.Z })
    {
      if (finish >= Map.Finishes.Count)
        throw new ArgumentException($"Finish {finish} is not in the finish table ({Map.Finishes.Count} entries).", param);
    }
    GetLiveSpace(spec.SpaceId, param);
    CheckPieceSource(spec.Source, spec.SpaceId, param);

    var piece = new LilPiece
    {
      AssetKey = Intern(spec.Key), Variant = spec.Variant, SpaceId = spec.SpaceId, Position = spec.Position,
      Rotation = spec.Rotation, Scale = scale, Source = spec.Source, Finishes = spec.Finishes,
    };
    Map.Pieces.Add(piece);
    TouchPiece(piece);
    return Map.Pieces.Count - 1;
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
