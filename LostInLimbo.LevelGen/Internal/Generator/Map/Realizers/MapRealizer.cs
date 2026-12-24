using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

/// <summary>
/// Makes the pieces a consumer draws from a map and a theme catalog: walls and slabs (<see cref="FacePieces"/>), what closes the
/// notches between them (<see cref="FillerPieces"/>), openings (<see cref="OpeningPieces"/>), stairs and ladders
/// (<see cref="FeaturePieces"/>), entities (<see cref="EntityPieces"/>), seams between different looks
/// (<see cref="SeamPieces"/>), and the rims where a wall's thickness shows
/// (<see cref="PieceHiddenSides"/>). Every piece gets its asset, materials and look from the theme of the cells around it.
/// </summary>
/// <remarks>
/// <para>
/// Incremental: only sources touching a dirty chunk (stamped after <see cref="LilMap.RealizedRevision"/>) are redone, then the map
/// is marked realized. Cells of a source: a face, those on both sides of it; an opening, those on both sides of it and of
/// the faces along its edges, and the ground below it; a feature or entity, those its fit reads, for a carried entity also its
/// root's; a notch filler or seam, its box; a piece without a source, the cell of its position. The old pieces of a redone source are deleted (with those
/// of removed spaces and gone sources) and new ones are appended, so the result is the same set of pieces as after a full
/// realization, though not in the same order.
/// </para>
/// <para>
/// Order of appended pieces: live spaces by id, each with the faces of its dirty chunks, then its notch fillers by vertex
/// (Z, Y, X), each vertex's own before those of its edges along +X, +Y and +Z; then live openings, features and entities by id;
/// then the seams; last the rims. No randomness: looks come from the areas' seeds, so the result is deterministic.
/// </para>
/// <para>
/// Whatever has no asset, or one that doesn't fit, gets a stand-in a consumer shows as an error box, never an exception.
/// </para>
/// <para>Not thread-safe. Reuse one object per map: it remembers the resolved theme paths.</para>
/// </remarks>
internal sealed class MapRealizer
{
  /// <summary>Resolves the theme paths of the catalog.</summary>
  private readonly ThemeResolver _themes;

  /// <summary>Create for a catalog.</summary>
  /// <param name="catalog">The world's catalog.</param>
  /// <param name="style">Style of the world's configuration, for its knob values; null when unknown (default values).</param>
  /// <exception cref="ArgumentNullException"><paramref name="catalog"/> is null.</exception>
  public MapRealizer(ThmCatalog catalog, CnfStyle? style = null) => _themes = ThemeResolver.ForStyle(catalog, style);

  /// <summary>Realize a map once; see <see cref="Realize(LevelMapEditor)"/>.</summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="catalog">The world's catalog.</param>
  /// <param name="style">Style of the world's configuration; null when unknown.</param>
  /// <returns>True when something was dirty and the map was realized.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="editor"/> or <paramref name="catalog"/> is null.</exception>
  public static bool Realize(LevelMapEditor editor, ThmCatalog catalog, CnfStyle? style = null) => new MapRealizer(catalog, style).Realize(editor);

  /// <summary>
  /// Redo the pieces of every source touching a dirty chunk, then mark the map realized. Does nothing (revision included) when no
  /// chunk is dirty. Not cancellable.
  /// </summary>
  /// <param name="editor">Editor of the map.</param>
  /// <returns>True when something was dirty and the map was realized.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="editor"/> is null.</exception>
  public bool Realize(LevelMapEditor editor)
  {
    if (editor is null) throw new ArgumentNullException(nameof(editor));
    var map = editor.Map;
    var dirty = new DirtyChunks(map);
    if (dirty.IsEmpty) return false;

    var context = new PieceContext(editor, _themes, dirty);
    var hidden = new PieceHiddenSides(context);
    editor.RemovePieces(piece =>
    {
      if (!IsStale(map, dirty, piece)) return false;
      hidden.AddChanged(piece);
      return true;
    });
    var firstNew = map.Pieces.Count;
    var faces = new FacePieces(context);
    var fillers = new FillerPieces(context);
    foreach (var space in map.Spaces)
    {
      if (!dirty.TryGet(space.Id, out var chunks)) continue;
      faces.Add(space, chunks);
      fillers.Add(space, chunks);
    }
    new OpeningPieces(context).Add();
    new FeaturePieces(context).Add();
    new EntityPieces(context).Add();
    new SeamPieces(context).Add();
    hidden.Update(firstNew);
    editor.MarkRealized();
    return true;
  }

  /// <summary>
  /// Whether a piece must go: its space is removed, its source is missing, gone or can't be realized, or its source touches a
  /// dirty chunk. In a space without dirty chunks only the first two are possible, so no box is computed there.
  /// </summary>
  private static bool IsStale(LilMap map, DirtyChunks dirty, LilPiece piece)
  {
    if (piece.SpaceId < 1 || piece.SpaceId > map.Spaces.Count || map.Spaces[piece.SpaceId - 1].Removed) return true;
    var isSpaceDirty = dirty.HasAny(piece.SpaceId);
    var source = piece.Source;
    switch (source.Kind)
    {
      case EnPieceSource.Faces:
        return source.Rect is not { } rect || isSpaceDirty && FacePieces.IsDirty(dirty, piece.SpaceId, rect);
      case EnPieceSource.Cells:
        return source.Box is not { } box || isSpaceDirty && dirty.Touches(piece.SpaceId, box);
      case EnPieceSource.Opening:
        return Live(map.Openings, source.Id) is not { } opening || isSpaceDirty && OpeningPieces.IsDirty(dirty, opening);
      case EnPieceSource.Feature:
        return Live(map.Features, source.Id) is not { } feature || isSpaceDirty && FeaturePieces.IsDirty(dirty, feature);
      case EnPieceSource.Entity:
        if (Live(map.Entities, source.Id) is not { } entity) return true;
        return isSpaceDirty ? EntityPieces.IsDirty(map, dirty, entity) != false : !EntityPieces.IsRealizable(map, entity, out _);
      default:
        var position = piece.Position;
        return isSpaceDirty && dirty.Touches(piece.SpaceId,
          LilBox.FromCell(new LilPoint((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), (int)MathF.Floor(position.Z))));
    }
  }

  /// <summary>The live object with an id, or null when out of range or removed.</summary>
  private static T? Live<T>(List<T> objects, int id) where T : class, IMapObject =>
    id >= 1 && id <= objects.Count && !objects[id - 1].Removed ? objects[id - 1] : null;
}
