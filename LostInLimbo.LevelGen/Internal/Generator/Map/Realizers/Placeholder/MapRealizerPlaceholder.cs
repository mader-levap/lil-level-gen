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

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Placeholder;

/// <summary>
/// Simple, incremental realization: one debug piece per face with a boundary (except faces cut by an opening),
/// per opening and per entity (except reservations), and notch fillers (<see cref="NotchFillers"/>) closing the gaps
/// where panels meet at grid edges and vertices. A window <see cref="EnObjectLinkKind.Joined"/> to neighbours
/// becomes the left, middle or right part of a wide window; the editor stamps both ends whenever a link changes, so a
/// joined neighbour is redone with it. Redoes only the sources touching a dirty chunk (stamped after
/// <see cref="LilMap.RealizedRevision"/>), then marks the map realized.
/// </summary>
/// <remarks>
/// <para>
/// Chunks of a source: a face, the chunk of its cell on side B; an opening, every chunk of its faces; an entity, its
/// footprint grown by one cell towards +X, +Y and +Z (its offset reads boundaries on faces owned by those cells);
/// a cell box or feature, its box (a notch filler's box holds the cells owning the faces it was computed from); a piece
/// without a source, the cell of its position. A source is redone when any of
/// its chunks is dirty: its old pieces are deleted (with pieces of removed spaces and gone sources) and new ones are
/// appended, so the result is the same set of pieces as a full realization, though not in the same order.
/// </para>
/// <para>
/// Order of appended pieces: live spaces by id, each with its dirty geometry chunks in key order, faces by index in
/// the chunk, then its notch fillers by vertex (Z, Y, X), each vertex's own fillers before those of its edges along
/// +X, +Y and +Z; then live openings by id; then live entities by id. No randomness, so the result is deterministic.
/// Variant 0; scale 1 except openings and fillers.
/// </para>
/// <para>
/// Panels (faces and openings) pivot at their rect's minimum corner, with local X = U, local Z = V and local Y = the
/// face normal (thickness centred on Y = 0). Entities keep their rotation; their position moves away from the
/// boundary they are mounted on, and (for <see cref="EnOccupancy.Body"/> types) from every boundary their box
/// touches, by half that boundary's thickness, since logical positions lie on the grid planes.
/// </para>
/// </remarks>
internal static class MapRealizerPlaceholder
{
  /// <summary>Piece key of a doorway.</summary>
  public const string DoorKey = "debug.geo.door";

  /// <summary>Piece key of a window joined to no neighbour (a small window).</summary>
  public const string WindowKey = "debug.geo.window";

  /// <summary>Piece key of the minimum-U end (local −X of the panel) of a wide window: joined only towards +U.</summary>
  public const string WindowLeftKey = "debug.geo.window.left";

  /// <summary>Piece key of an inner part of a wide window: joined towards both −U and +U.</summary>
  public const string WindowMiddleKey = "debug.geo.window.middle";

  /// <summary>Piece key of the maximum-U end (local +X of the panel) of a wide window: joined only towards −U.</summary>
  public const string WindowRightKey = "debug.geo.window.right";

  /// <summary>
  /// Piece key of a notch filler whose three finishes are equal (a plain single-material box): a unit box from its pivot
  /// (0, 0, 0)–(1, 1, 1), scaled to the filler's size, no rotation; coloured by <see cref="LilPiece.Finishes"/>;
  /// source <see cref="EnPieceSource.Cells"/>.
  /// </summary>
  public const string FillerKey = "debug.geo.filler";

  /// <summary>
  /// Piece key of a notch filler whose finishes differ between axes: as <see cref="FillerKey"/>, but each pair of sides
  /// takes its own finish (<see cref="LilPieceFinishes.X"/> for the sides perpendicular to X, and so on).
  /// </summary>
  public const string Filler3Key = "debug.geo.filler3";

  /// <summary>The six cell faces, in <see cref="EnMount"/> order.</summary>
  private static readonly EnMount[] Directions =
    [EnMount.Floor, EnMount.Ceiling, EnMount.XMinus, EnMount.XPlus, EnMount.YMinus, EnMount.YPlus];

  /// <summary>
  /// Intern the realizer's own piece keys (doorway and the window parts). The map generator calls it when it starts a map, so
  /// the string table does not depend on where generation stops to realize. Idempotent.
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
  }

  /// <summary>
  /// Redo the pieces of every source touching a dirty chunk, then mark the map realized. Does nothing (revision
  /// included) when no chunk is dirty. Not cancellable.
  /// </summary>
  /// <param name="editor">Editor of the map.</param>
  /// <returns>True when something was dirty and the map was realized.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="editor"/> is null.</exception>
  /// <exception cref="InvalidOperationException">An opening has a kind other than Doorway or Window.</exception>
  public static bool Realize(LevelMapEditor editor)
  {
    if (editor is null) throw new ArgumentNullException(nameof(editor));
    var map = editor.Map;
    var dirty = DirtyChunks(map);
    if (dirty.Count == 0) return false;

    editor.RemovePieces(piece => IsStale(map, dirty, piece));
    var joined = JoinedSides(map);
    foreach (var space in map.Spaces)
    {
      if (!dirty.TryGetValue(space.Id, out var chunks)) continue;
      AddFacePieces(editor, space, chunks.Ordered);
      AddFillerPieces(editor, space, dirty);
    }
    foreach (var opening in map.Openings)
      if (!opening.Removed && Touches(dirty, opening.SpaceId, OpeningCells(opening))) AddOpeningPiece(editor, opening, joined);
    foreach (var entity in map.Entities)
      if (!entity.Removed && entity.Kind != EnEntityKind.Reserve && Touches(dirty, entity.SpaceId, EntityCells(map, entity)))
        AddEntityPiece(editor, entity);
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
  /// Whether a piece must go: its space is removed, its source object is gone, or its source touches a dirty chunk.
  /// </summary>
  private static bool IsStale(LilMap map, Dictionary<int, DirtySet> dirty, LilPiece piece)
  {
    if (piece.SpaceId < 1 || piece.SpaceId > map.Spaces.Count || map.Spaces[piece.SpaceId - 1].Removed) return true;
    var source = piece.Source;
    LilBox? cells = source.Kind switch
    {
      EnPieceSource.Faces => source.Rect?.GetCells(EnFaceSide.B),
      EnPieceSource.Cells => source.Box,
      EnPieceSource.Opening => Live(map.Openings, source.Id) is { } opening ? OpeningCells(opening) : null,
      EnPieceSource.Feature => Live(map.Features, source.Id) is { } feature ? feature.Box : null,
      EnPieceSource.Entity => Live(map.Entities, source.Id) is { } entity && entity.Type >= 1 && entity.Type < map.EntityTypes.Count
        && EntityFootprint.CanCompute(entity, map.EntityTypes[entity.Type]) ? EntityCells(map, entity) : null,
      _ => LilBox.FromCell(new LilPoint((int)MathF.Floor(piece.Position.X), (int)MathF.Floor(piece.Position.Y), (int)MathF.Floor(piece.Position.Z))),
    };
    return cells is not { } box || Touches(dirty, piece.SpaceId, box);
  }

  /// <summary>The live object with an id, or null when out of range or removed.</summary>
  private static T? Live<T>(List<T> objects, int id) where T : class, IMapObject =>
    id >= 1 && id <= objects.Count && !objects[id - 1].Removed ? objects[id - 1] : null;

  /// <summary>Cells owning an opening's faces (side B).</summary>
  private static LilBox OpeningCells(LilOpening opening) => opening.Rect.GetCells(EnFaceSide.B);

  /// <summary>
  /// An entity's footprint grown by one cell towards +X, +Y and +Z: the cells owning every face its offset may read.
  /// </summary>
  private static LilBox EntityCells(LilMap map, LilEntity entity)
  {
    var footprint = EntityFootprint.Cells(entity, map.EntityTypes[entity.Type]);
    return new LilBox(footprint.Min, new LilPoint(footprint.Size.X + 1, footprint.Size.Y + 1, footprint.Size.Z + 1));
  }

  /// <summary>
  /// Rotation of a panel on a plane with the normal: maps local X onto U and local Z onto V
  /// (<see cref="FaceAddressing.GetU"/>, <see cref="FaceAddressing.GetV"/>).
  /// </summary>
  /// <param name="normal">Plane normal.</param>
  /// <returns>Identity for Y, +90° about Z for X, −90° about X for Z.</returns>
  internal static Quaternion PanelRotation(EnDimension normal) => normal switch
  {
    EnDimension.X => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2),
    EnDimension.Y => Quaternion.Identity,
    EnDimension.Z => Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2),
    _ => throw new ArgumentOutOfRangeException(nameof(normal), normal, "Not a plane normal."),
  };

  /// <summary>
  /// Offset of an entity's piece from its logical position: away from the mounted boundary and, for a body, from
  /// every boundary its box touches (within <see cref="MapTolerances.PositionEpsilon"/>), by half the thickest
  /// boundary on that side of its footprint.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="entity">A live entity with a sound footprint.</param>
  /// <returns>The offset, metres.</returns>
  internal static Vector3 EntityOffset(LilMap map, LilEntity entity)
  {
    var type = map.EntityTypes[entity.Type];
    var space = map.Spaces[entity.SpaceId - 1];
    var world = EntityFootprint.WorldBox(entity, type);
    var cells = EntityFootprint.Cells(entity, type);
    var body = (type.Occupancy & EnOccupancy.Body) != 0;
    var offset = Vector3.Zero;
    foreach (var direction in Directions)
    {
      if (direction != entity.Mount && !(body && Gap(direction, world, cells) <= MapTolerances.PositionEpsilon)) continue;
      var thickest = 0f;
      foreach (var cell in MapRules.MountedLayer(cells, direction).Cells())
      {
        var (face, _) = FaceAddressing.FaceOf(cell, direction);
        thickest = MathF.Max(thickest, map.BoundaryTypes[space.GetFace(face).BoundaryType].Thickness);
      }
      offset -= Outward(direction) * (thickest / 2);
    }
    return offset;
  }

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
        editor.AddPiece(new LilPieceSpec
        {
          Key = map.Strings[map.BoundaryTypes[face.BoundaryType].Key], SpaceId = space.Id,
          Position = new Vector3(cell.X, cell.Y, cell.Z), Rotation = PanelRotation(faceRef.Axis),
          Source = new LilPieceSource(EnPieceSource.Faces, null, LilFaceRect.FromFace(faceRef), 0),
        });
      }
    }
  }

  /// <summary>
  /// Notch fillers of every grid vertex and edge whose dependency cells reach a dirty chunk of the space. Candidates are
  /// the corners of the faces with a boundary in the dirty chunks and their neighbours (a filler needs faces, and every
  /// face around a vertex has it as a corner).
  /// </summary>
  private static void AddFillerPieces(LevelMapEditor editor, LilSpace space, Dictionary<int, DirtySet> dirty)
  {
    var map = editor.Map;
    // Adding pieces leaves the geometry untouched, so one reader serves the whole pass.
    var faces = space.CreateAccessor();
    foreach (var vertex in FillerCandidates(space, dirty[space.Id].Ordered))
    {
      if (Touches(dirty, space.Id, NotchFillers.VertexCells(vertex)))
        AddFillers(editor, space.Id, NotchFillers.ForVertex(map, ref faces, vertex));
      // The dependency box is known up front, so edges away from dirty chunks are skipped before any face is read.
      foreach (var axis in NotchFillers.Axes)
      {
        if (Touches(dirty, space.Id, NotchFillers.EdgeCells(vertex, axis)))
          AddFillers(editor, space.Id, NotchFillers.ForEdge(map, ref faces, vertex, axis));
      }
    }
  }

  /// <summary>Corners of the faces with a boundary in the given chunks and their 26 neighbours, sorted by Z, Y, X.</summary>
  private static List<LilPoint> FillerCandidates(LilSpace space, IReadOnlyList<LilPoint> chunks)
  {
    var keys = new HashSet<LilPoint>();
    foreach (var key in chunks)
    {
      for (var dz = -1; dz <= 1; dz++)
      for (var dy = -1; dy <= 1; dy++)
      for (var dx = -1; dx <= 1; dx++)
        keys.Add(new LilPoint(key.X + dx, key.Y + dy, key.Z + dz));
    }
    var corners = new HashSet<LilPoint>();
    foreach (var key in keys)
    {
      if (!space.Geometry.TryGet(key, out var chunk)) continue;
      for (var index = 0; index < chunk.Faces.Length; index++)
      {
        if (chunk.Faces[index].BoundaryType == 0) continue;
        var face = chunk.FaceRefAt(index);
        var (b, c) = face.Axis switch
        {
          EnDimension.X => (EnDimension.Y, EnDimension.Z),
          EnDimension.Y => (EnDimension.X, EnDimension.Z),
          _ => (EnDimension.X, EnDimension.Y),
        };
        corners.Add(face.Cell);
        corners.Add(face.Cell.Move(b, 1));
        corners.Add(face.Cell.Move(c, 1));
        corners.Add(face.Cell.Move(b, 1).Move(c, 1));
      }
    }
    var sorted = new List<LilPoint>(corners);
    sorted.Sort((left, right) => (left.Z, left.Y, left.X).CompareTo((right.Z, right.Y, right.X)));
    return sorted;
  }

  /// <summary>One piece per filler: <see cref="FillerKey"/> when its three finishes are equal, else <see cref="Filler3Key"/>.</summary>
  private static void AddFillers(LevelMapEditor editor, int spaceId, IReadOnlyList<NotchFiller> fillers)
  {
    foreach (var filler in fillers)
    {
      editor.AddPiece(new LilPieceSpec
      {
        Key = FillerKeyOf(filler.Finishes), SpaceId = spaceId, Position = filler.Min, Scale = filler.Max - filler.Min,
        Source = new LilPieceSource(EnPieceSource.Cells, filler.Cells, null, 0), Finishes = filler.Finishes,
      });
    }
  }

  /// <summary>The filler key for its finishes: <see cref="FillerKey"/> when all three are equal, else <see cref="Filler3Key"/>.</summary>
  internal static string FillerKeyOf(LilPieceFinishes finishes) =>
    finishes.X == finishes.Y && finishes.Y == finishes.Z ? FillerKey : Filler3Key;

  /// <summary>
  /// For every live opening with a live, sound <see cref="EnObjectLinkKind.Joined"/> link: whether it is joined to a
  /// neighbour on its minimum-U side and on its maximum-U side. Openings with no such link are absent.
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
  /// One piece for an opening, stretched over its rect. A window joined to neighbours is a part of a wide window
  /// (<see cref="WindowPartKey"/>); other kinds ignore links.
  /// </summary>
  private static void AddOpeningPiece(LevelMapEditor editor, LilOpening opening, Dictionary<int, (bool Min, bool Max)> joined)
  {
    var key = opening.Kind switch
    {
      EnOpeningKind.Doorway => DoorKey,
      EnOpeningKind.Window => joined.TryGetValue(opening.Id, out var sides) ? WindowPartKey(sides.Min, sides.Max) : WindowKey,
      _ => throw new InvalidOperationException($"Opening {opening.Id} has kind {opening.Kind}; the placeholder realizer handles only doorways and windows."),
    };
    var rect = opening.Rect;
    var corner = FaceAddressing.ToPoint(rect.Axis, rect.Plane, rect.MinU, rect.MinV);
    editor.AddPiece(new LilPieceSpec
    {
      Key = key, SpaceId = opening.SpaceId, Position = new Vector3(corner.X, corner.Y, corner.Z),
      Rotation = PanelRotation(rect.Axis), Scale = new Vector3(rect.SizeU, 1, rect.SizeV),
      Source = new LilPieceSource(EnPieceSource.Opening, null, null, opening.Id),
    });
  }

  /// <summary>One piece for an entity, moved off the boundaries it rests on.</summary>
  private static void AddEntityPiece(LevelMapEditor editor, LilEntity entity)
  {
    var map = editor.Map;
    editor.AddPiece(new LilPieceSpec
    {
      Key = map.Strings[map.EntityTypes[entity.Type].Key], SpaceId = entity.SpaceId,
      Position = entity.Position + EntityOffset(map, entity), Rotation = entity.Rotation,
      Source = new LilPieceSource(EnPieceSource.Entity, null, null, entity.Id),
    });
  }

  /// <summary>Distance from a world box to the footprint's outer plane in a direction; ≤ 0 when touching.</summary>
  private static float Gap(EnMount direction, (Vector3 Min, Vector3 Max) world, LilBox cells)
  {
    var normal = Outward(direction);
    var positive = normal.X + normal.Y + normal.Z > 0;
    var max = new Vector3(cells.Max.X, cells.Max.Y, cells.Max.Z);
    var min = new Vector3(cells.Min.X, cells.Min.Y, cells.Min.Z);
    return positive ? Vector3.Dot(max - world.Max, normal) : Vector3.Dot(min - world.Min, normal);
  }

  /// <summary>Unit outward normal of a cell face.</summary>
  private static Vector3 Outward(EnMount direction) => direction switch
  {
    EnMount.Floor => -Vector3.UnitZ,
    EnMount.Ceiling => Vector3.UnitZ,
    EnMount.XMinus => -Vector3.UnitX,
    EnMount.XPlus => Vector3.UnitX,
    EnMount.YMinus => -Vector3.UnitY,
    EnMount.YPlus => Vector3.UnitY,
    _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "Not a cell face."),
  };
}
