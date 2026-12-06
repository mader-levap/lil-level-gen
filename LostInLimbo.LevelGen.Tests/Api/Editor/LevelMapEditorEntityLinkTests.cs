using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests of entity links in <see cref="LevelMapEditor"/>: <see cref="LevelMapEditor.AddEntityLink"/>,
/// <see cref="LevelMapEditor.RemoveEntityLink"/>, the <see cref="EnEntityLinkKind.Bound"/> cascade of
/// <see cref="LevelMapEditor.RemoveEntity"/> and the link index rebuilt on construction.
/// </summary>
public sealed class LevelMapEditorEntityLinkTests
{
  #region Helpers

  /// <summary>Space of every test entity.</summary>
  private const int Space = 1;

  /// <summary>
  /// <see cref="TestMaps.HallGarden"/> with a lamp type (a free-standing <c>Body</c> box in one cell) and
  /// <paramref name="lamps"/> lamps along y = 1 in cells x = 0, 1, 2… (ids 1, 2, 3…).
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

  /// <summary>Spec of a bound link.</summary>
  private static LilEntityLinkSpec Bound(int entityA, int entityB) => new() { Kind = EnEntityLinkKind.Bound, EntityA = entityA, EntityB = entityB };

  /// <summary>Ids of the live entities, ascending.</summary>
  private static int[] LiveEntities(LevelMapEditor editor) => MapObjects.Live(editor.Map.Entities).Select(entity => entity.Id).ToArray();

  /// <summary>Ids of the live links, ascending.</summary>
  private static int[] LiveLinks(LevelMapEditor editor) => MapObjects.Live(editor.Map.EntityLinks).Select(link => link.Id).ToArray();

  #endregion

  /// <summary>Adding links.</summary>
  public sealed class AddTests
  {
    [Fact]
    public void AddEntityLink_TwoLiveEntities_StoresLinkWithDenseId()
    {
      // Arrange: Three lamps.
      var editor = RoomWithLamps(3);

      // Act: Link 1–2 and 2–3.
      var first = editor.AddEntityLink(Bound(1, 2));
      var second = editor.AddEntityLink(Bound(2, 3));

      // Assert: Ids 1 and 2, with the given kind and ends in order.
      Assert.True((first, second) == (1, 2), $"Ids {first}, {second}.");
      Assert.Equal(new LilEntityLink { Id = 1, Kind = EnEntityLinkKind.Bound, EntityA = 1, EntityB = 2 }, editor.Map.EntityLinks[0]);
    }

    [Theory]
    [InlineData("self", 1, 1, EnEntityLinkKind.Bound)]
    [InlineData("missing entity", 1, 9, EnEntityLinkKind.Bound)]
    [InlineData("entity 0", 0, 1, EnEntityLinkKind.Bound)]
    [InlineData("kind none", 1, 2, EnEntityLinkKind.None)]
    [InlineData("undefined kind", 1, 2, (EnEntityLinkKind)200)]
    public void AddEntityLink_InvalidInput_ThrowsArgumentExceptionAndChangesNothing(string what, int entityA, int entityB, EnEntityLinkKind kind)
    {
      // Arrange: Two lamps.
      var editor = RoomWithLamps(2);

      // Act/Assert: Refused as a caller error, map unchanged.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntityLink(new LilEntityLinkSpec { Kind = kind, EntityA = entityA, EntityB = entityB }));
      Assert.True(editor.Map.EntityLinks.Count == 0, $"{what}: a link was stored.");
    }

    [Fact]
    public void AddEntityLink_RemovedEntity_ThrowsArgumentException()
    {
      // Arrange: Two lamps, the second removed.
      var editor = RoomWithLamps(2);
      editor.RemoveEntity(2);

      // Act/Assert: A removed end is refused.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntityLink(Bound(1, 2)));
    }

    [Fact]
    public void AddEntityLink_NullSpec_ThrowsArgumentNullException()
    {
      // Arrange: A room.
      var editor = RoomWithLamps(1);

      // Act/Assert: Null spec.
      Assert.Throws<ArgumentNullException>(() => editor.AddEntityLink(null!));
    }

    [Fact]
    public void AddEntityLink_DuplicateInEitherOrder_ThrowsInvalidOperationException()
    {
      // Arrange: Lamps 1 and 2, bound.
      var editor = RoomWithLamps(2);
      editor.AddEntityLink(Bound(1, 2));

      // Act/Assert: The same link again, also reversed (Bound is symmetric), is refused; nothing changes.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddEntityLink(Bound(1, 2)));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddEntityLink(Bound(2, 1)));
    }

    [Fact]
    public void AddEntityLink_AfterTheLinkWasRemoved_Succeeds()
    {
      // Arrange: Lamps 1 and 2, bound then unlinked.
      var editor = RoomWithLamps(2);
      editor.RemoveEntityLink(editor.AddEntityLink(Bound(1, 2)));

      // Act: Bind them again.
      var id = editor.AddEntityLink(Bound(2, 1));

      // Assert: A new link (the tombstone does not count as a duplicate).
      Assert.True(id == 2, $"Id {id}.");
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
      editor.AddEntityLink(Bound(1, 2));

      // Act: Remove one end.
      var ids = editor.RemoveEntity(removed);

      // Assert: Both ends removed and reported; the link is gone; lamp 3 stays.
      Assert.Equal([1, 2], ids);
      Assert.Equal([3], LiveEntities(editor));
      Assert.Empty(LiveLinks(editor));
    }

    [Fact]
    public void RemoveEntity_MiddleOfChain_RemovesWholeChainAscending()
    {
      // Arrange: Chain 3–1–2 (lamp 1 in the middle) and lamp 4 alone.
      var editor = RoomWithLamps(4);
      editor.AddEntityLink(Bound(3, 1));
      editor.AddEntityLink(Bound(1, 2));

      // Act: Remove the middle.
      var ids = editor.RemoveEntity(1);

      // Assert: All three, ascending; lamp 4 stays.
      Assert.Equal([1, 2, 3], ids);
      Assert.Equal([4], LiveEntities(editor));
      Assert.Empty(LiveLinks(editor));
    }

    [Fact]
    public void RemoveEntity_Unlinked_RemovesOnlyItself()
    {
      // Arrange: Two lamps, no links.
      var editor = RoomWithLamps(2);

      // Act: Remove one.
      var ids = editor.RemoveEntity(2);

      // Assert: Only it.
      Assert.Equal([2], ids);
      Assert.Equal([1], LiveEntities(editor));
    }

    [Fact]
    public void RemoveEntity_Cascade_FreesSlotsAndPiecesOfEveryRemovedEntity()
    {
      // Arrange: Bound lamps 1 and 2, each with a piece.
      var editor = RoomWithLamps(2);
      editor.AddEntityLink(Bound(1, 2));
      foreach (var id in new[] { 1, 2 })
        editor.AddPiece(new LilPieceSpec { Key = "debug.lamp", SpaceId = Space, Position = new Vector3(id - 0.5f, 1.5f, 0), Source = new LilPieceSource(EnPieceSource.Entity, null, null, id) });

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
      var poi = Guid.NewGuid();
      editor.AddEntity(Lamp(1) with { Kind = EnEntityKind.Poi, PoiId = poi });
      editor.AddEntityLink(Bound(1, 2));

      // Act: Remove the lamp.
      editor.RemoveEntity(1);

      // Assert: The POI can be realized by a new entity.
      Assert.Empty(editor.FindEntityConflicts(Lamp(2) with { Kind = EnEntityKind.Poi, PoiId = poi }));
    }

    [Fact]
    public void RemoveEntityLink_KeepsBothEntities_AndStopsTheCascade()
    {
      // Arrange: Lamps 1 and 2, bound.
      var editor = RoomWithLamps(2);
      var link = editor.AddEntityLink(Bound(1, 2));

      // Act: Unlink, then remove lamp 1.
      editor.RemoveEntityLink(link);
      var entitiesAfterUnlink = LiveEntities(editor);
      var ids = editor.RemoveEntity(1);

      // Assert: Unlinking kept both; the later removal took only lamp 1.
      Assert.Equal([1, 2], entitiesAfterUnlink);
      Assert.Equal([1], ids);
      Assert.Equal([2], LiveEntities(editor));
    }

    [Fact]
    public void RemoveEntityLink_UnknownOrRemoved_ThrowsArgumentException()
    {
      // Arrange: A link, removed.
      var editor = RoomWithLamps(2);
      editor.RemoveEntityLink(editor.AddEntityLink(Bound(1, 2)));

      // Act/Assert: Removed and unknown ids are refused.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemoveEntityLink(1));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemoveEntityLink(5));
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
      editor.AddEntityLink(Bound(1, 2));
      editor.AddEntityLink(Bound(2, 3));

      // Act: Remove lamp 3 through a fresh editor.
      var fresh = new LevelMapEditor(editor.Map, TestMaps.HallGarden.WorldSeed);
      var ids = fresh.RemoveEntity(3);

      // Assert: The chain is removed.
      Assert.Equal([1, 2, 3], ids);
      Assert.Equal([4], LiveEntities(fresh));
    }

    [Fact]
    public void NewEditor_OnMapWithRemovedLink_DoesNotCascade()
    {
      // Arrange: Lamps 1 and 2, bound then unlinked, through a first editor.
      var editor = RoomWithLamps(2);
      editor.RemoveEntityLink(editor.AddEntityLink(Bound(1, 2)));

      // Act: Remove lamp 1 through a fresh editor.
      var ids = new LevelMapEditor(editor.Map, TestMaps.HallGarden.WorldSeed).RemoveEntity(1);

      // Assert: Only lamp 1.
      Assert.Equal([1], ids);
    }

    [Fact]
    public void GetEntityLinks_ReturnsLiveLinksOfEntityAscending()
    {
      // Arrange: Links 1–2 (id 1), 3–1 (id 2), 2–3 (id 3, removed later) and 1–4 removed.
      var editor = RoomWithLamps(4);
      editor.AddEntityLink(Bound(1, 2));
      editor.AddEntityLink(Bound(3, 1));
      editor.AddEntityLink(Bound(2, 3));
      editor.RemoveEntityLink(editor.AddEntityLink(Bound(1, 4)));

      // Act: The links of lamp 1 and of lamp 4.
      var ofFirst = LevelMapQueries.GetEntityLinks(editor.Map, 1).Select(link => link.Id).ToArray();
      var ofFourth = LevelMapQueries.GetEntityLinks(editor.Map, 4);

      // Assert: Lamp 1 has links 1 and 2; lamp 4 none (its link is removed).
      Assert.Equal([1, 2], ofFirst);
      Assert.Empty(ofFourth);
    }
  }
}
