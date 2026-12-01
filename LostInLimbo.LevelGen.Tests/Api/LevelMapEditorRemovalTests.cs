using System.Numerics;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api;

/// <summary>
/// Tests the object removal methods of <see cref="LevelMapEditor"/>: <c>RemoveOpening</c>,
/// <c>RemoveFeature</c>, <c>RemovePortal</c>, <c>RemovePassage</c> and <c>RemoveEntity</c>. Each clears
/// every reference (a fresh editor then constructs), keeps bookkeeping in step and leaves a tombstone.
/// </summary>
public sealed class LevelMapEditorRemovalTests
{
  #region Helpers

  /// <summary>Boundary type indices of <see cref="NewEditor"/>.</summary>
  private const ushort Brick = 1, Slab = 2;

  /// <summary>Area ids of <see cref="NewEditor"/>.</summary>
  private const int Hall = 1, Garden = 2, Cellar = 3, Annex = 4;

  /// <summary>A 1×2 doorway rect in the hall/garden wall at Y = 1.</summary>
  private static readonly LilFaceRect DoorRect = new(EnDimension.X, 4, 1, 0, 1, 2);

  /// <summary>
  /// Editor with two spaces. Space 1: root Hall owning (0..3, 0..3, 0..1), root Garden owning
  /// (4..5, 0..3, 0..1), root Cellar owning (0..3, 0..3, −1); a brick wall on plane X = 4 (Y 0..3, Z 0..1,
  /// finish 1 on both sides); a slab on plane Z = 0 over X, Y 0..3. Space 2: root Annex owning (0..3, 0..3, 0..1).
  /// </summary>
  private static LevelMapEditor NewEditor()
  {
    var editor = new LevelMapEditor(new LilMap(), 31);
    editor.AddSpace();
    editor.AddSpace();
    editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "brick", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, Thickness = 0.2f });
    editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = 0.2f });
    editor.AddFinish("plaster");
    editor.AddArea(new LilAreaSpec { SpaceId = 1 });
    editor.AddArea(new LilAreaSpec { SpaceId = 1 });
    editor.AddArea(new LilAreaSpec { SpaceId = 1 });
    editor.AddArea(new LilAreaSpec { SpaceId = 2 });
    editor.FillOwners(1, Box(0, 0, 0, 3, 3, 1), Hall);
    editor.FillOwners(1, Box(4, 0, 0, 5, 3, 1), Garden);
    editor.FillOwners(1, Box(0, 0, -1, 3, 3, -1), Cellar);
    editor.FillOwners(2, Box(0, 0, 0, 3, 3, 1), Annex);
    editor.FillFaces(1, new LilFaceRect(EnDimension.X, 4, 0, 0, 4, 2), new LilFace(Brick, 1, 1, 0));
    editor.FillFaces(1, new LilFaceRect(EnDimension.Z, 0, 0, 0, 4, 4), new LilFace(Slab, 0, 0, 0));
    return editor;
  }

  /// <summary>Box from min and max corner (both inclusive).</summary>
  private static LilBox Box(int x0, int y0, int z0, int x1, int y1, int z1) =>
    new(new LilPoint(x0, y0, z0), new LilPoint(x1 - x0 + 1, y1 - y0 + 1, z1 - z0 + 1));

  /// <summary>Add a piece sourced from an opening, feature or entity.</summary>
  private static void AddPiece(LevelMapEditor editor, EnPieceSource kind, int id, string asset) =>
    editor.Map.Pieces.Add(new LilPiece { AssetKey = editor.Intern(asset), SpaceId = 1, Source = new LilPieceSource(kind, null, null, id) });

  /// <summary>Asset keys of the pieces, in list order.</summary>
  private static string[] PieceAssets(LevelMapEditor editor) =>
    editor.Map.Pieces.Select(piece => editor.Map.Strings[piece.AssetKey]).ToArray();

  /// <summary>Asserts that a fresh editor constructs on the map, so no reference to a removed object is left.</summary>
  private static void AssertNoDanglingReferences(LevelMapEditor editor) => _ = new LevelMapEditor(editor.Map, 31);

  /// <summary>Asserts that an action throws <typeparamref name="TException"/> and leaves the map unchanged.</summary>
  private static void AssertRejected<TException>(LevelMapEditor editor, Action act) where TException : Exception
  {
    var before = WorldCopy.Copy(new LilWorld { Map = editor.Map })!.Map;
    Assert.Throws<TException>(act);
    DeepAssert.Equal(before, editor.Map);
  }

  #endregion

  /// <summary>Removing openings.</summary>
  public sealed class OpeningTests
  {
    [Fact]
    public void RemoveOpening_ClearsFacesKeepsWall_DropsFromPassageAndDeletesItsPieces()
    {
      // Arrange: A door passage realized by a doorway; pieces of the doorway and of something else.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Door });
      var door = editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = DoorRect, Kind = EnOpeningKind.Doorway, PassageId = passage });
      editor.MarkPassageRealized(passage);
      var window = editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 4, 3, 0, 1, 1), Kind = EnOpeningKind.Window });
      var lamp = editor.AddEntity(new LilEntitySpec { Kind = EnEntityKind.Prop, Key = "prop.lamp", SpaceId = 1, Anchor = new LilPoint(1, 1, 0), Position = new Vector3(1.5f, 1.5f, 0.5f) });
      AddPiece(editor, EnPieceSource.Opening, door, "frame");
      AddPiece(editor, EnPieceSource.Entity, lamp, "lamp");
      AddPiece(editor, EnPieceSource.Opening, window, "other.frame");

      // Act: Remove the doorway.
      editor.RemoveOpening(door);

      // Assert: The wall closes up with its finishes; the passage drops it and is planned again; only its pieces are gone.
      var space = editor.Map.Spaces[0];
      Assert.All(DoorRect.Faces(), face => Assert.Equal(new LilFace(Brick, 1, 1, 0), space.GetFace(face)));
      Assert.True(editor.Map.Openings[door - 1].Removed);
      Assert.Empty(editor.Map.Passages[passage - 1].OpeningIds);
      Assert.Equal(EnPassageState.Planned, editor.Map.Passages[passage - 1].State);
      Assert.Equal(["lamp", "other.frame"], PieceAssets(editor));
      AssertNoDanglingReferences(editor);
    }

    [Theory]
    [InlineData(EnFaceSide.A)]
    [InlineData(EnFaceSide.B)]
    public void RemoveOpening_WithPortalInIt_ThrowsUntilPortalRemoved(EnFaceSide side)
    {
      // Arrange: A portal in the doorway, entered from the given side.
      var editor = NewEditor();
      var door = editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = DoorRect, Kind = EnOpeningKind.Doorway });
      var portal = editor.AddPortal(new LilPortalSpec
      {
        From = new LilPortalEnd(1, DoorRect, side),
        To = new LilPortalEnd(2, new LilFaceRect(EnDimension.Y, 2, 1, 0, 1, 2), EnFaceSide.B),
      });

      // Act/Assert: Refused while the portal lies in it; also through a fresh editor.
      AssertRejected<InvalidOperationException>(editor, () => editor.RemoveOpening(door));
      var fresh = new LevelMapEditor(editor.Map, 31);
      AssertRejected<InvalidOperationException>(fresh, () => fresh.RemoveOpening(door));

      // Act: Remove the portal, then the opening.
      fresh.RemovePortal(portal);
      fresh.RemoveOpening(door);

      // Assert: Both are tombstones.
      Assert.True(editor.Map.Portals[0].Removed);
      Assert.True(editor.Map.Openings[0].Removed);
      AssertNoDanglingReferences(editor);
    }

    [Fact]
    public void RemoveOpening_FacesCanBeCutAgain()
    {
      // Arrange: A doorway, removed.
      var editor = NewEditor();
      editor.RemoveOpening(editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = DoorRect, Kind = EnOpeningKind.Doorway }));

      // Act: An arch over the same faces.
      var arch = editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = DoorRect, Kind = EnOpeningKind.Arch });

      // Assert: A new id (Count + 1), stamped.
      Assert.Equal(2, arch);
      Assert.Equal(arch, editor.Map.Spaces[0].GetFace(DoorRect.GetFace(1, 0)).Opening);
    }
  }

  /// <summary>Removing features.</summary>
  public sealed class FeatureTests
  {
    [Fact]
    public void RemoveFeature_LeavesEmptyCellsAndEmptyInnerFaces_ShrinksBounds()
    {
      // Arrange: A staircase (8, 0, 0..1) outside the owned cells, linked to a realized stairs passage; a piece of it.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Stairs });
      var stairs = editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Stairs, Box = Box(8, 0, 0, 8, 0, 1), Direction = EnDir.N, PassageId = passage });
      editor.MarkPassageRealized(passage);
      AddPiece(editor, EnPieceSource.Feature, stairs, "stairs");
      var boundsWithStairs = editor.Map.Spaces[0].Bounds;

      // Act: Remove it.
      editor.RemoveFeature(stairs);

      // Assert: Empty cells and inner face; bounds back to the owned cells; passage planned and empty; piece gone.
      var space = editor.Map.Spaces[0];
      Assert.Equal(LilCell.Empty, space.GetCell(new LilPoint(8, 0, 0)));
      Assert.Equal(LilCell.Empty, space.GetCell(new LilPoint(8, 0, 1)));
      Assert.True(space.GetFace(new LilFaceRef(new LilPoint(8, 0, 1), EnDimension.Z)).IsEmpty);
      Assert.Equal(Box(0, 0, -1, 8, 3, 1), boundsWithStairs);
      Assert.Equal(Box(0, 0, -1, 5, 3, 1), space.Bounds);
      Assert.Empty(editor.Map.Passages[passage - 1].FeatureIds);
      Assert.Equal(EnPassageState.Planned, editor.Map.Passages[passage - 1].State);
      Assert.Empty(editor.Map.Pieces);
      Assert.True(editor.Map.Features[0].Removed);
      AssertNoDanglingReferences(editor);
    }

    [Fact]
    public void RemoveFeature_CellsCanBeWrittenAgain()
    {
      // Arrange: A ladder in the cellar, removed.
      var editor = NewEditor();
      editor.RemoveFeature(editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(1, 1, -1, 1, 1, -1) }));

      // Act: Fill its cell with solid.
      editor.SetCell(1, new LilPoint(1, 1, -1), LilCell.Solid());

      // Assert: Written.
      Assert.Equal(LilCell.Solid(), editor.Map.Spaces[0].GetCell(new LilPoint(1, 1, -1)));
    }
  }

  /// <summary>Removing portals.</summary>
  public sealed class PortalTests
  {
    /// <summary>An open-air portal from the hall (plane X = 2) to the annex (plane Y = 2).</summary>
    private static readonly LilPortalSpec Portal = new()
    {
      From = new LilPortalEnd(1, new LilFaceRect(EnDimension.X, 2, 1, 0, 1, 2), EnFaceSide.A),
      To = new LilPortalEnd(2, new LilFaceRect(EnDimension.Y, 2, 1, 0, 1, 2), EnFaceSide.B),
    };

    [Fact]
    public void RemovePortal_IndexForgetsIt_PassageDropsIt_FaceSidesReusable()
    {
      // Arrange: Two portals, one of them realizing a portal passage.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Annex, Kind = EnPassageKind.Portal });
      var first = editor.AddPortal(Portal with { PassageId = passage });
      editor.AddPortal(Portal with { From = Portal.From with { Side = EnFaceSide.B }, To = Portal.To with { Side = EnFaceSide.A } });
      editor.MarkPassageRealized(passage);

      // Act: Remove the first.
      editor.RemovePortal(first);

      // Assert: The index holds only the second portal and matches a fresh one; the passage is planned and empty.
      Assert.Equal(4, editor.PortalIndex.Count);
      Assert.All(editor.PortalIndex.Values, end => Assert.Equal(2, end.PortalId));
      Assert.Equal(LevelMapQueries.GetPortalIndex(editor.Map).OrderBy(pair => pair.Key.ToString()), editor.PortalIndex.OrderBy(pair => pair.Key.ToString()));
      Assert.Empty(editor.Map.Passages[passage - 1].PortalIds);
      Assert.Equal(EnPassageState.Planned, editor.Map.Passages[passage - 1].State);

      // Act: A new portal on the freed face sides.
      var again = editor.AddPortal(Portal);

      // Assert: Accepted with the next id.
      Assert.Equal(3, again);
      AssertNoDanglingReferences(editor);
    }
  }

  /// <summary>Removing passages and entities.</summary>
  public sealed class PassageEntityTests
  {
    [Fact]
    public void RemovePassage_ClearsOpeningsPassageId_KeepsItsLists()
    {
      // Arrange: A door passage with two openings.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Door });
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = DoorRect, Kind = EnOpeningKind.Doorway, PassageId = passage });
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 4, 3, 0, 1, 1), Kind = EnOpeningKind.Window, PassageId = passage });

      // Act: Remove the passage.
      editor.RemovePassage(passage);

      // Assert: Openings are unlinked; the tombstone keeps its history.
      Assert.All(editor.Map.Openings, opening => Assert.Equal(0, opening.PassageId));
      Assert.True(editor.Map.Passages[0].Removed);
      Assert.Equal([1, 2], editor.Map.Passages[0].OpeningIds);
      AssertNoDanglingReferences(editor);
    }

    [Fact]
    public void RemoveEntity_DeletesItsPieces_AndFreesItsPoi()
    {
      // Arrange: A POI entity with a piece, and a piece of another entity.
      var editor = NewEditor();
      var poi = Guid.NewGuid();
      var spec = new LilEntitySpec { Kind = EnEntityKind.Poi, PoiId = poi, Key = "poi.key", SpaceId = 1, Anchor = new LilPoint(1, 1, 0), Position = new Vector3(1.5f, 1.5f, 0.5f) };
      var entity = editor.AddEntity(spec);
      var other = editor.AddEntity(spec with { Kind = EnEntityKind.Prop, PoiId = null, Key = "prop.other" });
      AddPiece(editor, EnPieceSource.Entity, entity, "key.mesh");
      AddPiece(editor, EnPieceSource.Entity, other, "other.mesh");

      // Act: Remove it.
      editor.RemoveEntity(entity);

      // Assert: Tombstone; only its piece is gone; the POI can be realized again, here and through a fresh editor.
      Assert.True(editor.Map.Entities[0].Removed);
      Assert.Equal(["other.mesh"], PieceAssets(editor));
      var fresh = new LevelMapEditor(editor.Map, 31);
      Assert.Equal(3, fresh.AddEntity(spec));
      Assert.Throws<InvalidOperationException>(() => fresh.AddEntity(spec));
    }

    [Fact]
    public void RemoveEntity_SameEditor_FreesPoi()
    {
      // Arrange: A POI entity.
      var editor = NewEditor();
      var spec = new LilEntitySpec { Kind = EnEntityKind.Poi, PoiId = Guid.NewGuid(), Key = "poi.key", SpaceId = 1, Anchor = new LilPoint(1, 1, 0), Position = new Vector3(1.5f, 1.5f, 0.5f) };
      editor.RemoveEntity(editor.AddEntity(spec));

      // Act: Realize the POI again with the same editor.
      var again = editor.AddEntity(spec);

      // Assert: The next id.
      Assert.Equal(2, again);
    }
  }

  /// <summary>Rejected removals.</summary>
  public sealed class RejectionTests
  {
    [Fact]
    public void Remove_UnknownZeroOrRemovedIds_ThrowArgumentExceptionAndChangeNothing()
    {
      // Arrange: One of each object, then each removed.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Door });
      var opening = editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = DoorRect, Kind = EnOpeningKind.Doorway });
      var feature = editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(1, 1, -1, 1, 1, -1) });
      var portal = editor.AddPortal(PortalTests_Portal());
      var entity = editor.AddEntity(new LilEntitySpec { Kind = EnEntityKind.Prop, Key = "prop", SpaceId = 1, Anchor = new LilPoint(1, 1, 0), Position = new Vector3(1.5f, 1.5f, 0.5f) });
      editor.RemovePassage(passage);
      editor.RemoveOpening(opening);
      editor.RemoveFeature(feature);
      editor.RemovePortal(portal);
      editor.RemoveEntity(entity);

      // Act/Assert: Removed, zero and unknown ids are rejected for every method.
      Action<int>[] removers = [editor.RemoveOpening, editor.RemoveFeature, editor.RemovePortal, editor.RemovePassage, editor.RemoveEntity];
      foreach (var remove in removers)
      {
        AssertRejected<ArgumentException>(editor, () => remove(1));
        AssertRejected<ArgumentException>(editor, () => remove(0));
        AssertRejected<ArgumentException>(editor, () => remove(7));
      }
    }

    /// <summary>The open-air portal of <see cref="PortalTests"/>.</summary>
    private static LilPortalSpec PortalTests_Portal() => new()
    {
      From = new LilPortalEnd(1, new LilFaceRect(EnDimension.X, 2, 1, 0, 1, 2), EnFaceSide.A),
      To = new LilPortalEnd(2, new LilFaceRect(EnDimension.Y, 2, 1, 0, 1, 2), EnFaceSide.B),
    };
  }
}
