using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme.Debug;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Placeholder;

/// <summary>
/// Simple, incremental realization: one debug piece per face with a boundary (except faces cut by an opening),
/// per opening (except holes, where the missing face is the hole) with its strip fillers (<see cref="OpeningFillers"/>),
/// per staircase and ladder, and per entity (except reservations), and notch fillers (<see cref="NotchFillers"/>)
/// closing the gaps where panels meet at grid edges and vertices. A window <see cref="EnObjectLinkKind.Joined"/> to
/// neighbors becomes the left, middle or right part of a wide window; the editor stamps both ends whenever a link
/// changes, so a joined neighbor is redone with it. Redoes only the sources touching a dirty chunk (stamped after
/// <see cref="LilMap.RealizedRevision"/>), then marks the map realized.
/// </summary>
/// <remarks>
/// <para>
/// Chunks of a source: a face, the chunk of its cell on side B; an opening, every chunk of the cells owning its faces and
/// the perpendicular faces along its four edges (<see cref="OpeningTrims.DependencyCells"/>); an entity, the cells its
/// fit reads around its footprint (<see cref="DrawnFit.DependencyCells"/>), and those around its root's when carried;
/// a feature, the cells its fit reads around its box (they hold the floors at both ends and the wall it hangs on too);
/// a cell box, its box (a notch filler's box holds the cells owning the faces it was computed from); a piece without a
/// source, the cell of its position. A source is redone when any of its chunks is dirty: its old pieces are deleted
/// (with pieces of removed spaces and gone sources) and new ones are appended, so the result is the same set of pieces
/// as a full realization, though not in the same order.
/// </para>
/// <para>
/// Order of appended pieces: live spaces by id, each with its dirty geometry chunks in key order, faces by index in
/// the chunk, then its notch fillers by vertex (Z, Y, X), each vertex's own fillers before those of its edges along
/// +X, +Y and +Z; then live openings by id, each its piece, then its strip fillers; then live features by id; then live
/// entities by id. No randomness, so the result is deterministic. Variant 0; scale 1 except openings (their rect less
/// its trims), features (their measures) and fillers.
/// </para>
/// <para>
/// Panels (faces and openings) pivot at their rect's minimum corner, with local X = U, local Z = V and local Y = the
/// face normal (thickness centered on Y = 0). Entities keep their rotation; their position moves by the shift of their
/// fit (<see cref="DrawnFit"/>), off the boundary they are mounted on and off the walls around them, since logical
/// positions lie on the grid planes. A carried entity (<see cref="LilEntity.Support"/>) takes its root's shift instead,
/// and its piece is redone when its root's is.
/// </para>
/// <para>
/// Hidden sides: at the end the sides of panels and fillers that other pieces or solid cells cover completely are marked
/// (<see cref="LilPiece.HiddenSides"/>, <see cref="PlaceholderHiddenSides"/>). That may change, and stamp, pieces beside
/// those redone.
/// </para>
/// </remarks>
internal static class MapRealizerPlaceholder
{
  /// <summary>Piece key of a doorway.</summary>
  public const string DoorKey = DebugKeys.Door;

  /// <summary>Piece key of a window joined to no neighbor (a small window).</summary>
  public const string WindowKey = DebugKeys.Window;

  /// <summary>Piece key of the minimum-U end (local −X of the panel) of a wide window: joined only toward +U.</summary>
  public const string WindowLeftKey = DebugKeys.WindowLeft;

  /// <summary>Piece key of an inner part of a wide window: joined toward both −U and +U.</summary>
  public const string WindowMiddleKey = DebugKeys.WindowMiddle;

  /// <summary>Piece key of the maximum-U end (local +X of the panel) of a wide window: joined only toward −U.</summary>
  public const string WindowRightKey = DebugKeys.WindowRight;

  /// <summary>
  /// Piece key of a notch filler whose three finishes are equal (a plain single-material box): a unit box from its pivot
  /// (0, 0, 0)–(1, 1, 1), scaled to the filler's size, no rotation; colored by <see cref="LilPiece.Finishes"/>;
  /// source <see cref="EnPieceSource.Cells"/>, or <see cref="EnPieceSource.Opening"/> for an opening's strip fillers.
  /// </summary>
  public const string FillerKey = DebugKeys.Filler;

  /// <summary>
  /// Piece key of a notch filler whose finishes differ between axes: as <see cref="FillerKey"/>, but each pair of sides
  /// takes its own finish (<see cref="LilPieceFinishes.X"/> for the sides perpendicular to X, and so on).
  /// </summary>
  public const string Filler3Key = "debug.geo.filler3";

  /// <summary>
  /// Prefix of a staircase's piece key, followed by its shape in lower case (<c>debug.feat.stairs.straight</c>). Pivot at
  /// the middle of the near end's bottom edge, on the lower floor's top; local +Y along the climb; scale (width,
  /// length, rise), so the steps fill the scaled unit box. The width is its outer box's (<see cref="LilFeature.OuterMin"/>);
  /// where that box reaches into the walls beside it, the piece keeps its width and moves off them
  /// (<see cref="DrawnFit"/>). Source <see cref="EnPieceSource.Feature"/>. None without a floor at either end.
  /// </summary>
  public const string StairsKeyPrefix = DebugKeys.StairsPrefix;

  /// <summary>
  /// Piece key of a ladder. Pivot at the bottom middle of its outer box's side at the wall, on the wall's surface (of the
  /// minimum Y side when free-standing), on the floor's top; local +Y away from the wall; scale (width along the wall,
  /// depth, height up to the floor above its box), in meters, width and depth of its outer box
  /// (<see cref="LilFeature.OuterMin"/>), so its rails reach through a hole. Source
  /// <see cref="EnPieceSource.Feature"/>. Without a floor below or above, the box's planes stand in.
  /// </summary>
  public const string LadderKey = DebugKeys.Ladder;

  /// <summary>Piece key of a staircase of a shape: <see cref="StairsKeyPrefix"/> and the shape in lower case.</summary>
  /// <param name="shape">A staircase shape.</param>
  /// <returns>The key.</returns>
  internal static string StairsKey(EnFeatureShape shape) => StairsKeyPrefix + shape.ToString().ToLowerInvariant();

  /// <summary>
  /// Intern the realizer's own piece keys (doorway, window parts, fillers, staircase shapes, ladder). The map generator
  /// calls it when it starts a map, so the string table does not depend on where generation stops to realize. Idempotent.
  /// </summary>
  /// <param name="editor">Editor of the map.</param>
  /// <exception cref="ArgumentNullException"><paramref name="editor"/> is null.</exception>
  public static void InternKeys(LevelMapEditor editor)
  {
    if (editor is null) throw new ArgumentNullException(nameof(editor));
    editor.Intern(DoorKey);
    editor.Intern(WindowKey);
    editor.Intern(WindowLeftKey);
    editor.Intern(WindowMiddleKey);
    editor.Intern(WindowRightKey);
    editor.Intern(FillerKey);
    editor.Intern(Filler3Key);
    foreach (var shape in new[] { EnFeatureShape.Straight, EnFeatureShape.UTurn, EnFeatureShape.Spiral }) editor.Intern(StairsKey(shape));
    editor.Intern(LadderKey);
  }

  /// <summary>
  /// Redo the pieces of every source touching a dirty chunk, then mark the map realized. Does nothing (revision
  /// included) when no chunk is dirty. Not cancellable.
  /// </summary>
  /// <param name="editor">Editor of the map.</param>
  /// <returns>True when something was dirty and the map was realized.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="editor"/> is null.</exception>
  /// <exception cref="InvalidOperationException">An opening has a kind other than Doorway, Window or Hole.</exception>
  public static bool Realize(LevelMapEditor editor)
  {
    if (editor is null) throw new ArgumentNullException(nameof(editor));
    var map = editor.Map;
    var dirty = DirtyChunks(map);
    if (dirty.Count == 0) return false;

    var hidden = new PlaceholderHiddenSides(editor);
    foreach (var (spaceId, chunks) in dirty) hidden.AddChanged(spaceId, chunks.Ordered);
    editor.RemovePieces(piece =>
    {
      if (!IsStale(map, dirty, piece)) return false;
      hidden.AddChanged(piece);
      return true;
    });
    var firstNew = map.Pieces.Count;
    var joined = JoinedSides(map);
    var candidates = new FillerCandidates();
    var fillerKeys = new FillerKeyIds(editor);
    foreach (var space in map.Spaces)
    {
      if (!dirty.TryGetValue(space.Id, out var chunks)) continue;
      AddFacePieces(editor, space, chunks.Ordered);
      AddFillerPieces(editor, space, dirty, candidates, fillerKeys);
    }
    foreach (var opening in map.Openings)
      if (!opening.Removed && Touches(dirty, opening.SpaceId, OpeningDependencyCells(opening))) AddOpeningPiece(editor, opening, joined, fillerKeys);
    foreach (var feature in map.Features)
      if (!feature.Removed && Touches(dirty, feature.SpaceId, FeatureDependencyCells(feature))) AddFeaturePiece(editor, feature);
    // A space without dirty chunks has nothing to redo; test that before computing a footprint.
    foreach (var entity in map.Entities)
    {
      if (entity.Removed || entity.Kind == EnEntityKind.Reserve || !dirty.ContainsKey(entity.SpaceId)) continue;
      if (TouchesEntity(map, dirty, entity) == true) AddEntityPiece(editor, entity);
    }
    hidden.Update(firstNew);
    editor.MarkRealized();
    return true;
  }

  /// <summary>Dirty chunks of every live space with any, by space id: chunks stamped after the realized revision.</summary>
  private static Dictionary<int, DirtySet> DirtyChunks(LilMap map)
  {
    var dirty = new Dictionary<int, DirtySet>();
    foreach (var space in map.Spaces)
    {
      if (space.Removed) continue;
      var chunks = space.ChunksChangedSince(map.RealizedRevision);
      if (chunks.Count > 0) dirty.Add(space.Id, new DirtySet(chunks, new HashSet<LilPoint>(chunks)));
    }
    return dirty;
  }

  /// <summary>Dirty chunks of one space: in key order (for output order) and as a set (for lookups only).</summary>
  private readonly record struct DirtySet(IReadOnlyList<LilPoint> Ordered, HashSet<LilPoint> Lookup);

  /// <summary>
  /// Whether a box of cells in a space reaches a dirty chunk. Walks the chunk keys of the box (the same keys as
  /// <see cref="ChunkAddressing.ChunkParts"/>) without allocating; most boxes lie in one chunk.
  /// </summary>
  private static bool Touches(Dictionary<int, DirtySet> dirty, int spaceId, LilBox cells)
  {
    if (!dirty.TryGetValue(spaceId, out var chunks)) return false;
    var max = cells.Max; // exclusive
    var keyMin = ChunkAddressing.ChunkKeyOf(cells.Min);
    var keyMax = ChunkAddressing.ChunkKeyOf(new LilPoint(max.X - 1, max.Y - 1, max.Z - 1));
    for (var kz = keyMin.Z; kz <= keyMax.Z; kz++)
    for (var ky = keyMin.Y; ky <= keyMax.Y; ky++)
    for (var kx = keyMin.X; kx <= keyMax.X; kx++)
    {
      if (chunks.Lookup.Contains(new LilPoint(kx, ky, kz))) return true;
    }
    return false;
  }

  /// <summary>
  /// Whether a piece must go: its space is removed, its source is missing, gone or can't be realized, or its source
  /// touches a dirty chunk. In a space without dirty chunks only the first two are possible, so no box is computed there.
  /// </summary>
  private static bool IsStale(LilMap map, Dictionary<int, DirtySet> dirty, LilPiece piece)
  {
    if (piece.SpaceId < 1 || piece.SpaceId > map.Spaces.Count || map.Spaces[piece.SpaceId - 1].Removed) return true;
    var spaceDirty = dirty.ContainsKey(piece.SpaceId);
    var source = piece.Source;
    switch (source.Kind)
    {
      case EnPieceSource.Faces:
        if (source.Rect is not { } rect) return true;
        return spaceDirty && Touches(dirty, piece.SpaceId, rect.GetCells(EnFaceSide.B));
      case EnPieceSource.Cells:
        if (source.Box is not { } box) return true;
        return spaceDirty && Touches(dirty, piece.SpaceId, box);
      case EnPieceSource.Opening:
        if (Live(map.Openings, source.Id) is not { } opening) return true;
        return spaceDirty && Touches(dirty, piece.SpaceId, OpeningDependencyCells(opening));
      case EnPieceSource.Feature:
        if (Live(map.Features, source.Id) is not { } feature) return true;
        return spaceDirty && Touches(dirty, piece.SpaceId, FeatureDependencyCells(feature));
      case EnPieceSource.Entity:
        if (Live(map.Entities, source.Id) is not { } entity) return true;
        if (!spaceDirty) return !IsRealizable(map, entity, out _);
        return TouchesEntity(map, dirty, entity) != false;
      default:
        var position = piece.Position;
        return spaceDirty && Touches(dirty, piece.SpaceId,
          LilBox.FromCell(new LilPoint((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), (int)MathF.Floor(position.Z))));
    }
  }

  /// <summary>
  /// Whether an entity's piece must be redone: a dirty chunk touches the cells its fit reads or, for a carried
  /// entity, those its root's fit reads (its piece takes the root's offset). Null when the entity can't be realized.
  /// </summary>
  private static bool? TouchesEntity(LilMap map, Dictionary<int, DirtySet> dirty, LilEntity entity)
  {
    if (!IsRealizable(map, entity, out var root)) return null;
    if (Touches(dirty, entity.SpaceId, DrawnFit.DependencyCells(EntityFootprint.Cells(entity, map.EntityTypes[entity.Type])))) return true;
    return root.Id != entity.Id && Touches(dirty, root.SpaceId, DrawnFit.DependencyCells(EntityFootprint.Cells(root, map.EntityTypes[root.Type])));
  }

  /// <summary>
  /// Whether an entity can be realized: its type and footprint are sound, and so are its root's (itself on the grid;
  /// for a carried entity, the entity on the grid at the bottom of its chain, which must be live).
  /// </summary>
  private static bool IsRealizable(LilMap map, LilEntity entity, out LilEntity root)
  {
    root = entity;
    if (!HasSoundFootprint(map, entity)) return false;
    if (entity.Support == 0) return true;
    if (StackingRules.RootOf(map, entity) is not { } found || found.SpaceId != entity.SpaceId || !HasSoundFootprint(map, found)) return false;
    root = found;
    return true;
  }

  /// <summary>Whether an entity's type index is valid and its footprint can be computed.</summary>
  private static bool HasSoundFootprint(LilMap map, LilEntity entity) =>
    entity.Type >= 1 && entity.Type < map.EntityTypes.Count && EntityFootprint.CanCompute(entity, map.EntityTypes[entity.Type]);

  /// <summary>The live object with an id, or null when out of range or removed.</summary>
  private static T? Live<T>(List<T> objects, int id) where T : class, IMapObject =>
    id >= 1 && id <= objects.Count && !objects[id - 1].Removed ? objects[id - 1] : null;

  /// <summary>Cells owning every face an opening's piece reads: its own and those along its edges (see <see cref="OpeningTrims"/>).</summary>
  private static LilBox OpeningDependencyCells(LilOpening opening) => OpeningTrims.DependencyCells(opening.Rect);

  /// <summary>
  /// Cells owning every wall and floor a feature's piece reads: those of its fit, which hold the floors at its ends too
  /// (at most one cell outside its box, see <see cref="StairRules.Ends"/> and <see cref="StairRules.FloorTop"/>).
  /// </summary>
  private static LilBox FeatureDependencyCells(LilFeature feature) => DrawnFit.DependencyCells(feature.Box);

  /// <summary>
  /// Rotation of a panel on a plane with the normal: maps local X onto U and local Z onto V
  /// (<see cref="FaceAddressing.GetU"/>, <see cref="FaceAddressing.GetV"/>).
  /// </summary>
  /// <param name="normal">Plane normal.</param>
  /// <returns>Identity for Y, +90° about Z for X, −90° about X for Z.</returns>
  internal static Quaternion PanelRotation(EnDimension normal) => normal switch
  {
    EnDimension.X or EnDimension.Y or EnDimension.Z => PanelRotations[(int)normal],
    _ => throw new ArgumentOutOfRangeException(nameof(normal), normal, "Not a plane normal."),
  };

  /// <summary>Panel rotations by normal axis index (see <see cref="PanelRotation"/>), computed once.</summary>
  private static readonly Quaternion[] PanelRotations =
  [
    Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2),
    Quaternion.Identity,
    Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2),
  ];

  /// <summary>One piece per face with a boundary and no opening, in the given chunks (in their order).</summary>
  private static void AddFacePieces(LevelMapEditor editor, LilSpace space, IReadOnlyList<LilPoint> chunks)
  {
    var map = editor.Map;
    foreach (var key in chunks)
    {
      if (!space.Geometry.TryGet(key, out var chunk)) continue;
      for (var index = 0; index < chunk.Faces.Length; index++)
      {
        var face = chunk.Faces[index];
        if (face.BoundaryType == 0 || face.Opening != 0) continue;
        var faceRef = chunk.FaceRefAt(index);
        var cell = faceRef.Cell;
        editor.AddPiece(map.BoundaryTypes[face.BoundaryType].Key, space.Id, new Vector3(cell.X, cell.Y, cell.Z),
          PanelRotations[(int)faceRef.Axis], Vector3.One, new LilPieceSource(EnPieceSource.Faces, null, LilFaceRect.FromFace(faceRef), 0),
          default);
      }
    }
  }

  /// <summary>
  /// Notch fillers of every grid vertex and edge that depend on a dirty chunk of the space. Candidates are the corners of
  /// the faces with a boundary in the dirty chunks and their neighboring chunks (a filler needs faces, and every face
  /// around a vertex has it as a corner), visited in (Z, Y, X) order.
  /// </summary>
  private static void AddFillerPieces(LevelMapEditor editor, LilSpace space, Dictionary<int, DirtySet> dirty, FillerCandidates candidates,
    FillerKeyIds keys)
  {
    // Adding pieces leaves the geometry untouched, so one reader serves the whole pass.
    var faces = space.CreateAccessor();
    candidates.Collect(space, dirty[space.Id]);
    var chunks = candidates.Chunks;
    // Chunks are in (Z, Y, X) key order; a global (Z, Y, X) walk takes, per chunk layer and local z, each chunk row
    // and local y in turn, then the chunks of that row side by side.
    for (var layer = 0; layer < chunks.Count;)
    {
      var layerEnd = layer;
      while (layerEnd < chunks.Count && chunks[layerEnd].Key.Z == chunks[layer].Key.Z) layerEnd++;
      for (var localZ = 0; localZ < ChunkAddressing.ChunkSizeZ; localZ++)
      {
        for (var row = layer; row < layerEnd;)
        {
          var rowEnd = row;
          while (rowEnd < layerEnd && chunks[rowEnd].Key.Y == chunks[row].Key.Y) rowEnd++;
          for (var localY = 0; localY < ChunkAddressing.ChunkSizeY; localY++)
          {
            for (var at = row; at < rowEnd; at++)
            {
              var chunk = chunks[at];
              var bits = chunk.RowBits(localY, localZ);
              if (bits == 0) continue;
              var origin = ChunkAddressing.OriginOf(chunk.Key);
              for (var localX = 0; localX < ChunkAddressing.ChunkSizeX; localX++)
              {
                if ((bits & (1UL << localX)) == 0) continue;
                var vertex = new LilPoint(origin.X + localX, origin.Y + localY, origin.Z + localZ);
                AddVertexFillers(editor, ref faces, keys, space.Id, dirty, vertex, chunk.Dirty);
              }
            }
          }
          row = rowEnd;
        }
      }
      layer = layerEnd;
    }
  }

  /// <summary>
  /// Fillers of a vertex and of its edges along +X, +Y and +Z whose cells (<see cref="NotchFiller.Cells"/>) reach a dirty
  /// chunk: exactly those whose pieces <see cref="IsStale"/> removed, and new ones. Each of those boxes holds the
  /// vertex's own cell, so when its chunk is dirty (<paramref name="ownChunkDirty"/>) all of them do.
  /// </summary>
  private static void AddVertexFillers(LevelMapEditor editor, ref SpaceAccessor faces, FillerKeyIds keys, int spaceId,
    Dictionary<int, DirtySet> dirty, LilPoint vertex, bool ownChunkDirty)
  {
    var map = editor.Map;
    if (ownChunkDirty || Touches(dirty, spaceId, NotchFillers.VertexSearchCells(vertex)))
      AddFillers(editor, keys, spaceId, NotchFillers.ForVertex(map, ref faces, vertex), dirty, ownChunkDirty);
    // The largest possible box is known up front, so edges away from dirty chunks are skipped before any face is read.
    foreach (var axis in NotchFillers.Axes)
    {
      if (ownChunkDirty || Touches(dirty, spaceId, NotchFillers.EdgeSearchCells(vertex, axis)))
        AddFillers(editor, keys, spaceId, NotchFillers.ForEdge(map, ref faces, vertex, axis), dirty, ownChunkDirty);
    }
  }

  /// <summary>
  /// Candidate vertices of notch fillers in one space: the corners of every face with a boundary in the dirty chunks and
  /// their 26 neighboring chunks, as one bitmap per chunk (a vertex belongs to the chunk of the cell it is the minimum
  /// corner of, bit <see cref="ChunkAddressing.LocalIndex(LilPoint)"/>). Reused across the spaces of one realization.
  /// </summary>
  private sealed class FillerCandidates
  {
    /// <summary>Bits per bitmap word.</summary>
    private const int WordBits = 64;

    /// <summary>Words per chunk bitmap: one bit per cell.</summary>
    private const int WordsPerChunk = ChunkAddressing.CellsPerChunk / WordBits;

    /// <summary>Bitmaps by chunk key.</summary>
    private readonly Dictionary<LilPoint, ulong[]> _bits = new();

    /// <summary>Cleared bitmaps of earlier spaces, for reuse.</summary>
    private readonly Stack<ulong[]> _spare = new();

    /// <summary>Chunks whose faces are scanned: the dirty ones and their neighbors.</summary>
    private readonly HashSet<LilPoint> _scanned = new();

    /// <summary>Key of the bitmap last marked (most corners fall in the same chunk as the one before).</summary>
    private LilPoint _lastKey;

    /// <summary>Bitmap last marked; null after clearing.</summary>
    private ulong[]? _lastBits;

    /// <summary>Chunks with candidates, in (Z, Y, X) key order.</summary>
    public List<CandidateChunk> Chunks { get; } = new();

    /// <summary>Replace the candidates with those of a space's dirty chunks.</summary>
    public void Collect(LilSpace space, DirtySet dirty)
    {
      Clear();
      foreach (var key in dirty.Ordered)
      {
        for (var dz = -1; dz <= 1; dz++)
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
          _scanned.Add(new LilPoint(key.X + dx, key.Y + dy, key.Z + dz));
      }
      foreach (var key in _scanned)
      {
        if (space.Geometry.TryGet(key, out var chunk)) MarkCorners(chunk);
      }
      foreach (var entry in _bits) Chunks.Add(new CandidateChunk(entry.Key, entry.Value, dirty.Lookup.Contains(entry.Key)));
      Chunks.Sort(static (left, right) => ChunkAddressing.KeyComparer.Compare(left.Key, right.Key));
    }

    /// <summary>
    /// Mark the 4 corners of every face with a boundary in a chunk. A filler always has a face with its vertex as a
    /// corner, but along a gap in a slab (<see cref="MissingBlocks"/>) that may be the wall's alone, and along one in a wall
    /// (<see cref="GapRuns"/>) the slab's, so no axis can be skipped.
    /// </summary>
    private void MarkCorners(LilGeometryChunk chunk)
    {
      var faces = chunk.Faces;
      for (var cellIndex = 0; cellIndex < ChunkAddressing.CellsPerChunk; cellIndex++)
      {
        var faceIndex = cellIndex * ChunkAddressing.FacesPerCell;
        var x = faces[faceIndex + (int)EnDimension.X].BoundaryType != 0;
        var (y, z) = (faces[faceIndex + (int)EnDimension.Y].BoundaryType != 0, faces[faceIndex + (int)EnDimension.Z].BoundaryType != 0);
        if (!x && !y && !z) continue;
        var cell = ChunkAddressing.CellAt(chunk.Origin, cellIndex);
        // A face ⊥ an axis has its corners at the cell, moved by 0 or 1 along both other axes.
        if (x) MarkFace(cell, 0, 1, 1);
        if (y) MarkFace(cell, 1, 0, 1);
        if (z) MarkFace(cell, 1, 1, 0);
      }
    }

    /// <summary>Mark the corners of a face of a cell: the cell moved by 0 or 1 along each axis whose step is 1.</summary>
    private void MarkFace(LilPoint cell, int stepX, int stepY, int stepZ)
    {
      for (var dz = 0; dz <= stepZ; dz++)
      for (var dy = 0; dy <= stepY; dy++)
      for (var dx = 0; dx <= stepX; dx++)
        Mark(new LilPoint(cell.X + dx, cell.Y + dy, cell.Z + dz));
    }

    /// <summary>Mark a vertex.</summary>
    private void Mark(LilPoint vertex)
    {
      var key = ChunkAddressing.ChunkKeyOf(vertex);
      if (_lastBits is null || key != _lastKey)
      {
        if (!_bits.TryGetValue(key, out var bits))
        {
          bits = _spare.Count > 0 ? _spare.Pop() : new ulong[WordsPerChunk];
          _bits.Add(key, bits);
        }
        (_lastKey, _lastBits) = (key, bits);
      }
      var index = ChunkAddressing.LocalIndex(vertex);
      _lastBits[index / WordBits] |= 1UL << (index % WordBits);
    }

    /// <summary>Forget every candidate, keeping the bitmaps for reuse.</summary>
    private void Clear()
    {
      foreach (var bits in _bits.Values)
      {
        Array.Clear(bits, 0, bits.Length);
        _spare.Push(bits);
      }
      _bits.Clear();
      _scanned.Clear();
      Chunks.Clear();
      _lastBits = null;
    }
  }

  /// <summary>A chunk's candidate bitmap.</summary>
  /// <param name="Key">The chunk key.</param>
  /// <param name="Bits">One bit per vertex, by local index.</param>
  /// <param name="Dirty">Whether the chunk itself is dirty.</param>
  private readonly record struct CandidateChunk(LilPoint Key, ulong[] Bits, bool Dirty)
  {
    /// <summary>Bits per bitmap word.</summary>
    private const int WordBits = 64;

    /// <summary>Mask of the bits of one X row.</summary>
    private const ulong RowMask = (1UL << ChunkAddressing.ChunkSizeX) - 1;

    /// <summary>The bits of the X row at local y and z, bit n for local x = n (a row never spans two words).</summary>
    public ulong RowBits(int localY, int localZ)
    {
      var index = ChunkAddressing.LocalIndex(0, localY, localZ);
      return (Bits[index / WordBits] >> (index % WordBits)) & RowMask;
    }
  }

  /// <summary>
  /// One piece per filler whose cells reach a dirty chunk (all of them when <paramref name="allDirty"/>):
  /// <see cref="FillerKey"/> when its three finishes are equal, else <see cref="Filler3Key"/>.
  /// </summary>
  private static void AddFillers(LevelMapEditor editor, FillerKeyIds keys, int spaceId, IReadOnlyList<NotchFiller> fillers,
    Dictionary<int, DirtySet> dirty, bool allDirty)
  {
    for (var index = 0; index < fillers.Count; index++)
    {
      var filler = fillers[index];
      if (!allDirty && !Touches(dirty, spaceId, filler.Cells)) continue;
      editor.AddPiece(keys.Of(filler.Finishes), spaceId, filler.Min, Quaternion.Identity, filler.Max - filler.Min,
        new LilPieceSource(EnPieceSource.Cells, filler.Cells, null, 0), filler.Finishes);
    }
  }

  /// <summary>
  /// String ids of the filler keys (<see cref="FillerKeyOf"/>), interned on first use, so the string table grows as if
  /// each piece interned its key.
  /// </summary>
  private sealed class FillerKeyIds(LevelMapEditor editor)
  {
    /// <summary>Id of <see cref="FillerKey"/>; −1 until used.</summary>
    private int _plain = -1;

    /// <summary>Id of <see cref="Filler3Key"/>; −1 until used.</summary>
    private int _three = -1;

    /// <summary>The key id for a filler's finishes.</summary>
    public int Of(LilPieceFinishes finishes)
    {
      if (ReferenceEquals(FillerKeyOf(finishes), FillerKey)) return _plain >= 0 ? _plain : _plain = editor.Intern(FillerKey);
      return _three >= 0 ? _three : _three = editor.Intern(Filler3Key);
    }
  }

  /// <summary>The filler key for its finishes: <see cref="FillerKey"/> when all three are equal, else <see cref="Filler3Key"/>.</summary>
  internal static string FillerKeyOf(LilPieceFinishes finishes) =>
    finishes.X == finishes.Y && finishes.Y == finishes.Z ? FillerKey : Filler3Key;

  /// <summary>
  /// For every live opening with a live, sound <see cref="EnObjectLinkKind.Joined"/> link: whether it is joined to a
  /// neighbor on its minimum-U side and on its maximum-U side. Openings with no such link are absent.
  /// </summary>
  private static Dictionary<int, (bool Min, bool Max)> JoinedSides(LilMap map)
  {
    var sides = new Dictionary<int, (bool Min, bool Max)>();
    foreach (var link in MapObjects.Live(map.ObjectLinks))
    {
      if (link.Kind != EnObjectLinkKind.Joined) continue;
      if (ObjectLinkRules.GetLive(map, link.A) is not LilOpening a || ObjectLinkRules.GetLive(map, link.B) is not LilOpening b) continue;
      if (ObjectLinkRules.JoinedProblem(a, b) is not null) continue;
      var (low, high) = a.Rect.MinU < b.Rect.MinU ? (a, b) : (b, a);
      sides[low.Id] = (sides.TryGetValue(low.Id, out var lowSides) && lowSides.Min, true);
      sides[high.Id] = (true, sides.TryGetValue(high.Id, out var highSides) && highSides.Max);
    }
    return sides;
  }

  /// <summary>The window piece key for the joined sides of a window (see <see cref="JoinedSides"/>).</summary>
  internal static string WindowPartKey(bool joinedMin, bool joinedMax) => (joinedMin, joinedMax) switch
  {
    (false, false) => WindowKey,
    (false, true) => WindowLeftKey,
    (true, true) => WindowMiddleKey,
    _ => WindowRightKey,
  };

  /// <summary>
  /// One piece for an opening, stretched over its rect less the strips perpendicular boundaries cover
  /// (<see cref="OpeningTrims"/>): the pivot moves in by the minimum-U and minimum-V trims, and the scale shrinks by
  /// both trims of each axis. A doorway keeps its bottom on the floor plane (its threshold handles the floor slab). A
  /// window joined to neighbors is a part of a wide window (<see cref="WindowPartKey"/>); other kinds ignore links.
  /// Then its strip fillers (<see cref="OpeningFillers"/>), closing what the trims leave open on a side no
  /// perpendicular panel covers: filler keys as notch fillers have, source the opening.
  /// </summary>
  private static void AddOpeningPiece(LevelMapEditor editor, LilOpening opening, Dictionary<int, (bool Min, bool Max)> joined,
    FillerKeyIds fillerKeys)
  {
    var key = opening.Kind switch
    {
      EnOpeningKind.Doorway => DoorKey,
      EnOpeningKind.Window => joined.TryGetValue(opening.Id, out var sides) ? WindowPartKey(sides.Min, sides.Max) : WindowKey,
      EnOpeningKind.Hole => null,
      _ => throw new InvalidOperationException(
        $"Opening {opening.Id} has kind {opening.Kind}; the placeholder realizer handles only doorways, windows and holes."),
    };
    if (key is null) return; // a hole is the missing face
    var map = editor.Map;
    var rect = opening.Rect;
    var faces = map.Spaces[opening.SpaceId - 1].CreateAccessor();
    var trim = OpeningTrims.Of(map, ref faces, rect);
    if (opening.Kind == EnOpeningKind.Doorway) trim = trim with { MinV = 0 };
    var corner = FaceAddressing.ToPoint(rect.Axis, rect.Plane, rect.MinU, rect.MinV);
    var position = new Vector3(corner.X, corner.Y, corner.Z) + UnitVector(rect.Axis.GetU()) * trim.MinU + UnitVector(rect.Axis.GetV()) * trim.MinV;
    var scale = new Vector3(rect.SizeU - trim.MinU - trim.MaxU, 1, rect.SizeV - trim.MinV - trim.MaxV);
    var source = new LilPieceSource(EnPieceSource.Opening, null, null, opening.Id);
    editor.AddPiece(editor.Intern(key), opening.SpaceId, position, PanelRotation(rect.Axis), scale, source, default);
    foreach (var filler in OpeningFillers.For(map, ref faces, opening, trim))
      editor.AddPiece(fillerKeys.Of(filler.Finishes), opening.SpaceId, filler.Min, Quaternion.Identity, filler.Max - filler.Min, source,
        filler.Finishes);
  }

  /// <summary>Unit vector along an axis.</summary>
  private static Vector3 UnitVector(EnDimension axis) => axis switch
  {
    EnDimension.X => Vector3.UnitX,
    EnDimension.Y => Vector3.UnitY,
    EnDimension.Z => Vector3.UnitZ,
    _ => throw new ArgumentOutOfRangeException(nameof(axis), axis, "Not an axis."),
  };

  /// <summary>One piece for a live staircase (when both its floors exist) or ladder; other kinds get none.</summary>
  private static void AddFeaturePiece(LevelMapEditor editor, LilFeature feature)
  {
    var map = editor.Map;
    if (feature.Kind == EnFeatureKind.Stairs && feature.Direction is { } direction && direction.IsCardinal()
        && feature.Shape != EnFeatureShape.None && StairRules.Rise(map, feature) is { } rise)
    {
      var space = map.Spaces[feature.SpaceId - 1];
      var (lower, _) = StairRules.Ends(feature.Box, direction, feature.Shape);
      var (length, _) = StairRules.Extents(feature.Box, direction);
      var (dx, dy) = direction.GetOffset();
      // As wide as its outer box, fitted across its direction between the walls beside it (DrawnFit).
      var (drawnMin, drawnMax) = DrawnFit.DrawnBox(map, feature);
      var width = dx != 0 ? drawnMax.Y - drawnMin.Y : drawnMax.X - drawnMin.X;
      // The near end's outer edge, across the middle of the width, at the lower floor's top.
      var bottom = StairRules.FloorTop(map, space, lower.Min) ?? lower.Min.Z;
      var x = dx != 0 ? (dx > 0 ? lower.Min.X : lower.Max.X) : (drawnMin.X + drawnMax.X) / 2;
      var y = dy != 0 ? (dy > 0 ? lower.Min.Y : lower.Max.Y) : (drawnMin.Y + drawnMax.Y) / 2;
      editor.AddPiece(editor.Intern(StairsKey(feature.Shape)), feature.SpaceId, new Vector3(x, y, bottom), MapRules.YawToward(direction),
        new Vector3(width, length, rise), new LilPieceSource(EnPieceSource.Feature, null, null, feature.Id), default);
    }
    else if (feature.Kind == EnFeatureKind.Ladder)
    {
      AddLadderPiece(editor, feature);
    }
  }

  /// <summary>One piece for a ladder (see <see cref="LadderKey"/>).</summary>
  private static void AddLadderPiece(LevelMapEditor editor, LilFeature feature)
  {
    var map = editor.Map;
    var space = map.Spaces[feature.SpaceId - 1];
    var box = feature.Box;
    var cell = box.Min;
    var bottom = StairRules.FloorTop(map, space, cell) ?? box.Min.Z;
    var top = StairRules.FloorTop(map, space, new LilPoint(cell.X, cell.Y, box.Max.Z)) ?? box.Max.Z;
    var (drawnMin, drawnMax) = DrawnFit.DrawnBox(map, feature);
    var size = drawnMax - drawnMin;
    var position = ((drawnMin + drawnMax) / 2) with { Z = bottom };
    var rotation = Quaternion.Identity;
    if (feature.Mount.IsWall())
    {
      // On the wall's surface: a ladder that fills its box isn't moved off the wall by its fit, but its piece is.
      var outward = DrawnFit.Outward(feature.Mount);
      var axis = DrawnFit.MountAxis(feature.Mount);
      float plane = DrawnFit.IsPositive(feature.Mount) ? DrawnFit.Get(box.Max, axis) : DrawnFit.Get(box.Min, axis);
      position = DrawnFit.With(position, axis, plane + DrawnFit.Get(DrawnFit.MountShift(map, feature), axis));
      rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(outward.X, -outward.Y));
      if (axis == EnDimension.X) size = new Vector3(size.Y, size.X, size.Z);
    }
    else
    {
      position = position with { Y = drawnMin.Y };
    }
    editor.AddPiece(editor.Intern(LadderKey), feature.SpaceId, position, rotation, new Vector3(size.X, size.Y, top - bottom),
      new LilPieceSource(EnPieceSource.Feature, null, null, feature.Id), default);
  }

  /// <summary>
  /// One piece for a realizable entity, drawn where <see cref="DrawnFit"/> puts it; a carried entity takes its root's
  /// shift, so it moves with what it stands on.
  /// </summary>
  private static void AddEntityPiece(LevelMapEditor editor, LilEntity entity)
  {
    var map = editor.Map;
    IsRealizable(map, entity, out var root);
    var shift = DrawnFit.Of(map, root).Shift;
    editor.AddPiece(map.EntityTypes[entity.Type].Key, entity.SpaceId, entity.Position + shift, entity.Rotation,
      Vector3.One, new LilPieceSource(EnPieceSource.Entity, null, null, entity.Id), default);
  }
}
