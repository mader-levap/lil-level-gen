using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realization;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realization;

/// <summary>
/// Tests of <see cref="RealizerPlaceholder"/>: face, opening and entity pieces, panel rotations, entity offsets,
/// counts on completed placeholder maps, determinism and stale pieces.
/// </summary>
public sealed class RealizerPlaceholderTests
{
  #region Helpers

  /// <summary>Tolerance of vector comparisons.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>Wall and slab thickness of the hand-made room, metres.</summary>
  private const float WallThickness = 0.15f, SlabThickness = 0.2f;

  /// <summary>Entity ids of the hand-made room.</summary>
  private const int Chair = 1, Painting = 2, Wardrobe = 3, Probe = 4, Reserve = 5;

  /// <summary>Opening ids of the hand-made room.</summary>
  private const int Door = 1, Window = 2;

  /// <summary>
  /// A hand-made room in space 1, area 1 owning cells (0..2, 0..2, 0..1): a slab floor on plane Z = 0 (3 × 3 faces), walls
  /// on planes X = 0 and Y = 0 (3 × 2 faces each), a doorway in the −X wall at column Y = 1 (rows 0–1) and a window in the
  /// −Y wall at column X = 2, row 1. Entities: a chair in cell (1, 1, 0); a painting on the −X wall of cell (0, 2, 1); a
  /// 1 m wide wardrobe in corner cell (0, 0, 0) flush with both walls; an unmounted probe floating in cell (2, 2, 0) that
  /// touches nothing; a reservation in cell (2, 1, 0). Not realized yet.
  /// </summary>
  private static LevelMapEditor HandMadeRoom()
  {
    var editor = new LevelMapEditor(new LilMap(), 1);
    var space = editor.AddSpace();
    var area = editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["room"] });
    editor.FillOwners(space, new LilBox(new LilPoint(0, 0, 0), new LilPoint(3, 3, 2)), area);
    const EnBoundaryFlags flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;
    var slab = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = flags, Thickness = SlabThickness });
    var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = flags, Thickness = WallThickness });
    editor.FillFaces(space, new LilFaceRect(EnDimension.Z, 0, 0, 0, 3, 3), new LilFace(slab, 0, 0, 0));
    editor.FillFaces(space, new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 2), new LilFace(wall, 0, 0, 0));
    editor.FillFaces(space, new LilFaceRect(EnDimension.Y, 0, 0, 0, 3, 2), new LilFace(wall, 0, 0, 0));
    editor.AddOpening(new LilOpeningSpec { SpaceId = space, Rect = new LilFaceRect(EnDimension.X, 0, 1, 0, 1, 2), Kind = EnOpeningKind.Doorway, PassableFrom = EnOpeningPass.Both });
    editor.AddOpening(new LilOpeningSpec { SpaceId = space, Rect = new LilFaceRect(EnDimension.Y, 0, 2, 1, 1, 1), Kind = EnOpeningKind.Window, PassableFrom = EnOpeningPass.Both });

    var chair = AddType(editor, "chair", new(-0.25f, -0.25f, 0), new(0.25f, 0.25f, 0.9f), EnOccupancy.Body);
    var painting = AddType(editor, "painting", new(-0.4f, 0, -0.3f), new(0.4f, 0.05f, 0.3f), EnOccupancy.Surface);
    var wardrobe = AddType(editor, "wardrobe", new(-0.5f, -0.3f, 0), new(0.5f, 0.3f, 1.5f), EnOccupancy.Body);
    var probe = AddType(editor, "probe", new(-0.1f, -0.1f, 0.2f), new(0.1f, 0.1f, 0.4f), EnOccupancy.Body);
    var reserve = AddType(editor, "reserve.test", new(-0.35f, -0.35f, 0.15f), new(0.35f, 0.35f, 0.85f), EnOccupancy.Body);
    Add(editor, EnEntityKind.Prop, chair, new(1.5f, 1.5f, 0), new(1, 1, 0), EnMount.Floor);
    Add(editor, EnEntityKind.Prop, painting, new(0, 2.5f, 1.5f), new(0, 2, 1), EnMount.XMinus, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.PI / 2));
    Add(editor, EnEntityKind.Prop, wardrobe, new(0.5f, 0.3f, 0), new(0, 0, 0), EnMount.Floor);
    Add(editor, EnEntityKind.Marker, probe, new(2.5f, 2.5f, 0.3f), new(2, 2, 0), EnMount.None);
    Add(editor, EnEntityKind.Reserve, reserve, new(2.5f, 1.5f, 0), new(2, 1, 0), EnMount.None);
    return editor;
  }

  /// <summary>Add an entity type.</summary>
  private static ushort AddType(LevelMapEditor editor, string key, Vector3 min, Vector3 max, EnOccupancy occupancy) =>
    editor.AddEntityType(new LilEntityTypeSpec { Key = key, BoxMin = min, BoxMax = max, Occupancy = occupancy });

  /// <summary>Add an entity in space 1.</summary>
  private static void Add(LevelMapEditor editor, EnEntityKind kind, ushort type, Vector3 position, LilPoint anchor, EnMount mount, Quaternion? rotation = null) =>
    editor.AddEntity(new LilEntitySpec { Kind = kind, Type = type, SpaceId = 1, Position = position, Anchor = anchor, Mount = mount, Rotation = rotation ?? Quaternion.Identity });

  /// <summary>The single piece with a source.</summary>
  private static LilPiece PieceOf(LilMap map, EnPieceSource kind, int id) =>
    Assert.Single(map.Pieces, piece => piece.Source.Kind == kind && piece.Source.Id == id);

  /// <summary>Whether two vectors are equal within <see cref="Tolerance"/>.</summary>
  private static bool Near(Vector3 a, Vector3 b) => Vector3.Distance(a, b) <= Tolerance;

  /// <summary>Unit vector of an axis.</summary>
  private static Vector3 Unit(EnDimension axis) => axis switch { EnDimension.X => Vector3.UnitX, EnDimension.Y => Vector3.UnitY, _ => Vector3.UnitZ };

  /// <summary>A completed placeholder world for a world seed.</summary>
  private static LilWorld CompletedWorld(long seed)
  {
    var world = new LilWorld();
    var generator = new MapGenerator(CnfLevelGeneration.Default with { General = new CnfGeneral { Seed = seed } }, world,
      new MapBuilderPlaceholder(), name => MapBuilderRegistry.TryGet(name, out var builder) ? builder : null);
    while (!generator.IsComplete()) generator.ExecuteStep();
    return world;
  }

  #endregion

  #region Pieces

  public sealed class PieceTests
  {
    [Fact]
    public void Realize_HandMadeRoom_GivesFaceOpeningAndEntityPiecesInOrder()
    {
      // Arrange: The hand-made room.
      var editor = HandMadeRoom();

      // Act: Realize it.
      RealizerPlaceholder.Realize(editor);
      var map = editor.Map;

      // Assert: 21 faces − 3 under openings, 2 openings, 4 entities (the reservation has none); faces, then openings, then
      // entities by id; all variant 0; the map is realized.
      var kinds = map.Pieces.Select(piece => piece.Source.Kind).ToList();
      Assert.True(kinds.Count == 24, $"{kinds.Count} pieces.");
      Assert.True(kinds.Take(18).All(kind => kind == EnPieceSource.Faces), "Faces first.");
      Assert.True(map.Pieces.Skip(18).Select(piece => (piece.Source.Kind, piece.Source.Id)).SequenceEqual(
        [(EnPieceSource.Opening, Door), (EnPieceSource.Opening, Window), (EnPieceSource.Entity, Chair), (EnPieceSource.Entity, Painting),
          (EnPieceSource.Entity, Wardrobe), (EnPieceSource.Entity, Probe)]), "Openings, then entities by id.");
      Assert.True(map.Pieces.All(piece => piece.Variant == 0 && piece.SpaceId == 1), "Variant 0, space 1.");
      Assert.True(map.Realized, "The map should be realized.");
    }

    [Fact]
    public void FacePieces_HaveBoundaryKeyCornerAndUnitRect_AndSkipOpenings()
    {
      // Arrange/Act: The realized hand-made room.
      var editor = HandMadeRoom();
      RealizerPlaceholder.Realize(editor);
      var map = editor.Map;
      var faces = map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Faces).ToList();

      // Assert: Each face piece sits at its face's min corner, keyed by its boundary, scale 1.
      foreach (var piece in faces)
      {
        var rect = piece.Source.Rect!.Value; // Faces sources always carry a rect.
        var corner = FaceAddressing.ToPoint(rect.Axis, rect.Plane, rect.MinU, rect.MinV);
        var key = map.Strings[piece.AssetKey];
        Assert.True(rect.SizeU == 1 && rect.SizeV == 1, $"Rect {rect} is not 1 × 1.");
        Assert.True(key == (rect.Axis == EnDimension.Z ? "slab" : "wall"), $"Rect {rect}: key {key}.");
        Assert.True(Near(piece.Position, new Vector3(corner.X, corner.Y, corner.Z)) && piece.Scale == Vector3.One, $"Rect {rect}: {piece.Position}, scale {piece.Scale}.");
      }

      // Assert: No face piece under the doorway or the window.
      var cut = new[] { new LilFaceRect(EnDimension.X, 0, 1, 0, 1, 1), new LilFaceRect(EnDimension.X, 0, 1, 1, 1, 1), new LilFaceRect(EnDimension.Y, 0, 2, 1, 1, 1) };
      Assert.True(!faces.Any(piece => cut.Contains(piece.Source.Rect!.Value)), "A face cut by an opening got a piece.");
    }

    [Fact]
    public void OpeningPieces_HaveKindKeyCornerAndScale()
    {
      // Arrange/Act: The realized hand-made room.
      var editor = HandMadeRoom();
      RealizerPlaceholder.Realize(editor);
      var map = editor.Map;

      // Assert: Door at (0, 1, 0) stretched 1 × 2; window at (2, 0, 1), 1 × 1.
      var door = PieceOf(map, EnPieceSource.Opening, Door);
      var window = PieceOf(map, EnPieceSource.Opening, Window);
      Assert.True(map.Strings[door.AssetKey] == RealizerPlaceholder.DoorKey && Near(door.Position, new Vector3(0, 1, 0)) && door.Scale == new Vector3(1, 1, 2),
        $"Door: {map.Strings[door.AssetKey]} at {door.Position}, scale {door.Scale}.");
      Assert.True(map.Strings[window.AssetKey] == RealizerPlaceholder.WindowKey && Near(window.Position, new Vector3(2, 0, 1)) && window.Scale == Vector3.One,
        $"Window: {map.Strings[window.AssetKey]} at {window.Position}, scale {window.Scale}.");
      Assert.True(door.Rotation == RealizerPlaceholder.PanelRotation(EnDimension.X) && window.Rotation == RealizerPlaceholder.PanelRotation(EnDimension.Y),
        "Openings use the panel rotation of their plane.");
    }

    [Theory]
    [InlineData(EnDimension.X)]
    [InlineData(EnDimension.Y)]
    [InlineData(EnDimension.Z)]
    public void PanelRotation_MapsLocalXToUAndLocalZToV(EnDimension normal)
    {
      // Act: Rotate the panel's local X and Z.
      var rotation = RealizerPlaceholder.PanelRotation(normal);
      var u = Vector3.Transform(Vector3.UnitX, rotation);
      var v = Vector3.Transform(Vector3.UnitZ, rotation);

      // Assert: They are the plane's U and V axes, and local Y lies along the normal.
      Assert.True(Near(u, Unit(normal.GetU())), $"{normal}: local X → {u}, U is {normal.GetU()}.");
      Assert.True(Near(v, Unit(normal.GetV())), $"{normal}: local Z → {v}, V is {normal.GetV()}.");
      Assert.True(MathF.Abs(MathF.Abs(Vector3.Dot(Vector3.Transform(Vector3.UnitY, rotation), Unit(normal))) - 1) <= Tolerance, $"{normal}: local Y off the normal.");
    }
  }

  #endregion

  #region Entity offsets

  public sealed class EntityOffsetTests
  {
    /// <summary>Piece position minus the entity's position, for an entity of the realized hand-made room.</summary>
    private static Vector3 Offset(int entityId)
    {
      var editor = HandMadeRoom();
      RealizerPlaceholder.Realize(editor);
      return PieceOf(editor.Map, EnPieceSource.Entity, entityId).Position - editor.Map.Entities[entityId - 1].Position;
    }

    [Fact]
    public void FloorChair_MovesUpByHalfTheSlab()
    {
      // Act/Assert: Up 0.1 m, nothing else.
      Assert.True(Near(Offset(Chair), new Vector3(0, 0, SlabThickness / 2)), $"Chair offset {Offset(Chair)}.");
    }

    [Fact]
    public void PaintingOnMinusXWall_MovesOffTheWallByHalfItsThickness()
    {
      // Act/Assert: +X by 0.075 m (a surface item moves off its mount only).
      Assert.True(Near(Offset(Painting), new Vector3(WallThickness / 2, 0, 0)), $"Painting offset {Offset(Painting)}.");
    }

    [Fact]
    public void WardrobeInCorner_MovesOffFloorAndBothWalls()
    {
      // Act/Assert: Up 0.1 m and 0.075 m off the −X and −Y walls; the side at x = 1 has no boundary, so no push back.
      Assert.True(Near(Offset(Wardrobe), new Vector3(WallThickness / 2, WallThickness / 2, SlabThickness / 2)), $"Wardrobe offset {Offset(Wardrobe)}.");
    }

    [Fact]
    public void UnmountedProbeTouchingNothing_StaysPut()
    {
      // Act/Assert: No offset.
      Assert.True(Near(Offset(Probe), Vector3.Zero), $"Probe offset {Offset(Probe)}.");
    }

    [Fact]
    public void Reservation_GetsNoPiece()
    {
      // Arrange/Act: The realized hand-made room.
      var editor = HandMadeRoom();
      RealizerPlaceholder.Realize(editor);

      // Assert: Nothing sourced from the reservation.
      Assert.DoesNotContain(editor.Map.Pieces, piece => piece.Source.Kind == EnPieceSource.Entity && piece.Source.Id == Reserve);
    }

    [Fact]
    public void EntityPieces_KeepRotationAndTypeKey()
    {
      // Arrange/Act: The realized hand-made room.
      var editor = HandMadeRoom();
      RealizerPlaceholder.Realize(editor);
      var map = editor.Map;

      // Assert: Each entity piece has its entity's rotation and type key, scale 1.
      foreach (var entity in map.Entities.Where(entity => entity.Kind != EnEntityKind.Reserve))
      {
        var piece = PieceOf(map, EnPieceSource.Entity, entity.Id);
        Assert.True(piece.Rotation == entity.Rotation && piece.AssetKey == map.EntityTypes[entity.Type].Key && piece.Scale == Vector3.One,
          $"Entity {entity.Id}: piece {piece}.");
      }
    }
  }

  #endregion

  #region Completed maps

  public sealed class CompletedMapTests
  {
    [Fact]
    public void PieceCount_MatchesFacesOpeningsAndEntities()
    {
      foreach (var seed in Enumerable.Range(0, 20))
      {
        // Arrange: A completed placeholder map.
        var map = CompletedWorld(seed).Map;

        // Act: Count faces with a boundary, those cut by an opening, live openings and live non-reserve entities.
        var (boundaryFaces, cutFaces) = (0, 0);
        foreach (var space in map.Spaces.Where(space => !space.Removed))
          foreach (var (_, chunk) in space.Geometry.SortedChunks())
            foreach (var face in chunk.Faces.Where(face => face.BoundaryType != 0))
            {
              boundaryFaces++;
              if (face.Opening != 0) cutFaces++;
            }
        var openings = map.Openings.Count(opening => !opening.Removed);
        var entities = map.Entities.Count(entity => !entity.Removed && entity.Kind != EnEntityKind.Reserve);

        // Assert: One piece each.
        var expected = boundaryFaces - cutFaces + openings + entities;
        Assert.True(map.Pieces.Count == expected,
          $"Seed {seed}: {map.Pieces.Count} pieces, expected {boundaryFaces} − {cutFaces} + {openings} + {entities} = {expected}.");
      }
    }

    [Fact]
    public void Realize_Again_GivesIdenticalPieces()
    {
      // Arrange: A completed map and its pieces.
      var map = CompletedWorld(3).Map;
      var before = map.Pieces.ConvertAll(piece => piece with { });

      // Act: Realize again.
      RealizerPlaceholder.Realize(new LevelMapEditor(map, 3));

      // Assert: The same pieces, still realized.
      DeepAssert.Equal(before, map.Pieces);
      Assert.True(map.Realized, "Still realized.");
    }

    [Fact]
    public void RemoveEntity_AfterRealization_DropsOnlyItsPieceAndMarksStale()
    {
      // Arrange: A completed map; its spawn.
      var map = CompletedWorld(5).Map;
      var spawn = map.Entities.Single(entity => entity.Kind == EnEntityKind.Spawn);
      var count = map.Pieces.Count;

      // Act: Remove the spawn.
      new LevelMapEditor(map, 5).RemoveEntity(spawn.Id);

      // Assert: One piece fewer, none sourced from it, and not realized any more.
      Assert.True(map.Pieces.Count == count - 1, $"{map.Pieces.Count} pieces, expected {count - 1}.");
      Assert.DoesNotContain(map.Pieces, piece => piece.Source.Kind == EnPieceSource.Entity && piece.Source.Id == spawn.Id);
      Assert.False(map.Realized, "Removing an entity should mark the pieces stale.");
    }

    [Fact]
    public void FurnishedEntities_AreOffsetFromTheirLogicalPositions()
    {
      // Arrange: A completed map.
      var map = CompletedWorld(7).Map;

      // Act: The spawn's piece.
      var spawn = map.Entities.Single(entity => entity.Kind == EnEntityKind.Spawn);
      var piece = PieceOf(map, EnPieceSource.Entity, spawn.Id);

      // Assert: Raised by half the debug slab.
      Assert.True(Near(piece.Position - spawn.Position, new Vector3(0, 0, PlaceholderRoom.SlabThickness / 2)), $"Spawn piece at {piece.Position}, spawn at {spawn.Position}.");
    }
  }

  #endregion
}
