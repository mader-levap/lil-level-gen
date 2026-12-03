using System;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realization;

/// <summary>
/// Very simple realization: one debug piece per face with a boundary (except faces cut by an opening), per opening
/// and per entity (except reservations). Deletes all pieces first, then marks the map realized.
/// </summary>
/// <remarks>
/// <para>
/// Order: live spaces by id, their geometry chunks in key order, faces by index in the chunk; then live openings by
/// id; then live entities by id. No randomness, so the result is deterministic. Variant 0; scale 1 except openings.
/// </para>
/// <para>
/// Panels (faces and openings) pivot at their rect's minimum corner, with local X = U, local Z = V and local Y = the
/// face normal (thickness centred on Y = 0). Entities keep their rotation; their position moves away from the
/// boundary they are mounted on, and (for <see cref="EnOccupancy.Body"/> types) from every boundary their box
/// touches, by half that boundary's thickness, since logical positions lie on the grid planes.
/// </para>
/// </remarks>
internal static class RealizerPlaceholder
{
  /// <summary>Piece key of a doorway.</summary>
  public const string DoorKey = "debug.geo.door";

  /// <summary>Piece key of a window.</summary>
  public const string WindowKey = "debug.geo.window";

  /// <summary>The six cell faces, in <see cref="EnMount"/> order.</summary>
  private static readonly EnMount[] Directions =
    [EnMount.Floor, EnMount.Ceiling, EnMount.XMinus, EnMount.XPlus, EnMount.YMinus, EnMount.YPlus];

  /// <summary>Regenerate every piece of the map, then mark it realized. Not cancellable (one map step).</summary>
  /// <param name="editor">Editor of the map.</param>
  /// <exception cref="ArgumentNullException"><paramref name="editor"/> is null.</exception>
  /// <exception cref="InvalidOperationException">An opening has a kind other than Doorway or Window.</exception>
  public static void Realize(LevelMapEditor editor)
  {
    if (editor is null) throw new ArgumentNullException(nameof(editor));
    var map = editor.Map;
    editor.ClearPieces();
    foreach (var space in map.Spaces)
      if (!space.Removed) AddFacePieces(editor, space);
    foreach (var opening in map.Openings)
      if (!opening.Removed) AddOpeningPiece(editor, opening);
    foreach (var entity in map.Entities)
      if (!entity.Removed && entity.Kind != EnEntityKind.Reserve) AddEntityPiece(editor, entity);
    editor.MarkRealized();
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

  /// <summary>One piece per face with a boundary and no opening.</summary>
  private static void AddFacePieces(LevelMapEditor editor, LilSpace space)
  {
    var map = editor.Map;
    foreach (var (_, chunk) in space.Geometry.SortedChunks())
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

  /// <summary>One piece for an opening, stretched over its rect.</summary>
  private static void AddOpeningPiece(LevelMapEditor editor, LilOpening opening)
  {
    var key = opening.Kind switch
    {
      EnOpeningKind.Doorway => DoorKey,
      EnOpeningKind.Window => WindowKey,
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
