using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;
using LostInLimbo.LevelGen.Tests.Generator.Graph;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests of entity collision in <see cref="LevelMapEditor"/>: overlaps, placement against geometry,
/// <see cref="LevelMapEditor.FindEntityConflicts"/>, removal and the index rebuilt on construction.
/// </summary>
public sealed class LevelMapEditorCollisionTests
{
  #region Helpers

  /// <summary>Space of every test entity.</summary>
  private const int Space = 1;

  /// <summary>A quarter turn counter-clockwise about Z (+Y becomes −X).</summary>
  private static readonly Quaternion QuarterTurn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);

  /// <summary>Entity type indices added by <see cref="NewRoom"/>.</summary>
  private const ushort Carpet = 1, Lamp = 2, Wardrobe = 3, Painting = 4, Bed = 5, TallLamp = 6;

  /// <summary>
  /// <see cref="TestMaps.HallGarden"/> (Hall owns (0..3, 0..3, 0..1), Garden (4..5, 0..3, 0..1), brick wall on
  /// plane X = 4) made into a room ready to furnish: a slab floor on plane Z = 0 under both areas, a brick
  /// south wall on plane Y = 0 along the hall, the hall ceiling (plane Z = 1) made mountable, and the
  /// entity types listed in the constants.
  /// </summary>
  private static LevelMapEditor NewRoom()
  {
    var editor = TestMaps.HallGarden.CreateEditor();
    var ceiling = editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = "ceiling", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable,
      Thickness = 0.2f,
    });
    editor.FillFaces(Space, new LilFaceRect(EnDimension.Z, 0, 0, 0, 6, 4), new LilFace(TestMaps.HallGarden.Slab, 0, 0, 0));
    editor.FillFaces(Space, new LilFaceRect(EnDimension.Y, 0, 0, 0, 4, 2), new LilFace(TestMaps.HallGarden.Brick, 0, 0, 0));
    editor.FillFaces(Space, TestMaps.HallGarden.HallSlab, new LilFace(ceiling, 0, 0, 0));
    AddType(editor, "carpet", new Vector3(-1, -1, 0), new Vector3(1, 1, 0), EnOccupancy.Surface);
    AddType(editor, "lamp", new Vector3(-0.2f, -0.2f, 0), new Vector3(0.2f, 0.2f, 0.8f), EnOccupancy.Body);
    AddType(editor, "wardrobe", new Vector3(-0.3f, 0, 0), new Vector3(0.3f, 0.6f, 0.8f), EnOccupancy.Body);
    AddType(editor, "painting", new Vector3(-0.4f, 0, 0), new Vector3(0.4f, 0, 0.5f), EnOccupancy.Surface);
    AddType(editor, "bed", new Vector3(-0.9f, -0.4f, 0), new Vector3(0.9f, 0.4f, 0.5f), EnOccupancy.Body);
    AddType(editor, "lamp.tall", new Vector3(-0.2f, -0.2f, 0), new Vector3(0.2f, 0.2f, 1.5f), EnOccupancy.Body);
    return editor;
  }

  /// <summary>Add an entity type.</summary>
  private static void AddType(LevelMapEditor editor, string key, Vector3 min, Vector3 max, EnOccupancy occupancy) =>
    editor.AddEntityType(new LilEntityTypeSpec { Key = key, Box = new(min, max), Occupancy = occupancy });

  /// <summary>Spec of a prop in <see cref="Space"/>.</summary>
  private static LilEntitySpec Prop(ushort type, Vector3 position, LilPoint anchor, EnMount mount = EnMount.Floor, Quaternion? rotation = null) =>
    new()
    {
      Kind = EnEntityKind.Prop, Type = type, SpaceId = Space, Position = position, Anchor = anchor, Mount = mount, Rotation = rotation ?? Quaternion.Identity,
    };

  /// <summary>The 2 × 2 carpet centered on the floor corner (2, 2): floor of cells (1..2, 1..2, 0).</summary>
  private static readonly LilEntitySpec CarpetSpec = Prop(Carpet, new Vector3(2, 2, 0), new LilPoint(1, 1, 0));

  /// <summary>The lamp standing in the middle of cell (1, 1, 0).</summary>
  private static readonly LilEntitySpec LampSpec = Prop(Lamp, new Vector3(1.5f, 1.5f, 0), new LilPoint(1, 1, 0));

  /// <summary>
  /// The wardrobe with its back flush with the south wall, in cell (1, 0, 0). (A gap smaller than half the wall's
  /// thickness would draw it into the wall.)
  /// </summary>
  private static readonly LilEntitySpec WardrobeSpec = Prop(Wardrobe, new Vector3(1.5f, 0, 0), new LilPoint(1, 0, 0));

  /// <summary>The painting on the south wall of cell (1, 0, 0).</summary>
  private static readonly LilEntitySpec PaintingSpec = Prop(Painting, new Vector3(1.5f, 0, 0.3f), new LilPoint(1, 0, 0), EnMount.YMinus);

  /// <summary>Asserts the issues are exactly one error with the code and subjects.</summary>
  private static void AssertSingle(IReadOnlyList<LilIssue> issues, EnIssueCode code, params LilIssueSubject[] subjects)
  {
    var issue = Assert.Single(issues);
    Assert.True(issue.IsError, $"{code} should be an error.");
    Assert.Equal(code, issue.Code);
    Assert.Equal(subjects, issue.Subjects);
  }

  #endregion

  /// <summary>Entities against entities.</summary>
  public sealed class OverlapTests
  {
    [Fact]
    public void AddEntity_LampOnCarpet_Succeeds()
    {
      // Arrange: A room with the carpet.
      var editor = NewRoom();
      editor.AddEntity(CarpetSpec);

      // Act: Stand the lamp on it.
      var lamp = editor.AddEntity(LampSpec);

      // Assert: Both live.
      Assert.Equal(2, lamp);
      Assert.Equal(2, editor.Map.Entities.Count);
    }

    [Fact]
    public void AddEntity_SecondCarpetOverFirst_IsRejectedNamingHolder()
    {
      // Arrange: A room with the carpet; a second carpet shifted by one cell.
      var editor = NewRoom();
      editor.AddEntity(CarpetSpec);
      var second = CarpetSpec with { Position = new Vector3(3, 3, 0), Anchor = new LilPoint(2, 2, 0) };

      // Act: Ask why it does not fit.
      var issues = editor.FindEntityConflicts(second);

      // Assert: Overlap with entity 1 in the first shared cell; AddEntity throws and changes nothing.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(1), LilIssueSubject.Cell(Space, new LilPoint(2, 2, 0)));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddEntity(second));
    }

    [Fact]
    public void AddEntity_SecondLampWhereLampStands_IsRejected()
    {
      // Arrange: A room with the lamp.
      var editor = NewRoom();
      editor.AddEntity(LampSpec);

      // Act/Assert: Another body in the same cell is refused.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddEntity(LampSpec with { Position = new Vector3(1.3f, 1.6f, 0) }));
    }

    [Fact]
    public void FindEntityConflicts_TwoHolders_AreReportedInAscendingIdOrder()
    {
      // Arrange: Carpet (1) and lamp (2); an unmounted body at the lamp's spot claims the lamp's volume and the carpet's floor.
      var editor = NewRoom();
      editor.AddEntity(CarpetSpec);
      editor.AddEntity(LampSpec);

      // Act: Ask about it.
      var issues = editor.FindEntityConflicts(LampSpec with { Mount = EnMount.None });

      // Assert: Entity 1 first, then entity 2.
      Assert.All(issues, issue => Assert.Equal(EnIssueCode.MapEntityOverlap, issue.Code));
      Assert.Equal([LilIssueSubject.Entity(1), LilIssueSubject.Entity(2)], issues.Select(issue => issue.Subjects[0]));
    }

    [Fact]
    public void AddEntity_PaintingsOnOppositeCorridorWalls_Succeed()
    {
      // Arrange: Brick walls on planes X = 0 and X = 1 make cell column x = 0 a 1 m corridor.
      var editor = NewRoom();
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, 0, 0, 0, 4, 1), new LilFace(TestMaps.HallGarden.Brick, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, 1, 0, 0, 4, 1), new LilFace(TestMaps.HallGarden.Brick, 0, 0, 0));
      var anchor = new LilPoint(0, 1, 0);

      // Act: Hang a painting on each wall of the same cell, facing into the corridor.
      editor.AddEntity(Prop(Painting, new Vector3(0, 1.5f, 0.3f), anchor, EnMount.XMinus, Quaternion.Conjugate(QuarterTurn)));
      editor.AddEntity(Prop(Painting, new Vector3(1, 1.5f, 0.3f), anchor, EnMount.XPlus, QuarterTurn));

      // Assert: Both live.
      Assert.Equal(2, editor.Map.Entities.Count);
    }

    [Fact]
    public void AddEntity_PaintingBehindWardrobe_IsRejected()
    {
      // Arrange: The wardrobe against the south wall.
      var editor = NewRoom();
      editor.AddEntity(WardrobeSpec);

      // Act: Ask about a painting on the wall behind it.
      var issues = editor.FindEntityConflicts(PaintingSpec);

      // Assert: The wardrobe holds that wall surface.
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(1), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 0)));
    }
  }

  /// <summary>Entities against geometry.</summary>
  public sealed class PlacementTests
  {
    /// <summary>The bed over cells (1..2, 1, 0), anchored in (1, 1, 0).</summary>
    private static readonly LilEntitySpec BedSpec = Prop(Bed, new Vector3(2, 1.5f, 0), new LilPoint(1, 1, 0));

    [Fact]
    public void AddEntity_FootprintOnSolidCell_IsRejected()
    {
      // Arrange: Cell (2, 1, 0) is solid.
      var editor = NewRoom();
      editor.SetCell(Space, new LilPoint(2, 1, 0), LilCell.Solid(1));

      // Act: Ask about the bed.
      var issues = editor.FindEntityConflicts(BedSpec);

      // Assert: The solid footprint cell.
      AssertSingle(issues, EnIssueCode.MapEntityFootprintInvalid, LilIssueSubject.Cell(Space, new LilPoint(2, 1, 0)));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddEntity(BedSpec));
    }

    [Fact]
    public void AddEntity_FootprintOnUnownedCell_IsRejected()
    {
      // Arrange: The bed at the garden's east edge, reaching unowned cell (6, 1, 0).
      var editor = NewRoom();
      var spec = BedSpec with { Position = new Vector3(6, 1.5f, 0), Anchor = new LilPoint(5, 1, 0) };

      // Act/Assert: The unowned footprint cell.
      AssertSingle(editor.FindEntityConflicts(spec), EnIssueCode.MapEntityFootprintInvalid, LilIssueSubject.Cell(Space, new LilPoint(6, 1, 0)));
    }

    [Fact]
    public void AddEntity_FootprintPastCoordinateLimits_IsRejectedWithoutReadingBeyond()
    {
      // Arrange: The top cell along X owned; an unmounted beam (type 7) sticking out past the limit.
      var editor = NewRoom();
      var top = CoordinateLimits.MaxCoordinate - 1;
      editor.FillOwners(Space, TestMaps.Box(top, 0, 0, top, 0, 0), TestMaps.HallGarden.Garden);
      editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "beam", Box = new(new Vector3(0, -0.2f, 0), new Vector3(0.8f, 0.2f, 0.5f)), Occupancy = EnOccupancy.Body,
      });
      var spec = Prop(7, new Vector3(top + 0.5f, 0.5f, 0.2f), new LilPoint(top, 0, 0), EnMount.None);

      // Act/Assert: Only the footprint problem; crossing and opening checks are skipped.
      AssertSingle(editor.FindEntityConflicts(spec), EnIssueCode.MapEntityFootprintInvalid, LilIssueSubject.Cell(Space, new LilPoint(top + 1, 0, 0)));
    }

    [Fact]
    public void AddEntity_CoveringTooManyCells_IsRejected()
    {
      // Arrange: A beam 4 km long, turned by 45°, so that the box around it holds millions of cells.
      var editor = NewRoom();
      AddType(editor, "beam", new Vector3(-2000, -0.2f, 0), new Vector3(2000, 0.2f, 0.5f), EnOccupancy.Body);
      var spec = Prop(7, new Vector3(1.5f, 1.5f, 0), new LilPoint(1, 1, 0)) with { Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4) };

      // Act/Assert: Only that; its cells aren't checked one by one.
      AssertSingle(editor.FindEntityConflicts(spec), EnIssueCode.MapEntityFootprintInvalid);
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddEntity(spec));
    }

    [Fact]
    public void AddEntity_WronglyRotatedWallItem_MissesAnchorAndIsRejected()
    {
      // Arrange: The wardrobe on the south wall, turned to grow through the wall.
      var editor = NewRoom();
      var spec = WardrobeSpec with { Position = new Vector3(1.5f, 0, 0), Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI) };

      // Act/Assert: The anchor is not covered.
      AssertSingle(editor.FindEntityConflicts(spec), EnIssueCode.MapEntityFootprintInvalid, LilIssueSubject.Cell(Space, new LilPoint(1, 0, 0)));
    }

    [Fact]
    public void AddEntity_SurfaceWithoutMount_IsRejected()
    {
      // Arrange: A room.
      var editor = NewRoom();

      // Act/Assert: An unmounted carpet has no subject but is refused.
      AssertSingle(editor.FindEntityConflicts(CarpetSpec with { Mount = EnMount.None }), EnIssueCode.MapEntityFootprintInvalid);
    }

    [Fact]
    public void AddEntity_BedAcrossWall_IsRejected()
    {
      // Arrange: The bed over cells (3..4, 1, 0), across the brick wall on plane X = 4.
      var editor = NewRoom();
      var spec = BedSpec with { Position = new Vector3(4, 1.5f, 0), Anchor = new LilPoint(3, 1, 0) };

      // Act/Assert: The wall face is named.
      AssertSingle(editor.FindEntityConflicts(spec), EnIssueCode.MapEntityCrossesBoundary,
        LilIssueSubject.Face(Space, new LilFaceRef(new LilPoint(4, 1, 0), EnDimension.X)));
    }

    [Fact]
    public void AddEntity_BedAcrossDoorway_IsRejected()
    {
      // Arrange: A doorway in the brick wall at y = 1; the bed through it.
      var editor = NewRoom();
      editor.AddOpening(new LilOpeningSpec { SpaceId = Space, Rect = new LilFaceRect(EnDimension.X, 4, 1, 0, 1, 2), Kind = EnOpeningKind.Doorway });
      var spec = BedSpec with { Position = new Vector3(4, 1.5f, 0), Anchor = new LilPoint(3, 1, 0) };

      // Act/Assert: The opening does not let it through.
      AssertSingle(editor.FindEntityConflicts(spec), EnIssueCode.MapEntityCrossesBoundary,
        LilIssueSubject.Face(Space, new LilFaceRef(new LilPoint(4, 1, 0), EnDimension.X)));
    }

    [Fact]
    public void AddEntity_TallLampThroughSlab_IsRejected()
    {
      // Arrange: A 1.5 m lamp in the 1 m hall storey.
      var editor = NewRoom();
      var spec = LampSpec with { Type = TallLamp };

      // Act/Assert: It pierces the ceiling slab.
      AssertSingle(editor.FindEntityConflicts(spec), EnIssueCode.MapEntityCrossesBoundary,
        LilIssueSubject.Face(Space, new LilFaceRef(new LilPoint(1, 1, 1), EnDimension.Z)));
    }

    [Fact]
    public void AddEntity_WardrobeAgainstWindow_IsRejected()
    {
      // Arrange: A window in the south wall at x = 1.
      var editor = NewRoom();
      var window = editor.AddOpening(new LilOpeningSpec { SpaceId = Space, Rect = new LilFaceRect(EnDimension.Y, 0, 1, 0, 1, 1), Kind = EnOpeningKind.Window });

      // Act/Assert: The wardrobe would cover it.
      AssertSingle(editor.FindEntityConflicts(WardrobeSpec), EnIssueCode.MapEntityBlocksOpening,
        LilIssueSubject.Opening(window), LilIssueSubject.Face(Space, new LilFaceRef(new LilPoint(1, 0, 0), EnDimension.Y)));
    }

    [Fact]
    public void AddEntity_CarpetOverHatch_IsRejected()
    {
      // Arrange: A hatch in the floor of cell (1, 1, 0).
      var editor = NewRoom();
      var hatch = editor.AddOpening(new LilOpeningSpec { SpaceId = Space, Rect = new LilFaceRect(EnDimension.Z, 0, 1, 1, 1, 1), Kind = EnOpeningKind.Hatch });

      // Act/Assert: The carpet would cover it.
      AssertSingle(editor.FindEntityConflicts(CarpetSpec), EnIssueCode.MapEntityBlocksOpening,
        LilIssueSubject.Opening(hatch), LilIssueSubject.Face(Space, new LilFaceRef(new LilPoint(1, 1, 0), EnDimension.Z)));
    }

    [Fact]
    public void AddEntity_LampInFeatureCell_Succeeds()
    {
      // Arrange: A ladder in cell (3, 3, 0).
      var editor = NewRoom();
      editor.AddFeature(new LilFeatureSpec { SpaceId = Space, Kind = EnFeatureKind.Ladder, Box = TestMaps.Box(3, 3, 0, 3, 3, 0) });

      // Act: Stand the lamp there.
      var issues = editor.FindEntityConflicts(LampSpec with { Position = new Vector3(3.5f, 3.5f, 0), Anchor = new LilPoint(3, 3, 0) });

      // Assert: Allowed.
      Assert.Empty(issues);
    }
  }

  /// <summary>The non-throwing query.</summary>
  public sealed class FindEntityConflictsTests
  {
    [Fact]
    public void FindEntityConflicts_NeverChangesTheMap()
    {
      // Arrange: A room with the carpet.
      var editor = NewRoom();
      editor.AddEntity(CarpetSpec);
      var before = EditorAssert.CopyMap(editor.Map);

      // Act: Ask about a free and a conflicting spot.
      editor.FindEntityConflicts(LampSpec);
      editor.FindEntityConflicts(CarpetSpec);

      // Assert: Unchanged.
      DeepAssert.Equal(before, editor.Map);
    }

    [Fact]
    public void FindEntityConflicts_EmptyResult_MeansAddEntitySucceeds()
    {
      // Arrange: A room.
      var editor = NewRoom();

      // Act: Ask, then add.
      var issues = editor.FindEntityConflicts(LampSpec);
      var id = editor.AddEntity(LampSpec);

      // Assert: No issue; added.
      Assert.Empty(issues);
      Assert.Equal(1, id);
    }

    [Fact]
    public void FindEntityConflicts_StateIssues_ComeInFixedOrder()
    {
      // Arrange: An anchor in unowned cell (6, 1, 0), with no floor under it.
      var editor = NewRoom();
      var spec = LampSpec with { Position = new Vector3(6.5f, 1.5f, 0), Anchor = new LilPoint(6, 1, 0) };

      // Act: Ask about it.
      var issues = editor.FindEntityConflicts(spec);

      // Assert: Anchor, support, then footprint.
      Assert.Equal(
        [EnIssueCode.MapEntityAnchorInvalid, EnIssueCode.MapEntityMountUnsupported, EnIssueCode.MapEntityFootprintInvalid],
        issues.Select(issue => issue.Code));
    }

    [Fact]
    public void FindEntityConflicts_SolidAnchor_SaysSo()
    {
      // Arrange: The lamp's cell filled.
      var editor = NewRoom();
      editor.SetCell(Space, LampSpec.Anchor, LilCell.Solid());

      // Act: Ask about the lamp.
      var issues = editor.FindEntityConflicts(LampSpec);

      // Assert: The anchor comes first, and only once.
      var issue = Assert.Single(issues, issue => issue.Code == EnIssueCode.MapEntityAnchorInvalid);
      Assert.True(ReferenceEquals(issues[0], issue) && issue.Message.Contains("is solid", StringComparison.Ordinal), $"First: {issues[0].Message}");
    }

    [Fact]
    public void AddAndRemoveEntity_InASecondSpace_CollideThereOnly_AndStampItsChunk()
    {
      // Arrange: A second space, owned and floored like the hall.
      var editor = NewRoom();
      var other = editor.AddSpace();
      editor.FillOwners(other, new LilBox(new LilPoint(0, 0, 0), new LilPoint(4, 4, 1)), editor.AddArea(new LilAreaSpec { SpaceId = other }));
      editor.FillFaces(other, new LilFaceRect(EnDimension.Z, 0, 0, 0, 4, 4), new LilFace(TestMaps.HallGarden.Slab, 0, 0, 0));
      var there = LampSpec with { SpaceId = other };
      editor.AddEntity(LampSpec);
      var revision = editor.BeginRevision();

      // Act: The same place in the second space, twice.
      var lamp = editor.AddEntity(there);
      var second = editor.FindEntityConflicts(there);

      // Assert: Only the lamp of that space is in the way, and only that space is stamped.
      AssertSingle(second, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(lamp), LilIssueSubject.Cell(other, LampSpec.Anchor));
      Assert.Empty(editor.Map.Spaces[0].ChunksChangedSince(revision - 1));
      Assert.Equal([new LilPoint(0, 0, 0)], editor.Map.Spaces[other - 1].ChunksChangedSince(revision - 1));

      // Act: Remove it in the next revision.
      revision = editor.BeginRevision();
      editor.RemoveEntity(lamp);

      // Assert: The place is free again and its chunk stamped.
      Assert.Empty(editor.FindEntityConflicts(there));
      Assert.Equal([new LilPoint(0, 0, 0)], editor.Map.Spaces[other - 1].ChunksChangedSince(revision - 1));
    }

    [Fact]
    public void FindEntityConflicts_PoiThenOverlap()
    {
      // Arrange: A POI chest (a lamp-sized body) realized; a second entity realizing the same POI at the same spot.
      var editor = NewRoom();
      var poi = GraphTestCreate.Id(1);
      var chest = LampSpec with { Kind = EnEntityKind.Poi, PoiId = poi };
      editor.AddEntity(chest);

      // Act: Ask about the duplicate.
      var issues = editor.FindEntityConflicts(chest);

      // Assert: POI duplicate first (naming the holder and the POI), then the overlap.
      Assert.Equal([EnIssueCode.MapEntityPoiDuplicate, EnIssueCode.MapEntityOverlap], issues.Select(issue => issue.Code));
      Assert.Equal([LilIssueSubject.Entity(1), LilIssueSubject.Poi(poi)], issues[0].Subjects);
    }

    [Fact]
    public void FindEntityConflicts_InvalidInput_Throws()
    {
      // Arrange: A room.
      var editor = NewRoom();

      // Act/Assert: Input problems are caller bugs, as for AddEntity.
      Assert.Throws<ArgumentNullException>(() => editor.FindEntityConflicts(null!));
      Assert.Throws<ArgumentException>(() => editor.FindEntityConflicts(LampSpec with { Type = 0 }));
      Assert.Throws<ArgumentException>(() => editor.FindEntityConflicts(LampSpec with { SpaceId = 9 }));
    }
  }

  /// <summary>Removal and the index rebuilt by a new editor.</summary>
  public sealed class IndexTests
  {
    [Fact]
    public void RemoveEntity_FreesItsSlots()
    {
      // Arrange: The carpet, removed.
      var editor = NewRoom();
      editor.RemoveEntity(editor.AddEntity(CarpetSpec));

      // Act/Assert: Another carpet fits there, in the same editor and through a fresh one.
      Assert.Empty(editor.FindEntityConflicts(CarpetSpec));
      var fresh = new LevelMapEditor(editor.Map, TestMaps.HallGarden.WorldSeed);
      Assert.Empty(fresh.FindEntityConflicts(CarpetSpec));
      Assert.Equal(2, fresh.AddEntity(CarpetSpec));
    }

    [Fact]
    public void NewEditor_OnMapWithEntities_RefusesOverlap()
    {
      // Arrange: The carpet added through a first editor.
      var editor = NewRoom();
      editor.AddEntity(CarpetSpec);

      // Act: Build a second editor on the map.
      var fresh = new LevelMapEditor(editor.Map, TestMaps.HallGarden.WorldSeed);

      // Assert: The carpet's slots are held; the overlap's center is the floor corner (2, 2).
      AssertSingle(fresh.FindEntityConflicts(CarpetSpec), EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(1),
        LilIssueSubject.Cell(Space, new LilPoint(2, 2, 0)));
    }

    [Fact]
    public void NewEditor_OnBrokenMapWithOverlap_FirstHolderKeepsSlots()
    {
      // Arrange: A map where entity 2 duplicates carpet 1 (written behind the editor's back).
      var editor = NewRoom();
      editor.AddEntity(CarpetSpec);
      editor.Map.Entities.Add(editor.Map.Entities[0] with { Id = 2 });

      // Act: Build an editor on it and remove the duplicate.
      var fresh = new LevelMapEditor(editor.Map, TestMaps.HallGarden.WorldSeed);
      fresh.RemoveEntity(2);

      // Assert: Carpet 1 still holds its slots; the overlap's center is the floor corner (2, 2).
      AssertSingle(fresh.FindEntityConflicts(CarpetSpec), EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(1),
        LilIssueSubject.Cell(Space, new LilPoint(2, 2, 0)));
    }

    [Fact]
    public void NewEditor_OnMapWithUncomputableEntity_SkipsIt()
    {
      // Arrange: A map with a lamp whose position is NaN (written behind the editor's back).
      var editor = NewRoom();
      editor.AddEntity(LampSpec);
      editor.Map.Entities[0].Position = new Vector3(float.NaN);

      // Act: Build an editor on it.
      var fresh = new LevelMapEditor(editor.Map, TestMaps.HallGarden.WorldSeed);

      // Assert: No exception; the broken lamp holds nothing, and removing it does not throw.
      Assert.Empty(fresh.FindEntityConflicts(LampSpec));
      fresh.RemoveEntity(1);
    }
  }

  /// <summary>Reservation entities (<see cref="EnEntityKind.Reserve"/>) keep space clear for every later placement.</summary>
  public sealed class ReserveTests
  {
    /// <summary>
    /// A room with a reservation keeping cell (1, 0, 0) clear (the hall is one cell high): a box filling the cell
    /// inset 0.15 m on every side (more than the contact distance, so it claims volume only, no faces).
    /// </summary>
    private static LevelMapEditor RoomWithReservation()
    {
      var editor = NewRoom();
      AddType(editor, "reserve.clearance", new Vector3(-0.35f, -0.35f, 0.15f), new Vector3(0.35f, 0.35f, 0.85f), EnOccupancy.Body);
      editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Reserve, Type = 7, SpaceId = Space, Position = new Vector3(1.5f, 0.5f, 0), Anchor = new LilPoint(1, 0, 0),
      });
      return editor;
    }

    [Fact]
    public void FindEntityConflicts_BodyInReservedCell_ReportsOverlapWithReservation()
    {
      // Arrange: The reservation and a lamp standing in its cell.
      var editor = RoomWithReservation();
      var lamp = Prop(Lamp, new Vector3(1.5f, 0.5f, 0), new LilPoint(1, 0, 0));

      // Act: Ask why the lamp does not fit.
      var issues = editor.FindEntityConflicts(lamp);

      // Assert: It overlaps the reservation (entity 1).
      AssertSingle(issues, EnIssueCode.MapEntityOverlap, LilIssueSubject.Entity(1), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 0)));
    }

    [Fact]
    public void FindEntityConflicts_WardrobeAgainstWallInReservedCell_IsRejected()
    {
      // Arrange: The reservation and the wardrobe flush with the south wall in its cell.
      var editor = RoomWithReservation();

      // Act/Assert: Refused only for the reservation (entity 1): the wall behind the wardrobe is no obstacle.
      AssertSingle(editor.FindEntityConflicts(WardrobeSpec), EnIssueCode.MapEntityOverlap,
        LilIssueSubject.Entity(1), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 0)));
    }

    [Fact]
    public void FindEntityConflicts_FlatItemsBesideReservation_Succeed()
    {
      // Arrange: The reservation; a painting on the south wall of its cell and a carpet over its floor.
      var editor = RoomWithReservation();
      var carpet = Prop(Carpet, new Vector3(2, 1, 0), new LilPoint(1, 0, 0));

      // Act: Ask about both.
      var paintingIssues = editor.FindEntityConflicts(PaintingSpec);
      var carpetIssues = editor.FindEntityConflicts(carpet);

      // Assert: The reservation claims neither the wall face nor the floor face.
      Assert.True(paintingIssues.Count == 0, $"Painting: {string.Join("; ", paintingIssues.Select(issue => issue.Message))}");
      Assert.True(carpetIssues.Count == 0, $"Carpet: {string.Join("; ", carpetIssues.Select(issue => issue.Message))}");
    }

    /// <summary>A second reservation of the same type, over the first one's cell (1, 0, 0).</summary>
    private static readonly LilEntitySpec SecondReservation = new()
    {
      Kind = EnEntityKind.Reserve, Type = 7, SpaceId = Space, Position = new Vector3(1.5f, 0.5f, 0), Anchor = new LilPoint(1, 0, 0),
    };

    /// <summary>A lamp standing in the reserved cell (1, 0, 0).</summary>
    private static readonly LilEntitySpec LampInReservedCell = Prop(Lamp, new Vector3(1.5f, 0.5f, 0), new LilPoint(1, 0, 0));

    [Fact]
    public void AddEntity_ReservationOverReservation_Succeeds()
    {
      // Arrange: The reservation (entity 1).
      var editor = RoomWithReservation();

      // Act: Ask about a second one in the same cell, then add it.
      var issues = editor.FindEntityConflicts(SecondReservation);
      var id = editor.AddEntity(SecondReservation);

      // Assert: Reservations never conflict with each other.
      Assert.True(issues.Count == 0, $"Issues: {string.Join("; ", issues.Select(issue => issue.Message))}");
      Assert.True(id == 2, $"Second reservation got id {id}.");
    }

    [Fact]
    public void FindEntityConflicts_BodyInDoublyReservedCell_ReportsBothReservations()
    {
      // Arrange: Two reservations of cell (1, 0, 0).
      var editor = RoomWithReservation();
      editor.AddEntity(SecondReservation);

      // Act: Ask about the lamp there.
      var issues = editor.FindEntityConflicts(LampInReservedCell);

      // Assert: One overlap per reservation, ascending ids.
      Assert.True(issues.All(issue => issue.Code == EnIssueCode.MapEntityOverlap), $"Codes: {string.Join(", ", issues.Select(issue => issue.Code))}.");
      Assert.Equal([LilIssueSubject.Entity(1), LilIssueSubject.Entity(2)], issues.Select(issue => issue.Subjects[0]));
    }

    [Fact]
    public void FindEntityConflicts_ReservationOverBody_IsRejected()
    {
      // Arrange: A room with the lamp in cell (1, 0, 0) (entity 1) and the reservation type.
      var editor = NewRoom();
      AddType(editor, "reserve.clearance", new Vector3(-0.35f, -0.35f, 0.15f), new Vector3(0.35f, 0.35f, 0.85f), EnOccupancy.Body);
      editor.AddEntity(LampInReservedCell);

      // Act/Assert: A reservation cannot keep clear what is already taken.
      AssertSingle(editor.FindEntityConflicts(SecondReservation), EnIssueCode.MapEntityOverlap,
        LilIssueSubject.Entity(1), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 0)));
    }

    [Fact]
    public void RemoveEntity_OneOfTwoReservations_KeepsTheOtherClaim()
    {
      // Arrange: Two reservations of cell (1, 0, 0).
      var editor = RoomWithReservation();
      editor.AddEntity(SecondReservation);

      // Act: Remove the first one.
      editor.RemoveEntity(1);

      // Assert: The second still keeps the lamp out; once it is removed too, the lamp fits.
      AssertSingle(editor.FindEntityConflicts(LampInReservedCell), EnIssueCode.MapEntityOverlap,
        LilIssueSubject.Entity(2), LilIssueSubject.Cell(Space, new LilPoint(1, 0, 0)));
      editor.RemoveEntity(2);
      Assert.Empty(editor.FindEntityConflicts(LampInReservedCell));
    }

    [Fact]
    public void NewEditor_OnMapWithSharedReservations_KeepsBothClaims()
    {
      // Arrange: Two reservations of cell (1, 0, 0), added through a first editor.
      var editor = RoomWithReservation();
      editor.AddEntity(SecondReservation);

      // Act: Build a second editor on the map.
      var fresh = new LevelMapEditor(editor.Map, TestMaps.HallGarden.WorldSeed);

      // Assert: Both reservations hold the cell; another reservation still fits.
      Assert.Equal([LilIssueSubject.Entity(1), LilIssueSubject.Entity(2)], fresh.FindEntityConflicts(LampInReservedCell).Select(issue => issue.Subjects[0]));
      Assert.Empty(fresh.FindEntityConflicts(SecondReservation));
    }
  }
}
