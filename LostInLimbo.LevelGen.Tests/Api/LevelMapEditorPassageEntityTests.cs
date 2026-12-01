using System.Numerics;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api;

/// <summary>
/// Tests <see cref="LevelMapEditor.AddPassage"/> and <see cref="LevelMapEditor.AddEntity"/>: what they
/// create, and every rule that rejects a spec without changing the map.
/// </summary>
public sealed class LevelMapEditorPassageEntityTests
{
  #region Helpers

  /// <summary>Boundary type indices of <see cref="NewEditor"/>.</summary>
  private const ushort Slab = 1, Brick = 2, Railing = 3;

  /// <summary>Ids of the two root areas of <see cref="NewEditor"/>.</summary>
  private const int Hall = 1, Cellar = 2;

  /// <summary>
  /// Editor over a map with space 1; boundary types slab (blocks movement and sight), brick (also
  /// mountable) and railing (blocks movement only); root area Hall owning cells (0..3, 0..3, 0..1) and root
  /// area Cellar owning (0..3, 0..3, −1).
  /// </summary>
  private static LevelMapEditor NewEditor()
  {
    var editor = new LevelMapEditor(new LilMap(), 3);
    editor.AddSpace();
    editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = 0.2f });
    editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "brick", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, Thickness = 0.2f });
    editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "railing", Kind = EnBoundaryKind.Railing, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.1f });
    editor.AddArea(new LilAreaSpec { SpaceId = 1 });
    editor.AddArea(new LilAreaSpec { SpaceId = 1 });
    editor.FillOwners(1, new LilBox(new LilPoint(0, 0, 0), new LilPoint(4, 4, 2)), Hall);
    editor.FillOwners(1, new LilBox(new LilPoint(0, 0, -1), new LilPoint(4, 4, 1)), Cellar);
    return editor;
  }

  /// <summary>A valid free-standing prop in the middle of cell (1, 1, 0).</summary>
  private static readonly LilEntitySpec Prop = new()
  {
    Kind = EnEntityKind.Prop,
    Key = "prop.crate",
    SpaceId = 1,
    Anchor = new LilPoint(1, 1, 0),
    Position = new Vector3(1.5f, 1.5f, 0.5f),
  };

  /// <summary>A valid bidirectional door passage from Hall to Cellar.</summary>
  private static readonly LilPassageSpec Door = new() { AreaA = Hall, AreaB = Cellar, Kind = EnPassageKind.Door };

  /// <summary>Asserts that an action throws <typeparamref name="TException"/> and leaves the map unchanged.</summary>
  private static void AssertRejected<TException>(LevelMapEditor editor, Action act) where TException : Exception
  {
    var before = WorldCopy.Copy(new LilWorld { Map = editor.Map })!.Map;
    Assert.Throws<TException>(act);
    DeepAssert.Equal(before, editor.Map);
  }

  #endregion

  /// <summary>Creating passages.</summary>
  public sealed class PassageTests
  {
    [Fact]
    public void AddPassage_Valid_CreatesPlannedPassageWithEmptyLists()
    {
      // Arrange: Editor with two areas.
      var editor = NewEditor();
      var edge = Guid.NewGuid();
      var region = new LilFaceRect(EnDimension.Z, 0, 0, 0, 2, 2);

      // Act: Add a one-way secret door with a region and a graph edge.
      var id = editor.AddPassage(Door with { Direction = EnPassageDirection.OneWay, Secret = true, Required = true, Region = region, GraphEdgeId = edge });

      // Assert: Id 1, fields copied, planned, empty lists.
      var passage = Assert.Single(editor.Map.Passages);
      Assert.Equal(1, id);
      Assert.Equal(1, passage.Id);
      Assert.Equal((Hall, Cellar), (passage.AreaA, passage.AreaB));
      Assert.Equal((EnPassageKind.Door, EnPassageDirection.OneWay), (passage.Kind, passage.Direction));
      Assert.True(passage.Secret);
      Assert.True(passage.Required);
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
      AssertRejected<ArgumentNullException>(editor, () => editor.AddPassage(null!));
      AssertRejected<ArgumentException>(editor, () => editor.AddPassage(Door with { AreaB = Hall }));
      AssertRejected<ArgumentException>(editor, () => editor.AddPassage(Door with { AreaB = 99 }));
      AssertRejected<ArgumentException>(editor, () => editor.AddPassage(Door with { AreaA = 0 }));
      AssertRejected<ArgumentException>(editor, () => editor.AddPassage(Door with { AreaB = removed }));
      AssertRejected<ArgumentException>(editor, () => editor.AddPassage(Door with { Kind = (EnPassageKind)42 }));
      AssertRejected<ArgumentException>(editor, () => editor.AddPassage(Door with { Direction = (EnPassageDirection)7 }));
      AssertRejected<ArgumentException>(editor, () => editor.AddPassage(Door with { Region = new LilFaceRect(EnDimension.X, CoordinateLimits.MaxCoordinate + 1, 0, 0, 1, 1) }));
      AssertRejected<ArgumentException>(editor, () => editor.AddPassage(Door with { Region = new LilFaceRect(EnDimension.X, 0, 0, 0, 0, 1) }));
      AssertRejected<ArgumentException>(editor, () => editor.AddPassage(Door with { GraphEdgeId = Guid.Empty }));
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
      AssertRejected<ArgumentException>(editor, () => editor.AddPassage(Door with { Kind = kind, Direction = direction }));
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
    public void AddEntity_Valid_CopiesFieldsAndInternsKey()
    {
      // Arrange: Editor with owned cells.
      var editor = NewEditor();
      var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1f);

      // Act: Add the prop with a rotation.
      var id = editor.AddEntity(Prop with { Rotation = rotation });

      // Assert: Id 1, fields copied, key interned.
      var entity = Assert.Single(editor.Map.Entities);
      Assert.Equal(1, id);
      Assert.Equal(EnEntityKind.Prop, entity.Kind);
      Assert.True(editor.TryGetStringId("prop.crate", out var key));
      Assert.Equal(key, entity.Key);
      Assert.Equal((Prop.Anchor, Prop.Position, rotation, EnMount.None), (entity.Anchor, entity.Position, entity.Rotation, entity.Mount));
      Assert.Null(entity.PoiId);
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
      var poi = Guid.NewGuid();
      var poiSpec = Prop with { Kind = EnEntityKind.Poi, PoiId = poi };
      editor.AddEntity(poiSpec);

      // Act/Assert: A second entity for the same POI is rejected, also through a fresh editor.
      AssertRejected<InvalidOperationException>(editor, () => editor.AddEntity(poiSpec));
      var fresh = new LevelMapEditor(editor.Map, 3);
      AssertRejected<InvalidOperationException>(fresh, () => fresh.AddEntity(poiSpec));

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

      // Act: A crate on the railing face (a grating), then one on thin air.
      editor.AddEntity(Prop with { Mount = EnMount.Floor, Position = new Vector3(1.5f, 1.5f, 0) });

      // Assert: The first is supported; the second is rejected.
      Assert.Single(editor.Map.Entities);
      AssertRejected<InvalidOperationException>(editor, () => editor.AddEntity(Prop with { Anchor = new LilPoint(2, 2, 0), Mount = EnMount.Floor, Position = new Vector3(2.5f, 2.5f, 0) }));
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
      AssertRejected<InvalidOperationException>(railing, () => railing.AddEntity(spec));
    }

    [Fact]
    public void AddEntity_MountedOffFacePlane_Throws()
    {
      // Arrange: A brick wall on the +X face of (1, 1, 0).
      var editor = NewEditor();
      editor.SetFace(1, new LilFaceRef(new LilPoint(2, 1, 0), EnDimension.X), new LilFace(Brick, 0, 0, 0));

      // Act/Assert: A clock 10 cm in front of the wall is rejected.
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Mount = EnMount.XPlus, Position = new Vector3(1.9f, 1.5f, 0.5f) }));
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
      AssertRejected<ArgumentNullException>(editor, () => editor.AddEntity(null!));
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { SpaceId = 2 }));
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { SpaceId = 9 }));
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Kind = (EnEntityKind)50 }));
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Mount = (EnMount)50 }));
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Key = "" }));
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Key = null! }));
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Kind = EnEntityKind.Poi }));
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { PoiId = Guid.NewGuid() }));
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Kind = EnEntityKind.Poi, PoiId = Guid.Empty }));
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Anchor = new LilPoint(beyond, 0, 0), Position = new Vector3(beyond, 0, 0) }));
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Position = new Vector3(float.NaN, 1.5f, 0.5f) }));
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Position = new Vector3(2.5f, 1.5f, 0.5f) }));
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Position = new Vector3(1.5f, 1.5f, -0.1f) }));
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Rotation = new Quaternion(0, 0, 0, 2) }));
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Rotation = new Quaternion(float.NaN, 0, 0, 1) }));
      AssertRejected<ArgumentException>(editor, () => editor.AddEntity(Prop with { Rotation = default }));
    }

    [Fact]
    public void AddEntity_AnchorSolidOrUnowned_ThrowsInvalidOperationException()
    {
      // Arrange: A solid cell inside the hall; cell (9, 9, 0) owned by nobody.
      var editor = NewEditor();
      editor.SetCell(1, new LilPoint(1, 1, 0), LilCell.Solid());

      // Act/Assert: Anchored in the solid, or in unowned air.
      AssertRejected<InvalidOperationException>(editor, () => editor.AddEntity(Prop));
      AssertRejected<InvalidOperationException>(editor, () => editor.AddEntity(Prop with { Anchor = new LilPoint(9, 9, 0), Position = new Vector3(9.5f, 9.5f, 0.5f) }));
    }
  }
}
