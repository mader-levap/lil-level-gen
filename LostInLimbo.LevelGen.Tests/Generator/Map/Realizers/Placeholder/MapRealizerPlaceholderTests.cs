using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Placeholder;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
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

  /// <summary>Adds a movement-blocking wall type of a thickness and puts it on the faces of a rect in the stairs map's space.</summary>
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
  private static void Add(LevelMapEditor editor, EnEntityKind kind, ushort type, Vector3 position, LilPoint anchor, EnMount mount, Quaternion? rotation = null) =>
    editor.AddEntity(new LilEntitySpec { Kind = kind, Type = type, SpaceId = 1, Position = position, Anchor = anchor, Mount = mount, Rotation = rotation ?? Quaternion.Identity });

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
    editor.AddEntity(new LilEntitySpec { Kind = EnEntityKind.Prop, Type = type, SpaceId = 1, Position = position, Anchor = anchor, Mount = EnMount.None, Support = support });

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
      MapRealizerPlaceholder.Realize(editor);
      var map = editor.Map;

      // Assert: Door at (0, 1, 0) stretched 1 × 2; window at (2, 0, 1), 1 × 1.
      var door = PieceOf(map, EnPieceSource.Opening, Door);
      var window = PieceOf(map, EnPieceSource.Opening, Window);
      Assert.True(map.Strings[door.AssetKey] == MapRealizerPlaceholder.DoorKey && Near(door.Position, new Vector3(0, 1, 0)) && door.Scale == new Vector3(1, 1, 2),
        $"Door: {map.Strings[door.AssetKey]} at {door.Position}, scale {door.Scale}.");
      Assert.True(map.Strings[window.AssetKey] == MapRealizerPlaceholder.WindowKey && Near(window.Position, new Vector3(2, 0, 1)) && window.Scale == Vector3.One,
        $"Window: {map.Strings[window.AssetKey]} at {window.Position}, scale {window.Scale}.");
      Assert.True(door.Rotation == MapRealizerPlaceholder.PanelRotation(EnDimension.X) && window.Rotation == MapRealizerPlaceholder.PanelRotation(EnDimension.Y),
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
      Assert.True(MathF.Abs(MathF.Abs(Vector3.Dot(Vector3.Transform(Vector3.UnitY, rotation), Unit(normal))) - 1) <= Tolerance, $"{normal}: local Y off the normal.");
    }
  }

  #endregion

  #region Feature pieces

  /// <summary>Pieces of stairs, ladders and holes.</summary>
  public sealed class FeaturePieceTests
  {
    /// <summary>Storey height of the stairs map, cells.</summary>
    private const int Storey = 3;

    /// <summary>Slab top above its plane in the stairs map, metres.</summary>
    private const float FloorTop = TestMaps.Stairs.SlabThickness / 2;

    /// <summary>Wall thickness of the ladder's wall, metres.</summary>
    private const float LadderWallThickness = 0.15f;

    /// <summary>A Straight staircase box for the 3 m storey: 5 cells long from the origin, 4 layers high.</summary>
    private static LilBox StraightBox(EnDir direction) => direction is EnDir.N or EnDir.S
      ? new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 5, 4))
      : new LilBox(new LilPoint(0, 0, 0), new LilPoint(5, 1, 4));

    /// <summary>The stairs map with one Straight staircase, realized; returns its feature id.</summary>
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
      Assert.True(Near(Vector3.Transform(Vector3.UnitY, piece.Rotation), new Vector3(dx, dy, 0)), $"{direction}: +Y turned to {Vector3.Transform(Vector3.UnitY, piece.Rotation)}.");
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

    [Fact]
    public void StairsShiftedOffAThickWall_ClipIntoFurnitureBesideThem_WhichStaysAsPlaced()
    {
      // Arrange: A Straight staircase heading N in column x = 0, a 0.5 m wall on plane X = 0 along it, and a
      // 0.5 × 0.5 m crate on the floor of the next column, its side 0.05 m from the stairs' box (x 1.05..1.55).
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 0, 0, 5, 4));
      var stairs = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, StraightBox(EnDir.N), EnDir.N));
      const float crateHalf = 0.25f, crateX = 1.3f;
      var crateType = AddType(editor, "crate", new Vector3(-crateHalf, -crateHalf, 0), new Vector3(crateHalf, crateHalf, 0.8f), EnOccupancy.Body);
      var crateSpec = new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = crateType, SpaceId = TestMaps.Stairs.Space, Position = new Vector3(crateX, 2.5f, 0),
        Anchor = new LilPoint(1, 2, 0), Mount = EnMount.Floor, Rotation = Quaternion.Identity,
      };

      // Act: Check and add the crate, realize, validate.
      var conflicts = editor.FindEntityConflicts(crateSpec);
      var crate = editor.AddEntity(crateSpec);
      MapRealizerPlaceholder.Realize(editor);
      var map = editor.Map;
      var result = new MapValidator(map, CnfValidMapOpt.Default with { Enabled = true }).Validate();

      // Assert: Nothing refuses or reports the crate: the stairs' box is still their own column.
      Assert.True(conflicts.Count == 0, $"Conflicts: {string.Join("; ", conflicts.Select(issue => issue.Code))}.");
      Assert.True(result.Success && result.Issues.Count == 0,
        $"Issues: {string.Join("; ", result.Issues.Select(issue => $"{issue.Severity} {issue.Code}: {issue.Message}"))}");

      // Assert: The crate's piece stays where it was placed (only lifted onto the slab's top).
      var cratePiece = PieceOf(map, EnPieceSource.Entity, crate);
      Assert.True(Near(cratePiece.Position, new Vector3(crateX, 2.5f, FloorTop)), $"Crate pivot {cratePiece.Position}.");

      // Assert: The shifted steps (x 0.25..1.25) reach 0.2 m into the crate (from x 1.05): the clipping is accepted.
      var stairsPiece = PieceOf(map, EnPieceSource.Feature, stairs);
      var stairsEdge = stairsPiece.Position.X + stairsPiece.Scale.X / 2;
      Assert.True(MathF.Abs(stairsEdge - (crateX - crateHalf) - 0.2f) <= Tolerance, $"Steps end at x {stairsEdge}.");
    }

    [Fact]
    public void StairsPiece_BetweenTwoWalls_SitsMidwayBetweenTheirSurfaces_AndTheThickestPartCounts()
    {
      // Arrange: A Straight staircase heading N in column x = 0. On plane X = 0 a 0.15 m wall, with one 0.5 m face
      // at y = 2; on plane X = 1 a 0.15 m wall.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      AddWall(editor, 0.15f, new LilFaceRect(EnDimension.X, 0, 0, 0, 5, 4));
      AddWall(editor, 0.15f, new LilFaceRect(EnDimension.X, 1, 0, 0, 5, 4));
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 2, 1, 1, 1));
      var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, StraightBox(EnDir.N), EnDir.N));

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);

      // Assert: Full width; the middle between the two surfaces (0.25 and 1 − 0.075).
      var piece = PieceOf(editor.Map, EnPieceSource.Feature, id);
      Assert.True(Near(piece.Scale, new Vector3(1, 5, Storey)), $"Scale {piece.Scale}.");
      Assert.True(Near(piece.Position, new Vector3((0.25f + 1 - 0.075f) / 2, 0, FloorTop)), $"Pivot {piece.Position}.");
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
    public void StairsPiece_BesideAWallThatDoesNotBlock_IsUnchanged()
    {
      // Arrange: A Straight staircase heading N with a 0.5 m railing that does not block movement on plane X = 0.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var railing = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "railing", Kind = EnBoundaryKind.Railing, Thickness = 0.5f });
      editor.FillFaces(TestMaps.Stairs.Space, new LilFaceRect(EnDimension.X, 0, 0, 0, 5, 4), new LilFace(railing, 0, 0, 0));
      var id = editor.AddFeature(TestMaps.Stairs.Spec(EnFeatureShape.Straight, StraightBox(EnDir.N), EnDir.N));

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);

      // Assert: Full width, centred in the column.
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
      var thick = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab.thick", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.45f });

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
      var thick = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab.thick", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.45f });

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
        SpaceId = TestMaps.Stairs.Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, Storey)), Mount = EnMount.XMinus,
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

    [Fact]
    public void Hole_GetsNoPiece_AndItsFaceNone()
    {
      // Arrange: A hole in the upper slab over cell (4, 4).
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var rect = new LilFaceRect(EnDimension.Z, Storey, 4, 4, 1, 1);
      var hole = editor.AddOpening(new LilOpeningSpec { SpaceId = TestMaps.Stairs.Space, Rect = rect, Kind = EnOpeningKind.Hole, PassableFrom = EnOpeningPass.Both });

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
        // Arrange: A placeholder generator realized after every step.
        var world = new LilWorld();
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
    public void WardrobeInAThickWallCorner_IsDrawnIntoTheBookcaseInTheNextCell()
    {
      // Arrange: The open stairs hall with a 0.5 m wall on plane X = 0 and a 0.15 m wall on plane Y = 0. Against the
      // Y = 0 wall, both Body | Exact as in the placeholder: a 1 m wide wardrobe in corner cell (0, 0, 0), flush with
      // both walls and touching plane X = 1; a 0.8 m wide bookcase centred in cell (1, 0, 0) (x 1.1..1.9).
      var editor = TestMaps.Stairs.CreateEditor(3);
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.X, 0, 0, 0, 2, 3));
      AddWall(editor, WallThickness, new LilFaceRect(EnDimension.Y, 0, 0, 0, 3, 3));
      const EnOccupancy exactBody = EnOccupancy.Body | EnOccupancy.Exact;
      var wardrobeType = AddType(editor, "wardrobe", new(-0.5f, -0.3f, 0), new(0.5f, 0.3f, 2f), exactBody);
      var bookcaseType = AddType(editor, "bookcase", new(-0.4f, -0.15f, 0), new(0.4f, 0.15f, 1.8f), exactBody);

      // Act: Add both (the editor would throw on a conflict), realize, validate.
      editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = wardrobeType, SpaceId = TestMaps.Stairs.Space, Position = new(0.5f, 0.3f, 0), Anchor = new(0, 0, 0),
        Mount = EnMount.Floor, Rotation = Quaternion.Identity,
      });
      editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = bookcaseType, SpaceId = TestMaps.Stairs.Space, Position = new(1.5f, 0.15f, 0), Anchor = new(1, 0, 0),
        Mount = EnMount.Floor, Rotation = Quaternion.Identity,
      });
      MapRealizerPlaceholder.Realize(editor);
      var map = editor.Map;
      var result = new MapValidator(map, CnfValidMapOpt.Default with { Enabled = true }).Validate();

      // Assert: The validator reports nothing.
      Assert.True(result.Success && result.Issues.Count == 0,
        $"Issues: {string.Join("; ", result.Issues.Select(issue => $"{issue.Severity} {issue.Code}: {issue.Message}"))}");

      // Assert: The wardrobe is drawn 0.25 m off the thick wall, past plane X = 1 (x 0.25..1.25); the bookcase only
      // off the Y = 0 wall and the floor, so x 1.1..1.9 still. They overlap by 0.15 m along X, and along Y and Z.
      var (wardrobeMin, wardrobeMax) = DrawnBox(map, 1);
      var (bookcaseMin, bookcaseMax) = DrawnBox(map, 2);
      Assert.True(MathF.Abs(wardrobeMax.X - 1.25f) <= Tolerance && MathF.Abs(bookcaseMin.X - 1.1f) <= Tolerance,
        $"Wardrobe x {wardrobeMin.X}..{wardrobeMax.X}, bookcase x {bookcaseMin.X}..{bookcaseMax.X}.");
      var overlap = Vector3.Min(wardrobeMax, bookcaseMax) - Vector3.Max(wardrobeMin, bookcaseMin);
      Assert.True(MathF.Abs(overlap.X - 0.15f) <= Tolerance && overlap.Y > 0 && overlap.Z > 0, $"Overlap {overlap}.");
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
        var fillers = map.Pieces.Count(piece => piece.Source.Kind == EnPieceSource.Cells);
        Assert.True(map.Pieces.Count - fillers == expected,
          $"Seed {seed}: {map.Pieces.Count - fillers} pieces besides fillers, expected {boundaryFaces} − {cutFaces} + {openings} + {features} + {entities} = {expected}.");
        Assert.True(fillers > 0, $"Seed {seed}: no fillers.");
      }
    }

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
      Assert.True(Near(piece.Position - spawn.Position, new Vector3(0, 0, PlaceholderRoom.SlabThickness / 2)), $"Spawn piece at {piece.Position}, spawn at {spawn.Position}.");
    }
  }

  #endregion
  
  #region Incremental realization

  public sealed class IncrementalTests
  {
    /// <summary>Boundary type indices of <see cref="TwoChunkMap"/>.</summary>
    private const ushort Wall = 1, ThickWall = 2;

    /// <summary>Thickness of <see cref="ThickWall"/>, metres.</summary>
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
      var area = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["room"] });
      editor.FillOwners(1, new LilBox(new LilPoint(12, 0, 0), new LilPoint(8, 3, 2)), area);
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = WallThickness });
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall.thick", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = ThickWallThickness });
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
      var westFaces = map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Faces && piece.Source.Rect!.Value.GetCells(EnFaceSide.B).Min.X < 16).ToList();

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
      // Arrange: The L corner of the previous test, realized.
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
    public void WallInNeighbouringPlusChunk_Changed_RedoesEntityOffset()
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

    [Fact]
    public void WallTouchingOnlyTheSupport_Changed_RedoesCarriedItem()
    {
      // Arrange: The realized two-chunk map with a 1.8 m bench over cells (14..15, 2, 0) touching the wall at X = 16, and
      // keys on its −X end in cell 14, whose own neighbourhood stays in chunk (0, 0, 0); realized.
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
        () => editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 15, 0, 2, 2), Kind = EnOpeningKind.Doorway, PassableFrom = EnOpeningPass.Both }),
        () => Add(editor, EnEntityKind.Prop, crate, new(18.5f, 1.5f, 0), new(18, 1, 0), EnMount.None),
        () => editor.FillFaces(1, new LilFaceRect(EnDimension.Y, 0, 12, 0, 3, 2), new LilFace(ThickWall, 0, 0, 0)),
        () => editor.RemoveOpening(1),
        () => editor.RemoveEntity(Crate),
        () => editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), default),
        () => editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 13, 1, 1, 1), Kind = EnOpeningKind.Window, PassableFrom = EnOpeningPass.Both }),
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
        () => editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 15, 0, 2, 2), Kind = EnOpeningKind.Doorway, PassableFrom = EnOpeningPass.Both }),
        () => Add(editor, EnEntityKind.Prop, crate, new(18.5f, 1.5f, 0), new(18, 1, 0), EnMount.None),
        () => editor.FillFaces(1, new LilFaceRect(EnDimension.Y, 0, 12, 0, 3, 2), new LilFace(ThickWall, 0, 0, 0)),
        () => editor.RemoveOpening(1),
        () => editor.RemoveEntity(Crate),
        () => editor.FillFaces(1, new LilFaceRect(EnDimension.X, 16, 0, 0, 3, 2), default),
        () => editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 13, 1, 1, 1), Kind = EnOpeningKind.Window, PassableFrom = EnOpeningPass.Both }),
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
      var area = editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["room"] });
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
      Enumerable.Range(1, 4).Select(id => map.Strings[PieceOf(map, EnPieceSource.Opening, id).AssetKey]).ToArray();

    [Fact]
    public void Realize_JoinedChainAndLoneWindow_PicksPartKeys()
    {
      // Arrange: The wall.
      var editor = WallWithWindows();

      // Act: Realize.
      MapRealizerPlaceholder.Realize(editor);

      // Assert: The chain is left, middle, right (U ascending); the lone window is small.
      Assert.Equal([MapRealizerPlaceholder.WindowLeftKey, MapRealizerPlaceholder.WindowMiddleKey, MapRealizerPlaceholder.WindowRightKey, MapRealizerPlaceholder.WindowKey],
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
      Assert.Equal([MapRealizerPlaceholder.WindowLeftKey, MapRealizerPlaceholder.WindowMiddleKey, MapRealizerPlaceholder.WindowRightKey, MapRealizerPlaceholder.WindowKey],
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
      Assert.Equal([MapRealizerPlaceholder.WindowLeftKey, MapRealizerPlaceholder.WindowRightKey, MapRealizerPlaceholder.WindowKey, MapRealizerPlaceholder.WindowKey],
        KeysOfWindows(editor.Map));
      Assert.Equal(KeysOfWindows(FullyRealized(editor.Map)), KeysOfWindows(editor.Map));
    }

    [Fact]
    public void Realize_AfterRemovingAJoinedWindow_TheNeighbourBecomesSmall()
    {
      // Arrange: The wall, realized; a new revision.
      var editor = WallWithWindows();
      MapRealizerPlaceholder.Realize(editor);
      editor.BeginRevision();

      // Act: Remove window 3 (the right end) and realize again.
      editor.RemoveOpening(3);
      MapRealizerPlaceholder.Realize(editor);

      // Assert: Window 2 is now the right end of a two-part window.
      Assert.True(editor.Map.Strings[PieceOf(editor.Map, EnPieceSource.Opening, 2).AssetKey] == MapRealizerPlaceholder.WindowRightKey,
        $"Window 2 key: {editor.Map.Strings[PieceOf(editor.Map, EnPieceSource.Opening, 2).AssetKey]}.");
    }

    [Fact]
    public void Realize_AfterRemovingJoinedPartnerInOtherChunk_RedoesTheSurvivor()
    {
      // Arrange: A wall on plane Y = 0 (x 0..17) with joined windows at x = 15 (chunk 0) and x = 16 (chunk 1), realized;
      // a new revision.
      var editor = new LevelMapEditor(new LilMap(), 1);
      var space = editor.AddSpace();
      var area = editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["room"] });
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
      var key = editor.Map.Strings[PieceOf(editor.Map, EnPieceSource.Opening, 1).AssetKey];
      Assert.True(key == MapRealizerPlaceholder.WindowKey, $"Window 1 key: {key}.");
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
      // Arrange: Two walls with different outside finishes (side A) meeting at (0, 0) over a floor reaching towards +X, +Y.
      var editor = new LevelMapEditor(new LilMap(), 1);
      var space = editor.AddSpace();
      var area = editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["room"] });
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
      Assert.True(fillers.Count > 1 && fillers.Where(piece => piece != corner).All(piece => editor.Map.Strings[piece.AssetKey] == MapRealizerPlaceholder.FillerKey),
        $"{fillers.Count} fillers: {string.Join(", ", fillers.Select(piece => editor.Map.Strings[piece.AssetKey]))}.");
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

  #region Filler order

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
      var area = editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["room"] });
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
      var mins = editor.Map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Cells).Select(piece => piece.Source.Box!.Value.Min).ToList();

      // Assert: Fillers exist on both sides of both borders, within one row; their dependency boxes (whose minimum is
      // the vertex − 1) come in (Z, Y, X) order of the vertex.
      Assert.True(mins.Any(min => min.X < 15 && min.Y == 11) && mins.Any(min => min.X > 16 && min.Y == 11), "A row of fillers crosses X = 16.");
      Assert.True(mins.Any(min => min.Y < 15) && mins.Any(min => min.Y > 16), "Fillers on both sides of Y = 16.");
      var sorted = mins.OrderBy(min => (min.Z, min.Y, min.X)).ToList();
      Assert.True(mins.SequenceEqual(sorted), $"Fillers out of vertex order: {string.Join(" ", mins)}.");
    }

    [Fact]
    public void FloorEditInOneChunk_LeavesFillersOfCleanNeighbourChunks()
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
