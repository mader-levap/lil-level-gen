using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Placeholder;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.Placeholder;

/// <summary>
/// Tests of <see cref="MapRealizerPlaceholder"/>: face, opening and entity pieces, panel rotations, entity offsets,
/// counts on completed placeholder maps, determinism, stale pieces and incremental realization.
/// </summary>
public sealed class MapRealizerPlaceholderTests
{
  #region Helpers

  /// <summary>Tolerance of vector comparisons.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>Wall and slab thickness of the hand-made room, meters.</summary>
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
    var area = editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["s.room"] });
    editor.FillOwners(space, new LilBox(new LilPoint(0, 0, 0), new LilPoint(3, 3, 2)), area);
    const EnBoundaryFlags flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;
    var slab = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = flags, Thickness = SlabThickness });
    var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = flags, Thickness = WallThickness });
    editor.FillFaces(space, new LilFaceRect(EnDimension.Z, 0, 0, 0, 3, 3), new LilFace(slab, 0, 0, 0));
    editor.FillFaces(space, new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 2), new LilFace(wall, 0, 0, 0));
    editor.FillFaces(space, new LilFaceRect(EnDimension.Y, 0, 0, 0, 3, 2), new LilFace(wall, 0, 0, 0));
    editor.AddOpening(new LilOpeningSpec
    {
      SpaceId = space, Rect = new LilFaceRect(EnDimension.X, 0, 1, 0, 1, 2), Kind = EnOpeningKind.Doorway, PassableFrom = EnOpeningPass.Both,
    });
    editor.AddOpening(new LilOpeningSpec
    {
      SpaceId = space, Rect = new LilFaceRect(EnDimension.Y, 0, 2, 1, 1, 1), Kind = EnOpeningKind.Window, PassableFrom = EnOpeningPass.Both,
    });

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

  /// <summary>Add a movement-blocking wall type of a thickness and put it on the faces of a rect in space 1.</summary>
  private static void AddWall(LevelMapEditor editor, float thickness, LilFaceRect rect)
  {
    var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = $"wall.{thickness}", Kind = EnBoundaryKind.Wall, Thickness = thickness,
      Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable,
    });
    editor.FillFaces(TestMaps.Stairs.Space, rect, new LilFace(wall, 0, 0, 0));
  }

  /// <summary>Add an entity type.</summary>
  private static ushort AddType(LevelMapEditor editor, string key, Vector3 min, Vector3 max, EnOccupancy occupancy) =>
    editor.AddEntityType(new LilEntityTypeSpec { Key = key, BoxMin = min, BoxMax = max, Occupancy = occupancy });

  /// <summary>Add an entity in space 1.</summary>
  private static void Add(LevelMapEditor editor, EnEntityKind kind, ushort type, Vector3 position, LilPoint anchor, EnMount mount,
    Quaternion? rotation = null) =>
    editor.AddEntity(new LilEntitySpec
    {
      Kind = kind, Type = type, SpaceId = 1, Position = position, Anchor = anchor, Mount = mount, Rotation = rotation ?? Quaternion.Identity,
    });

  /// <summary>
  /// Add a support type (Body box <paramref name="min"/>..<paramref name="max"/> with its whole top an open surface) and a
  /// small item type (keys, 0.1 × 0.1 × 0.02 m, resting on its bottom); returns both.
  /// </summary>
  private static (ushort Support, ushort Item) AddStackTypes(LevelMapEditor editor, Vector3 min, Vector3 max)
  {
    var support = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "support", BoxMin = min, BoxMax = max, Occupancy = EnOccupancy.Body,
      Surfaces = [new LilEntitySurface(new Vector3(min.X, min.Y, max.Z), new Vector3(max.X, max.Y, max.Z))],
    });
    var item = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "keys", BoxMin = new(-0.05f, -0.05f, 0), BoxMax = new(0.05f, 0.05f, 0.02f), Occupancy = EnOccupancy.Body, RestFaces = EnRestFaces.Bottom,
    });
    return (support, item);
  }

  /// <summary>Add an item in space 1 carried by a support: unmounted, anchored in the support's cell.</summary>
  private static int AddCarried(LevelMapEditor editor, ushort type, Vector3 position, LilPoint anchor, int support) =>
    editor.AddEntity(new LilEntitySpec
    {
      Kind = EnEntityKind.Prop, Type = type, SpaceId = 1, Position = position, Anchor = anchor, Mount = EnMount.None, Support = support,
    });

  /// <summary>The single piece with a source.</summary>
  private static LilPiece PieceOf(LilMap map, EnPieceSource kind, int id) =>
    Assert.Single(map.Pieces, piece => piece.Source.Kind == kind && piece.Source.Id == id);

  /// <summary>Whether a piece is a filler (a notch filler or an opening's strip filler).</summary>
  private static bool IsFiller(LilMap map, LilPiece piece) =>
    map.Strings[piece.AssetKey] is MapRealizerPlaceholder.FillerKey or MapRealizerPlaceholder.Filler3Key;

  /// <summary>The single piece of an opening that is not one of its strip fillers.</summary>
  private static LilPiece OpeningPieceOf(LilMap map, int id) =>
    Assert.Single(map.Pieces, piece => piece.Source.Kind == EnPieceSource.Opening && piece.Source.Id == id && !IsFiller(map, piece));

  /// <summary>The strip fillers of an opening.</summary>
  private static LilPiece[] StripFillersOf(LilMap map, int id) =>
    map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Opening && piece.Source.Id == id && IsFiller(map, piece)).ToArray();

  /// <summary>Whether two vectors are equal within <see cref="Tolerance"/>.</summary>
  private static bool Near(Vector3 a, Vector3 b) => Vector3.Distance(a, b) <= Tolerance;

  /// <summary>Unit vector of an axis.</summary>
  private static Vector3 Unit(EnDimension axis) => axis switch { EnDimension.X => Vector3.UnitX, EnDimension.Y => Vector3.UnitY, _ => Vector3.UnitZ };

  /// <summary>A completed placeholder world for a world seed.</summary>
  private static LilWorld CompletedWorld(long seed)
  {
    var world = MapRunHelpers.NewWorld();
    var generator = new MapGenerator(CnfLevelGeneration.Default with { General = new CnfGeneral { Seed = seed } }, world,
      new MapBuilderPlaceholder(), name => MapBuilderRegistry.TryGet(name, out var builder) ? builder : null);
    MapRunHelpers.RunToCompletion(generator);
    generator.Realize();
    return world;
  }

  /// <summary>Pieces of a full realization of a map's content: a copy with no pieces, never realized, realized.</summary>
  private static LilMap FullyRealized(LilMap map)
  {
    var copy = WorldCopy.Copy(new LilWorld { Map = map })!.Map;
    copy.Pieces.Clear();
    copy.RealizedRevision = -1;
    MapRealizerPlaceholder.Realize(new LevelMapEditor(copy, 1));
    return copy;
  }

  #endregion

  #region Pieces

  /// <summary>Face, filler, opening and entity pieces of the hand-made room, panel rotations, and filler keys and finishes.</summary>
  public sealed class PieceTests
  {
    [Fact]
    public void Realize_HandMadeRoom_GivesFaceFillerOpeningAndEntityPiecesInOrder()
    {
      // Arrange: The hand-made room.
      var editor = HandMadeRoom();

      // Act: Realize it.
      MapRealizerPlaceholder.Realize(editor);
      var map = editor.Map;

      // Assert: 21 faces − 3 under openings; 9 fillers (2 on the wall corner, 3 under each wall's floor edge, 1 at the
      // corner vertex); 2 openings, 4 entities (the reservation has none); faces, fillers, then openings, then entities by
      // id; all variant 0; realized at revision 0 (the room's), now at revision 1, nothing stale.
      var kinds = map.Pieces.Select(piece => piece.Source.Kind).ToList();
      Assert.True(kinds.Count == 33, $"{kinds.Count} pieces.");
      Assert.True(kinds.Take(18).All(kind => kind == EnPieceSource.Faces), "Faces first.");
      Assert.True(kinds.Skip(18).Take(9).All(kind => kind == EnPieceSource.Cells), "Fillers next.");
      Assert.True(map.Pieces.Skip(27).Select(piece => (piece.Source.Kind, piece.Source.Id)).SequenceEqual(
        [(EnPieceSource.Opening, Door), (EnPieceSource.Opening, Window), (EnPieceSource.Entity, Chair), (EnPieceSource.Entity, Painting),
          (EnPieceSource.Entity, Wardrobe), (EnPieceSource.Entity, Probe)]), "Openings, then entities by id.");
      Assert.True(map.Pieces.All(piece => piece.Variant == 0 && piece.SpaceId == 1), "Variant 0, space 1.");
      Assert.True(map.RealizedRevision == 0 && map.Revision == 1 && MapCompare.StaleChunks(map).Count == 0,
        $"Realized {map.RealizedRevision}, revision {map.Revision}, stale {string.Join(", ", MapCompare.StaleChunks(map))}.");
    }

    [Fact]
    public void FacePieces_HaveBoundaryKeyCornerAndUnitRect_AndSkipOpenings()
    {
      // Arrange/Act: The realized hand-made room.
      var editor = HandMadeRoom();
      MapRealizerPlaceholder.Realize(editor);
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
        Assert.True(Near(piece.Position, new Vector3(corner.X, corner.Y, corner.Z)) && piece.Scale == Vector3.One,
          $"Rect {rect}: {piece.Position}, scale {piece.Scale}.");
      }

      // Assert: No face piece under the doorway or the window.
      var cut = new[] { new LilFaceRect(EnDimension.X, 0, 1, 0, 1, 1), new LilFaceRect(EnDimension.X, 0, 1, 1, 1, 1),
        new LilFaceRect(EnDimension.Y, 0, 2, 1, 1, 1) };
      Assert.True(!faces.Any(piece => cut.Contains(piece.Source.Rect!.Value)), "A face cut by an opening got a piece.");
    }

    [Fact]
    public void OpeningPieces_HaveKindKeyCornerAndScale()
    {
      // Arrange/Act: The realized hand-made room.
      var editor = HandMadeRoom();
      MapRealizerPlaceholder.Realize(editor);
      var map = editor.Map;

      // Assert: Door at (0, 1, 0) stretched 1 × 2; window at (2, 0, 1), 1 × 1.
      var door = OpeningPieceOf(map, Door);
      var window = OpeningPieceOf(map, Window);
      Assert.True(map.Strings[door.AssetKey] == MapRealizerPlaceholder.DoorKey && Near(door.Position, new Vector3(0, 1, 0))
        && door.Scale == new Vector3(1, 1, 2),
        $"Door: {map.Strings[door.AssetKey]} at {door.Position}, scale {door.Scale}.");
      Assert.True(map.Strings[window.AssetKey] == MapRealizerPlaceholder.WindowKey && Near(window.Position, new Vector3(2, 0, 1))
        && window.Scale == Vector3.One,
        $"Window: {map.Strings[window.AssetKey]} at {window.Position}, scale {window.Scale}.");
      Assert.True(door.Rotation == MapRealizerPlaceholder.PanelRotation(EnDimension.X)
        && window.Rotation == MapRealizerPlaceholder.PanelRotation(EnDimension.Y),
        "Openings use the panel rotation of their plane.");
    }

    [Theory]
    [InlineData(EnDimension.X)]
    [InlineData(EnDimension.Y)]
    [InlineData(EnDimension.Z)]
    public void PanelRotation_MapsLocalXToUAndLocalZToV(EnDimension normal)
    {
      // Act: Rotate the panel's local X and Z.
      var rotation = MapRealizerPlaceholder.PanelRotation(normal);
      var u = Vector3.Transform(Vector3.UnitX, rotation);
      var v = Vector3.Transform(Vector3.UnitZ, rotation);

      // Assert: They are the plane's U and V axes, and local Y lies along the normal.
      Assert.True(Near(u, Unit(normal.GetU())), $"{normal}: local X → {u}, U is {normal.GetU()}.");
      Assert.True(Near(v, Unit(normal.GetV())), $"{normal}: local Z → {v}, V is {normal.GetV()}.");
      Assert.True(MathF.Abs(MathF.Abs(Vector3.Dot(Vector3.Transform(Vector3.UnitY, rotation), Unit(normal))) - 1) <= Tolerance,
        $"{normal}: local Y off the normal.");
    }

    [Theory]
    [InlineData(2, 2, 2, MapRealizerPlaceholder.FillerKey)]
    [InlineData(0, 0, 0, MapRealizerPlaceholder.FillerKey)]
    [InlineData(1, 2, 1, MapRealizerPlaceholder.Filler3Key)]
    [InlineData(1, 1, 2, MapRealizerPlaceholder.Filler3Key)]
    [InlineData(2, 1, 1, MapRealizerPlaceholder.Filler3Key)]
    public void FillerKeyOf_EqualFinishes_PlainBox_ElseThreeMaterialBox(int x, int y, int z, string expected)
    {
      // Act/Assert: Equal finishes give the plain key; any difference the three-finish key.
      Assert.Equal(expected, MapRealizerPlaceholder.FillerKeyOf(new LilPieceFinishes((ushort)x, (ushort)y, (ushort)z)));
    }

    [Fact]
    public void Realize_WallCornerWithDifferentOutsides_GivesThreeFinishFiller_AndSlabEdgesPlainOnes()
    {
      // Arrange: Two walls with different outside finishes (side A) meeting at (0, 0) over a floor reaching toward +X, +Y.
      var editor = new LevelMapEditor(new LilMap(), 1);
      var space = editor.AddSpace();
      var area = editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["s.room"] });
      editor.FillOwners(space, new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, 1)), area);
      const EnBoundaryFlags flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = flags, Thickness = WallThickness });
      var slab = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = flags, Thickness = SlabThickness });
      var (red, blue) = (editor.AddFinish("red"), editor.AddFinish("blue"));
      editor.FillFaces(space, new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 1), new LilFace(wall, red, 0, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 1), new LilFace(wall, blue, 0, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.Z, 0, 0, 0, 1, 1), new LilFace(slab, 0, 0, 0));

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);
      var fillers = editor.Map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Cells).ToList();

      // Assert: The vertical corner filler is three-finish (red ⊥X, blue ⊥Y); the slab-side fillers are plain.
      var corner = Assert.Single(fillers, piece => editor.Map.Strings[piece.AssetKey] == MapRealizerPlaceholder.Filler3Key);
      Assert.Equal(new LilPieceFinishes(red, blue, red), corner.Finishes);
      Assert.True(fillers.Count > 1
        && fillers.Where(piece => piece != corner).All(piece => editor.Map.Strings[piece.AssetKey] == MapRealizerPlaceholder.FillerKey),
        $"{fillers.Count} fillers: {string.Join(", ", fillers.Select(piece => editor.Map.Strings[piece.AssetKey]))}.");
    }
  }

  #endregion

  #region Feature pieces

  /// <summary>Pieces of stairs, ladders and holes.</summary>
  public sealed class FeaturePieceTests
  {
    /// <summary>Storey height of the stairs map, cells.</summary>
    private const int Storey = 3;

    /// <summary>Slab top above its plane in the stairs map, meters.</summary>
    private const float FloorTop = TestMaps.Stairs.SlabThickness / 2;

    /// <summary>Wall thickness of the ladder's wall, meters.</summary>
    private const float LadderWallThickness = 0.15f;

    /// <summary>A Straight staircase box for the 3 m storey: 5 cells long from the origin, 4 layers high.</summary>
    private static LilBox StraightBox(EnDir direction) => direction is EnDir.N or EnDir.S
      ? new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 5, 4))
      : new LilBox(new LilPoint(0, 0, 0), new LilPoint(5, 1, 4));

    /// <summary>The stairs map with one Straight staircase, realized, and the staircase's feature id.</summary>
    private static (LevelMapEditor Editor, int Stairs) StairsMap(EnDir direction)
    {
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, StraightBox(direction), direction));
      MapRealizerPlaceholder.Realize(editor);
      return (editor, id);
    }

    [Theory]
    [InlineData(EnDir.N, 0.5f, 0f)]
    [InlineData(EnDir.S, 0.5f, 5f)]
    [InlineData(EnDir.E, 0f, 0.5f)]
    [InlineData(EnDir.W, 5f, 0.5f)]
    public void StairsPiece_PivotsAtNearEndOnLowerFloor_FacesItsDirection_ScaledToBoxAndRise(EnDir direction, float x, float y)
    {
      // Arrange/Act: A realized Straight staircase between 0.25 m slabs on planes 0 and 3.
      var (editor, id) = StairsMap(direction);
      var map = editor.Map;

      // Assert: Straight key; pivot at the middle of the near end's outer edge, at the lower floor's top; +Y along the
      // direction; scale (width, length, rise).
      var piece = PieceOf(map, EnPieceSource.Feature, id);
      var (dx, dy) = direction.GetOffset();
      Assert.True(map.Strings[piece.AssetKey] == MapRealizerPlaceholder.StairsKeyPrefix + "straight", $"Key {map.Strings[piece.AssetKey]}.");
      Assert.True(Near(piece.Position, new Vector3(x, y, FloorTop)), $"{direction}: pivot {piece.Position}.");
      Assert.True(Near(Vector3.Transform(Vector3.UnitY, piece.Rotation), new Vector3(dx, dy, 0)),
        $"{direction}: +Y turned to {Vector3.Transform(Vector3.UnitY, piece.Rotation)}.");
      Assert.True(Near(piece.Scale, new Vector3(1, 5, Storey)), $"{direction}: scale {piece.Scale}.");
    }

    [Theory]
    [InlineData(EnDir.N)]
    [InlineData(EnDir.E)]
    public void StairsPiece_BesideAThickWall_IsShiftedOffIt_AtFullWidth(EnDir direction)
    {
      // Arrange: A Straight staircase along the row or column at 0, with a 0.5 m wall on its min side (plane 0 across
      // the climb) along its whole length and height.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var across = direction == EnDir.N ? EnDimension.X : EnDimension.Y;
      AddWall(editor, 0.5f, new LilFaceRect(across, 0, 0, 0, 5, 4));
      var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, StraightBox(direction), direction));

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);

      // Assert: Full width; the middle moved off the wall by half its thickness, so the side against the wall starts
      // at its surface.
      var piece = PieceOf(editor.Map, EnPieceSource.Feature, id);
      var expected = direction == EnDir.N ? new Vector3(0.75f, 0, FloorTop) : new Vector3(0, 0.75f, FloorTop);
      Assert.True(Near(piece.Position, expected), $"{direction}: pivot {piece.Position}.");
      Assert.True(Near(piece.Scale, new Vector3(1, 5, Storey)), $"{direction}: scale {piece.Scale}.");
    }

    [Theory]
    [InlineData(EnDir.N)]
    [InlineData(EnDir.S)]
    [InlineData(EnDir.E)]
    [InlineData(EnDir.W)]
    public void StairsPiece_WithAnOuterBox_HasItsWidthAndMiddle(EnDir direction)
    {
      // Arrange: Stairs drawn from 0.2 to 0.9 m across their direction.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var northSouth = direction is EnDir.N or EnDir.S;
      var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, StraightBox(direction), direction) with
      {
        OuterMin = northSouth ? new Vector3(0.2f, 0f, 0f) : new Vector3(0f, 0.2f, 0f),
        OuterMax = northSouth ? new Vector3(0.9f, 5f, 4f) : new Vector3(5f, 0.9f, 4f),
      });

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);

      // Assert: 0.7 m wide, its pivot in the middle of that width at the near end.
      var piece = PieceOf(editor.Map, EnPieceSource.Feature, id);
      var near = direction is EnDir.N or EnDir.E ? 0f : 5f;
      Assert.True(Near(piece.Position, northSouth ? new Vector3(0.55f, near, FloorTop) : new Vector3(near, 0.55f, FloorTop)),
        $"{direction}: pivot {piece.Position}.");
      Assert.True(Near(piece.Scale, new Vector3(0.7f, 5, Storey)), $"{direction}: scale {piece.Scale}.");
    }

    [Fact]
    public void StairsShiftedOffAThickWall_IntoACrateBeside_AreRefused_EitherOrder()
    {
      // Arrange: A Straight staircase heading N in column x = 0, a 0.5 m wall on plane X = 0 along it (the stairs are
      // drawn 0.25 m off it, to x 0.25..1.25), and a 0.5 × 0.5 m crate on the floor of the next column (x 1.05..1.55).
      // One storey with the stairs first, one with the crate first.
      var stairsSpec = TestMaps.Stairs.Spec(EnFeatureShape.Straight, StraightBox(EnDir.N), EnDir.N);
      var (stairsFirst, crateSpec) = ThickWallStorey();
      var (crateFirst, _) = ThickWallStorey();
      var stairs = stairsFirst.AddFeature(stairsSpec);
      crateFirst.AddEntity(crateSpec);

      // Act: The other one.
      var crateIssues = stairsFirst.FindEntityConflicts(crateSpec!);
      var stairsError = Assert.Throws<InvalidOperationException>(() => crateFirst.AddFeature(stairsSpec));

      // Assert: The crate would be drawn into by the shifted steps: refused either way, so nothing clips it.
      var issue = Assert.Single(crateIssues);
      Assert.True(issue.Code == EnIssueCode.MapEntityHitsFeature && issue.Subjects[^1] == LilIssueSubject.Feature(stairs),
        $"Crate: {issue.Code}: {issue.Message}");
      Assert.True(stairsError.Message.Contains("live entity 1", StringComparison.Ordinal), $"Stairs: {stairsError.Message}");
    }

    /// <summary>The storey with the 0.5 m wall on plane X = 0 and the crate type; the crate's spec.</summary>
    private static (LevelMapEditor Editor, LilEntitySpec Crate) ThickWallStorey()
    {
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 0, 0, 5, 4));
      var crateType = AddType(editor, "crate", new Vector3(-0.25f, -0.25f, 0), new Vector3(0.25f, 0.25f, 0.8f), EnOccupancy.Body);
      return (editor, new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = crateType, SpaceId = TestMaps.Stairs.Space, Position = new Vector3(1.3f, 2.5f, 0),
        Anchor = new LilPoint(1, 2, 0), Mount = EnMount.Floor, Rotation = Quaternion.Identity,
      });
    }

    [Fact]
    public void StairsPiece_BetweenTwoWalls_StaysCenteredAndClipsBoth()
    {
      // Arrange: A Straight staircase heading N in column x = 0, 0.8 m wide inside, between 0.15 m walls on planes X = 0
      // and X = 1.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      AddWall(editor, 0.15f, new LilFaceRect(EnDimension.X, 0, 0, 0, 5, 4));
      AddWall(editor, 0.15f, new LilFaceRect(EnDimension.X, 1, 0, 0, 5, 4));
      var box = StraightBox(EnDir.N);
      var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, box, EnDir.N) with
      {
        InnerMin = new Vector3(0.1f, 0f, 0f), InnerMax = new Vector3(0.9f, box.Size.Y, box.Size.Z),
      });

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);

      // Assert: Full width, centered in its column: no room to move, so it clips 0.075 m into each wall.
      var piece = PieceOf(editor.Map, EnPieceSource.Feature, id);
      Assert.True(Near(piece.Scale, new Vector3(1, 5, Storey)), $"Scale {piece.Scale}.");
      Assert.True(Near(piece.Position, new Vector3(0.5f, 0, FloorTop)), $"Pivot {piece.Position}.");
    }

    [Fact]
    public void Stairs_AfterASideWallIsAdded_AreRedoneLikeAFullRealization()
    {
      // Arrange: A realized Straight staircase heading N, free-standing.
      var (editor, id) = StairsMap(EnDir.N);
      var map = editor.Map;

      // Act: Put a 0.5 m wall on plane X = 1 along it, then realize.
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 1, 0, 0, 5, 4));
      MapRealizerPlaceholder.Realize(editor);

      // Assert: The piece moved off the wall toward −X, as in a full realization.
      var piece = PieceOf(map, EnPieceSource.Feature, id);
      Assert.True(MathF.Abs(piece.Position.X - 0.25f) <= Tolerance, $"Pivot {piece.Position}.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
    }

    [Fact]
    public void Stairs_AfterAFramedWindowIsAddedToTheFarWall_InTheNextChunk_AreRedoneLikeAFullRealization()
    {
      // Arrange: A Straight staircase heading N in column X = -2, 0.8 m wide inside; a 0.5 m wall on its plane X = -2 and
      // a 0.8 m one across the free cell beside it, on plane X = 0, whose faces belong to the next chunk. Realized.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var map = editor.Map;
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, -2, 0, 0, 5, 4));
      AddWall(editor, 0.8f, new LilFaceRect(EnDimension.X, 0, 0, 0, 5, 4));
      var box = new LilBox(new LilPoint(-2, 0, 0), new LilPoint(1, 5, 4));
      var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, box, EnDir.N) with
      {
        InnerMin = new Vector3(0.1f, 0f, 0f), InnerMax = new Vector3(0.9f, box.Size.Y, box.Size.Z),
      });
      MapRealizerPlaceholder.Realize(editor);
      var before = PieceOf(map, EnPieceSource.Feature, id).Position.X;
      Assert.True(MathF.Abs(before - -1.25f) <= Tolerance, $"Stairs piece X {before} before.");

      // Act: Add a window whose frame stands 0.45 m out of the far wall, realize.
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 0, 2, 1, 1, 1), Kind = EnOpeningKind.Window, PassableFrom = EnOpeningPass.Both,
        FrameProtrusion = 0.45f,
      });
      MapRealizerPlaceholder.Realize(editor);

      // Assert: The staircase is centered between the near wall and the frame, as in a full realization.
      var after = PieceOf(map, EnPieceSource.Feature, id).Position.X;
      Assert.True(MathF.Abs(after - -1.3f) <= Tolerance, $"Stairs piece X {after} after.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
    }

    [Fact]
    public void StairsPiece_BesideAWallThatDoesNotBlock_IsUnchanged()
    {
      // Arrange: A Straight staircase heading N with a 0.5 m railing that does not block movement on plane X = 0.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var railing = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "railing", Kind = EnBoundaryKind.Railing, Thickness = 0.5f });
      editor.FillFaces(TestMaps.Stairs.Space, new LilFaceRect(EnDimension.X, 0, 0, 0, 5, 4), new LilFace(railing, 0, 0, 0));
      var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, StraightBox(EnDir.N), EnDir.N));

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);

      // Assert: Full width, centered in the column.
      var piece = PieceOf(editor.Map, EnPieceSource.Feature, id);
      Assert.True(Near(piece.Position, new Vector3(0.5f, 0, FloorTop)) && Near(piece.Scale, new Vector3(1, 5, Storey)),
        $"Pivot {piece.Position}, scale {piece.Scale}.");
    }

    [Fact]
    public void StairsWithoutArrivalFloor_GetNoPiece()
    {
      // Arrange: A Straight staircase heading N whose arrival floor (0, 5, 3) is removed.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, StraightBox(EnDir.N), EnDir.N));
      editor.SetFace(TestMaps.Stairs.Space, new LilFaceRef(new LilPoint(0, 5, Storey), EnDimension.Z), default);

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);

      // Assert: No feature piece.
      Assert.False(editor.Map.Pieces.Any(piece => piece.Source.Kind == EnPieceSource.Feature && piece.Source.Id == id), "Stairs without a rise got a piece.");
    }

    [Fact]
    public void Stairs_AfterArrivalSlabChangesInAnotherChunk_AreRedoneLikeAFullRealization()
    {
      // Arrange: A realized Straight staircase heading S from row Y = 4 down to row 0; it arrives in row Y = −1, chunk
      // (0, −1, 0), which the box does not touch.
      var (editor, id) = StairsMap(EnDir.S);
      var map = editor.Map;
      var thick = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "slab.thick", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.45f,
      });

      // Act: Thicken the arrival slab, then realize.
      editor.SetFace(TestMaps.Stairs.Space, new LilFaceRef(new LilPoint(0, -1, Storey), EnDimension.Z), new LilFace(thick, 0, 0, 0));
      MapRealizerPlaceholder.Realize(editor);

      // Assert: The rise grew by the extra half thickness, as in a full realization.
      var piece = PieceOf(map, EnPieceSource.Feature, id);
      Assert.True(MathF.Abs(piece.Scale.Z - (Storey + 0.45f / 2 - FloorTop)) <= Tolerance, $"Rise {piece.Scale.Z}.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
    }

    [Fact]
    public void Stairs_AfterLowerSlabChanges_AreRedoneLikeAFullRealization()
    {
      // Arrange: A realized Straight staircase heading N; its lower floor is the slab face under (0, 0, 0).
      var (editor, id) = StairsMap(EnDir.N);
      var map = editor.Map;
      var thick = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "slab.thick", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.45f,
      });

      // Act: Thicken the lower slab, then realize.
      editor.SetFace(TestMaps.Stairs.Space, new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.Z), new LilFace(thick, 0, 0, 0));
      MapRealizerPlaceholder.Realize(editor);

      // Assert: The pivot rose and the rise shrank, as in a full realization.
      var piece = PieceOf(map, EnPieceSource.Feature, id);
      Assert.True(MathF.Abs(piece.Position.Z - 0.45f / 2) <= Tolerance && MathF.Abs(piece.Scale.Z - (Storey + FloorTop - 0.45f / 2)) <= Tolerance,
        $"Pivot {piece.Position}, rise {piece.Scale.Z}.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
    }

    [Fact]
    public void LadderPiece_StandsOnItsWallFace_FacesAwayFromIt_ReachesTheFloorAbove()
    {
      // Arrange: A wall on plane X = 0 over cell column (0, 0, 0..2) and a ladder in that column mounted on it.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "wall", Kind = EnBoundaryKind.Wall, Thickness = LadderWallThickness,
        Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable,
      });
      editor.FillFaces(TestMaps.Stairs.Space, new LilFaceRect(EnDimension.X, 0, 0, 0, 1, Storey), new LilFace(wall, 0, 0, 0));
      var id = editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = TestMaps.Stairs.Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, Storey)),
        Mount = EnMount.XMinus,
      });

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);
      var map = editor.Map;

      // Assert: Ladder key; pivot on the wall's room-side surface at the column's middle and the floor's top; +Y away
      // from the wall (+X); scale (1, 1, floor to the floor above).
      var piece = PieceOf(map, EnPieceSource.Feature, id);
      Assert.True(map.Strings[piece.AssetKey] == MapRealizerPlaceholder.LadderKey, $"Key {map.Strings[piece.AssetKey]}.");
      Assert.True(Near(piece.Position, new Vector3(LadderWallThickness / 2, 0.5f, FloorTop)), $"Pivot {piece.Position}.");
      Assert.True(Near(Vector3.Transform(Vector3.UnitY, piece.Rotation), Vector3.UnitX), $"+Y turned to {Vector3.Transform(Vector3.UnitY, piece.Rotation)}.");
      Assert.True(Near(piece.Scale, new Vector3(1, 1, Storey)), $"Scale {piece.Scale}.");
    }

    [Theory]
    [InlineData(EnMount.XMinus, 0.25f, 0.4f)]
    [InlineData(EnMount.XPlus, 0.75f, 0.4f)]
    [InlineData(EnMount.YMinus, 0.4f, 0.25f)]
    [InlineData(EnMount.YPlus, 0.4f, 0.75f)]
    public void LadderPiece_WithAnOuterBox_HasItsWidthAndDepth_OnItsWallsSurface(EnMount mount, float x, float y)
    {
      // Arrange: A 0.5 m wall on one side of column (0, 0) and a ladder on it, 0.15 m deep, 0.2..0.6 m along the wall.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var axis = mount is EnMount.XMinus or EnMount.XPlus ? EnDimension.X : EnDimension.Y;
      var plus = mount is EnMount.XPlus or EnMount.YPlus;
      AddWall(editor, 0.5f, new LilFaceRect(axis, plus ? 1 : 0, 0, 0, 1, Storey));
      var (near, far) = plus ? (0.85f, 1f) : (0f, 0.15f);
      var id = editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = TestMaps.Stairs.Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, Storey)), Mount = mount,
        OuterMin = axis == EnDimension.X ? new Vector3(near, 0.2f, 0f) : new Vector3(0.2f, near, 0f),
        OuterMax = axis == EnDimension.X ? new Vector3(far, 0.6f, Storey) : new Vector3(0.6f, far, Storey),
      });

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);

      // Assert: Pivot on the surface at the middle of its width; scale (width, depth, height).
      var piece = PieceOf(editor.Map, EnPieceSource.Feature, id);
      Assert.True(Near(piece.Position, new Vector3(x, y, FloorTop)), $"{mount}: pivot {piece.Position}.");
      Assert.True(Near(piece.Scale, new Vector3(0.4f, 0.15f, Storey)), $"{mount}: scale {piece.Scale}.");
    }

    [Fact]
    public void LadderPiece_FreeStanding_PivotsAtItsMinimumYSide()
    {
      // Arrange: A free-standing ladder in column (0, 0), drawn 0.2..0.6 on X and 0.5..0.65 on Y.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var id = editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = TestMaps.Stairs.Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, Storey)),
        OuterMin = new Vector3(0.2f, 0.5f, 0f), OuterMax = new Vector3(0.6f, 0.65f, Storey),
      });

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);

      // Assert: Unturned, so local +Y reaches from the pivot through its depth.
      var piece = PieceOf(editor.Map, EnPieceSource.Feature, id);
      Assert.True(Near(piece.Position, new Vector3(0.4f, 0.5f, FloorTop)), $"Pivot {piece.Position}.");
      Assert.True(Near(piece.Scale, new Vector3(0.4f, 0.15f, Storey)) && piece.Rotation.IsIdentity, $"Scale {piece.Scale}, rotation {piece.Rotation}.");
    }

    [Fact]
    public void Hole_GetsNoPiece_AndItsFaceNone()
    {
      // Arrange: A hole in the upper slab over cell (4, 4).
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var rect = new LilFaceRect(EnDimension.Z, Storey, 4, 4, 1, 1);
      var hole = editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = TestMaps.Stairs.Space, Rect = rect, Kind = EnOpeningKind.Hole, PassableFrom = EnOpeningPass.Both,
      });

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);
      var map = editor.Map;

      // Assert: No opening piece, and no face piece covers the hole's face; the slab around it still has pieces.
      Assert.False(map.Pieces.Any(piece => piece.Source.Kind == EnPieceSource.Opening && piece.Source.Id == hole), "The hole got a piece.");
      var faces = map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Faces).ToList();
      Assert.False(faces.Any(piece => piece.Source.Rect!.Value == rect), "The hole's face got a piece.");
      Assert.True(faces.Count == 2 * TestMaps.Stairs.HallSize * TestMaps.Stairs.HallSize - 1, $"{faces.Count} face pieces.");
    }

    [Fact]
    public void PlaceholderMapsWithClimbs_StepByStep_EqualFullRealization()
    {
      var climbs = 0;
      foreach (var seed in Enumerable.Range(0, 30))
      {
        // Arrange/Act: A placeholder map, realized after every step of its generator.
        var world = MapRunHelpers.NewWorld();
        var generator = new MapGenerator(CnfLevelGeneration.Default with { General = new CnfGeneral { Seed = seed } }, world,
          new MapBuilderPlaceholder(), name => MapBuilderRegistry.TryGet(name, out var builder) ? builder : null);
        while (!generator.IsComplete())
        {
          Assert.True(generator.ExecuteStep().Outcome == Internal.Generator.EnGenerationOutcome.Success, $"Seed {seed}: a step failed.");
          generator.Realize();
        }
        if (world.Map.Features.Count == 0) continue;
        climbs++;

        // Assert: Every climb has its piece, and the pieces equal a full realization.
        foreach (var feature in world.Map.Features)
          PieceOf(world.Map, EnPieceSource.Feature, feature.Id);
        MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(world.Map), world.Map);
      }

      // Assert: The seeds had climbs at all.
      Assert.True(climbs > 0, "No seed had a climb.");
    }
  }

  #endregion

  #region Entity offsets

  /// <summary>Entity pieces drawn off the slabs, walls and frames they touch.</summary>
  public sealed class EntityOffsetTests
  {
    /// <summary>Piece position minus the entity's position, for an entity of the realized hand-made room.</summary>
    private static Vector3 Offset(int entityId)
    {
      var editor = HandMadeRoom();
      MapRealizerPlaceholder.Realize(editor);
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
      // Act/Assert: +X by 0.075 m; it is clear of every other boundary.
      Assert.True(Near(Offset(Painting), new Vector3(WallThickness / 2, 0, 0)), $"Painting offset {Offset(Painting)}.");
    }

    [Fact]
    public void PictureInACorner_EndsAtTheNextWallsSurface_AlsoAfterThatWallChanges()
    {
      // Arrange: A 0.25 m picture on the −X wall, 0.015 m from the plane of the −Y wall, above the wardrobe.
      var editor = HandMadeRoom();
      var map = editor.Map;
      var type = AddType(editor, "picture", new(-0.125f, 0, -0.1f), new(0.125f, 0.02f, 0.1f), EnOccupancy.Surface);
      Add(editor, EnEntityKind.Prop, type, new(0, 0.14f, 1.8f), new(0, 0, 1), EnMount.XMinus, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.PI / 2));
      var picture = map.Entities.Count;

      // Act: Realize; make the −Y wall beside it 0.5 m thick; realize again.
      MapRealizerPlaceholder.Realize(editor);
      var thin = PieceOf(map, EnPieceSource.Entity, picture).Position;
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 1));
      MapRealizerPlaceholder.Realize(editor);
      var thick = PieceOf(map, EnPieceSource.Entity, picture).Position;

      // Assert: Its edge lies on the wall's surface both times, and the second result equals a full realization.
      Assert.True(Near(thin, new Vector3(WallThickness / 2, WallThickness / 2 + 0.125f, 1.8f)), $"By the 0.15 m wall: {thin}.");
      Assert.True(Near(thick, new Vector3(WallThickness / 2, 0.25f + 0.125f, 1.8f)), $"By the 0.5 m wall: {thick}.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
    }

    [Fact]
    public void PictureInACorner_EndsAtTheFrameOfAWindowAddedBesideIt()
    {
      // Arrange: The same picture, realized beside the plain −Y wall.
      var editor = HandMadeRoom();
      var map = editor.Map;
      var type = AddType(editor, "picture", new(-0.125f, 0, -0.1f), new(0.125f, 0.02f, 0.1f), EnOccupancy.Surface);
      Add(editor, EnEntityKind.Prop, type, new(0, 0.14f, 1.8f), new(0, 0, 1), EnMount.XMinus, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.PI / 2));
      var picture = map.Entities.Count;
      MapRealizerPlaceholder.Realize(editor);

      // Act: Cut a window with a 0.02 m frame into that wall and realize again.
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 1), Kind = EnOpeningKind.Window, FrameProtrusion = 0.02f,
      });
      MapRealizerPlaceholder.Realize(editor);

      // Assert: Its edge lies on the frame, and the result equals a full realization.
      var position = PieceOf(map, EnPieceSource.Entity, picture).Position;
      Assert.True(Near(position, new Vector3(WallThickness / 2, WallThickness / 2 + 0.02f + 0.125f, 1.8f)), $"Beside the window: {position}.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
    }

    [Fact]
    public void WardrobeInCorner_MovesOffFloorAndBothWalls()
    {
      // Act/Assert: Up 0.1 m and 0.075 m off the −X and −Y walls; the side at x = 1 has no boundary, so no push back.
      Assert.True(Near(Offset(Wardrobe), new Vector3(WallThickness / 2, WallThickness / 2, SlabThickness / 2)), $"Wardrobe offset {Offset(Wardrobe)}.");
    }

    [Fact]
    public void WardrobeInAThickWallCorner_IsDrawnIntoTheNextCell_SoTheBookcaseThereIsRefused()
    {
      // Arrange: The open stairs hall with a 0.5 m wall on plane X = 0 and a 0.15 m wall on plane Y = 0. Against the
      // Y = 0 wall: a 1 m wide wardrobe in corner cell (0, 0, 0), flush with both walls and touching plane X = 1; a
      // 0.8 m wide bookcase centered in cell (1, 0, 0) (x 1.1..1.9).
      var editor = TestMaps.Stairs.CreateEditor(3);
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 0, 0, 2, 3));
      AddWall(editor, WallThickness, new LilFaceRect(EnDimension.Y, 0, 0, 0, 3, 3));
      var wardrobeType = AddType(editor, "wardrobe", new(-0.5f, -0.3f, 0), new(0.5f, 0.3f, 2f), EnOccupancy.Body);
      var bookcaseType = AddType(editor, "bookcase", new(-0.4f, -0.15f, 0), new(0.4f, 0.15f, 1.8f), EnOccupancy.Body);
      editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = wardrobeType, SpaceId = TestMaps.Stairs.Space, Position = new(0.5f, 0.3f, 0), Anchor = new(0, 0, 0),
        Mount = EnMount.Floor, Rotation = Quaternion.Identity,
      });
      var bookcase = new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = bookcaseType, SpaceId = TestMaps.Stairs.Space, Position = new(1.5f, 0.15f, 0), Anchor = new(1, 0, 0),
        Mount = EnMount.Floor, Rotation = Quaternion.Identity,
      };

      // Act: Try the bookcase; realize and validate what is left.
      var refusal = Assert.Throws<InvalidOperationException>(() => editor.AddEntity(bookcase));
      MapRealizerPlaceholder.Realize(editor);
      var map = editor.Map;
      var result = new MapValidator(map, CnfValidMapOpt.Default with { Enabled = true }).Validate();

      // Assert: The bookcase would overlap the drawn wardrobe, so it is refused; the map stays clean.
      Assert.True(refusal.Message.Contains("overlaps", StringComparison.Ordinal), $"Refusal: {refusal.Message}");
      Assert.True(result.Success && result.Issues.Count == 0,
        $"Issues: {string.Join("; ", result.Issues.Select(issue => $"{issue.Severity} {issue.Code}: {issue.Message}"))}");

      // Assert: The wardrobe is drawn 0.25 m off the thick wall, past plane X = 1 (x 0.25..1.25).
      var (wardrobeMin, wardrobeMax) = DrawnBox(map, 1);
      Assert.True(MathF.Abs(wardrobeMin.X - 0.25f) <= Tolerance && MathF.Abs(wardrobeMax.X - 1.25f) <= Tolerance,
        $"Wardrobe x {wardrobeMin.X}..{wardrobeMax.X}.");
    }

    /// <summary>The world box an unrotated entity's piece is drawn with: its type's box around the piece position.</summary>
    private static (Vector3 Min, Vector3 Max) DrawnBox(LilMap map, int entityId)
    {
      var piece = PieceOf(map, EnPieceSource.Entity, entityId);
      var type = map.EntityTypes[map.Entities[entityId - 1].Type];
      return (piece.Position + type.BoxMin, piece.Position + type.BoxMax);
    }

    [Fact]
    public void UnmountedProbeTouchingNothing_StaysPut()
    {
      // Act/Assert: No offset.
      Assert.True(Near(Offset(Probe), Vector3.Zero), $"Probe offset {Offset(Probe)}.");
    }

    [Fact]
    public void CarriedKeys_GetTheirTablesOffset()
    {
      // Arrange: The hand-made room with a 0.8 × 0.6 m table flush with the −Y wall in cell (2, 0, 0), and keys on its
      // top that touch no boundary themselves.
      var editor = HandMadeRoom();
      var (tableType, keysType) = AddStackTypes(editor, new(-0.4f, -0.3f, 0), new(0.4f, 0.3f, 0.75f));
      var table = editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = tableType, SpaceId = 1, Position = new(2.5f, 0.3f, 0), Anchor = new(2, 0, 0), Mount = EnMount.Floor,
      });
      var keys = AddCarried(editor, keysType, new(2.5f, 0.4f, 0.75f), new(2, 0, 0), table);

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);
      var map = editor.Map;
      var tableOffset = PieceOf(map, EnPieceSource.Entity, table).Position - map.Entities[table - 1].Position;
      var keysOffset = PieceOf(map, EnPieceSource.Entity, keys).Position - map.Entities[keys - 1].Position;

      // Assert: The table moves off the floor and the wall; the keys move exactly with it, so they stay on its top.
      Assert.True(Near(tableOffset, new Vector3(0, WallThickness / 2, SlabThickness / 2)), $"Table offset {tableOffset}.");
      Assert.True(Near(keysOffset, tableOffset), $"Keys offset {keysOffset}, table offset {tableOffset}.");
    }

    [Fact]
    public void Reservation_GetsNoPiece()
    {
      // Arrange/Act: The realized hand-made room.
      var editor = HandMadeRoom();
      MapRealizerPlaceholder.Realize(editor);

      // Assert: Nothing sourced from the reservation.
      Assert.DoesNotContain(editor.Map.Pieces, piece => piece.Source.Kind == EnPieceSource.Entity && piece.Source.Id == Reserve);
    }

    [Fact]
    public void EntityPieces_KeepRotationAndTypeKey()
    {
      // Arrange/Act: The realized hand-made room.
      var editor = HandMadeRoom();
      MapRealizerPlaceholder.Realize(editor);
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

  /// <summary>Pieces of completed placeholder maps: counts, overlaps, and equality with a full realization.</summary>
  public sealed class CompletedMapTests
  {
    [Fact]
    public void PieceCount_MatchesFacesOpeningsAndEntities_PlusFillers()
    {
      foreach (var seed in Enumerable.Range(0, 20))
      {
        // Arrange: A completed placeholder map.
        var map = CompletedWorld(seed).Map;

        // Act: Count faces with a boundary, those cut by an opening, live openings but holes, live features and live
        // non-reserve entities.
        var (boundaryFaces, cutFaces) = (0, 0);
        foreach (var space in map.Spaces.Where(space => !space.Removed))
          foreach (var (_, chunk) in space.Geometry.SortedChunks())
            foreach (var face in chunk.Faces.Where(face => face.BoundaryType != 0))
            {
              boundaryFaces++;
              if (face.Opening != 0) cutFaces++;
            }
        var openings = map.Openings.Count(opening => !opening.Removed && opening.Kind != EnOpeningKind.Hole);
        var features = map.Features.Count(feature => !feature.Removed);
        var entities = map.Entities.Count(entity => !entity.Removed && entity.Kind != EnEntityKind.Reserve);

        // Assert: One piece each, besides the fillers (a room always has corners).
        var expected = boundaryFaces - cutFaces + openings + features + entities;
        var fillers = map.Pieces.Count(piece => IsFiller(map, piece));
        Assert.True(map.Pieces.Count - fillers == expected,
          $"Seed {seed}: {map.Pieces.Count - fillers} pieces besides fillers, " +
          $"expected {boundaryFaces} − {cutFaces} + {openings} + {features} + {entities} = {expected}.");
        Assert.True(fillers > 0, $"Seed {seed}: no fillers.");
      }
    }

    [Fact]
    public void Fillers_OverlapNoPanelOpeningPieceOrOtherFiller()
    {
      var stripFillers = 0;
      var holes = 0;
      foreach (var seed in Enumerable.Range(0, 20))
      {
        // Arrange: A completed placeholder map; the boxes of its face panels, opening pieces and fillers.
        var map = CompletedWorld(seed).Map;
        holes += map.Openings.Count(opening => !opening.Removed && opening.Kind == EnOpeningKind.Hole);
        var boxes = new List<(int SpaceId, string Name, Vector3 Min, Vector3 Max, bool Filler)>();
        foreach (var piece in map.Pieces)
        {
          if (IsFiller(map, piece))
            boxes.Add((piece.SpaceId, $"filler {piece.Source.Kind} {piece.Source.Id} at {piece.Position}", piece.Position, piece.Position + piece.Scale, true));
          else if (piece.Source.Kind == EnPieceSource.Faces && piece.Source.Rect is { } rect)
            boxes.Add(PanelBox(map, piece.SpaceId, $"face {rect}", rect, default));
          else if (piece.Source.Kind == EnPieceSource.Opening)
          {
            var opening = map.Openings[piece.Source.Id - 1];
            var trim = OpeningTrims.Of(map, map.Spaces[opening.SpaceId - 1], opening.Rect);
            if (opening.Kind == EnOpeningKind.Doorway) trim = trim with { MinV = 0 };
            boxes.Add(PanelBox(map, piece.SpaceId, $"opening {opening.Id}", opening.Rect, trim));
          }
        }

        // Act/Assert: No filler (notch or strip) overlaps another box of its space.
        foreach (var strip in boxes.Where(box => box.Filler))
        {
          if (strip.Name.StartsWith("filler Opening", StringComparison.Ordinal)) stripFillers++;
          foreach (var other in boxes.Where(box => box.SpaceId == strip.SpaceId && box != strip))
            Assert.False(Overlap(strip.Min, strip.Max, other.Min, other.Max),
              $"Seed {seed}: {strip.Name} {strip.Min}–{strip.Max} overlaps {other.Name} {other.Min}–{other.Max}.");
        }
      }

      // Assert: The sweep had strip fillers and holes.
      Assert.True(stripFillers > 0 && holes > 0,
        $"Strip fillers {stripFillers}, holes {holes}: the maps should have both, or the test checks less than meant.");
    }

    /// <summary>The box of a panel: a rect less trims, as deep as its boundary type, centered on its plane.</summary>
    private static (int, string, Vector3, Vector3, bool) PanelBox(LilMap map, int spaceId, string name, LilFaceRect rect, OpeningTrim trim)
    {
      var type = map.Spaces[spaceId - 1].GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType;
      var half = map.BoundaryTypes[type].Thickness / 2;
      var (u, v) = (Unit(rect.Axis.GetU()), Unit(rect.Axis.GetV()));
      var normal = Unit(rect.Axis);
      var min = normal * (rect.Plane - half) + u * (rect.MinU + trim.MinU) + v * (rect.MinV + trim.MinV);
      var max = normal * (rect.Plane + half) + u * (rect.MaxU - trim.MaxU) + v * (rect.MaxV - trim.MaxV);
      return (spaceId, name, min, max, false);
    }

    /// <summary>Whether two boxes overlap by more than <see cref="Tolerance"/> on every axis.</summary>
    private static bool Overlap(Vector3 minA, Vector3 maxA, Vector3 minB, Vector3 maxB) =>
      minA.X < maxB.X - Tolerance && minB.X < maxA.X - Tolerance && minA.Y < maxB.Y - Tolerance && minB.Y < maxA.Y - Tolerance
      && minA.Z < maxB.Z - Tolerance && minB.Z < maxA.Z - Tolerance;

    [Fact]
    public void Realize_CleanMap_ChangesNothing()
    {
      // Arrange: A completed, realized map and a copy of it.
      var map = CompletedWorld(3).Map;
      var before = WorldCopy.Copy(new LilWorld { Map = map })!.Map;

      // Act: Realize again.
      var realized = MapRealizerPlaceholder.Realize(new LevelMapEditor(map, 3));

      // Assert: Nothing to do; the map, revisions included, is unchanged.
      Assert.False(realized, "A clean map should not be realized again.");
      DeepAssert.Equal(before, map);
    }

    [Fact]
    public void CompletedMap_EqualsFullRealization()
    {
      foreach (var seed in Enumerable.Range(0, 10))
      {
        // Arrange/Act: A completed map (realized once, at the end).
        var map = CompletedWorld(seed).Map;

        // Assert: The same content as a full realization from scratch.
        MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
      }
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

      // Assert: One piece fewer, none sourced from it, and its chunks stale.
      Assert.True(map.Pieces.Count == count - 1, $"{map.Pieces.Count} pieces, expected {count - 1}.");
      Assert.DoesNotContain(map.Pieces, piece => piece.Source.Kind == EnPieceSource.Entity && piece.Source.Id == spawn.Id);
      Assert.True(MapCompare.StaleChunks(map).Count > 0, "Removing an entity should leave stale chunks.");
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
      Assert.True(Near(piece.Position - spawn.Position, new Vector3(0, 0, DebugStructure.SlabThickness / 2)),
        $"Spawn piece at {piece.Position}, spawn at {spawn.Position}.");
    }
  }

  #endregion

  #region Incremental realization

  /// <summary>Realizing again after edits redoes only what changed, across chunk borders, and matches a full realization.</summary>
  public sealed class IncrementalTests
  {
    /// <summary>Boundary type indices of <see cref="TwoChunkMap"/>.</summary>
    private const ushort Wall = 1, ThickWall = 2;

    /// <summary>Thickness of <see cref="ThickWall"/>, meters.</summary>
    private const float ThickWallThickness = 0.4f;

    /// <summary>Entity id of the crate in <see cref="TwoChunkMap"/>.</summary>
    private const int Crate = 1;

    /// <summary>
    /// Space 1, area 1 owning cells (12..19, 0..2, 0..1), across the chunk plane X = 16; walls on plane Y = 0 over
    /// X 12..19 and on plane X = 16 over Y 0..2 (faces owned by cells X = 16, chunk (1, 0, 0)); a 0.5 m crate (Body,
    /// unmounted) in cell (15, 1, 0) touching the plane X = 16 from below. Realized once.
    /// </summary>
    private static LevelMapEditor TwoChunkMap()
    {
      var editor = new LevelMapEditor(new LilMap(), 1);
      editor.AddSpace();
      var area = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.room"] });
      editor.FillOwners(1, new LilBox(new LilPoint(12, 0, 0), new LilPoint(8, 3, 2)), area);
      editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = WallThickness,
      });
      editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "wall.thick", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = ThickWallThickness,
      });
      editor.FillFaces(1, new LilFaceRect(EnDimension.Y, 0, 12, 0, 8, 2), new LilFace(Wall, 0, 0, 0));
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), new LilFace(Wall, 0, 0, 0));
      var crate = AddType(editor, "crate", new(-0.25f, -0.25f, 0), new(0.25f, 0.25f, 0.5f), EnOccupancy.Body);
      Add(editor, EnEntityKind.Prop, crate, new(15.75f, 1.5f, 0.2f), new(15, 1, 0), EnMount.None);
      MapRealizerPlaceholder.Realize(editor);
      return editor;
    }

    [Fact]
    public void FaceEditInOneChunk_RedoesOnlyPiecesTouchingIt()
    {
      // Arrange: The realized two-chunk map; the face pieces of chunk (0, 0, 0).
      var editor = TwoChunkMap();
      var map = editor.Map;
      var westFaces = map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Faces && piece.Source.Rect!.Value.GetCells(EnFaceSide.B).Min.X < 16)
        .ToList();

      // Act: Thicken one wall face at X = 18 (chunk (1, 0, 0)), then realize.
      editor.SetFace(1, new LilFaceRef(new LilPoint(18, 0, 0), EnDimension.Y), new LilFace(ThickWall, 0, 0, 0));
      MapRealizerPlaceholder.Realize(editor);

      // Assert: The west face pieces are the same instances, in order, at the front; the content matches a full
      // realization, the thick face included.
      Assert.True(map.Pieces.Take(westFaces.Count).Zip(westFaces, ReferenceEquals).All(same => same), "West face pieces were redone.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
      Assert.Contains(map.Pieces, piece => map.Strings[piece.AssetKey] == "wall.thick");
    }

    [Fact]
    public void FillerAcrossChunkBorder_FollowsFaceEditInTheOtherChunk()
    {
      // Arrange: The two-chunk map with the Y = 0 wall opened east of X = 16, so the walls meet in an L at (16, 0)
      // (wall X = 16 in chunk (1, 0, 0), wall Y = 0 ending in chunk (0, 0, 0)); realized.
      var editor = TwoChunkMap();
      var map = editor.Map;
      editor.FillFaces(1, new LilFaceRect(EnDimension.Y, 0, 16, 0, 4, 2), default);
      MapRealizerPlaceholder.Realize(editor);
      var fillersBefore = map.Pieces.Count(piece => piece.Source.Kind == EnPieceSource.Cells);

      // Act: Thicken the last Y = 0 face before the corner (cell X = 15, chunk (0, 0, 0)), then realize.
      editor.SetFace(1, new LilFaceRef(new LilPoint(15, 0, 0), EnDimension.Y), new LilFace(ThickWall, 0, 0, 0));
      MapRealizerPlaceholder.Realize(editor);

      // Assert: The corner had fillers (2 rows); the lower one follows the thick face; the same as a full realization.
      Assert.True(fillersBefore == 2, $"{fillersBefore} fillers before.");
      var lower = Assert.Single(map.Pieces, piece => piece.Source.Kind == EnPieceSource.Cells && piece.Position.Z < 0.5f);
      Assert.True(MathF.Abs(lower.Position.Y + ThickWallThickness / 2) <= Tolerance, $"Filler at {lower.Position}.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
    }

    [Fact]
    public void WallRemoved_RemovesItsFillers()
    {
      // Arrange: The two-chunk map with the Y = 0 wall opened east of X = 16, so the walls meet in an L at (16, 0); realized.
      var editor = TwoChunkMap();
      var map = editor.Map;
      editor.FillFaces(1, new LilFaceRect(EnDimension.Y, 0, 16, 0, 4, 2), default);
      MapRealizerPlaceholder.Realize(editor);

      // Act: Open the X = 16 wall, then realize.
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), default);
      MapRealizerPlaceholder.Realize(editor);

      // Assert: No filler is left; the same as a full realization.
      Assert.DoesNotContain(map.Pieces, piece => piece.Source.Kind == EnPieceSource.Cells);
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
    }

    [Fact]
    public void WallInNeighboringPlusChunk_Changed_RedoesEntityOffset()
    {
      // Arrange: The realized two-chunk map; the crate is pushed off the wall at X = 16 by half its thickness.
      var editor = TwoChunkMap();
      var map = editor.Map;
      var before = PieceOf(map, EnPieceSource.Entity, Crate).Position.X;
      Assert.True(MathF.Abs(before - (15.75f - WallThickness / 2)) <= Tolerance, $"Crate piece X {before}.");

      // Act: Thicken the wall at X = 16 (its faces belong to chunk (1, 0, 0), the crate to chunk (0, 0, 0)), realize.
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), new LilFace(ThickWall, 0, 0, 0));
      MapRealizerPlaceholder.Realize(editor);

      // Assert: The crate's piece follows the thicker wall.
      var after = PieceOf(map, EnPieceSource.Entity, Crate).Position.X;
      Assert.True(MathF.Abs(after - (15.75f - ThickWallThickness / 2)) <= Tolerance, $"Crate piece X {after}.");
    }

    /// <summary>
    /// Space 1 with area 1 owning the cells up to 5 away from a cell, and a boundary of a thickness on each of the given
    /// faces. Not realized.
    /// </summary>
    private static LevelMapEditor AreaAround(LilPoint cell, params (LilFaceRef Face, float Thickness)[] boundaries)
    {
      var editor = new LevelMapEditor(new LilMap(), 1);
      editor.AddSpace();
      var area = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.room"] });
      editor.FillOwners(1, new LilBox(new LilPoint(cell.X - 5, cell.Y - 5, cell.Z - 5), new LilPoint(11, 11, 11)), area);
      foreach (var (face, thickness) in boundaries)
      {
        var type = editor.AddBoundaryType(new LilBoundaryTypeSpec
        {
          Key = $"boundary.{thickness}", Kind = face.Axis == EnDimension.Z ? EnBoundaryKind.Slab : EnBoundaryKind.Wall,
          Flags = EnBoundaryFlags.BlocksMovement, Thickness = thickness,
        });
        editor.SetFace(1, face, new LilFace(type, 0, 0, 0));
      }
      return editor;
    }

    /// <summary>Add an unmounted 1 m cube filling a cell, which may clip 0.2 m into walls on every side; returns its id.</summary>
    private static int AddCube(LevelMapEditor editor, LilPoint cell)
    {
      var type = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "cube", BoxMin = new Vector3(-0.5f), BoxMax = new Vector3(0.5f), InnerMin = new Vector3(-0.3f), InnerMax = new Vector3(0.3f),
        Occupancy = EnOccupancy.Body,
      });
      return editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = type, SpaceId = 1, Position = new Vector3(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f), Anchor = cell,
        Mount = EnMount.None,
      });
    }

    /// <summary>How far an entity's piece is drawn from its logical position.</summary>
    private static Vector3 ShiftOf(LilMap map, int entityId) => PieceOf(map, EnPieceSource.Entity, entityId).Position - map.Entities[entityId - 1].Position;

    /// <summary>Make a cell unusable for the things beside it: solid, or owned by nobody.</summary>
    private static void Close(LevelMapEditor editor, LilPoint cell, bool isSolid)
    {
      if (isSolid) editor.FillCells(1, LilBox.FromCell(cell), LilCell.Solid(0));
      else editor.FillOwners(1, LilBox.FromCell(cell), 0);
    }

    [Theory]
    [InlineData(EnDimension.X, true)]
    [InlineData(EnDimension.X, false)]
    [InlineData(EnDimension.Y, true)]
    [InlineData(EnDimension.Y, false)]
    [InlineData(EnDimension.Z, true)]
    [InlineData(EnDimension.Z, false)]
    public void CellBeyondMinusSide_InTheNextChunk_Changed_RedoesEntityOffset(EnDimension axis, bool isSolid)
    {
      // Arrange: A cube in a cell that is the first of its chunk along the axis and inside it along the others, pushed
      // half a 0.5 m boundary on its plus side toward the free cell before it; realized.
      var cell = axis switch { EnDimension.X => new LilPoint(16, 5, 1), EnDimension.Y => new LilPoint(5, 16, 1), _ => new LilPoint(5, 5, 4) };
      var editor = AreaAround(cell, (new LilFaceRef(cell.Move(axis, 1), axis), 0.5f));
      var map = editor.Map;
      var cube = AddCube(editor, cell);
      MapRealizerPlaceholder.Realize(editor);
      var before = ShiftOf(map, cube);
      Assert.True(Near(before, -0.25f * Unit(axis)), $"{axis}: shift {before} before.");

      // Act: Close the cell before it, in the previous chunk, realize.
      Close(editor, cell.Move(axis, -1), isSolid);
      MapRealizerPlaceholder.Realize(editor);

      // Assert: The cube may not leave its cell any more, so it is back in place and clips the boundary, as in a full
      // realization.
      var after = ShiftOf(map, cube);
      Assert.True(Near(after, Vector3.Zero), $"{axis}: shift {after} after.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
    }

    [Fact]
    public void FarWallBeyondPlusSide_InTheNextChunk_Changed_RedoesEntityOffset()
    {
      // Arrange: A cube in cell (14, 5, 1) between a 0.5 m wall on its plane X = 14 and a 0.8 m one across the free cell
      // beside it, on plane X = 16, whose face belongs to the next chunk; realized.
      var cell = new LilPoint(14, 5, 1);
      var editor = AreaAround(cell, (new LilFaceRef(cell, EnDimension.X), 0.5f), (new LilFaceRef(new LilPoint(16, 5, 1), EnDimension.X), 0.8f));
      var map = editor.Map;
      var cube = AddCube(editor, cell);
      MapRealizerPlaceholder.Realize(editor);
      var before = ShiftOf(map, cube);
      Assert.True(Near(before, new Vector3(0.25f, 0, 0)), $"Shift {before} before.");

      // Act: Add a window whose frame stands 0.45 m out of the far wall, realize.
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 16, 5, 1, 1, 1), Kind = EnOpeningKind.Window, PassableFrom = EnOpeningPass.Both,
        FrameProtrusion = 0.45f,
      });
      MapRealizerPlaceholder.Realize(editor);

      // Assert: The cube is centered between the near wall and the frame, as in a full realization.
      var after = ShiftOf(map, cube);
      Assert.True(Near(after, new Vector3(0.2f, 0, 0)), $"Shift {after} after.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
    }

    [Fact]
    public void CellBeyondMinusSideOfTheRoot_Changed_RedoesCarriedItem()
    {
      // Arrange: A bench over cells (16..18, 5, 1), pushed off a 0.5 m wall on plane X = 19 toward the free cell before
      // it, and keys on it in cell 18, whose own neighborhood stays in the bench's chunk; realized.
      var cell = new LilPoint(17, 5, 1);
      var editor = AreaAround(cell, (new LilFaceRef(new LilPoint(19, 5, 1), EnDimension.X), 0.5f));
      var map = editor.Map;
      var benchType = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "bench", BoxMin = new(-1.5f, -0.25f, 0), BoxMax = new(1.5f, 0.25f, 0.5f), InnerMin = new(-1.3f, -0.25f, 0), InnerMax = new(1.3f, 0.25f, 0.5f),
        Occupancy = EnOccupancy.Body, Surfaces = [new LilEntitySurface(new Vector3(-1.5f, -0.25f, 0.5f), new Vector3(1.5f, 0.25f, 0.5f))],
      });
      var (_, keysType) = AddStackTypes(editor, new(-0.1f, -0.1f, 0), new(0.1f, 0.1f, 0.1f));
      var bench = editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = benchType, SpaceId = 1, Position = new(17.5f, 5.5f, 1f), Anchor = cell, Mount = EnMount.None,
      });
      var keys = AddCarried(editor, keysType, new(18.5f, 5.5f, 1.5f), new(18, 5, 1), bench);
      MapRealizerPlaceholder.Realize(editor);
      var before = ShiftOf(map, keys);
      Assert.True(Near(before, new Vector3(-0.25f, 0, 0)), $"Keys' shift {before} before.");

      // Act: Fill the cell before the bench, in the previous chunk, realize.
      Close(editor, new LilPoint(15, 5, 1), isSolid: true);
      MapRealizerPlaceholder.Realize(editor);

      // Assert: The keys move back with the bench, which may not leave its cells any more, as in a full realization.
      var after = ShiftOf(map, keys);
      Assert.True(Near(after, Vector3.Zero), $"Keys' shift {after} after.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
    }

    [Fact]
    public void WallTouchingOnlyTheSupport_Changed_RedoesCarriedItem()
    {
      // Arrange: The realized two-chunk map with a 1.8 m bench over cells (14..15, 2, 0) touching the wall at X = 16, and
      // keys on its −X end in cell 14, whose own neighborhood stays in chunk (0, 0, 0); realized.
      var editor = TwoChunkMap();
      var map = editor.Map;
      var (benchType, keysType) = AddStackTypes(editor, new(-0.9f, -0.25f, 0), new(0.9f, 0.25f, 0.5f));
      var bench = editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = benchType, SpaceId = 1, Position = new(15.1f, 2.5f, 0), Anchor = new(15, 2, 0), Mount = EnMount.None,
      });
      var keys = AddCarried(editor, keysType, new(14.3f, 2.5f, 0.5f), new(14, 2, 0), bench);
      MapRealizerPlaceholder.Realize(editor);
      var before = PieceOf(map, EnPieceSource.Entity, keys).Position.X;
      Assert.True(MathF.Abs(before - (14.3f - WallThickness / 2)) <= Tolerance, $"Keys piece X {before}.");

      // Act: Thicken the wall at X = 16 (chunk (1, 0, 0)), realize.
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), new LilFace(ThickWall, 0, 0, 0));
      MapRealizerPlaceholder.Realize(editor);

      // Assert: The keys' piece follows the bench's; the same as a full realization.
      var after = PieceOf(map, EnPieceSource.Entity, keys).Position.X;
      var benchShift = PieceOf(map, EnPieceSource.Entity, bench).Position.X - map.Entities[bench - 1].Position.X;
      Assert.True(MathF.Abs(after - (14.3f - ThickWallThickness / 2)) <= Tolerance && MathF.Abs(after - 14.3f - benchShift) <= Tolerance,
        $"Keys piece X {after}, bench shift {benchShift}.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
    }

    [Fact]
    public void WallTouchingOnlyTheRoot_Changed_RedoesItemTwoLevelsUp()
    {
      // Arrange: The realized two-chunk map with the bench touching the wall at X = 16, a 0.2 m tray on its −X end and
      // keys on the tray (level 2), both in cell 14; realized.
      var editor = TwoChunkMap();
      var map = editor.Map;
      var (benchType, keysType) = AddStackTypes(editor, new(-0.9f, -0.25f, 0), new(0.9f, 0.25f, 0.5f));
      var trayType = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "tray", BoxMin = new(-0.1f, -0.1f, 0), BoxMax = new(0.1f, 0.1f, 0.02f), Occupancy = EnOccupancy.Body, RestFaces = EnRestFaces.Bottom,
        Surfaces = [new LilEntitySurface(new Vector3(-0.1f, -0.1f, 0.02f), new Vector3(0.1f, 0.1f, 0.02f))],
      });
      var bench = editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = benchType, SpaceId = 1, Position = new(15.1f, 2.5f, 0), Anchor = new(15, 2, 0), Mount = EnMount.None,
      });
      var tray = AddCarried(editor, trayType, new(14.3f, 2.5f, 0.5f), new(14, 2, 0), bench);
      var keys = AddCarried(editor, keysType, new(14.3f, 2.5f, 0.52f), new(14, 2, 0), tray);
      MapRealizerPlaceholder.Realize(editor);
      var before = PieceOf(map, EnPieceSource.Entity, keys).Position.X;
      Assert.True(MathF.Abs(before - (14.3f - WallThickness / 2)) <= Tolerance, $"Keys piece X {before}: the root's offset.");

      // Act: Thicken the wall at X = 16 (chunk (1, 0, 0)), realize.
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), new LilFace(ThickWall, 0, 0, 0));
      MapRealizerPlaceholder.Realize(editor);

      // Assert: The keys' piece follows the bench's, as the tray's does; the same as a full realization.
      var after = PieceOf(map, EnPieceSource.Entity, keys).Position.X;
      var trayAfter = PieceOf(map, EnPieceSource.Entity, tray).Position.X;
      Assert.True(MathF.Abs(after - (14.3f - ThickWallThickness / 2)) <= Tolerance && MathF.Abs(after - trayAfter) <= Tolerance,
        $"Keys piece X {after}, tray piece X {trayAfter}.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
    }

    [Fact]
    public void EditSequence_RealizedAfterEach_EqualsFullRealization()
    {
      // Arrange: The realized two-chunk map.
      var editor = TwoChunkMap();
      var map = editor.Map;
      var crate = map.Entities[Crate - 1].Type;
      Action[] edits =
      [
        () => editor.AddOpening(new LilOpeningSpec
        {
          SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 15, 0, 2, 2), Kind = EnOpeningKind.Doorway, PassableFrom = EnOpeningPass.Both,
        }),
        () => Add(editor, EnEntityKind.Prop, crate, new(18.5f, 1.5f, 0), new(18, 1, 0), EnMount.None),
        () => editor.FillFaces(1, new LilFaceRect(EnDimension.Y, 0, 12, 0, 3, 2), new LilFace(ThickWall, 0, 0, 0)),
        () => editor.RemoveOpening(1),
        () => editor.RemoveEntity(Crate),
        () => editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), default),
        () => editor.AddOpening(new LilOpeningSpec
        {
          SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 13, 1, 1, 1), Kind = EnOpeningKind.Window, PassableFrom = EnOpeningPass.Both,
        }),
      ];

      foreach (var (edit, index) in edits.Select((edit, index) => (edit, index)))
      {
        // Act: The edit, then realization.
        edit();
        Assert.True(MapRealizerPlaceholder.Realize(editor), $"Edit {index}: nothing to realize.");

        // Assert: The same content as a full realization; nothing stale.
        MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
        Assert.True(MapCompare.StaleChunks(map).Count == 0, $"Edit {index}: stale {string.Join(", ", MapCompare.StaleChunks(map))}.");
      }
    }

    [Fact]
    public void ConsumerRedrawingChangedChunks_MatchesAllPieces()
    {
      // Arrange: The realized two-chunk map; a consumer holding its pieces grouped by the chunk of their position,
      // and the revision they match.
      var editor = TwoChunkMap();
      var map = editor.Map;
      var crate = map.Entities[Crate - 1].Type;
      var drawn = GroupByPositionChunk(map.Pieces);
      var drawnRevision = map.RealizedRevision;
      Action[] edits =
      [
        // The crate (chunk (0, 0, 0)) is redone through the wall at X = 16, whose faces belong to chunk (1, 0, 0).
        () => editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), new LilFace(ThickWall, 0, 0, 0)),
        () => editor.AddOpening(new LilOpeningSpec
        {
          SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 15, 0, 2, 2), Kind = EnOpeningKind.Doorway, PassableFrom = EnOpeningPass.Both,
        }),
        () => Add(editor, EnEntityKind.Prop, crate, new(18.5f, 1.5f, 0), new(18, 1, 0), EnMount.None),
        () => editor.FillFaces(1, new LilFaceRect(EnDimension.Y, 0, 12, 0, 3, 2), new LilFace(ThickWall, 0, 0, 0)),
        () => editor.RemoveOpening(1),
        () => editor.RemoveEntity(Crate),
        () => editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), default),
        () => editor.AddOpening(new LilOpeningSpec
        {
          SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 13, 1, 1, 1), Kind = EnOpeningKind.Window, PassableFrom = EnOpeningPass.Both,
        }),
        // Only the hidden sides of the wall panel at x = 15 change, in chunk (0, 0, 0); the edit lies in chunk (1, 0, 0).
        () => editor.SetFace(1, new LilFaceRef(new LilPoint(16, 0, 0), EnDimension.Y), default),
      ];

      foreach (var (edit, index) in edits.Select((edit, index) => (edit, index)))
      {
        // Act: The edit and realization; the consumer redraws only the chunks changed since the revision it drew.
        edit();
        Assert.True(MapRealizerPlaceholder.Realize(editor), $"Edit {index}: nothing to realize.");
        var current = GroupByPositionChunk(map.Pieces);
        foreach (var space in map.Spaces.Where(space => !space.Removed))
          foreach (var chunk in space.ChunksChangedSince(drawnRevision))
          {
            var key = (space.Id, chunk);
            if (current.TryGetValue(key, out var pieces)) drawn[key] = pieces;
            else drawn.Remove(key);
          }
        drawnRevision = map.RealizedRevision;

        // Assert: The consumer's groups hold exactly the map's pieces.
        AssertSameGroups(current, drawn, $"Edit {index}");
      }
    }

    /// <summary>Pieces grouped by space and by the chunk of their position (the cell it lies in), as a consumer draws them.</summary>
    private static Dictionary<(int SpaceId, LilPoint Chunk), List<LilPiece>> GroupByPositionChunk(IEnumerable<LilPiece> pieces) =>
      pieces.GroupBy(piece => (piece.SpaceId, LilSpace.ChunkKeyOf(new LilPoint(
          (int)MathF.Floor(piece.Position.X), (int)MathF.Floor(piece.Position.Y), (int)MathF.Floor(piece.Position.Z)))))
        .ToDictionary(group => group.Key, group => group.ToList());

    /// <summary>Assert two groupings have the same keys and, per key, the same pieces in any order.</summary>
    private static void AssertSameGroups(Dictionary<(int SpaceId, LilPoint Chunk), List<LilPiece>> expected,
      Dictionary<(int SpaceId, LilPoint Chunk), List<LilPiece>> actual, string step)
    {
      var expectedKeys = expected.Keys.OrderBy(key => key.ToString()).ToList();
      var actualKeys = actual.Keys.OrderBy(key => key.ToString()).ToList();
      Assert.True(expectedKeys.SequenceEqual(actualKeys),
        $"{step}: drawn chunks [{string.Join(", ", actualKeys)}], expected [{string.Join(", ", expectedKeys)}].");
      foreach (var key in expectedKeys)
      {
        var left = actual[key].ToList();
        var missing = expected[key].Where(piece => !left.Remove(piece)).ToList();
        Assert.True(missing.Count == 0 && left.Count == 0,
          $"{step}: chunk {key} is stale: {missing.Count} pieces missing, {left.Count} extra.");
      }
    }

    [Fact]
    public void Realize_RecordsRealizedRevisionAndBeginsNewOne()
    {
      // Arrange: The realized two-chunk map at revision 1; a new revision with an edit.
      var editor = TwoChunkMap();
      var map = editor.Map;
      editor.BeginRevision();
      editor.SetFace(1, new LilFaceRef(new LilPoint(18, 0, 0), EnDimension.Y), new LilFace(ThickWall, 0, 0, 0));

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);

      // Assert: Realized at 2, now at 3.
      Assert.True(map.RealizedRevision == 2 && map.Revision == 3, $"Realized {map.RealizedRevision}, revision {map.Revision}.");
    }
  }

  #endregion

  #region Joined windows

  /// <summary>Window parts: joined windows realize as the parts of one wide window.</summary>
  public sealed class JoinedWindowTests
  {
    /// <summary>
    /// A wall on plane Y = 0 (x 0..5, rows 0–1) of a room owning cells (0..5, 0..1, 0..1), with 1×1 windows on row 1 at
    /// x = 0, 1, 2 (ids 1–3) and x = 4 (id 4); links: 1–2 and 2–3 joined (ids 1, 2). Not realized yet.
    /// </summary>
    private static LevelMapEditor WallWithWindows()
    {
      var editor = new LevelMapEditor(new LilMap(), 1);
      var space = editor.AddSpace();
      var area = editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["s.room"] });
      editor.FillOwners(space, new LilBox(new LilPoint(0, 0, 0), new LilPoint(6, 2, 2)), area);
      const EnBoundaryFlags flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = flags, Thickness = WallThickness });
      editor.FillFaces(space, new LilFaceRect(EnDimension.Y, 0, 0, 0, 6, 2), new LilFace(wall, 0, 0, 0));
      foreach (var x in new[] { 0, 1, 2, 4 })
        editor.AddOpening(new LilOpeningSpec { SpaceId = space, Rect = new LilFaceRect(EnDimension.Y, 0, x, 1, 1, 1), Kind = EnOpeningKind.Window });
      editor.AddLink(Joined(1, 2));
      editor.AddLink(Joined(2, 3));
      return editor;
    }

    /// <summary>Spec of a joined link between two openings.</summary>
    private static LilObjectLinkSpec Joined(int a, int b) =>
      new() { Kind = EnObjectLinkKind.Joined, A = LilMapObjectRef.Opening(a), B = LilMapObjectRef.Opening(b) };

    /// <summary>The piece key of each opening 1–4.</summary>
    private static string[] KeysOfWindows(LilMap map) =>
      Enumerable.Range(1, 4).Select(id => map.Strings[OpeningPieceOf(map, id).AssetKey]).ToArray();

    [Fact]
    public void Realize_JoinedChainAndLoneWindow_PicksPartKeys()
    {
      // Arrange: The wall.
      var editor = WallWithWindows();

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);

      // Assert: The chain is left, middle, right (U ascending); the lone window is small.
      Assert.Equal([MapRealizerPlaceholder.WindowLeftKey, MapRealizerPlaceholder.WindowMiddleKey, MapRealizerPlaceholder.WindowRightKey,
        MapRealizerPlaceholder.WindowKey],
        KeysOfWindows(editor.Map));
    }

    [Fact]
    public void Realize_ReversedLinkEnds_PicksTheSameKeys()
    {
      // Arrange: The wall with its links stored the other way round.
      var editor = WallWithWindows();
      foreach (var link in editor.Map.ObjectLinks) (link.A, link.B) = (link.B, link.A);

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);

      // Assert: Sides come from the rects, not from the end order.
      Assert.Equal([MapRealizerPlaceholder.WindowLeftKey, MapRealizerPlaceholder.WindowMiddleKey, MapRealizerPlaceholder.WindowRightKey,
        MapRealizerPlaceholder.WindowKey],
        KeysOfWindows(editor.Map));
    }

    [Fact]
    public void Realize_AfterUnjoining_RedoesBothWindowsLikeAFullRealization()
    {
      // Arrange: The wall, realized; a new revision.
      var editor = WallWithWindows();
      MapRealizerPlaceholder.Realize(editor);
      editor.BeginRevision();

      // Act: Unjoin 2–3 and realize again.
      editor.RemoveLink(2);
      MapRealizerPlaceholder.Realize(editor);

      // Assert: Window 2 is now the right end, window 3 small; the same as realizing the map from scratch.
      Assert.Equal([MapRealizerPlaceholder.WindowLeftKey, MapRealizerPlaceholder.WindowRightKey, MapRealizerPlaceholder.WindowKey,
        MapRealizerPlaceholder.WindowKey],
        KeysOfWindows(editor.Map));
      Assert.Equal(KeysOfWindows(FullyRealized(editor.Map)), KeysOfWindows(editor.Map));
    }

    [Fact]
    public void Realize_AfterRemovingAJoinedWindow_TheNeighborBecomesTheEnd()
    {
      // Arrange: The wall, realized; a new revision.
      var editor = WallWithWindows();
      MapRealizerPlaceholder.Realize(editor);
      editor.BeginRevision();

      // Act: Remove window 3 (the right end) and realize again.
      editor.RemoveOpening(3);
      MapRealizerPlaceholder.Realize(editor);

      // Assert: Window 2 is now the right end of a two-part window.
      Assert.True(editor.Map.Strings[OpeningPieceOf(editor.Map, 2).AssetKey] == MapRealizerPlaceholder.WindowRightKey,
        $"Window 2 key: {editor.Map.Strings[OpeningPieceOf(editor.Map, 2).AssetKey]}.");
    }

    [Fact]
    public void Realize_AfterRemovingJoinedPartnerInOtherChunk_RedoesTheSurvivor()
    {
      // Arrange: A wall on plane Y = 0 (x 0..17) with joined windows at x = 15 (chunk 0) and x = 16 (chunk 1), realized;
      // a new revision.
      var editor = new LevelMapEditor(new LilMap(), 1);
      var space = editor.AddSpace();
      var area = editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["s.room"] });
      editor.FillOwners(space, new LilBox(new LilPoint(0, 0, 0), new LilPoint(18, 2, 2)), area);
      const EnBoundaryFlags flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = flags, Thickness = WallThickness });
      editor.FillFaces(space, new LilFaceRect(EnDimension.Y, 0, 0, 0, 18, 2), new LilFace(wall, 0, 0, 0));
      foreach (var x in new[] { ChunkAddressing.ChunkSizeX - 1, ChunkAddressing.ChunkSizeX })
        editor.AddOpening(new LilOpeningSpec { SpaceId = space, Rect = new LilFaceRect(EnDimension.Y, 0, x, 1, 1, 1), Kind = EnOpeningKind.Window });
      editor.AddLink(Joined(1, 2));
      MapRealizerPlaceholder.Realize(editor);
      editor.BeginRevision();

      // Act: Remove the window in chunk 1 and realize again.
      editor.RemoveOpening(2);
      MapRealizerPlaceholder.Realize(editor);

      // Assert: The window in chunk 0 was redone as a small window (its chunk was stamped though nothing in it changed).
      var key = editor.Map.Strings[OpeningPieceOf(editor.Map, 1).AssetKey];
      Assert.True(key == MapRealizerPlaceholder.WindowKey, $"Window 1 key: {key}.");
    }

    [Theory]
    [InlineData(false, false, MapRealizerPlaceholder.WindowKey)]
    [InlineData(false, true, MapRealizerPlaceholder.WindowLeftKey)]
    [InlineData(true, true, MapRealizerPlaceholder.WindowMiddleKey)]
    [InlineData(true, false, MapRealizerPlaceholder.WindowRightKey)]
    public void WindowPartKey_MapsJoinedSides(bool joinedMin, bool joinedMax, string expected)
    {
      // Act/Assert: Each combination of joined sides has its key.
      Assert.Equal(expected, MapRealizerPlaceholder.WindowPartKey(joinedMin, joinedMax));
    }
  }

  #endregion

  #region Opening trims

  /// <summary>Opening pieces cut back where perpendicular boundaries reach into their rects.</summary>
  public sealed class OpeningTrimTests
  {
    /// <summary>Thicknesses of the trim room's boundary types, meters.</summary>
    private const float Thin = 0.15f, Thick = 0.5f, BaseSlab = 0.2f, ThickSlab = 0.4f, CeilingSlab = 0.6f;

    /// <summary>
    /// A room owning cells (0..16, 0..2, 0..4), so it reaches into the next chunk along X and Z, with a thin wall on plane
    /// Y = 0 (x 0..16, rows 0–4) and a <see cref="BaseSlab"/> floor on plane Z = 0. Boundary types are added for the
    /// thin and thick walls and for the thick and ceiling slabs. Not realized.
    /// </summary>
    private sealed class TrimRoom
    {
      /// <summary>The editor.</summary>
      public LevelMapEditor Editor { get; } = new(new LilMap(), 1);

      /// <summary>Wall type <see cref="Thin"/> thick.</summary>
      public ushort ThinWall { get; }

      /// <summary>Wall type <see cref="Thick"/> thick.</summary>
      public ushort ThickWall { get; }

      /// <summary>Slab type <see cref="ThickSlab"/> thick.</summary>
      public ushort Floor { get; }

      /// <summary>Slab type <see cref="CeilingSlab"/> thick.</summary>
      public ushort Ceiling { get; }

      /// <summary>Create the room.</summary>
      public TrimRoom()
      {
        var space = Editor.AddSpace();
        var area = Editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["s.room"] });
        Editor.FillOwners(space, new LilBox(new LilPoint(0, 0, 0), new LilPoint(17, 3, 5)), area);
        ThinWall = Type("wall.thin", EnBoundaryKind.Wall, Thin);
        ThickWall = Type("wall.thick", EnBoundaryKind.Wall, Thick);
        Floor = Type("slab.thick", EnBoundaryKind.Slab, ThickSlab);
        Ceiling = Type("slab.ceiling", EnBoundaryKind.Slab, CeilingSlab);
        var baseSlab = Type("slab", EnBoundaryKind.Slab, BaseSlab);
        Fill(new LilFaceRect(EnDimension.Y, 0, 0, 0, 17, 5), ThinWall);
        Fill(new LilFaceRect(EnDimension.Z, 0, 0, 0, 17, 3), baseSlab);
      }

      /// <summary>Add a boundary type.</summary>
      private ushort Type(string key, EnBoundaryKind kind, float thickness) => Editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = key, Kind = kind, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, Thickness = thickness,
      });

      /// <summary>Fill a rect of faces with a boundary type.</summary>
      public void Fill(LilFaceRect rect, ushort type) => Editor.FillFaces(1, rect, new LilFace(type, 0, 0, 0));

      /// <summary>Add an opening 1 wide in the Y = 0 wall at column x, from a row up, of a height in rows.</summary>
      public int Add(EnOpeningKind kind, int x, int row, int height = 1) =>
        Editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, x, row, 1, height), Kind = kind });

      /// <summary>The opening's piece, after realizing.</summary>
      public LilPiece Piece(int opening)
      {
        MapRealizerPlaceholder.Realize(Editor);
        return OpeningPieceOf(Editor.Map, opening);
      }

      /// <summary>The opening's strip fillers, after realizing.</summary>
      public LilPiece[] Fillers(int opening)
      {
        MapRealizerPlaceholder.Realize(Editor);
        return StripFillersOf(Editor.Map, opening);
      }
    }

    [Theory]
    [InlineData(true, Thick / 2)]
    [InlineData(false, Thin / 2)]
    public void OpeningPiece_InACornerByAWall_IsTrimmedByHalfItsThickness(bool thick, float trim)
    {
      // Arrange: A wall on plane X = 0 (y 0..2, rows 0–4); a window at its corner, x 0, row 1.
      var room = new TrimRoom();
      room.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 5), thick ? room.ThickWall : room.ThinWall);
      var window = room.Add(EnOpeningKind.Window, 0, 1);

      // Act: Realize.
      var piece = room.Piece(window);

      // Assert: Moved along U (X) by the trim and that much narrower; height unchanged.
      Assert.True(Near(piece.Position, new Vector3(trim, 0, 1)) && Near(piece.Scale, new Vector3(1 - trim, 1, 1)),
        $"Pivot {piece.Position}, scale {piece.Scale}.");
    }

    [Fact]
    public void CornerWindow_ByAThickWallInsideOnly_GetsAStripFillerOutside()
    {
      // Arrange: A thick wall on plane X = 0 inside the room (y 0..2, rows 0–4); a window at its corner, x 0, row 1.
      var room = new TrimRoom();
      room.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 5), room.ThickWall);
      var window = room.Add(EnOpeningKind.Window, 0, 1);

      // Act: Realize.
      var filler = Assert.Single(room.Fillers(window));

      // Assert: A plain filler box outside, as wide as the trim and as deep as half the window's wall.
      Assert.True(room.Editor.Map.Strings[filler.AssetKey] == MapRealizerPlaceholder.FillerKey, $"Key {room.Editor.Map.Strings[filler.AssetKey]}.");
      Assert.True(Near(filler.Position, new Vector3(0, -Thin / 2, 1)) && Near(filler.Scale, new Vector3(Thick / 2, Thin / 2, 1))
        && filler.Rotation == Quaternion.Identity, $"Pivot {filler.Position}, scale {filler.Scale}, rotation {filler.Rotation}.");
    }

    [Fact]
    public void DoorPiece_OnAFloorInsideOnly_GetsNoStripUnderIt()
    {
      // Arrange: A doorway at x 8, rows 0–1; the room's floor slab lies inside (y 0..2) only.
      var room = new TrimRoom();
      var door = room.Add(EnOpeningKind.Doorway, 8, 0, 2);

      // Act/Assert: Its piece reaches the floor plane, so nothing is left open under it.
      Assert.True(room.Fillers(door).Length == 0, "A doorway's bottom is not trimmed, so it has no strip there.");
    }

    [Fact]
    public void RemoveOpening_AfterRealization_DropsItsPieceAndStripFillers()
    {
      // Arrange: A realized corner window with its strip filler.
      var room = new TrimRoom();
      room.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 5), room.ThickWall);
      var window = room.Add(EnOpeningKind.Window, 0, 1);
      Assert.True(room.Fillers(window).Length == 1, "The corner window should have a strip filler.");

      // Act: Remove it and realize.
      room.Editor.RemoveOpening(window);
      MapRealizerPlaceholder.Realize(room.Editor);

      // Assert: Nothing of it is left; the result is a full realization.
      var map = room.Editor.Map;
      Assert.False(map.Pieces.Any(piece => piece.Source.Kind == EnPieceSource.Opening && piece.Source.Id == window), "The window left pieces.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
    }

    [Fact]
    public void WindowPiece_BetweenThickSlabs_IsTrimmedAtBothEnds()
    {
      // Arrange: A 0.4 m floor on plane Z = 1 and a 0.6 m ceiling on Z = 2 over x 4..6, y 0..2; a window at x 5, row 1.
      var room = new TrimRoom();
      room.Fill(new LilFaceRect(EnDimension.Z, 1, 4, 0, 3, 3), room.Floor);
      room.Fill(new LilFaceRect(EnDimension.Z, 2, 4, 0, 3, 3), room.Ceiling);
      var window = room.Add(EnOpeningKind.Window, 5, 1);

      // Act: Realize.
      var piece = room.Piece(window);

      // Assert: Raised by half the floor, lowered at the top by half the ceiling; width unchanged.
      Assert.True(Near(piece.Position, new Vector3(5, 0, 1 + ThickSlab / 2)) && Near(piece.Scale, new Vector3(1, 1, 1 - ThickSlab / 2 - CeilingSlab / 2)),
        $"Pivot {piece.Position}, scale {piece.Scale}.");
    }

    [Fact]
    public void WindowPiece_OnTheFloor_IsTrimmedAtTheBottom()
    {
      // Arrange: A window at x 5, row 0, on the room's floor slab.
      var room = new TrimRoom();
      var window = room.Add(EnOpeningKind.Window, 5, 0);

      // Act: Realize.
      var piece = room.Piece(window);

      // Assert: Raised by half the floor slab.
      Assert.True(Near(piece.Position, new Vector3(5, 0, BaseSlab / 2)) && Near(piece.Scale, new Vector3(1, 1, 1 - BaseSlab / 2)),
        $"Pivot {piece.Position}, scale {piece.Scale}.");
    }

    [Fact]
    public void DoorPiece_OnAFloor_KeepsItsBottom_ButIsTrimmedAtTheTopAndSides()
    {
      // Arrange: A doorway at x 8, rows 0–1, on the floor slab; a 0.6 m ceiling on Z = 2 over it (y 0) and a thick wall
      // on plane X = 9 beside it (y 0, rows 0–1).
      var room = new TrimRoom();
      room.Fill(new LilFaceRect(EnDimension.Z, 2, 8, 0, 1, 1), room.Ceiling);
      room.Fill(new LilFaceRect(EnDimension.X, 9, 0, 0, 1, 2), room.ThickWall);
      var door = room.Add(EnOpeningKind.Doorway, 8, 0, 2);

      // Act: Realize.
      var piece = room.Piece(door);

      // Assert: The threshold stays on the floor plane; the max-U side and the top are cut.
      Assert.True(Near(piece.Position, new Vector3(8, 0, 0)) && Near(piece.Scale, new Vector3(1 - Thick / 2, 1, 2 - CeilingSlab / 2)),
        $"Pivot {piece.Position}, scale {piece.Scale}.");
    }

    [Fact]
    public void WideWindowInACorner_TrimsOnlyItsEndPart()
    {
      // Arrange: A thick wall on plane X = 0; windows at x 0 and 1, row 1, joined into one wide window.
      var room = new TrimRoom();
      room.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 5), room.ThickWall);
      var left = room.Add(EnOpeningKind.Window, 0, 1);
      var right = room.Add(EnOpeningKind.Window, 1, 1);
      room.Editor.AddLink(new LilObjectLinkSpec { Kind = EnObjectLinkKind.Joined, A = LilMapObjectRef.Opening(left), B = LilMapObjectRef.Opening(right) });

      // Act: Realize.
      MapRealizerPlaceholder.Realize(room.Editor);
      var map = room.Editor.Map;
      var (leftPiece, rightPiece) = (OpeningPieceOf(map, left), OpeningPieceOf(map, right));

      // Assert: The corner part is cut at its outer end; the other part is whole.
      Assert.True(Near(leftPiece.Position, new Vector3(Thick / 2, 0, 1)) && Near(leftPiece.Scale, new Vector3(1 - Thick / 2, 1, 1)),
        $"Left: pivot {leftPiece.Position}, scale {leftPiece.Scale}.");
      Assert.True(Near(rightPiece.Position, new Vector3(1, 0, 1)) && Near(rightPiece.Scale, Vector3.One),
        $"Right: pivot {rightPiece.Position}, scale {rightPiece.Scale}.");
    }

    [Fact]
    public void OpeningPiece_AfterAPerpendicularWallIsAddedInTheNextChunk_IsRedoneLikeAFullRealization()
    {
      // Arrange: A realized window at x 15, row 1, whose max-U end is the chunk boundary X = 16.
      var room = new TrimRoom();
      var window = room.Add(EnOpeningKind.Window, 15, 1);
      MapRealizerPlaceholder.Realize(room.Editor);

      // Act: Put a thick wall on plane X = 16 (owned by cells of the next chunk), then realize.
      room.Fill(new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 5), room.ThickWall);
      var piece = room.Piece(window);

      // Assert: Cut at its max-U end, as in a full realization.
      Assert.True(Near(piece.Position, new Vector3(15, 0, 1)) && Near(piece.Scale, new Vector3(1 - Thick / 2, 1, 1)),
        $"Pivot {piece.Position}, scale {piece.Scale}.");
      Assert.True(StripFillersOf(room.Editor.Map, window).Length == 1, "The new wall stands inside only, so a strip is left outside.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(room.Editor.Map), room.Editor.Map);
    }

    [Fact]
    public void OpeningPiece_AfterACeilingIsAddedInTheNextChunk_IsRedoneLikeAFullRealization()
    {
      // Arrange: A realized window at x 3, row 3, whose top is the chunk boundary Z = 4.
      var room = new TrimRoom();
      var window = room.Add(EnOpeningKind.Window, 3, 3);
      MapRealizerPlaceholder.Realize(room.Editor);

      // Act: Put a 0.6 m ceiling on plane Z = 4 over it (owned by cells of the next chunk), then realize.
      room.Fill(new LilFaceRect(EnDimension.Z, 4, 3, 0, 1, 3), room.Ceiling);
      var piece = room.Piece(window);

      // Assert: Cut at its top, as in a full realization.
      Assert.True(Near(piece.Position, new Vector3(3, 0, 3)) && Near(piece.Scale, new Vector3(1, 1, 1 - CeilingSlab / 2)),
        $"Pivot {piece.Position}, scale {piece.Scale}.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(room.Editor.Map), room.Editor.Map);
    }

    [Fact]
    public void HoleInTheFloorBesideTheWall_FillsUnderTheWallsFoot_AndRemovingItUndoesThat()
    {
      // Arrange: Outside the Y = 0 wall (y = −1), a 0.4 m floor slab too; realized.
      var room = new TrimRoom();
      room.Fill(new LilFaceRect(EnDimension.Z, 0, 0, -1, 17, 1), room.Floor);
      MapRealizerPlaceholder.Realize(room.Editor);
      var map = room.Editor.Map;
      var before = map.Pieces.Count;
      bool IsFootFiller(LilPiece piece) => IsFiller(map, piece) && piece.Source.Kind == EnPieceSource.Cells
        && Near(piece.Position, new Vector3(5, 0, -ThickSlab / 2)) && Near(piece.Scale, new Vector3(1, Thin / 2, ThickSlab / 2));

      // Act: Cut a hole in the inside floor face at x 5, y 0, and realize.
      var hole = room.Editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.Z, 0, 5, 0, 1, 1), Kind = EnOpeningKind.Hole });
      MapRealizerPlaceholder.Realize(room.Editor);

      // Assert: The hole draws nothing, so the wall's foot over it is filled down through the floor; as a full realization.
      Assert.True(map.Pieces.Count(IsFootFiller) == 1, $"Foot fillers: {map.Pieces.Count(IsFootFiller)}.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);

      // Act: Remove the hole and realize.
      room.Editor.RemoveOpening(hole);
      MapRealizerPlaceholder.Realize(room.Editor);

      // Assert: The filler is gone; the floor face is drawn again; as before.
      Assert.True(!map.Pieces.Any(IsFootFiller) && map.Pieces.Count == before,
        $"Foot fillers {map.Pieces.Count(IsFootFiller)}, pieces {map.Pieces.Count} (before {before}).");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
    }
  }

  #endregion

  #region Missing blocks

  /// <summary>Fillers along missing blocks of a platform, realized again after edits across chunk borders.</summary>
  public sealed class MissingBlockTests
  {
    /// <summary>
    /// A 3×7 platform on walls round its outline, its blocks at x 2, y 2..4 as given, placed at (13, 11): its max-X wall
    /// lies on X = 16, and its row y 5 starts the next chunk (Y = 16).
    /// </summary>
    private static PlatformPlan Platform(char block) => new(
      ["+-+-+-+", "|# # #|", "+ + + +", "|# # #|", "+ + + +", $"|# # {block}|", "+ + + +", $"|# # {block}|", "+ + + +", $"|# # {block}|",
        "+ + + +", "|# # #|", "+ + + +", "|# # #|", "+-+-+-+"], origin: new LilPoint(13, 11, 0));

    /// <summary>Top and finish of the fillers on the X = 16 wall's halves (inner, outer) along a row of cells.</summary>
    private static (float Top, ushort Finish)[] RaisedAt(PlatformPlan plan, int y) => plan.Map.Pieces
      .Where(piece => piece.Source.Kind == EnPieceSource.Cells && piece.Position.Z == 0 && piece.Scale.Y == 1 && piece.Position.Y == y
        && piece.Position.X >= 16 - PlatformPlan.Wall / 2 && piece.Position.X <= 16)
      .Select(piece => (piece.Position.Z + piece.Scale.Z, piece.Finishes.X)).ToArray();

    /// <summary>Realize, then assert the map's pieces are those of a full realization.</summary>
    private static void RealizeAndCompare(PlatformPlan plan)
    {
      MapRealizerPlaceholder.Realize(plan.Editor);
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(plan.Map), plan.Map);
    }

    [Fact]
    public void ThreeBlockGapAlongAnXWall_IsRaisedAlongItsWholeLength()
    {
      // Arrange: A 3-block gap; the wall's middle face there touches no Y or Z face.
      var plan = Platform('x');

      // Act: Realize.
      MapRealizerPlaceholder.Realize(plan.Editor);

      // Assert: Both halves of every wall face along the gap are raised.
      for (var y = 13; y <= 15; y++)
      {
        var raised = RaisedAt(plan, y);
        Assert.True(raised.Length == 2 && raised.All(half => half == (PlatformPlan.Slab / 2, plan.Top)), $"Row {y}: {string.Join(", ", raised)}.");
      }
    }

    [Fact]
    public void BlockClearedRestoredAndHoled_EqualsFullRealizationEachTime()
    {
      // Arrange: The whole platform, realized.
      var plan = Platform('#');
      var block = plan.At(2, 3);
      MapRealizerPlaceholder.Realize(plan.Editor);
      var before = plan.Map.Pieces.Count;

      // Act/Assert: Clear the block: the wall's inner half is raised too.
      plan.SetSlab(block, 0);
      RealizeAndCompare(plan);
      Assert.Equal(2, RaisedAt(plan, block.Y).Length);

      // Act/Assert: Put it back: as before.
      plan.SetSlab(block, plan.SlabType);
      RealizeAndCompare(plan);
      Assert.Single(RaisedAt(plan, block.Y));
      Assert.Equal(before, plan.Map.Pieces.Count);

      // Act/Assert: Cut a hole instead: raised again.
      var hole = plan.CutHole(block);
      RealizeAndCompare(plan);
      Assert.Equal(2, RaisedAt(plan, block.Y).Length);

      // Act/Assert: Remove the hole: as before.
      plan.Editor.RemoveOpening(hole);
      RealizeAndCompare(plan);
      Assert.Equal(before, plan.Map.Pieces.Count);
    }

    [Fact]
    public void SlabAtTheFarEndOfAGap_InTheNextChunk_RedoesTheWholeGap()
    {
      // Arrange: The 3-block gap at y 13..15, realized; the slab at its far end (y 16) lies in the next chunk.
      var plan = Platform('x');
      var end = plan.At(2, 5);
      Assert.Equal(16, end.Y);
      MapRealizerPlaceholder.Realize(plan.Editor);

      // Act: Make that slab thin.
      plan.SetSlab(end, plan.ThinType);
      RealizeAndCompare(plan);

      // Assert: The near end follows it, down to the thin slab.
      var lowered = RaisedAt(plan, 13);
      Assert.True(lowered.Length == 2 && lowered.All(half => half == (PlatformPlan.ThinSlab / 2, plan.ThinTop)), $"{string.Join(", ", lowered)}.");

      // Act: Remove it and the one after it: the gap grows past the limit.
      plan.SetSlab(end, 0);
      plan.SetSlab(plan.At(2, 6), 0);
      RealizeAndCompare(plan);

      // Assert: The near end is low.
      Assert.Empty(RaisedAt(plan, 13));

      // Act: Put both back.
      plan.SetSlab(end, plan.SlabType);
      plan.SetSlab(plan.At(2, 6), plan.SlabType);
      RealizeAndCompare(plan);

      // Assert: Raised again.
      Assert.Equal(2, RaisedAt(plan, 13).Length);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void RandomSlabEdits_AcrossChunkBorders_EqualFullRealizationAfterEach(int seed)
    {
      // Arrange: A random 10×10 platform on random walls over the corner of four chunks, realized.
      var random = new Random(seed);
      var plan = PlatformPlan.Random(random, 10, new LilPoint(11, 11, 0));
      MapRealizerPlaceholder.Realize(plan.Editor);
      for (var edit = 0; edit < 12; edit++)
      {
        // Act: Flip one slab.
        var position = plan.At(random.Next(10), random.Next(10));
        var open = plan.Space.GetFace(new LilFaceRef(position, EnDimension.Z)).BoundaryType == 0;
        plan.SetSlab(position, open ? plan.SlabType : (ushort)0);

        // Assert: As a full realization.
        RealizeAndCompare(plan);
      }
    }
  }

  /// <summary>Fillers beside missing wall blocks and wall holes, realized again after edits across chunk borders.</summary>
  public sealed class MissingWallBlockTests
  {
    /// <summary>Realize, then assert the map's pieces are those of a full realization.</summary>
    private static void RealizeAndCompare(HousePlan plan)
    {
      MapRealizerPlaceholder.Realize(plan.Editor);
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(plan.Map), plan.Map);
    }

    [Fact]
    public void WallBlockClearedRestoredAndHoled_EqualsFullRealizationEachTime()
    {
      // Arrange: A house 2 high whose roof lies on the border of two chunks, realized; its wall on X = 16.
      var plan = new HousePlan(HousePlan.House(), [], origin: new LilPoint(13, 13, 4));
      MapRealizerPlaceholder.Realize(plan.Editor);
      var before = plan.Map.Pieces.Count;
      LilFaceRef[] passage = [plan.At(HousePlan.X(3, 2, -2)), plan.At(HousePlan.X(3, 2, -1))];
      // Fillers outside the wall's plane at the passage: its rim, its threshold and the corner beside it.
      int Outside() => plan.Map.Pieces.Count(piece => piece.Source.Kind == EnPieceSource.Cells && piece.Position is { X: 16, Y: >= 15 });
      var whole = Outside();
      // What the open passage adds: its threshold, its top rim, and the corner beside it on each of the two layers.
      const int openPassage = 4;

      // Act/Assert: Clear the upper block, then the lower one: the rims and then the corner are filled.
      plan.Clear(passage[1]);
      RealizeAndCompare(plan);
      plan.Clear(passage[0]);
      RealizeAndCompare(plan);
      Assert.Equal(whole + openPassage, Outside());

      // Act/Assert: Put them back: as before.
      foreach (var block in passage) plan.Set(block);
      RealizeAndCompare(plan);
      Assert.Equal(before, plan.Map.Pieces.Count);

      // Act/Assert: Cut holes instead, then remove them.
      var holes = passage.Select(plan.CutHole).ToList();
      RealizeAndCompare(plan);
      Assert.Equal(whole + openPassage, Outside());
      foreach (var hole in holes) plan.Editor.RemoveOpening(hole);
      RealizeAndCompare(plan);
      Assert.Equal(before, plan.Map.Pieces.Count);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void SlabAtTheFootOfAWallEnd_InTheChunkBelow_RedoesItsTop(int originZ)
    {
      // Arrange: A corner passage 3 high, at every height against the chunk borders (4 layers), realized.
      var gaps = Enumerable.Range(-3, 3).Select(z => HousePlan.X(3, 2, z));
      var plan = new HousePlan(HousePlan.House(height: 3), gaps, origin: new LilPoint(13, 13, originZ));
      MapRealizerPlaceholder.Realize(plan.Editor);
      int AtTheTop() => plan.Map.Pieces.Count(piece => piece.Source.Kind == EnPieceSource.Cells && piece.Scale.Z > 0.5f
        && piece.Position is { X: 16, Y: > 15 } && piece.Position.Z == originZ - 1);
      Assert.Equal(2, AtTheTop());

      // Act/Assert: Without the floor there, the wall end borders no gap.
      var floor = plan.At(HousePlan.Z(2, 2, -3));
      plan.Clear(floor);
      RealizeAndCompare(plan);
      Assert.Equal(0, AtTheTop());

      // Act/Assert: With it, filled again.
      plan.Set(floor);
      RealizeAndCompare(plan);
      Assert.Equal(2, AtTheTop());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void HoleAtTheHousesCorner_AwayFromFloorAndRoof_EqualsFullRealizationEachTime(int originZ)
    {
      // Arrange: A house 5 high, at every height against the chunk borders (4 layers), realized.
      var plan = new HousePlan(HousePlan.House(height: 5), [], origin: new LilPoint(13, 13, originZ));
      MapRealizerPlaceholder.Realize(plan.Editor);
      var before = plan.Map.Pieces.Count;

      // Act/Assert: Cut three blocks at the corner, one after the other: each time the corner stays filled.
      var blocks = Enumerable.Range(-4, 3).Select(z => plan.At(HousePlan.X(3, 2, z))).ToList();
      var holes = new List<int>();
      foreach (var block in blocks)
      {
        holes.Add(plan.CutHole(block));
        RealizeAndCompare(plan);
        foreach (var cut in blocks.Take(holes.Count))
          Assert.True(plan.Map.Pieces.Any(piece => piece.Source.Kind == EnPieceSource.Cells && piece.Position is { X: >= 16, Y: >= 15 }
            && piece.Position.Z <= cut.Cell.Z + 0.5f && piece.Position.Z + piece.Scale.Z >= cut.Cell.Z + 0.5f), $"No filler at the corner beside {cut}.");
      }

      // Act/Assert: A fourth one makes the gap too high; without them, as before.
      holes.Add(plan.CutHole(plan.At(HousePlan.X(3, 2, -5))));
      RealizeAndCompare(plan);
      foreach (var hole in holes)
      {
        plan.Editor.RemoveOpening(hole);
        RealizeAndCompare(plan);
      }
      Assert.Equal(before, plan.Map.Pieces.Count);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void GapsFollowedAlongAWall_EditsAtTheirFarEnds_EqualFullRealizationEachTime(int originZ)
    {
      // Arrange: A house 5 high across chunk borders: a hole 3 high and wide beside the wall on y = 5, and the roof and the
      // other wall missing beside the corner (4, 0), 4 long; realized.
      var gaps = (from y in Enumerable.Range(2, 3) from z in Enumerable.Range(-4, 3) select HousePlan.X(4, y, z))
        .Concat(Enumerable.Range(0, 4).SelectMany(x => new[] { HousePlan.Z(x, 0, 0), HousePlan.Y(x, 0, -1) })).ToArray();
      var plan = new HousePlan(HousePlan.House(4, 5, 5), gaps, origin: new LilPoint(12, 13, originZ));
      MapRealizerPlaceholder.Realize(plan.Editor);
      var before = plan.Map.Pieces.ToList();

      // Act/Assert: Remove and restore what the gaps end at: the facade above and below the hole, the roof and the wall
      // round the corner, and the side wall; then fill and reopen a block within each gap.
      foreach (var face in new[] { HousePlan.X(4, 4, -1), HousePlan.X(4, 4, -5), HousePlan.Z(3, 1, 0), HousePlan.Y(3, 0, -2), HousePlan.X(4, 0, -1),
        HousePlan.Y(3, 5, -3) })
      {
        plan.Clear(plan.At(face));
        RealizeAndCompare(plan);
        plan.Set(plan.At(face));
        RealizeAndCompare(plan);
        Assert.Equal(before.Count, plan.Map.Pieces.Count);
      }
      foreach (var face in new[] { HousePlan.X(4, 3, -3), HousePlan.Z(2, 0, 0) })
      {
        plan.Set(plan.At(face));
        RealizeAndCompare(plan);
        plan.Clear(plan.At(face));
        RealizeAndCompare(plan);
        Assert.Equal(before.Count, plan.Map.Pieces.Count);
      }
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CornerOpenFromFloorToRoof_EditsOfWhatClosesIt_EqualFullRealizationEachTime(int originZ)
    {
      // Arrange: A house 3 high across chunk borders, its walls missing at the corner (5, 5) from floor to roof, 2 blocks
      // along each side; realized. The roof closes the gap above the floor's edge, the floor the gap below the roof's.
      var gaps = from z in Enumerable.Range(-3, 3) from i in new[] { 3, 4 } from face in new[] { HousePlan.X(5, i, z), HousePlan.Y(i, 5, z) } select face;
      var plan = new HousePlan(HousePlan.House(5, 5, 3), gaps, origin: new LilPoint(12, 13, originZ));
      MapRealizerPlaceholder.Realize(plan.Editor);
      var before = plan.Map.Pieces.Count;

      // Act/Assert: Remove and restore a block of the roof and of the floor over and under the gap, 3 layers from the other.
      foreach (var face in new[] { HousePlan.Z(4, 4, 0), HousePlan.Z(4, 3, 0), HousePlan.Z(4, 4, -3), HousePlan.Z(3, 4, -3) })
      {
        plan.Clear(plan.At(face));
        RealizeAndCompare(plan);
        plan.Set(plan.At(face));
        RealizeAndCompare(plan);
        Assert.Equal(before, plan.Map.Pieces.Count);
      }
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void WallHoleWhereAFloorAndAWallMeet_EditsAtItsFarEnds_EqualFullRealizationEachTime(int originZ)
    {
      // Arrange: The largest hole whose sides are both filled, across chunk borders, realized.
      var plan = HousePlan.WallHole(4, 3, origin: new LilPoint(12, 13, originZ));
      MapRealizerPlaceholder.Realize(plan.Editor);
      var before = plan.Map.Pieces.Count;

      // Act/Assert: Remove and restore the wall past each far end, then the floor and the wall at the joint.
      foreach (var face in new[] { HousePlan.X(3, 1, -1), HousePlan.X(3, 2, -1), HousePlan.X(3, 6, -4), HousePlan.X(3, 6, -5), HousePlan.Z(2, 1, -4),
        HousePlan.Y(2, 2, -5) })
      {
        plan.Clear(plan.At(face));
        RealizeAndCompare(plan);
        plan.Set(plan.At(face));
        RealizeAndCompare(plan);
        Assert.Equal(before, plan.Map.Pieces.Count);
      }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void RandomWallEdits_AcrossChunkBorders_EqualFullRealizationAfterEach(int seed)
    {
      // Arrange: A random house with gaps where four chunks meet, at a random height against the chunk borders; realized.
      var random = new Random(seed);
      var height = 1 + seed % 4;
      var plan = HousePlan.Random(random, height, new LilPoint(13, 13, random.Next(0, 4)), thinSlabs: true);
      MapRealizerPlaceholder.Realize(plan.Editor);
      for (var edit = 0; edit < 15; edit++)
      {
        // Act: Add, remove or thin one face.
        var face = plan.At(HousePlan.RandomFace(random, height));
        if (!plan.IsSet(face)) plan.Set(face);
        else if (random.Next(3) == 0) plan.Set(face, thin: true);
        else plan.Clear(face);

        // Assert: As a full realization.
        RealizeAndCompare(plan);
      }
    }
  }

  #endregion

  #region Filler order

  /// <summary>Order of filler pieces across chunk borders, and fillers of clean chunks kept.</summary>
  public sealed class FillerOrderTests
  {
    /// <summary>
    /// A room of cells (12..19, 12..19, 0..1) with a slab floor and walls on all four sides, crossing the chunk borders
    /// at X = 16 and Y = 16 (4 chunks, each with fillers of its own). Not realized.
    /// </summary>
    private static LevelMapEditor FourChunkRoom()
    {
      var editor = new LevelMapEditor(new LilMap(), 1);
      var space = editor.AddSpace();
      var area = editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["s.room"] });
      editor.FillOwners(space, new LilBox(new LilPoint(12, 12, 0), new LilPoint(8, 8, 2)), area);
      const EnBoundaryFlags flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;
      var slab = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = flags, Thickness = SlabThickness });
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = flags, Thickness = WallThickness });
      editor.FillFaces(space, new LilFaceRect(EnDimension.Z, 0, 12, 12, 8, 8), new LilFace(slab, 0, 0, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.X, 12, 12, 0, 8, 2), new LilFace(wall, 0, 0, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.X, 20, 12, 0, 8, 2), new LilFace(wall, 0, 0, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.Y, 12, 12, 0, 8, 2), new LilFace(wall, 0, 0, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.Y, 20, 12, 0, 8, 2), new LilFace(wall, 0, 0, 0));
      return editor;
    }

    [Fact]
    public void Fillers_AcrossChunkBorders_FollowGlobalVertexOrder()
    {
      // Arrange: The four-chunk room; one (Z, Y) row of vertices spans two chunks.
      var editor = FourChunkRoom();

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);
      var mins = editor.Map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Cells).Select(piece => Vertex(piece.Source.Box!.Value)).ToList();
      static LilPoint Vertex(LilBox box) => box.Size.X <= 3 ? box.Min : new LilPoint(box.Min.X + GapFaces.MaxLength, box.Min.Y + GapFaces.MaxLength,
        box.Min.Z + (box.Size.Z > 3 ? GapFaces.MaxHeight : 0));

      // Assert: Fillers exist on both sides of both borders, within one row; their dependency boxes (whose minimum is
      // the vertex − 1, less the reach of a search) come in (Z, Y, X) order of the vertex.
      Assert.True(mins.Any(min => min.X < 15 && min.Y == 11) && mins.Any(min => min.X > 16 && min.Y == 11), "A row of fillers crosses X = 16.");
      Assert.True(mins.Any(min => min.Y < 15) && mins.Any(min => min.Y > 16), "Fillers on both sides of Y = 16.");
      var sorted = mins.OrderBy(min => (min.Z, min.Y, min.X)).ToList();
      Assert.True(mins.SequenceEqual(sorted), $"Fillers out of vertex order: {string.Join(" ", mins)}.");
    }

    [Fact]
    public void FloorEditInOneChunk_LeavesFillersOfCleanNeighborChunks()
    {
      // Arrange: The four-chunk room, realized.
      var editor = FourChunkRoom();
      var map = editor.Map;
      MapRealizerPlaceholder.Realize(editor);
      var fillers = map.Pieces.Count(piece => piece.Source.Kind == EnPieceSource.Cells);

      // Act: Give one floor face in the middle of chunk (0, 0, 0), away from its fillers, the wall type (2), then realize.
      editor.SetFace(1, new LilFaceRef(new LilPoint(13, 13, 0), EnDimension.Z), new LilFace(2, 0, 0, 0));
      MapRealizerPlaceholder.Realize(editor);

      // Assert: The fillers of the other chunks are not added twice; the same as a full realization.
      var after = map.Pieces.Count(piece => piece.Source.Kind == EnPieceSource.Cells);
      Assert.True(after == fillers, $"{fillers} fillers before, {after} after.");
      MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map), map);
    }
  }

  #endregion
}
