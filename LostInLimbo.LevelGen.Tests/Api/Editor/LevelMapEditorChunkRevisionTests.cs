using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests of chunk revisions in <see cref="LevelMapEditor"/>: <see cref="LevelMapEditor.BeginRevision"/> and the
/// chunks each write stamps (see <see cref="LilSpace.ChunksChangedSince"/>).
/// </summary>
public sealed class LevelMapEditorChunkRevisionTests
{
  #region Helpers

  /// <summary>Chunk west of the plane X = 0 (cells X −16..−1).</summary>
  private static readonly LilPoint West = new(-1, 0, 0);

  /// <summary>Chunk east of the plane X = 0 (cells X 0..15).</summary>
  private static readonly LilPoint East = new(0, 0, 0);

  /// <summary>Boundary type indices of <see cref="NewEditor"/>.</summary>
  private const ushort WallType = 1, SlabType = 2;

  /// <summary>A wall on the plane X = 1 (cells X = 1 own it, east chunk), Y 0..1, Z 0.</summary>
  private static readonly LilFaceRect EastWall = new(EnDimension.X, 1, 0, 0, 2, 1);

  /// <summary>
  /// Space 1 with root area 1 owning (−2..1, 0..1, 0), across the chunk plane X = 0; a slab floor under it; the wall
  /// <see cref="EastWall"/>; entity type 1 (a 1 × 0.5 × 0.5 m crate, Body). Then revision 1 begins, so every stamp
  /// written by the arrangement is 0.
  /// </summary>
  private static LevelMapEditor NewEditor()
  {
    var editor = new LevelMapEditor(new LilMap(), 7);
    editor.AddSpace();
    editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.Mountable, Thickness = 0.15f,
    });
    editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.2f });
    var area = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.room"] });
    editor.FillOwners(1, new LilBox(new LilPoint(-2, 0, 0), new LilPoint(4, 2, 1)), area);
    editor.FillFaces(1, new LilFaceRect(EnDimension.Z, 0, -2, 0, 4, 2), new LilFace(SlabType, 0, 0, 0));
    editor.FillFaces(1, EastWall, new LilFace(WallType, 0, 0, 0));
    editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "crate", BoxMin = new Vector3(-0.5f, -0.25f, 0), BoxMax = new Vector3(0.5f, 0.25f, 0.5f), Occupancy = EnOccupancy.Body,
    });
    editor.BeginRevision();
    return editor;
  }

  /// <summary>Chunks of space 1 changed at the current revision.</summary>
  private static IReadOnlyList<LilPoint> Changed(LevelMapEditor editor) =>
    editor.Map.Spaces[0].ChunksChangedSince(editor.Map.Revision - 1);

  /// <summary>Text of a chunk list, for messages.</summary>
  private static string Text(IEnumerable<LilPoint> chunks) => string.Join(", ", chunks);

  /// <summary>A crate on the floor centered on the plane X = 0, so its footprint spans both chunks.</summary>
  private static readonly LilEntitySpec Crate = new()
  {
    Kind = EnEntityKind.Prop, Type = 1, SpaceId = 1, Anchor = new LilPoint(0, 0, 0), Position = new Vector3(0, 0.5f, 0), Mount = EnMount.Floor,
  };

  /// <summary>The map after saving and loading it.</summary>
  private static LilMap SavedAndLoaded(LilMap map)
  {
    using var stream = new MemoryStream();
    LevelGenWorldSerializer.Write(new LilWorld { Map = map }, stream);
    stream.Position = 0;
    return LevelGenWorldSerializer.Read(stream).Map;
  }

  #endregion

  /// <summary>BeginRevision and stamp bookkeeping.</summary>
  public sealed class RevisionTests
  {
    [Fact]
    public void BeginRevision_RaisesRevisionAndMarksNothing()
    {
      // Arrange: An editor at revision 1.
      var editor = NewEditor();

      // Act: Begin another revision.
      var revision = editor.BeginRevision();

      // Assert: Revision 2, returned; nothing stamped with it; the realized revision kept.
      Assert.True(revision == 2 && editor.Map.Revision == 2, $"Revision {revision}, map {editor.Map.Revision}.");
      Assert.True(Changed(editor).Count == 0, $"Changed: {Text(Changed(editor))}.");
      Assert.True(editor.Map.RealizedRevision == -1, $"Realized revision {editor.Map.RealizedRevision}.");
    }

    [Fact]
    public void LaterWrite_OverwritesChunkStamp()
    {
      // Arrange: A cell written at revision 1.
      var editor = NewEditor();
      var space = editor.Map.Spaces[0];
      editor.SetCell(1, new LilPoint(-1, 0, 0), LilCell.Solid(0));
      editor.BeginRevision();

      // Act: Write it back at revision 2.
      editor.SetCell(1, new LilPoint(-1, 0, 0), LilCell.Empty);

      // Assert: The west chunk carries revision 2; the east chunk keeps 0.
      Assert.True(space.TryGetChunkRevision(West, out var west) && west == 2, $"West: {west}.");
      Assert.True(space.TryGetChunkRevision(East, out var east) && east == 0, $"East: {east}.");
    }

    [Fact]
    public void Arrangement_StampsBothChunksAtRevisionZero()
    {
      // Arrange/Act: The fixture (owners across the plane, at revision 0).
      var space = NewEditor().Map.Spaces[0];

      // Assert: Both chunks stamped, at 0; no other chunk.
      Assert.True(space.ChunksChangedSince(-1).SequenceEqual([West, East]), $"Changed: {Text(space.ChunksChangedSince(-1))}.");
      Assert.True(space.ChunksChangedSince(0).Count == 0, "Nothing after revision 0.");
    }
  }

  /// <summary>Grid writes stamp the chunks of the cells they change.</summary>
  public sealed class GridTests
  {
    [Fact]
    public void SetCell_StampsItsChunkOnly()
    {
      // Arrange: The editor.
      var editor = NewEditor();

      // Act: Fill a west cell.
      editor.SetCell(1, new LilPoint(-1, 1, 0), LilCell.Solid(0));

      // Assert: Only the west chunk.
      Assert.True(Changed(editor).SequenceEqual([West]), $"Changed: {Text(Changed(editor))}.");
    }

    [Fact]
    public void FillCells_SameValue_StampsNothing()
    {
      // Arrange: The editor (all cells empty).
      var editor = NewEditor();

      // Act: Write empty cells over both chunks.
      editor.FillCells(1, new LilBox(new LilPoint(-2, 0, 0), new LilPoint(4, 2, 1)), LilCell.Empty);

      // Assert: Nothing changed, nothing stamped.
      Assert.True(Changed(editor).Count == 0, $"Changed: {Text(Changed(editor))}.");
    }

    [Fact]
    public void FillFaces_OnChunkPlane_StampsChunkOfOwningCells()
    {
      // Arrange: The editor.
      var editor = NewEditor();

      // Act: A wall on the plane X = 0 (its faces belong to the cells X = 0, east).
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 0, 0, 0, 2, 1), new LilFace(WallType, 0, 0, 0));

      // Assert: Only the east chunk.
      Assert.True(Changed(editor).SequenceEqual([East]), $"Changed: {Text(Changed(editor))}.");
    }

    [Fact]
    public void SetFace_StampsChunkOfItsCell()
    {
      // Arrange: The editor.
      var editor = NewEditor();

      // Act: One floor face of cell (−1, 0, 0).
      editor.SetFace(1, new LilFaceRef(new LilPoint(-1, 0, 0), EnDimension.Z), new LilFace(WallType, 0, 0, 0));

      // Assert: Only the west chunk.
      Assert.True(Changed(editor).SequenceEqual([West]), $"Changed: {Text(Changed(editor))}.");
    }

    [Fact]
    public void FillOwners_StampsChangedChunksOnly()
    {
      // Arrange: The editor; a second root area.
      var editor = NewEditor();
      var other = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.other"] });
      Assert.True(Changed(editor).Count == 0, "AddArea should stamp nothing.");

      // Act: Hand the east cells to it, and rewrite the west cells with their current owner.
      editor.FillOwners(1, new LilBox(new LilPoint(0, 0, 0), new LilPoint(2, 2, 1)), other);
      editor.FillOwners(1, new LilBox(new LilPoint(-2, 0, 0), new LilPoint(2, 2, 1)), 1);

      // Assert: Only the east chunk changed.
      Assert.True(Changed(editor).SequenceEqual([East]), $"Changed: {Text(Changed(editor))}.");
    }
  }

  /// <summary>Map objects stamp the chunks they sit in, when added and when removed.</summary>
  public sealed class ObjectTests
  {
    [Fact]
    public void AddAndRemoveOpening_StampChunkOfItsFaces()
    {
      // Arrange: The editor.
      var editor = NewEditor();
      var spec = new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 1, 0, 0, 1, 1), Kind = EnOpeningKind.Doorway };

      // Act/Assert: Adding stamps the east chunk.
      var id = editor.AddOpening(spec);
      Assert.True(Changed(editor).SequenceEqual([East]), $"Add: {Text(Changed(editor))}.");

      // Act/Assert: Removing at a new revision stamps it again.
      editor.BeginRevision();
      editor.RemoveOpening(id);
      Assert.True(Changed(editor).SequenceEqual([East]), $"Remove: {Text(Changed(editor))}.");
    }

    [Fact]
    public void AddAndRemoveEntity_StampEveryChunkOfFootprint()
    {
      // Arrange: The editor.
      var editor = NewEditor();

      // Act/Assert: The crate across the plane stamps both chunks.
      var id = editor.AddEntity(Crate);
      Assert.True(Changed(editor).SequenceEqual([West, East]), $"Add: {Text(Changed(editor))}.");

      // Act/Assert: Removing it at a new revision stamps both again.
      editor.BeginRevision();
      editor.RemoveEntity(id);
      Assert.True(Changed(editor).SequenceEqual([West, East]), $"Remove: {Text(Changed(editor))}.");
    }

    [Fact]
    public void AddPieceAndClearPieces_StampChunkOfPosition()
    {
      // Arrange: The editor.
      var editor = NewEditor();
      var piece = new LilPieceSpec { Key = "debug.x", SpaceId = 1, Position = new Vector3(-0.5f, 0.5f, 0.5f) };

      // Act/Assert: A piece at X −0.5 stamps the west chunk.
      editor.AddPiece(piece);
      Assert.True(Changed(editor).SequenceEqual([West]), $"Add: {Text(Changed(editor))}.");

      // Act/Assert: Clearing at a new revision stamps it again.
      editor.BeginRevision();
      editor.ClearPieces();
      Assert.True(Changed(editor).SequenceEqual([West]), $"Clear: {Text(Changed(editor))}.");
    }

    [Fact]
    public void RemoveEntity_StampsChunksOfItsPieces()
    {
      // Arrange: A crate (both chunks) with a piece placed far east, in chunk (1, 0, 0).
      var editor = NewEditor();
      var id = editor.AddEntity(Crate);
      editor.AddPiece(new LilPieceSpec
      {
        Key = "debug.x", SpaceId = 1, Position = new Vector3(20, 0.5f, 0), Source = new LilPieceSource(EnPieceSource.Entity, null, null, id),
      });
      editor.BeginRevision();

      // Act: Remove the crate (its piece goes with it).
      editor.RemoveEntity(id);

      // Assert: Its footprint's chunks and its piece's chunk.
      Assert.True(Changed(editor).SequenceEqual([West, East, new LilPoint(1, 0, 0)]), $"Changed: {Text(Changed(editor))}.");
    }

    [Fact]
    public void AddAndRemovePortal_StampBothEnds()
    {
      // Arrange: The two-space house at a new revision.
      var editor = TestMaps.TwoSpaceHouse.CreateEditor();
      editor.BeginRevision();
      var spec = new LilPortalSpec
      {
        From = new LilPortalEnd(1, new LilFaceRect(EnDimension.X, 2, 1, 0, 1, 2), EnFaceSide.A),
        To = new LilPortalEnd(2, new LilFaceRect(EnDimension.Y, 2, 1, 0, 1, 2), EnFaceSide.B),
      };

      // Act/Assert: Adding stamps chunk (0, 0, 0) of both spaces.
      var id = editor.AddPortal(spec);
      foreach (var space in editor.Map.Spaces)
        Assert.True(space.ChunksChangedSince(0).SequenceEqual([East]), $"Add, space {space.Id}: {Text(space.ChunksChangedSince(0))}.");

      // Act/Assert: Removing at a new revision stamps both again.
      editor.BeginRevision();
      editor.RemovePortal(id);
      foreach (var space in editor.Map.Spaces)
        Assert.True(space.ChunksChangedSince(1).SequenceEqual([East]), $"Remove, space {space.Id}: {Text(space.ChunksChangedSince(1))}.");
    }

    [Fact]
    public void AddAndRemoveFeature_StampItsCells()
    {
      // Arrange: The two-space house at a new revision.
      var editor = TestMaps.TwoSpaceHouse.CreateEditor();
      editor.BeginRevision();
      var space = editor.Map.Spaces[0];

      // Act/Assert: A free-standing ladder in the hall stamps chunk (0, 0, 0).
      var id = editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(1, 1, 0), new LilPoint(1, 1, 1)),
      });
      Assert.True(space.ChunksChangedSince(0).SequenceEqual([East]), $"Add: {Text(space.ChunksChangedSince(0))}.");

      // Act/Assert: Removing it at a new revision stamps it again.
      editor.BeginRevision();
      editor.RemoveFeature(id);
      Assert.True(space.ChunksChangedSince(1).SequenceEqual([East]), $"Remove: {Text(space.ChunksChangedSince(1))}.");
    }
  }

  /// <summary>Writes that stamp nothing.</summary>
  public sealed class NoStampTests
  {
    [Fact]
    public void AreaOnlyWritesAndTables_StampNothing()
    {
      // Arrange: The editor.
      var editor = NewEditor();

      // Act: A child area (the root expands), its advance and finalization, table additions and a string.
      var child = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = 1, Tags = ["s.child"] });
      editor.AdvanceArea(child);
      editor.FinalizeArea(child);
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "rail", Kind = EnBoundaryKind.Railing, Thickness = 0.05f });
      editor.AddFinish("paint");
      editor.AddEntityType(new LilEntityTypeSpec { Key = "lamp" });
      editor.Intern("text");

      // Assert: Nothing stamped.
      Assert.True(Changed(editor).Count == 0, $"Changed: {Text(Changed(editor))}.");
    }

    [Fact]
    public void RejectedWrite_StampsNothing()
    {
      // Arrange: The editor.
      var editor = NewEditor();

      // Act/Assert: A refused entity (unknown type) changes nothing, stamps included.
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.AddEntity(Crate with { Type = 9 }));
      Assert.True(Changed(editor).Count == 0, $"Changed: {Text(Changed(editor))}.");
    }
  }

  /// <summary>
  /// Stamps at and beyond the coordinate limits: removing an object of a broken loaded map that lies outside them must
  /// not stamp chunks no file can hold.
  /// </summary>
  public sealed class LimitsTests
  {
    /// <summary>A coordinate outside the limits.</summary>
    private const int Beyond = CoordinateLimits.MaxCoordinate + 100;

    [Fact]
    public void FacesOnTheLastPlane_StampTheTopChunk()
    {
      // Arrange: The last valid Z plane; its faces belong to cells one step outside the cell limits.
      const int top = CoordinateLimits.MaxCoordinate;
      var topChunk = new LilPoint(0, 0, ChunkAddressing.MaxKeyZ);
      var editor = NewEditor();

      // Act/Assert: A single face stamps its chunk.
      editor.SetFace(1, new LilFaceRef(new LilPoint(0, 0, top), EnDimension.Z), new LilFace(SlabType, 0, 0, 0));
      Assert.True(Changed(editor).SequenceEqual([topChunk]), $"Face: {Text(Changed(editor))}.");

      // Act/Assert: So does a rect at a new revision, and the map can be saved and loaded.
      editor.BeginRevision();
      editor.FillFaces(1, new LilFaceRect(EnDimension.Z, top, 0, 0, 2, 2), new LilFace(SlabType, 0, 0, 0));
      Assert.True(Changed(editor).SequenceEqual([topChunk]), $"Rect: {Text(Changed(editor))}.");
      DeepAssert.Equal(editor.Map, SavedAndLoaded(editor.Map));
    }

    [Theory]
    [InlineData(Beyond)]
    [InlineData(float.NaN)]
    public void RemoveEntity_OutsideLimits_StampsNothingAndMapStaysSavable(float positionX)
    {
      // Arrange: A loaded map whose crate lies outside the limits; with X = NaN its footprint can't be computed, so only its anchor counts.
      var source = NewEditor();
      var id = source.AddEntity(Crate);
      var crate = source.Map.Entities[id - 1];
      crate.Anchor = new LilPoint(Beyond, 0, 0);
      crate.Position = new Vector3(positionX, 0.5f, 0);
      var editor = new LevelMapEditor(SavedAndLoaded(source.Map), 7);
      editor.BeginRevision();

      // Act: Remove the crate, repairing the map.
      editor.RemoveEntity(id);

      // Assert: Nothing stamped, and the repaired map can be saved and loaded.
      Assert.True(Changed(editor).Count == 0, $"Changed: {Text(Changed(editor))}.");
      DeepAssert.Equal(editor.Map, SavedAndLoaded(editor.Map));
    }

    [Fact]
    public void RemoveLink_OfFeatureOutsideLimits_StampsOnlyTheOtherEnd()
    {
      // Arrange: A loaded map with a crate bound to a ladder whose box lies outside the limits.
      var source = NewEditor();
      var crate = source.AddEntity(Crate);
      var ladder = source.AddFeature(new LilFeatureSpec
      {
        SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(-2, 1, 0), new LilPoint(1, 1, 1)),
      });
      var link = source.AddLink(new LilObjectLinkSpec
      {
        Kind = EnObjectLinkKind.Bound, A = LilMapObjectRef.Entity(crate), B = LilMapObjectRef.Feature(ladder),
      });
      source.Map.Features[ladder - 1].Box = LilBox.FromCell(new LilPoint(Beyond, 0, 0));
      var editor = new LevelMapEditor(SavedAndLoaded(source.Map), 7);
      editor.BeginRevision();

      // Act: Remove the link.
      editor.RemoveLink(link);

      // Assert: Only the crate's chunks are stamped, and the map can be saved and loaded.
      Assert.True(Changed(editor).SequenceEqual([West, East]), $"Changed: {Text(Changed(editor))}.");
      DeepAssert.Equal(editor.Map, SavedAndLoaded(editor.Map));
    }
  }
}
