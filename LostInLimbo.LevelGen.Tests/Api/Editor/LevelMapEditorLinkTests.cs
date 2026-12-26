using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;
using LostInLimbo.LevelGen.Tests.Generator.Graph;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests of object links in <see cref="LevelMapEditor"/>: <see cref="LevelMapEditor.AddLink"/>,
/// <see cref="LevelMapEditor.RemoveLink"/>, the <see cref="EnObjectLinkKind.Bound"/> cascade of the removal methods
/// (across object kinds), <see cref="EnObjectLinkKind.Joined"/> openings, chunk stamping and the link index rebuilt on
/// construction.
/// </summary>
public sealed class LevelMapEditorLinkTests
{
  #region Helpers

  /// <summary>Space of every test object.</summary>
  private const int Space = 1;

  /// <summary>
  /// <see cref="TestMaps.HallGarden"/> with a lamp type (a free-standing <c>Body</c> box in one cell) and
  /// <paramref name="lamps"/> lamps along y = 1 in cells x = 0, 1, 2… (entity ids 1, 2, 3…).
  /// </summary>
  private static LevelMapEditor RoomWithLamps(int lamps)
  {
    var editor = TestMaps.HallGarden.CreateEditor();
    editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "lamp", BoxMin = new Vector3(-0.2f, -0.2f, 0), BoxMax = new Vector3(0.2f, 0.2f, 0.8f), Occupancy = EnOccupancy.Body,
    });
    for (var x = 0; x < lamps; x++) editor.AddEntity(Lamp(x));
    return editor;
  }

  /// <summary>Spec of a free-standing lamp in cell (x, 1, 0).</summary>
  private static LilEntitySpec Lamp(int x) => new()
  {
    Kind = EnEntityKind.Prop, Type = 1, SpaceId = Space, Position = new Vector3(x + 0.5f, 1.5f, 0), Anchor = new LilPoint(x, 1, 0),
  };

  /// <summary>Spec of a 1×1 opening of a kind in the hall–garden wall (plane X = 4) at column y and row z.</summary>
  private static LilOpeningSpec WallOpening(int y, int z = 1, EnOpeningKind kind = EnOpeningKind.Window) => new()
  {
    SpaceId = Space, Rect = new LilFaceRect(EnDimension.X, 4, y, z, 1, 1), Kind = kind,
  };

  /// <summary>Reference to an entity.</summary>
  private static LilMapObjectRef Ent(int id) => LilMapObjectRef.Entity(id);

  /// <summary>Reference to an opening.</summary>
  private static LilMapObjectRef Open(int id) => LilMapObjectRef.Opening(id);

  /// <summary>Spec of a bound link.</summary>
  private static LilObjectLinkSpec Bound(LilMapObjectRef a, LilMapObjectRef b) => new() { Kind = EnObjectLinkKind.Bound, A = a, B = b };

  /// <summary>Spec of a bound link between two entities.</summary>
  private static LilObjectLinkSpec Bound(int entityA, int entityB) => Bound(Ent(entityA), Ent(entityB));

  /// <summary>Spec of a joined link between two openings.</summary>
  private static LilObjectLinkSpec Joined(int openingA, int openingB) => new() { Kind = EnObjectLinkKind.Joined, A = Open(openingA), B = Open(openingB) };

  /// <summary>Ids of the live entities, ascending.</summary>
  private static int[] LiveEntities(LevelMapEditor editor) => MapObjects.Live(editor.Map.Entities).Select(entity => entity.Id).ToArray();

  /// <summary>Ids of the live openings, ascending.</summary>
  private static int[] LiveOpenings(LevelMapEditor editor) => MapObjects.Live(editor.Map.Openings).Select(opening => opening.Id).ToArray();

  /// <summary>Ids of the live links, ascending.</summary>
  private static int[] LiveLinks(LevelMapEditor editor) => MapObjects.Live(editor.Map.ObjectLinks).Select(link => link.Id).ToArray();

  #endregion

  /// <summary>Adding links: general rules.</summary>
  public sealed class AddTests
  {
    [Fact]
    public void AddLink_TwoLiveEntities_StoresLinkWithDenseId()
    {
      // Arrange: Three lamps.
      var editor = RoomWithLamps(3);

      // Act: Bind 1–2 and 2–3.
      var first = editor.AddLink(Bound(1, 2));
      var second = editor.AddLink(Bound(2, 3));

      // Assert: Ids 1 and 2; the first link has the given kind and ends, in order.
      Assert.True((first, second) == (1, 2), $"Ids {first}, {second}.");
      Assert.Equal(new LilObjectLink { Id = 1, Kind = EnObjectLinkKind.Bound, A = Ent(1), B = Ent(2) }, editor.Map.ObjectLinks[0]);
    }

    [Theory]
    [InlineData("self", 1, 1, EnObjectLinkKind.Bound)]
    [InlineData("missing entity", 1, 9, EnObjectLinkKind.Bound)]
    [InlineData("entity 0", 0, 1, EnObjectLinkKind.Bound)]
    [InlineData("kind none", 1, 2, EnObjectLinkKind.None)]
    [InlineData("undefined kind", 1, 2, (EnObjectLinkKind)200)]
    [InlineData("joined entities", 1, 2, EnObjectLinkKind.Joined)]
    public void AddLink_InvalidInput_ThrowsArgumentExceptionAndChangesNothing(string what, int entityA, int entityB, EnObjectLinkKind kind)
    {
      // Arrange: Two lamps.
      var editor = RoomWithLamps(2);

      // Act/Assert: Refused as a caller error, map unchanged.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddLink(new LilObjectLinkSpec { Kind = kind, A = Ent(entityA), B = Ent(entityB) }));
      Assert.True(editor.Map.ObjectLinks.Count == 0, $"{what}: a link was stored.");
    }

    [Theory]
    [InlineData(EnMapObjectKind.None)]
    [InlineData((EnMapObjectKind)50)]
    public void AddLink_EndOfUnlinkableKind_ThrowsArgumentException(EnMapObjectKind kind)
    {
      // Arrange: A lamp.
      var editor = RoomWithLamps(1);

      // Act/Assert: An end naming no linkable list is refused.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddLink(Bound(Ent(1), new LilMapObjectRef(kind, 1))));
    }

    [Theory]
    [InlineData(EnMapObjectKind.Opening)]
    [InlineData(EnMapObjectKind.Feature)]
    public void AddLink_MissingOpeningOrFeature_ThrowsArgumentExceptionAndChangesNothing(EnMapObjectKind kind)
    {
      // Arrange: A lamp; no openings or features.
      var editor = RoomWithLamps(1);

      // Act/Assert: Refused at either end.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddLink(Bound(Ent(1), new LilMapObjectRef(kind, 1))));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddLink(Bound(new LilMapObjectRef(kind, 1), Ent(1))));
    }

    [Fact]
    public void AddLink_RemovedEntity_ThrowsArgumentException()
    {
      // Arrange: Two lamps, the second removed.
      var editor = RoomWithLamps(2);
      editor.RemoveEntity(2);

      // Act/Assert: A removed end is refused.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddLink(Bound(1, 2)));
    }

    [Fact]
    public void AddLink_NullSpec_ThrowsArgumentNullException()
    {
      // Arrange: A room.
      var editor = RoomWithLamps(1);

      // Act/Assert: Null spec.
      Assert.Throws<ArgumentNullException>(() => editor.AddLink(null!));
    }

    [Fact]
    public void AddLink_DuplicateInEitherOrder_ThrowsInvalidOperationException()
    {
      // Arrange: Lamps 1 and 2, bound.
      var editor = RoomWithLamps(2);
      editor.AddLink(Bound(1, 2));

      // Act/Assert: The same link again, also reversed (Bound is symmetric), is refused; nothing changes.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddLink(Bound(1, 2)));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddLink(Bound(2, 1)));
    }

    [Fact]
    public void AddLink_AfterTheLinkWasRemoved_Succeeds()
    {
      // Arrange: Lamps 1 and 2, bound then unlinked.
      var editor = RoomWithLamps(2);
      editor.RemoveLink(editor.AddLink(Bound(1, 2)));

      // Act: Bind them again.
      var id = editor.AddLink(Bound(2, 1));

      // Assert: A new link (the tombstone does not count as a duplicate).
      Assert.True(id == 2, $"Id {id}.");
    }

    [Fact]
    public void AddLink_SameEndsOfAnotherKind_Succeeds()
    {
      // Arrange: Two neighboring windows, joined.
      var editor = RoomWithLamps(0);
      editor.AddOpening(WallOpening(0));
      editor.AddOpening(WallOpening(1));
      editor.AddLink(Joined(1, 2));

      // Act: Bind them as well.
      var id = editor.AddLink(Bound(Open(1), Open(2)));

      // Assert: Duplicates are judged per kind.
      Assert.True(id == 2, $"Id {id}.");
    }
  }

  /// <summary>Joined openings.</summary>
  public sealed class JoinedTests
  {
    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    public void AddLink_JoinedNeighborWindowsInEitherOrder_Succeeds(int first, int second)
    {
      // Arrange: Windows in columns 0 and 1 of one wall row.
      var editor = RoomWithLamps(0);
      editor.AddOpening(WallOpening(0));
      editor.AddOpening(WallOpening(1));

      // Act: Join them.
      var id = editor.AddLink(Joined(first, second));

      // Assert: Stored.
      Assert.True(id == 1 && editor.Map.ObjectLinks[0].Kind == EnObjectLinkKind.Joined, $"Id {id}.");
    }

    [Theory]
    [InlineData("gap", 2, 1, EnOpeningKind.Window)]
    [InlineData("other row", 1, 0, EnOpeningKind.Window)]
    [InlineData("other kind", 1, 1, EnOpeningKind.Hole)]
    public void AddLink_JoinedOpeningsThatDoNotForm_ThrowsArgumentException(string what, int secondColumn, int secondRow, EnOpeningKind secondKind)
    {
      // Arrange: A window in column 0, row 1, and a second opening elsewhere.
      var editor = RoomWithLamps(0);
      editor.AddOpening(WallOpening(0));
      editor.AddOpening(WallOpening(secondColumn, secondRow, secondKind));

      // Act/Assert: Refused, map unchanged.
      var exception = EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddLink(Joined(1, 2)));
      Assert.True(exception.Message.Contains("Joined"), $"{what}: {exception.Message}");
    }

    [Fact]
    public void AddLink_JoinedOpeningAndEntity_ThrowsArgumentException()
    {
      // Arrange: A window and a lamp.
      var editor = RoomWithLamps(1);
      editor.AddOpening(WallOpening(0));

      // Act/Assert: Joined needs two openings.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddLink(new LilObjectLinkSpec { Kind = EnObjectLinkKind.Joined, A = Open(1), B = Ent(1) }));
    }

    [Fact]
    public void RemoveOpening_JoinedWindow_KeepsTheOtherAndDropsTheLink()
    {
      // Arrange: Windows 1 and 2 joined.
      var editor = RoomWithLamps(0);
      editor.AddOpening(WallOpening(0));
      editor.AddOpening(WallOpening(1));
      editor.AddLink(Joined(1, 2));

      // Act: Remove window 1.
      var removed = editor.RemoveOpening(1);

      // Assert: Only window 1 goes (Joined does not cascade); the link is removed.
      Assert.Equal([Open(1)], removed);
      Assert.Equal([2], LiveOpenings(editor));
      Assert.Empty(LiveLinks(editor));
    }
  }

  /// <summary>Removal: the bound cascade, unlinking.</summary>
  public sealed class RemoveTests
  {
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void RemoveEntity_EitherEndOfBoundPair_RemovesBoth(int removed)
    {
      // Arrange: Lamps 1 and 2 bound; lamp 3 unlinked.
      var editor = RoomWithLamps(3);
      editor.AddLink(Bound(1, 2));

      // Act: Remove one end.
      var refs = editor.RemoveEntity(removed);

      // Assert: Both ends removed and reported; the link is gone; lamp 3 stays.
      Assert.Equal([Ent(1), Ent(2)], refs);
      Assert.Equal([3], LiveEntities(editor));
      Assert.Empty(LiveLinks(editor));
    }

    [Fact]
    public void RemoveEntity_MiddleOfChain_RemovesWholeChainAscending()
    {
      // Arrange: Chain 3–1–2 (lamp 1 in the middle) and lamp 4 alone.
      var editor = RoomWithLamps(4);
      editor.AddLink(Bound(3, 1));
      editor.AddLink(Bound(1, 2));

      // Act: Remove the middle.
      var refs = editor.RemoveEntity(1);

      // Assert: All three, ascending; lamp 4 stays.
      Assert.Equal([Ent(1), Ent(2), Ent(3)], refs);
      Assert.Equal([4], LiveEntities(editor));
      Assert.Empty(LiveLinks(editor));
    }

    [Fact]
    public void RemoveEntity_EndOfChain_RemovesWholeChain()
    {
      // Arrange: Chain 1–2–3–4.
      var editor = RoomWithLamps(4);
      for (var id = 1; id < 4; id++) editor.AddLink(Bound(id, id + 1));

      // Act: Remove its far end.
      var refs = editor.RemoveEntity(4);

      // Assert: The links are followed all the way.
      Assert.Equal([Ent(1), Ent(2), Ent(3), Ent(4)], refs);
      Assert.Empty(LiveEntities(editor));
    }

    [Fact]
    public void RemoveEntity_Unlinked_RemovesOnlyItself()
    {
      // Arrange: Two lamps, no links.
      var editor = RoomWithLamps(2);

      // Act: Remove one.
      var refs = editor.RemoveEntity(2);

      // Assert: Only it.
      Assert.Equal([Ent(2)], refs);
      Assert.Equal([1], LiveEntities(editor));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Remove_EntityBoundToOpening_RemovesBothAcrossKinds(bool removeEntity)
    {
      // Arrange: Lamp 1 bound to window 1 (a curtain to its window, say).
      var editor = RoomWithLamps(1);
      editor.AddOpening(WallOpening(0));
      editor.AddLink(Bound(Ent(1), Open(1)));

      // Act: Remove either end.
      var refs = removeEntity ? editor.RemoveEntity(1) : editor.RemoveOpening(1);

      // Assert: Both gone, reported opening first (sorted by kind); the wall face no longer holds the opening.
      Assert.Equal([Open(1), Ent(1)], refs);
      Assert.Empty(LiveEntities(editor));
      Assert.Empty(LiveOpenings(editor));
      Assert.True(editor.Map.Spaces[0].GetFace(new LilFaceRef(new LilPoint(4, 0, 1), EnDimension.X)).Opening == 0, "The face still holds the opening.");
    }

    [Fact]
    public void RemoveOpening_BoundToOpeningHoldingAPortal_ChangesNothing()
    {
      // Arrange: Two-space house: a doorway holding a portal end, bound to a window in the same wall.
      var editor = TestMaps.TwoSpaceHouse.CreateEditor();
      var door = editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = TestMaps.TwoSpaceHouse.DoorRect, Kind = EnOpeningKind.Doorway });
      editor.AddPortal(new LilPortalSpec
      {
        From = new LilPortalEnd(1, TestMaps.TwoSpaceHouse.DoorRect, EnFaceSide.A),
        To = new LilPortalEnd(2, new LilFaceRect(EnDimension.Y, 2, 1, 0, 1, 2), EnFaceSide.B),
      });
      var window = editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 4, 3, 1, 1, 1), Kind = EnOpeningKind.Window });
      editor.AddLink(Bound(Open(window), Open(door)));

      // Act/Assert: Removing the window would remove the doorway, which a portal blocks: refused, nothing changes.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.RemoveOpening(window));
    }

    [Fact]
    public void RemoveEntity_Cascade_FreesSlotsAndPiecesOfEveryRemovedEntity()
    {
      // Arrange: Bound lamps 1 and 2, each with a piece.
      var editor = RoomWithLamps(2);
      editor.AddLink(Bound(1, 2));
      foreach (var id in new[] { 1, 2 })
        editor.AddPiece(new LilPieceSpec
        {
          Key = "debug.lamp", SpaceId = Space, Position = new Vector3(id - 0.5f, 1.5f, 0), Source = new LilPieceSource(EnPieceSource.Entity, null, null, id),
        });

      // Act: Remove lamp 1.
      editor.RemoveEntity(1);

      // Assert: No piece left; the cell of lamp 2 takes a new lamp.
      Assert.True(editor.Map.Pieces.Count == 0, $"{editor.Map.Pieces.Count} pieces left.");
      Assert.Empty(editor.FindEntityConflicts(Lamp(1)));
    }

    [Fact]
    public void RemoveEntity_Cascade_FreesThePoiOfABoundEntity()
    {
      // Arrange: Lamp 1, and a POI entity (2) bound to it.
      var editor = RoomWithLamps(1);
      var poi = GraphTestCreate.Id(1);
      editor.AddEntity(Lamp(1) with { Kind = EnEntityKind.Poi, PoiId = poi });
      editor.AddLink(Bound(1, 2));

      // Act: Remove the lamp.
      editor.RemoveEntity(1);

      // Assert: The POI can be realized by a new entity.
      Assert.Empty(editor.FindEntityConflicts(Lamp(2) with { Kind = EnEntityKind.Poi, PoiId = poi }));
    }

    [Fact]
    public void RemoveLink_KeepsBothEntities_AndStopsTheCascade()
    {
      // Arrange: Lamps 1 and 2, bound.
      var editor = RoomWithLamps(2);
      var link = editor.AddLink(Bound(1, 2));

      // Act: Unlink, then remove lamp 1.
      editor.RemoveLink(link);
      var entitiesAfterUnlink = LiveEntities(editor);
      var refs = editor.RemoveEntity(1);

      // Assert: Unlinking kept both; the later removal took only lamp 1.
      Assert.Equal([1, 2], entitiesAfterUnlink);
      Assert.Equal([Ent(1)], refs);
      Assert.Equal([2], LiveEntities(editor));
    }

    [Fact]
    public void RemoveLink_UnknownOrRemoved_ThrowsArgumentException()
    {
      // Arrange: A link, removed.
      var editor = RoomWithLamps(2);
      editor.RemoveLink(editor.AddLink(Bound(1, 2)));

      // Act/Assert: Removed and unknown ids are refused.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemoveLink(1));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemoveLink(5));
    }
  }

  /// <summary>Chunk stamps: realization of a joined window depends on its neighbors.</summary>
  public sealed class StampTests
  {
    /// <summary>The chunks of space 1 stamped in the current revision, after a fresh revision and <paramref name="act"/>.</summary>
    private static IReadOnlyList<LilPoint> StampedBy(LevelMapEditor editor, Action act)
    {
      var revision = editor.BeginRevision();
      act();
      return editor.Map.Spaces[0].ChunksChangedSince(revision - 1);
    }

    /// <summary>First column of the second chunk along Y.</summary>
    private const int Border = ChunkAddressing.ChunkSizeY;

    /// <summary>The chunks of the two windows of <see cref="WindowsAcrossBorder"/>, window 1's first.</summary>
    private static readonly LilPoint[] WindowChunks =
      [ChunkAddressing.ChunkKeyOf(new LilPoint(4, Border - 1, 1)), ChunkAddressing.ChunkKeyOf(new LilPoint(4, Border, 1))];

    /// <summary>
    /// The room with its wall prolonged past the chunk border at y = <see cref="Border"/>, and windows 1 and 2 on either
    /// side of the border, not joined.
    /// </summary>
    private static LevelMapEditor WindowsAcrossBorder()
    {
      var editor = RoomWithLamps(0);
      editor.FillOwners(Space, new LilBox(new LilPoint(0, 4, 0), new LilPoint(4, Border, 2)), TestMaps.HallGarden.Hall);
      editor.FillOwners(Space, new LilBox(new LilPoint(4, 4, 0), new LilPoint(2, Border, 2)), TestMaps.HallGarden.Garden);
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, 4, 4, 0, Border, 2), new LilFace(TestMaps.HallGarden.Brick, 1, 1, 0));
      editor.AddOpening(WallOpening(Border - 1));
      editor.AddOpening(WallOpening(Border));
      return editor;
    }

    [Fact]
    public void AddAndRemoveLink_StampBothEnds()
    {
      // Arrange: Two neighboring windows, each in a chunk of its own.
      var editor = WindowsAcrossBorder();
      var link = 0;

      // Act: Join them in one revision, unlink in the next.
      var onAdd = StampedBy(editor, () => link = editor.AddLink(Joined(1, 2)));
      var onRemove = StampedBy(editor, () => editor.RemoveLink(link));

      // Assert: Both changes stamp the chunks of both windows, and no other.
      Assert.True(onAdd.SequenceEqual(WindowChunks), $"Adding the link stamped: {string.Join(", ", onAdd)}.");
      Assert.True(onRemove.SequenceEqual(WindowChunks), $"Removing the link stamped: {string.Join(", ", onRemove)}.");
    }

    [Fact]
    public void AddAndRemoveLink_StampALinkedFeature()
    {
      // Arrange: A lamp at the origin, and a ladder two chunks north.
      var editor = RoomWithLamps(1);
      var cells = new LilBox(new LilPoint(0, 2 * ChunkAddressing.ChunkSizeY, 0), new LilPoint(1, 1, 1));
      var ladder = editor.AddFeature(new LilFeatureSpec { SpaceId = Space, Kind = EnFeatureKind.Ladder, Box = cells });
      var link = 0;

      // Act: Link them in one revision, unlink in the next.
      var onAdd = StampedBy(editor, () => link = editor.AddLink(Bound(Ent(1), LilMapObjectRef.Feature(ladder))));
      var onRemove = StampedBy(editor, () => editor.RemoveLink(link));

      // Assert: The chunks of both ends.
      LilPoint[] expected = [new(0, 0, 0), new(0, 2, 0)];
      Assert.True(onAdd.SequenceEqual(expected), $"Adding the link stamped: {string.Join(", ", onAdd)}.");
      Assert.True(onRemove.SequenceEqual(expected), $"Removing the link stamped: {string.Join(", ", onRemove)}.");
    }

    [Fact]
    public void RemoveOpening_StampsTheJoinedNeighbor()
    {
      // Arrange: Joined windows, each in a chunk of its own.
      var editor = WindowsAcrossBorder();
      editor.AddLink(Joined(1, 2));

      // Act: Remove window 1.
      var stamped = StampedBy(editor, () => editor.RemoveOpening(1));

      // Assert: Both chunks are stamped: the removed window's, and the neighbor's, which only the link leads to.
      Assert.Equal(WindowChunks, stamped);
    }
  }

  /// <summary>The link index rebuilt by a new editor, and the public query.</summary>
  public sealed class IndexTests
  {
    [Fact]
    public void NewEditor_OnMapWithLinks_CascadesTheSameWay()
    {
      // Arrange: Chain 1–2–3 added through a first editor.
      var editor = RoomWithLamps(4);
      editor.AddLink(Bound(1, 2));
      editor.AddLink(Bound(2, 3));

      // Act: Remove lamp 3 through a fresh editor.
      var fresh = new LevelMapEditor(editor.Map, TestMaps.HallGarden.WorldSeed);
      var refs = fresh.RemoveEntity(3);

      // Assert: The chain is removed.
      Assert.Equal([Ent(1), Ent(2), Ent(3)], refs);
      Assert.Equal([4], LiveEntities(fresh));
    }

    [Fact]
    public void NewEditor_OnMapWithRemovedLink_DoesNotCascade()
    {
      // Arrange: Lamps 1 and 2, bound then unlinked, through a first editor.
      var editor = RoomWithLamps(2);
      editor.RemoveLink(editor.AddLink(Bound(1, 2)));

      // Act: Remove lamp 1 through a fresh editor.
      var refs = new LevelMapEditor(editor.Map, TestMaps.HallGarden.WorldSeed).RemoveEntity(1);

      // Assert: Only lamp 1.
      Assert.Equal([Ent(1)], refs);
    }

    [Fact]
    public void NewEditor_RefusesDuplicateOfLoadedLink()
    {
      // Arrange: A joined pair added through a first editor.
      var editor = RoomWithLamps(0);
      editor.AddOpening(WallOpening(0));
      editor.AddOpening(WallOpening(1));
      editor.AddLink(Joined(1, 2));

      // Act/Assert: A fresh editor knows the link.
      var fresh = new LevelMapEditor(editor.Map, TestMaps.HallGarden.WorldSeed);
      EditorAssert.Rejected<InvalidOperationException>(fresh, () => fresh.AddLink(Joined(2, 1)));
    }

    [Fact]
    public void GetLinks_ReturnsLiveLinksOfObjectAscending()
    {
      // Arrange: Links 1–2 (id 1), 3–1 (id 2), 2–3 (id 3), and 1–4 removed.
      var editor = RoomWithLamps(4);
      editor.AddLink(Bound(1, 2));
      editor.AddLink(Bound(3, 1));
      editor.AddLink(Bound(2, 3));
      editor.RemoveLink(editor.AddLink(Bound(1, 4)));

      // Act: The links of lamp 1, of lamp 4, and of an opening id 1 (no such opening).
      var ofFirst = LevelMapQueries.GetLinks(editor.Map, Ent(1)).Select(link => link.Id).ToArray();
      var ofFourth = LevelMapQueries.GetLinks(editor.Map, Ent(4));
      var ofOpening = LevelMapQueries.GetLinks(editor.Map, Open(1));

      // Assert: Lamp 1 has links 1 and 2; lamp 4 none (its link is removed); the kind is part of the reference.
      Assert.Equal([1, 2], ofFirst);
      Assert.Empty(ofFourth);
      Assert.Empty(ofOpening);
    }
  }
}
