using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;
using LostInLimbo.LevelGen.Tests.Generator.Graph;
using static LostInLimbo.LevelGen.Tests.Helpers.RemovalHelpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.HallCellar;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests <see cref="LevelMapEditor.AddPassage"/> and <see cref="LevelMapEditor.AddEntity"/>: what they
/// create, every rule that rejects a spec without changing the map, and their removal.
/// </summary>
public sealed class LevelMapEditorPassageEntityTests
{
  #region Helpers

  /// <summary>Index of the "prop.crate" entity type every <see cref="NewEditor"/> map holds.</summary>
  private const ushort CrateType = 1;

  /// <summary>
  /// Editor over a fresh <see cref="TestMaps.HallCellar"/> map (layout: see there), with the "prop.crate"
  /// entity type added as <see cref="CrateType"/>. It is a point type, so these tests of anchor, position,
  /// mount and POI rules are not affected by collision (tested in <c>LevelMapEditorCollisionTests</c>).
  /// </summary>
  private static LevelMapEditor NewEditor()
  {
    var editor = TestMaps.HallCellar.CreateEditor();
    TestMaps.PointEntityType(editor, "prop.crate");
    return editor;
  }

  /// <summary>A valid free-standing prop (a crate) in the middle of cell (1, 1, 0).</summary>
  private static readonly LilEntitySpec Prop = new()
  {
    Kind = EnEntityKind.Prop,
    Type = CrateType,
    SpaceId = 1,
    Anchor = new LilPoint(1, 1, 0),
    Position = new Vector3(1.5f, 1.5f, 0.5f),
  };

  /// <summary>A valid bidirectional door passage from Hall to Cellar.</summary>
  private static readonly LilPassageSpec Door = new() { AreaA = Hall, AreaB = Cellar, Kind = EnPassageKind.Door };

  #endregion

  /// <summary>Creating passages.</summary>
  public sealed class PassageTests
  {
    [Fact]
    public void AddPassage_Valid_CreatesPlannedPassageWithEmptyLists()
    {
      // Arrange: Editor with two areas.
      var editor = NewEditor();
      var edge = GraphTestCreate.Id(1);
      var region = new LilFaceRect(EnDimension.Z, 0, 0, 0, 2, 2);

      // Act: Add a one-way secret door with a region and a graph edge.
      var id = editor.AddPassage(Door with { Direction = EnPassageDirection.OneWay, Secret = true, Required = true, Region = region, GraphEdgeId = edge });

      // Assert: Id 1, fields copied, planned, empty lists.
      var passage = Assert.Single(editor.Map.Passages);
      Assert.Equal(1, id);
      Assert.Equal(1, passage.Id);
      Assert.Equal((Hall, Cellar), (passage.AreaA, passage.AreaB));
      Assert.Equal((EnPassageKind.Door, EnPassageDirection.OneWay), (passage.Kind, passage.Direction));
      Assert.True(passage.Secret, "Secret flag was not copied.");
      Assert.True(passage.Required, "Required flag was not copied.");
      Assert.Equal(region, passage.Region);
      Assert.Equal(edge, passage.GraphEdgeId);
      Assert.Equal(EnPassageState.Planned, passage.State);
      Assert.Empty(passage.OpeningIds);
      Assert.Empty(passage.FeatureIds);
      Assert.Empty(passage.PortalIds);
    }

    [Fact]
    public void AddPassage_InvalidSpecs_ThrowArgumentExceptionAndChangeNothing()
    {
      // Arrange: Editor with two areas and a removed third.
      var editor = NewEditor();
      var removed = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      editor.Map.Areas[removed - 1].Removed = true;

      // Act/Assert: Each bad spec is rejected.
      EditorAssert.Rejected<ArgumentNullException>(editor, () => editor.AddPassage(null!));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPassage(Door with { AreaB = Hall }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPassage(Door with { AreaB = 99 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPassage(Door with { AreaA = 0 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPassage(Door with { AreaB = removed }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPassage(Door with { Kind = (EnPassageKind)42 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPassage(Door with { Direction = (EnPassageDirection)7 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPassage(Door with
      {
        Region = new LilFaceRect(EnDimension.X, CoordinateLimits.MaxCoordinate + 1, 0, 0, 1, 1),
      }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPassage(Door with { Region = new LilFaceRect(EnDimension.X, 0, 0, 0, 0, 1) }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPassage(Door with { GraphEdgeId = Guid.Empty }));
    }

    [Theory]
    [InlineData(EnPassageKind.Stairs, EnPassageDirection.OneWay)]
    [InlineData(EnPassageKind.Open, EnPassageDirection.OneWay)]
    [InlineData(EnPassageKind.Climb, EnPassageDirection.OneWay)]
    [InlineData(EnPassageKind.Drop, EnPassageDirection.Bidirectional)]
    public void AddPassage_DirectionNotAllowedForKind_Throws(EnPassageKind kind, EnPassageDirection direction)
    {
      // Arrange: Editor with two areas.
      var editor = NewEditor();

      // Act/Assert: Rejected, nothing added.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPassage(Door with { Kind = kind, Direction = direction }));
    }

    [Fact]
    public void AddPassage_OneWayDrop_IsAccepted()
    {
      // Arrange: Editor with two areas.
      var editor = NewEditor();

      // Act: A drop from the hall into the cellar.
      editor.AddPassage(Door with { Kind = EnPassageKind.Drop, Direction = EnPassageDirection.OneWay });

      // Assert: Added.
      Assert.Equal(EnPassageKind.Drop, Assert.Single(editor.Map.Passages).Kind);
    }
  }

  /// <summary>Creating entities: fields, POI links and area lookup.</summary>
  public sealed class EntityTests
  {
    [Fact]
    public void AddEntity_Valid_CopiesFields()
    {
      // Arrange: Editor with owned cells.
      var editor = NewEditor();
      var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1f);

      // Act: Add the prop with a rotation.
      var id = editor.AddEntity(Prop with { Rotation = rotation, Variant = 2 });

      // Assert: Id 1, fields copied, type stored.
      var entity = Assert.Single(editor.Map.Entities);
      Assert.Equal(1, id);
      Assert.Equal(EnEntityKind.Prop, entity.Kind);
      Assert.Equal(CrateType, entity.Type);
      Assert.Equal((Prop.Anchor, Prop.Position, rotation, EnMount.None), (entity.Anchor, entity.Position, entity.Rotation, entity.Mount));
      Assert.Null(entity.PoiId);
      Assert.Equal(2, entity.Variant);
    }

    [Fact]
    public void AddEntity_VariantNegativeOrOnAReserve_ThrowsArgumentException()
    {
      // Arrange: Editor with owned cells.
      var editor = NewEditor();

      // Act/Assert: Refused for the variant; a reservation without one and the first variant of a prop are fine.
      Assert.Contains("Variant", EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Variant = -1 })).Message);
      var reserve = Prop with { Kind = EnEntityKind.Reserve };
      Assert.Contains("Variant", EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(reserve with { Variant = 0 })).Message);
      editor.AddEntity(Prop with { Variant = 0 });
      Assert.Equal(0, editor.Map.Entities[0].Variant);
    }

    [Fact]
    public void AddEntity_PositionOnBoxEdgeWithinEpsilon_IsAccepted()
    {
      // Arrange: Editor with owned cells.
      var editor = NewEditor();

      // Act: Positions on the closed box's corners, one just past by float noise.
      editor.AddEntity(Prop with { Position = new Vector3(1, 1, 0) });
      editor.AddEntity(Prop with { Position = new Vector3(2, 2, 1 + MapTolerances.PositionEpsilon / 2) });

      // Assert: Both added.
      Assert.Equal(2, editor.Map.Entities.Count);
    }

    [Fact]
    public void AddEntity_Poi_RecordsPoiAndRejectsSecondEntityForIt()
    {
      // Arrange: Editor with owned cells and one POI entity.
      var editor = NewEditor();
      var poi = GraphTestCreate.Id(1);
      var poiSpec = Prop with { Kind = EnEntityKind.Poi, PoiId = poi };
      editor.AddEntity(poiSpec);

      // Act/Assert: A second entity for the same POI is rejected, also through a fresh editor.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddEntity(poiSpec));
      var fresh = new LevelMapEditor(editor.Map, 3);
      EditorAssert.Rejected<InvalidOperationException>(fresh, () => fresh.AddEntity(poiSpec));

      // Act: A removed POI entity frees the POI for a fresh editor.
      editor.Map.Entities[0].Removed = true;
      var afterRemoval = new LevelMapEditor(editor.Map, 3);
      afterRemoval.AddEntity(poiSpec);

      // Assert: The new entity realizes the POI.
      Assert.Equal(poi, editor.Map.Entities[1].PoiId);
    }

    [Fact]
    public void Entity_AfterAnchorCellMovesToChild_BelongsToChild()
    {
      // Arrange: A prop in the hall; the hall expands into a bedroom.
      var editor = NewEditor();
      var id = editor.AddEntity(Prop);
      var bedroom = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = Hall });

      // Act: The anchor cell is handed to the bedroom.
      editor.FillChildren(Hall, [new LilOwnerClaim(bedroom, new LilBox(new LilPoint(0, 0, 0), new LilPoint(2, 2, 1)))]);

      // Assert: The owner lookup of the anchor names the bedroom.
      var entity = editor.Map.Entities[id - 1];
      Assert.Equal(bedroom, editor.Map.Spaces[entity.SpaceId - 1].GetOwner(entity.Anchor));
    }
  }

  /// <summary>Mounts: plane and support.</summary>
  public sealed class MountTests
  {
    [Fact]
    public void AddEntity_FloorMountOnSlab_IsAccepted()
    {
      // Arrange: A slab under cell (1, 1, 0).
      var editor = NewEditor();
      editor.SetFace(1, new LilFaceRef(new LilPoint(1, 1, 0), EnDimension.Z), new LilFace(Slab, 0, 0, 0));

      // Act: A crate standing on it.
      editor.AddEntity(Prop with { Mount = EnMount.Floor, Position = new Vector3(1.5f, 1.5f, 0) });

      // Assert: Added.
      Assert.Equal(EnMount.Floor, Assert.Single(editor.Map.Entities).Mount);
    }

    [Fact]
    public void AddEntity_FloorMountOverSolidCell_IsAccepted()
    {
      // Arrange: A solid cell under (1, 1, 0) and no floor face.
      var editor = NewEditor();
      editor.SetCell(1, new LilPoint(1, 1, -1), LilCell.Solid());

      // Act: A crate standing on the solid.
      editor.AddEntity(Prop with { Mount = EnMount.Floor, Position = new Vector3(1.5f, 1.5f, 0) });

      // Assert: Added.
      Assert.Single(editor.Map.Entities);
    }

    [Fact]
    public void AddEntity_FloorMountOnRailingOrNothing_HasSupportOnlyOnRailing()
    {
      // Arrange: A railing face (blocks movement) under (1, 1, 0); nothing under (2, 2, 0).
      var editor = NewEditor();
      editor.SetFace(1, new LilFaceRef(new LilPoint(1, 1, 0), EnDimension.Z), new LilFace(Railing, 0, 0, 0));

      // Act: A crate on the railing face (a grating).
      editor.AddEntity(Prop with { Mount = EnMount.Floor, Position = new Vector3(1.5f, 1.5f, 0) });

      // Assert: It is supported; one on thin air is rejected.
      Assert.Single(editor.Map.Entities);
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddEntity(Prop with
      {
        Anchor = new LilPoint(2, 2, 0), Mount = EnMount.Floor, Position = new Vector3(2.5f, 2.5f, 0),
      }));
    }

    [Theory]
    [InlineData(EnMount.XPlus, 2f, 1.5f, 0.5f)]
    [InlineData(EnMount.XMinus, 1f, 1.5f, 0.5f)]
    [InlineData(EnMount.YPlus, 1.5f, 2f, 0.5f)]
    [InlineData(EnMount.YMinus, 1.5f, 1f, 0.5f)]
    [InlineData(EnMount.Ceiling, 1.5f, 1.5f, 1f)]
    public void AddEntity_WallOrCeilingMount_NeedsMountableBoundaryOrSolid(EnMount mount, float x, float y, float z)
    {
      // Arrange: Three editors: the face is a railing, brick, or bare with a solid cell behind it.
      var anchor = new LilPoint(1, 1, 0);
      var (face, side) = FaceAddressing.FaceOf(anchor, mount);
      var spec = Prop with { Mount = mount, Position = new Vector3(x, y, z) };
      var railing = NewEditor();
      railing.SetFace(1, face, new LilFace(Railing, 0, 0, 0));
      var brick = NewEditor();
      brick.SetFace(1, face, new LilFace(Brick, 0, 0, 0));
      var solid = NewEditor();
      solid.SetCell(1, face.GetCell(side.Opposite()), LilCell.Solid());

      // Act: Mount on the brick and on the solid.
      brick.AddEntity(spec);
      solid.AddEntity(spec);

      // Assert: Both accepted; nothing hangs on the railing.
      Assert.Single(brick.Map.Entities);
      Assert.Single(solid.Map.Entities);
      EditorAssert.Rejected<InvalidOperationException>(railing, () => railing.AddEntity(spec));
    }

    [Fact]
    public void AddEntity_MountedOffFacePlane_Throws()
    {
      // Arrange: A brick wall on the +X face of (1, 1, 0).
      var editor = NewEditor();
      editor.SetFace(1, new LilFaceRef(new LilPoint(2, 1, 0), EnDimension.X), new LilFace(Brick, 0, 0, 0));

      // Act/Assert: A crate 10 cm in front of the wall is rejected.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Mount = EnMount.XPlus, Position = new Vector3(1.9f, 1.5f, 0.5f) }));
    }
  }

  /// <summary>Rejected entity specs.</summary>
  public sealed class EntityRejectionTests
  {
    [Fact]
    public void AddEntity_InvalidInput_ThrowsArgumentExceptionAndChangesNothing()
    {
      // Arrange: Editor with owned cells and a removed space 2.
      var editor = NewEditor();
      editor.AddSpace();
      editor.Map.Spaces[1].Removed = true;
      var beyond = CoordinateLimits.MaxCoordinate;

      // Act/Assert: Each bad spec is rejected.
      EditorAssert.Rejected<ArgumentNullException>(editor, () => editor.AddEntity(null!));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { SpaceId = 2 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { SpaceId = 9 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Kind = (EnEntityKind)50 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Mount = (EnMount)50 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Type = 0 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Type = 99 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Kind = EnEntityKind.Poi }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { PoiId = GraphTestCreate.Id(1) }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Kind = EnEntityKind.Poi, PoiId = Guid.Empty }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with
      {
        Anchor = new LilPoint(beyond, 0, 0), Position = new Vector3(beyond, 0, 0),
      }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Position = new Vector3(float.NaN, 1.5f, 0.5f) }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Position = new Vector3(2.5f, 1.5f, 0.5f) }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Position = new Vector3(1.5f, 1.5f, -0.1f) }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Rotation = new Quaternion(0, 0, 0, 2) }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Rotation = new Quaternion(float.NaN, 0, 0, 1) }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Rotation = default }));
    }

    [Fact]
    public void AddEntity_AnchorSolidOrUnowned_ThrowsInvalidOperationException()
    {
      // Arrange: A solid cell inside the hall; cell (9, 9, 0) owned by nobody.
      var editor = NewEditor();
      editor.SetCell(1, new LilPoint(1, 1, 0), LilCell.Solid());

      // Act/Assert: Anchored in the solid, or in unowned air.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddEntity(Prop));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddEntity(Prop with
      {
        Anchor = new LilPoint(9, 9, 0), Position = new Vector3(9.5f, 9.5f, 0.5f),
      }));
    }
  }

  /// <summary>Removing passages and entities.</summary>
  public sealed class RemovePassageEntityTests
  {
    /// <summary>Editor over a fresh <see cref="TestMaps.TwoSpaceHouse"/> map (layout: see there).</summary>
    private static LevelMapEditor NewHouseEditor() => TestMaps.TwoSpaceHouse.CreateEditor();

    [Fact]
    public void RemovePassage_ClearsOpeningsPassageId_KeepsItsLists()
    {
      // Arrange: A door passage with two openings.
      var editor = NewHouseEditor();
      var passage = editor.AddPassage(new LilPassageSpec
      {
        AreaA = TestMaps.TwoSpaceHouse.Hall, AreaB = TestMaps.TwoSpaceHouse.Garden, Kind = EnPassageKind.Door,
      });
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = TestMaps.TwoSpaceHouse.DoorRect, Kind = EnOpeningKind.Doorway, PassageId = passage });
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 4, 3, 0, 1, 1), Kind = EnOpeningKind.Window, PassageId = passage,
      });

      // Act: Remove the passage.
      editor.RemovePassage(passage);

      // Assert: Openings are unlinked; the tombstone keeps its history.
      Assert.All(editor.Map.Openings, opening => Assert.Equal(0, opening.PassageId));
      Assert.True(editor.Map.Passages[0].Removed, "Passage should be removed.");
      Assert.Equal([1, 2], editor.Map.Passages[0].OpeningIds);
      AssertNoDanglingReferences(editor, TestMaps.TwoSpaceHouse.WorldSeed);
    }

    [Fact]
    public void RemoveEntity_DeletesItsPieces_AndFreesItsPoi()
    {
      // Arrange: A POI entity with a piece, and a piece of another entity.
      var editor = NewHouseEditor();
      var poi = GraphTestCreate.Id(1);
      var spec = new LilEntitySpec
      {
        Kind = EnEntityKind.Poi, PoiId = poi, Type = TestMaps.EntityType(editor, "poi.key"), SpaceId = 1, Anchor = new LilPoint(1, 1, 0),
        Position = new Vector3(1.5f, 1.5f, 0.5f),
      };
      var entity = editor.AddEntity(spec);
      var other = editor.AddEntity(spec with { Kind = EnEntityKind.Prop, PoiId = null, Type = TestMaps.PointEntityType(editor, "prop.other") });
      AddPiece(editor, EnPieceSource.Entity, entity, "key.mesh");
      AddPiece(editor, EnPieceSource.Entity, other, "other.mesh");

      // Act: Remove it.
      editor.RemoveEntity(entity);

      // Assert: Tombstone; only its piece is gone; the POI can be realized again, here and through a fresh editor.
      Assert.True(editor.Map.Entities[0].Removed, "Entity should be removed.");
      Assert.Equal(["other.mesh"], PieceAssets(editor));
      var fresh = new LevelMapEditor(editor.Map, TestMaps.TwoSpaceHouse.WorldSeed);
      Assert.Equal(3, fresh.AddEntity(spec));
      Assert.Throws<InvalidOperationException>(() => fresh.AddEntity(spec));
    }

    [Fact]
    public void RemoveEntity_SameEditor_FreesPoi()
    {
      // Arrange: A POI entity.
      var editor = NewHouseEditor();
      var spec = new LilEntitySpec
      {
        Kind = EnEntityKind.Poi, PoiId = GraphTestCreate.Id(1), Type = TestMaps.EntityType(editor, "poi.key"), SpaceId = 1, Anchor = new LilPoint(1, 1, 0),
        Position = new Vector3(1.5f, 1.5f, 0.5f),
      };
      editor.RemoveEntity(editor.AddEntity(spec));

      // Act: Realize the POI again with the same editor.
      var again = editor.AddEntity(spec);

      // Assert: The next id.
      Assert.Equal(2, again);
    }

    [Fact]
    public void RemovePassage_UnknownZeroOrRemovedId_ThrowsArgumentExceptionAndChangesNothing()
    {
      // Arrange: A passage, removed.
      var editor = NewHouseEditor();
      editor.RemovePassage(editor.AddPassage(new LilPassageSpec
      {
        AreaA = TestMaps.TwoSpaceHouse.Hall, AreaB = TestMaps.TwoSpaceHouse.Garden, Kind = EnPassageKind.Door,
      }));

      // Act/Assert: Removed, zero and unknown ids are rejected.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemovePassage(1));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemovePassage(0));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemovePassage(7));
    }

    [Fact]
    public void RemoveEntity_UnknownZeroOrRemovedId_ThrowsArgumentExceptionAndChangesNothing()
    {
      // Arrange: A prop, removed.
      var editor = NewHouseEditor();
      editor.RemoveEntity(editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = TestMaps.EntityType(editor, "prop"), SpaceId = 1, Anchor = new LilPoint(1, 1, 0),
        Position = new Vector3(1.5f, 1.5f, 0.5f),
      }));

      // Act/Assert: Removed, zero and unknown ids are rejected.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemoveEntity(1));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemoveEntity(0));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemoveEntity(7));
    }
  }
}
