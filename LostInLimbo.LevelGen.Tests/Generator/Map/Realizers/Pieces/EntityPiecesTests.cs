using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.RealizerMaps;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.Pieces;

/// <summary>Tests of <see cref="EntityPieces"/>: pieces of entities.</summary>
public sealed class EntityPiecesTests
{
  /// <summary>Entity pieces drawn off the slabs, walls and frames they touch.</summary>
  public sealed class EntityOffsetTests
  {
    /// <summary>Piece position minus the entity's position, for an entity of the realized hand-made room.</summary>
    private static Vector3 Offset(int entityId)
    {
      var editor = HandMadeRoom();
      Realize(editor);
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
      Realize(editor);
      var thin = PieceOf(map, EnPieceSource.Entity, picture).Position;
      AddWall(editor, 0.5f, new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 1));
      Realize(editor);
      var thick = PieceOf(map, EnPieceSource.Entity, picture).Position;

      // Assert: Its edge lies on the wall's surface both times, and the second result equals a full realization.
      Assert.True(Near(thin, new Vector3(WallThickness / 2, WallThickness / 2 + 0.125f, 1.8f)), $"By the 0.15 m wall: {thin}.");
      Assert.True(Near(thick, new Vector3(WallThickness / 2, 0.25f + 0.125f, 1.8f)), $"By the 0.5 m wall: {thick}.");
      AssertLikeFull(map);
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
      Realize(editor);

      // Act: Cut a window with a 0.02 m frame into that wall and realize again.
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 1), Kind = EnOpeningKind.Window, FrameProtrusion = 0.02f,
      });
      Realize(editor);

      // Assert: Its edge lies on the frame, and the result equals a full realization.
      var position = PieceOf(map, EnPieceSource.Entity, picture).Position;
      Assert.True(Near(position, new Vector3(WallThickness / 2, WallThickness / 2 + 0.02f + 0.125f, 1.8f)), $"Beside the window: {position}.");
      AssertLikeFull(map);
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
      Realize(editor);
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
      return (piece.Position + type.Box.Min, piece.Position + type.Box.Max);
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
      Realize(editor);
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
      Realize(editor);

      // Assert: Nothing sourced from the reservation.
      Assert.DoesNotContain(editor.Map.Pieces, piece => piece.Source.Kind == EnPieceSource.Entity && piece.Source.Id == Reserve);
    }

    [Fact]
    public void EntityPieces_KeepRotationAndTypeKey()
    {
      // Arrange/Act: The realized hand-made room.
      var editor = HandMadeRoom();
      Realize(editor);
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

  /// <summary>Which look an entity has.</summary>
  public sealed class LookTests
  {
    /// <summary>Key of a chair with looks, and of a type the catalog lacks.</summary>
    private const string Chair = "test.chair", Unknown = "no.such.entity";

    /// <summary>Number of rooms, and of chairs in each.</summary>
    private const int Rooms = 8, ChairsPerRoom = 4;

    /// <summary>A catalog with a chair that has three looks beside the base look.</summary>
    private static ThmCatalog Catalog(EnVariantScope scope)
    {
      var catalog = new TestCatalogs.Realizer();
      catalog.Assets[Chair] = catalog.Assets[DebugKeys.LampCeiling];
      return catalog.AddLooks(scope, Chair).Create();
    }

    /// <summary>Rooms in a row with chairs; a chair's look.</summary>
    private static (ThemePlan Plan, Func<int, int, int> LookOf) RoomsWithChairs(EnVariantScope scope, int? own = null, string key = Chair)
    {
      var plan = new ThemePlan(Catalog(scope));
      var type = plan.Editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = key, Box = new(new(-0.2f, -0.2f, 0), new(0.2f, 0.2f, 0.9f)), Occupancy = EnOccupancy.Body,
      });
      for (var room = 0; room < Rooms; room++)
      {
        plan.Area(new LilBox(new LilPoint(0, room, 0), new LilPoint(ChairsPerRoom, 1, 2)));
        for (var chair = 0; chair < ChairsPerRoom; chair++)
          plan.Editor.AddEntity(new LilEntitySpec
          {
            Kind = EnEntityKind.Prop, Type = type, SpaceId = 1, Position = new Vector3(chair + 0.5f, room + 0.5f, 0), Anchor = new LilPoint(chair, room, 0),
            Mount = EnMount.None, Rotation = Quaternion.Identity, Variant = own,
          });
      }
      plan.RealizeAndCompare();
      return (plan, (room, chair) => PieceOf(plan.Map, EnPieceSource.Entity, 1 + room * ChairsPerRoom + chair).Variant);
    }

    [Fact]
    public void ChairsOfARoom_LookTheSame_ThoseOfOtherRoomsNot()
    {
      // Act: Chairs with one look per area.
      var (_, lookOf) = RoomsWithChairs(EnVariantScope.Area);

      // Assert: One look per room, not one for all.
      for (var room = 0; room < Rooms; room++) Assert.Single(Enumerable.Range(0, ChairsPerRoom).Select(chair => lookOf(room, chair)).Distinct());
      Assert.True(Enumerable.Range(0, Rooms).Select(room => lookOf(room, 0)).Distinct().Count() > 1, "All rooms look the same.");
    }

    [Fact]
    public void ChairsWithLooksPerPiece_VaryInsideARoom()
    {
      // Act: The same chairs drawing one by one.
      var (_, lookOf) = RoomsWithChairs(EnVariantScope.Piece);

      // Assert: Some room has different ones.
      Assert.Contains(Enumerable.Range(0, Rooms), room => Enumerable.Range(0, ChairsPerRoom).Select(chair => lookOf(room, chair)).Distinct().Count() > 1);
    }

    [Theory]
    [InlineData(0, 0)] // the base look can be forced
    [InlineData(2, 2)]
    [InlineData(4, 0)] // one more than it has
    public void LookABuilderChose_IsKept_AndOneTheAssetLacksIsTheBaseLook(int own, int expected)
    {
      // Act: Chairs with a look of their own.
      var (_, lookOf) = RoomsWithChairs(EnVariantScope.Area, own);

      // Assert: That look in every room.
      for (var room = 0; room < Rooms; room++) Assert.Equal(expected, lookOf(room, 0));
    }

    [Fact]
    public void TypeTheCatalogLacks_KeepsItsKey_InTheBaseLook()
    {
      // Act: Entities of an unknown type, with a look a builder chose.
      var (plan, lookOf) = RoomsWithChairs(EnVariantScope.Area, own: 1, Unknown);

      // Assert: Its key says more than a stand-in would.
      Assert.Equal(Unknown, plan.KeyOf(PieceOf(plan.Map, EnPieceSource.Entity, 1)));
      Assert.Equal(0, lookOf(0, 0));
    }

    [Fact]
    public void ChangedOwner_ChangesTheLook()
    {
      // Arrange: Rooms with chairs, one of which looks different from the first.
      var (plan, lookOf) = RoomsWithChairs(EnVariantScope.Area);
      var other = Enumerable.Range(1, Rooms - 1).First(room => lookOf(room, 0) != lookOf(0, 0));

      // Act: Give the cell of the first chair to that room.
      plan.Editor.FillOwners(1, new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, 1)), 1 + other);
      plan.RealizeAndCompare();

      // Assert: It looks like the chairs there.
      Assert.Equal(lookOf(other, 0), lookOf(0, 0));
    }
  }

  /// <summary>Entities with a slot that takes the finish of the wall they touch.</summary>
  public sealed class WallFinishTests
  {
    /// <summary>Key of the type that takes the finish, and of one like it that doesn't.</summary>
    private const string Taking = "box.taking", Own = "box.own";

    /// <summary>The test catalog with both.</summary>
    private static ThmCatalog Catalog()
    {
      var catalog = new TestCatalogs.Realizer();
      var lamp = catalog.Assets[DebugKeys.LampCeiling];
      catalog.Assets[Own] = lamp;
      catalog.Assets[Taking] = lamp with { MaterialSlots = lamp.MaterialSlots.Select(slot => slot with { From = EnThmMaterialSource.Wall }).ToArray() };
      return catalog.Create();
    }

    /// <summary>The hand-made room, whose walls at −X and −Y have finishes of their own, with a box 0.4 m wide, 0.2 m deep and 1 m high, realized.</summary>
    /// <param name="key">Its type.</param>
    /// <param name="position">Its position.</param>
    /// <param name="turn">Quarter turns around Z.</param>
    /// <returns>The editor and the id of the box.</returns>
    private static (LevelMapEditor Editor, int Box) RoomWithBox(string key, Vector3 position, int turn)
    {
      var editor = HandMadeRoom();
      foreach (var inTheWay in new[] { Chair, Wardrobe }) editor.RemoveEntity(inTheWay);
      foreach (var (axis, finish) in new[] { (EnDimension.X, "atMinusX"), (EnDimension.Y, "atMinusY") }) Paint(editor, axis, finish);
      var type = AddType(editor, key, new(-0.2f, -0.1f, 0), new(0.2f, 0.1f, 1), EnOccupancy.Body);
      var anchor = new LilPoint((int)position.X, (int)position.Y, 0);
      Add(editor, EnEntityKind.Prop, type, position, anchor, EnMount.Floor, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, turn * MathF.PI / 2));
      Realize(editor, Catalog());
      return (editor, editor.Map.Entities.Count);
    }

    /// <summary>Give the room's side of the wall at 0 of an axis a finish, where there is no opening.</summary>
    private static void Paint(LevelMapEditor editor, EnDimension axis, string finish)
    {
      var index = editor.AddFinish(finish);
      foreach (var v in new[] { 0, 1 })
        foreach (var u in new[] { 0, 1, 2 })
        {
          var at = new LilFaceRef(axis == EnDimension.X ? new LilPoint(0, u, v) : new LilPoint(u, 0, v), axis);
          var face = editor.Map.Spaces[0].GetFace(at);
          if (face.Opening == 0) editor.SetFace(1, at, face with { FinishB = index });
        }
    }

    /// <summary>Finish of the box, by key.</summary>
    private static string FinishOfBox((LevelMapEditor Editor, int Box) room) =>
      FinishKey(room.Editor.Map, PieceOf(room.Editor.Map, EnPieceSource.Entity, room.Box).Materials.M0);

    [Theory]
    [InlineData(1.5f, 0.1f, 0, "atMinusY")] // the back touches
    [InlineData(1.5f, 0.1f, 2, "atMinusY")] // only the front touches
    [InlineData(0.1f, 2.5f, 3, "atMinusX")] // the back, turned to another wall
    [InlineData(0.2f, 0.1f, 0, "atMinusY")] // a corner: the one behind it, not the one beside it
    [InlineData(0.1f, 0.2f, 3, "atMinusX")] // the same corner, turned
    [InlineData(1.5f, 1.5f, 0, "none")] // free
    [InlineData(1.5f, 0.3f, 0, "none")] // near a wall, without touching it
    public void Box_TakesTheFinishOfTheWallItTouches(float x, float y, int turn, string expected)
    {
      // Act/Assert
      Assert.Equal(expected, FinishOfBox(RoomWithBox(Taking, new Vector3(x, y, 0), turn)));
    }

    [Fact]
    public void BoxWithMaterialsOfItsOwn_TakesNone()
    {
      // Act/Assert: Also right at a wall.
      Assert.Equal("none", FinishOfBox(RoomWithBox(Own, new Vector3(1.5f, 0.1f, 0), 0)));
    }

    [Fact]
    public void RepaintedWall_RepaintsTheBox()
    {
      // Arrange: A box at a wall.
      var room = RoomWithBox(Taking, new Vector3(1.5f, 0.1f, 0), 0);

      // Act: Paint the wall and realize again, only what changed.
      Paint(room.Editor, EnDimension.Y, "fresh");
      Realize(room.Editor, Catalog());

      // Assert: The box follows, and the result equals a full realization.
      Assert.Equal("fresh", FinishOfBox(room));
      AssertLikeFull(room.Editor.Map, Catalog());
    }

    [Fact]
    public void WallWithoutAFinish_GivesThatOfTheTheme_AsOnTheWall()
    {
      // Arrange: A box at a wall whose finish is taken away.
      var room = RoomWithBox(Taking, new Vector3(1.5f, 0.1f, 0), 0);
      var (map, at) = (room.Editor.Map, new LilFaceRef(new LilPoint(1, 0, 0), EnDimension.Y));
      room.Editor.SetFace(1, at, map.Spaces[0].GetFace(at) with { FinishB = 0 });

      // Act
      Realize(room.Editor, Catalog());

      // Assert: The same as on the panel of the wall, on the side of the room, and not none.
      var panel = Assert.Single(map.Pieces, piece => piece.Source.Rect is { Axis: EnDimension.Y, Plane: 0, MinU: 1, MinV: 0 });
      Assert.NotEqual("none", FinishOfBox(room));
      Assert.Contains(FinishOfBox(room), new[] { FinishKey(map, panel.Materials.M0), FinishKey(map, panel.Materials.M1) });
    }
  }
}
