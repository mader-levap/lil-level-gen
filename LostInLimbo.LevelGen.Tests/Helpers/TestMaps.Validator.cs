using System.Numerics;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Base maps of the validator and serialization tests.</summary>
internal static partial class TestMaps
{
  /// <summary>
  /// Space 1: area House (1) owning (0..3, 0..3, 0..1); a solid pillar at (0, 0, 0..1) with material 1; an
  /// east wall on plane X = 4 (finish 1 on side A); a slab on plane Z = 1 except over the pillar; a
  /// free-standing ladder at (3, 3, 0..1); a doorway (<see cref="DoorRect"/>) in the wall holding a portal to
  /// space 2, where area Annex (2) owns (0..1, 0..1, 0..1); a prop at (1, 1, 0) with a piece.
  /// </summary>
  public static class Annexed
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 1;

    /// <summary>Boundary type indices.</summary>
    public const ushort Wall = 1, Slab = 2;

    /// <summary>The doorway rect in the house's east wall (plane X = 4, Y 1, Z 0..1).</summary>
    public static readonly LilFaceRect DoorRect = new(EnDimension.X, 4, 1, 0, 1, 2);

    /// <summary>Create the map.</summary>
    public static LilMap Create() => CreateEditor().Map;

    /// <summary>Create an editor over a fresh map.</summary>
    public static LevelMapEditor CreateEditor()
    {
      var editor = new LevelMapEditor(new LilMap(), WorldSeed);
      editor.AddSpace();
      editor.AddSpace();
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = SolidMountable, Thickness = 0.2f });
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = Solid, Thickness = 0.2f });
      editor.AddFinish("plaster");
      var house = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      var annex = editor.AddArea(new LilAreaSpec { SpaceId = 2 });
      editor.FillOwners(1, Box(0, 0, 0, 3, 3, 1), house);
      editor.FillOwners(2, Box(0, 0, 0, 1, 1, 1), annex);
      editor.FillCells(1, Box(0, 0, 0, 0, 0, 1), LilCell.Solid(1));
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 4, 0, 0, 4, 2), new LilFace(Wall, 1, 0, 0));
      editor.FillFaces(1, new LilFaceRect(EnDimension.Z, 1, 1, 0, 3, 4), new LilFace(Slab, 0, 0, 0));
      editor.FillFaces(1, new LilFaceRect(EnDimension.Z, 1, 0, 1, 1, 3), new LilFace(Slab, 0, 0, 0));
      editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(3, 3, 0, 3, 3, 1) });
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = DoorRect, Kind = EnOpeningKind.Doorway });
      editor.AddPortal(new LilPortalSpec
      {
        From = new LilPortalEnd(1, DoorRect, EnFaceSide.A),
        To = new LilPortalEnd(2, new LilFaceRect(EnDimension.Y, 1, 0, 0, 1, 2), EnFaceSide.B),
      });
      var prop = editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = EntityType(editor, "prop.chair"), SpaceId = 1, Anchor = new LilPoint(1, 1, 0),
        Position = new Vector3(1.5f, 1.5f, 0.5f),
      });
      editor.Map.Pieces.Add(new LilPiece
      {
        AssetKey = editor.Intern("mesh.chair"), SpaceId = 1, Position = new Vector3(1.5f, 1.5f, 0.5f),
        Source = new LilPieceSource(EnPieceSource.Entity, null, null, prop),
      });
      return editor;
    }
  }

  /// <summary>
  /// Space 1: area Hall (1) owns (0..1, 0..1, 0), area Room (2) owns (2..3, 0..1, 0); a wall on plane X = 2
  /// between them with a doorway at y = 0 (<see cref="HallDoor"/>, opening 1) realizing Door passage 1
  /// (Hall → Room). Space 2: area Annex (3) owns (0..1, 0..1, 0), with a wall on plane X = 0 at y = 0 holding a
  /// doorway (<see cref="AnnexDoor"/>, opening 2). Portal 1 joins Room's east edge (<see cref="RoomPortalRect"/>,
  /// open air, side A) to the annex doorway (side B); it and opening 2 realize Portal passage 2 (Room → Annex),
  /// whose Region is the portal's end in space 1.
  /// </summary>
  public static class Passages
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 1;

    /// <summary>The doorway between Hall and Room (plane X = 2, y = 0).</summary>
    public static readonly LilFaceRect HallDoor = new(EnDimension.X, 2, 0, 0, 1, 1);

    /// <summary>The portal end on Room's east edge (plane X = 4, y = 0).</summary>
    public static readonly LilFaceRect RoomPortalRect = new(EnDimension.X, 4, 0, 0, 1, 1);

    /// <summary>The annex doorway holding the portal's To end (space 2, plane X = 0, y = 0).</summary>
    public static readonly LilFaceRect AnnexDoor = new(EnDimension.X, 0, 0, 0, 1, 1);

    /// <summary>Create the map.</summary>
    public static LilMap Create() => CreateEditor().Map;

    /// <summary>Create an editor over a fresh map.</summary>
    public static LevelMapEditor CreateEditor()
    {
      var editor = new LevelMapEditor(new LilMap(), WorldSeed);
      editor.AddSpace();
      editor.AddSpace();
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = SolidMountable, Thickness = 0.2f });
      var hall = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      var room = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      var annex = editor.AddArea(new LilAreaSpec { SpaceId = 2 });
      editor.FillOwners(1, Box(0, 0, 0, 1, 1, 0), hall);
      editor.FillOwners(1, Box(2, 0, 0, 3, 1, 0), room);
      editor.FillOwners(2, Box(0, 0, 0, 1, 1, 0), annex);
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 2, 0, 0, 2, 1), new LilFace(wall, 0, 0, 0));
      editor.FillFaces(2, AnnexDoor, new LilFace(wall, 0, 0, 0));

      var door = editor.AddPassage(new LilPassageSpec { AreaA = hall, AreaB = room, Kind = EnPassageKind.Door, Direction = EnPassageDirection.Bidirectional });
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = HallDoor, Kind = EnOpeningKind.Doorway, PassageId = door });
      editor.MarkPassageRealized(door);

      var portalPassage = editor.AddPassage(new LilPassageSpec
      {
        AreaA = room, AreaB = annex, Kind = EnPassageKind.Portal, Direction = EnPassageDirection.Bidirectional, Region = RoomPortalRect,
      });
      editor.AddOpening(new LilOpeningSpec { SpaceId = 2, Rect = AnnexDoor, Kind = EnOpeningKind.Doorway, PassageId = portalPassage });
      editor.AddPortal(new LilPortalSpec
      {
        From = new LilPortalEnd(1, RoomPortalRect, EnFaceSide.A),
        To = new LilPortalEnd(2, AnnexDoor, EnFaceSide.B),
        PassageId = portalPassage,
      });
      editor.MarkPassageRealized(portalPassage);
      return editor;
    }
  }

  /// <summary>
  /// Space 1: Storey (1, theme "castle", tag "s.storey", nodes {<see cref="G1"/>, <see cref="G2"/>}, expanded)
  /// with children Hall (2, subtheme "keep", node G1, planned) owning (0..1, 0..1, 0) and Room (3, node G2,
  /// finalized) owning (2..3, 0..1, 0); a mountable wall on plane X = 2 (<see cref="WallRect"/>). Entities: a
  /// POI chest (1, <see cref="ChestPoi"/>) at (0, 0, 0) and a torch (2) anchored at (1, 1, 0), mounted on the
  /// wall (XPlus). Pieces: 0 from the torch, 1 from the hall's cells, 2 from the wall's faces.
  /// </summary>
  public static class Storey
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 1;

    /// <summary>Graph node ids in ascending order (<see cref="G3"/> is not used by the map).</summary>
    public static readonly Guid G1 = new("00000000-0000-0000-0000-000000000001"), G2 = new("00000000-0000-0000-0000-000000000002"),
      G3 = new("00000000-0000-0000-0000-000000000003");

    /// <summary>POI realized by the chest.</summary>
    public static readonly Guid ChestPoi = new("00000000-0000-0000-0000-0000000000c1");

    /// <summary>The wall between Hall and Room (plane X = 2, y 0..1, z 0).</summary>
    public static readonly LilFaceRect WallRect = new(EnDimension.X, 2, 0, 0, 2, 1);

    /// <summary>Create the map.</summary>
    public static LilMap Create() => CreateEditor().Map;

    /// <summary>Create an editor over a fresh map.</summary>
    public static LevelMapEditor CreateEditor()
    {
      var editor = new LevelMapEditor(new LilMap(), WorldSeed);
      editor.AddSpace();
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = SolidMountable, Thickness = 0.2f });
      var storey = editor.AddArea(new LilAreaSpec { SpaceId = 1, Theme = "castle", Tags = ["s.storey"], GraphNodeIds = [G1, G2] });
      var hall = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = storey, Subtheme = "keep", GraphNodeIds = [G1] });
      var room = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = storey, GraphNodeIds = [G2] });
      editor.FillOwners(1, Box(0, 0, 0, 1, 1, 0), hall);
      editor.FillOwners(1, Box(2, 0, 0, 3, 1, 0), room);
      editor.FinalizeArea(room);
      editor.FillFaces(1, WallRect, new LilFace(wall, 0, 0, 0));
      editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Poi, Type = EntityType(editor, "poi.chest"), SpaceId = 1, Anchor = new LilPoint(0, 0, 0), Position = new Vector3(0.5f, 0.5f, 0.5f),
        PoiId = ChestPoi,
      });
      var torch = editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = PointEntityType(editor, "prop.torch"), SpaceId = 1, Anchor = new LilPoint(1, 1, 0), Mount = EnMount.XPlus,
        Position = new Vector3(2f, 1.5f, 0.5f),
      });
      var mesh = editor.Intern("mesh");
      editor.Map.Pieces.Add(new LilPiece { AssetKey = mesh, SpaceId = 1, Source = new LilPieceSource(EnPieceSource.Entity, null, null, torch) });
      editor.Map.Pieces.Add(new LilPiece { AssetKey = mesh, SpaceId = 1, Source = new LilPieceSource(EnPieceSource.Cells, Box(0, 0, 0, 1, 1, 0), null, 0) });
      editor.Map.Pieces.Add(new LilPiece { AssetKey = mesh, SpaceId = 1, Source = new LilPieceSource(EnPieceSource.Faces, null, WallRect, 0) });
      return editor;
    }
  }

  /// <summary>
  /// One 4×3×3 room: area Room (1, theme "home", tag "s.room", finalized) owning (0..3, 0..2, 0..2); floor,
  /// ceiling and four walls, plastered inside; a doorway in the east wall (<see cref="DoorRect"/>), a window
  /// with an inset in the south wall (<see cref="WindowRect"/>); a POI chest at (0, 0, 0), a rotated chair at
  /// (2, 1, 0) and a torch on the east wall at (3, 2, 1).
  /// </summary>
  public static class OneRoom
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 7;

    /// <summary>Graph node realized by the room.</summary>
    public static readonly Guid NodeId = new("00000000-0000-0000-0000-00000000000a");

    /// <summary>POI realized by the chest.</summary>
    public static readonly Guid ChestPoi = new("00000000-0000-0000-0000-0000000000b1");

    /// <summary>The doorway in the east wall (plane X = 4, y 1, z 0..1).</summary>
    public static readonly LilFaceRect DoorRect = new(EnDimension.X, 4, 1, 0, 1, 2);

    /// <summary>The window in the south wall (plane Y = 0, x 1..2, z 1).</summary>
    public static readonly LilFaceRect WindowRect = new(EnDimension.Y, 0, 1, 1, 2, 1);

    /// <summary>Create the map.</summary>
    public static LilMap Create() => CreateEditor().Map;

    /// <summary>Create an editor over a fresh map.</summary>
    public static LevelMapEditor CreateEditor()
    {
      var editor = new LevelMapEditor(new LilMap(), WorldSeed);
      var space = editor.AddSpace();
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = SolidMountable, Thickness = 0.2f });
      var slab = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = Solid, Thickness = 0.25f });
      var plaster = editor.AddFinish("plaster");
      var room = editor.AddArea(new LilAreaSpec { SpaceId = space, Theme = "home", Tags = ["s.room"], GraphNodeIds = [NodeId] });
      editor.FillOwners(space, Box(0, 0, 0, 3, 2, 2), room);
      editor.FillFaces(space, new LilFaceRect(EnDimension.Z, 0, 0, 0, 4, 3), new LilFace(slab, 0, plaster, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.Z, 3, 0, 0, 4, 3), new LilFace(slab, plaster, 0, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 3), new LilFace(wall, 0, plaster, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.X, 4, 0, 0, 3, 3), new LilFace(wall, plaster, 0, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.Y, 0, 0, 0, 4, 3), new LilFace(wall, 0, plaster, 0));
      editor.FillFaces(space, new LilFaceRect(EnDimension.Y, 3, 0, 0, 4, 3), new LilFace(wall, plaster, 0, 0));
      editor.AddOpening(new LilOpeningSpec { SpaceId = space, Rect = DoorRect, Kind = EnOpeningKind.Doorway });
      editor.AddOpening(new LilOpeningSpec { SpaceId = space, Rect = WindowRect, Kind = EnOpeningKind.Window, Inset = new LilInset(0.1f, 0.1f, 0.2f, 0.1f) });
      editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Poi, Type = EntityType(editor, "poi.chest"), SpaceId = space, Anchor = new LilPoint(0, 0, 0),
        Position = new Vector3(0.5f, 0.5f, 0f), PoiId = ChestPoi,
      });
      editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = EntityType(editor, "prop.chair"), SpaceId = space, Anchor = new LilPoint(2, 1, 0),
        Position = new Vector3(2.5f, 1.5f, 0f), Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2),
      });
      editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = PointEntityType(editor, "prop.torch"), SpaceId = space, Anchor = new LilPoint(3, 2, 1), Mount = EnMount.XPlus,
        Position = new Vector3(4f, 2.5f, 1.5f),
      });
      editor.FinalizeArea(room);
      return editor;
    }
  }
}
