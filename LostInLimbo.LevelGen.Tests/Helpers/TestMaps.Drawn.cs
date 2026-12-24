using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>The room of the drawn overlap and mount contact tests.</summary>
internal static partial class TestMaps
{
  /// <summary>
  /// A room for drawn overlap and mount contact: space 1, area Room owning (0..3, 0..2, 0..2), 0.2 m slabs on planes Z = 0 and Z = 3,
  /// 0.6 m walls on planes X = 0 (west), X = 4 (east) and Y = 3 (north), and a 0.15 m wall on plane Y = 0 (south) over
  /// x 0..2 only, so the south face of column x = 3 has no boundary. A window cuts the south wall at (2, 0, 1); a hole
  /// cuts the floor of cell (3, 1, 0). Entity types: see the constants. No entities.
  /// </summary>
  public static class Drawn
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 29;

    /// <summary>The space and the area.</summary>
    public const int Space = 1, Room = 1;

    /// <summary>Boundary thicknesses, meters.</summary>
    public const float SlabThickness = 0.2f, ThickWallThickness = 0.6f, WallThickness = 0.15f;

    /// <summary>Boundary type indices, in the order added.</summary>
    public const ushort Slab = 1, ThickWall = 2, Wall = 3;

    /// <summary>Entity type indices, in the order added.</summary>
    public const ushort Picture = 1, FlatPicture = 2, Carpet = 3, Wardrobe = 4, LowBookcase = 5, Table = 6, LongTable = 7, Crate = 8,
      CellReserve = 9, Chair = 10, Lamp = 11, WallCabinet = 12, Book = 13, BigTable = 14;

    /// <summary>Height of the tables' open tops, meters.</summary>
    public const float TableTop = 0.75f;

    /// <summary>Picture half width and half height, meters (0.3 × 0.4).</summary>
    public const float PictureHalfWidth = 0.15f, PictureHalfHeight = 0.2f;

    /// <summary>Carpet half size, meters (0.4 × 0.4, flat).</summary>
    public const float CarpetHalf = 0.2f;

    /// <summary>
    /// The room with close neighbors: two pictures side by side on the south face of (0, 0, 1), two carpets side by side
    /// in cell (1, 1, 0), and a low bookcase flush with the south wall in column x = 1 with a picture above it.
    /// </summary>
    public static LilMap Create()
    {
      var editor = CreateEditor();
      editor.AddEntity(OnSouthWall(Picture, 0.47f, 1.5f, 0));
      editor.AddEntity(OnSouthWall(Picture, 0.8f, 1.5f, 0));
      editor.AddEntity(OnFloor(Carpet, 1.25f, 1.5f));
      editor.AddEntity(OnFloor(Carpet, 1.75f, 1.5f));
      editor.AddEntity(OnFloor(LowBookcase, 1.5f, 0f) with { Anchor = new LilPoint(1, 0, 0) });
      editor.AddEntity(OnSouthWall(Picture, 1.5f, 1.6f, 1));
      return editor.Map;
    }

    /// <summary>Create an editor over the room with its types and no entities.</summary>
    public static LevelMapEditor CreateEditor()
    {
      var editor = new LevelMapEditor(new LilMap(), WorldSeed);
      editor.AddSpace();
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = SolidMountable, Thickness = SlabThickness });
      editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "wall.thick", Kind = EnBoundaryKind.Wall, Flags = SolidMountable, Thickness = ThickWallThickness,
      });
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = SolidMountable, Thickness = WallThickness });
      editor.AddArea(new LilAreaSpec { SpaceId = Space });
      editor.FillOwners(Space, Box(0, 0, 0, 3, 2, 2), Room);
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Z, 0, 0, 0, 4, 3), new LilFace(Slab, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Z, 3, 0, 0, 4, 3), new LilFace(Slab, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 3), new LilFace(ThickWall, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, 4, 0, 0, 3, 3), new LilFace(ThickWall, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Y, 3, 0, 0, 4, 3), new LilFace(ThickWall, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Y, 0, 0, 0, 3, 3), new LilFace(Wall, 0, 0, 0));
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = Space, Rect = new LilFaceRect(EnDimension.Y, 0, 2, 1, 1, 1), Kind = EnOpeningKind.Window, PassableFrom = EnOpeningPass.Both,
      });
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = Space, Rect = new LilFaceRect(EnDimension.Z, 0, 3, 1, 1, 1), Kind = EnOpeningKind.Hole, PassableFrom = EnOpeningPass.Both,
      });

      AddType(editor, "drawn.picture", new Vector3(-PictureHalfWidth, 0f, -PictureHalfHeight), new Vector3(PictureHalfWidth, 0.02f, PictureHalfHeight),
        EnOccupancy.Surface);
      AddType(editor, "drawn.picture.flat", new Vector3(-PictureHalfWidth, 0f, -PictureHalfHeight), new Vector3(PictureHalfWidth, 0f, PictureHalfHeight),
        EnOccupancy.Surface);
      AddType(editor, "drawn.carpet", new Vector3(-CarpetHalf, -CarpetHalf, 0f), new Vector3(CarpetHalf, CarpetHalf, 0f), EnOccupancy.Surface);
      AddType(editor, "drawn.wardrobe", new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0.6f, 2f), EnOccupancy.Body);
      AddType(editor, "drawn.bookcase.low", new Vector3(-0.4f, 0f, 0f), new Vector3(0.4f, 0.3f, 1.2f), EnOccupancy.Body);
      AddType(editor, "drawn.table", new Vector3(-0.4f, -0.4f, 0f), new Vector3(0.4f, 0.4f, TableTop), EnOccupancy.Body,
        [new(new Vector3(-0.4f, -0.4f, TableTop), new Vector3(0.4f, 0.4f, TableTop))]);
      AddType(editor, "drawn.table.long", new Vector3(-0.8f, -0.4f, 0f), new Vector3(0.8f, 0.4f, TableTop), EnOccupancy.Body);
      AddType(editor, "drawn.crate", new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0.5f), EnOccupancy.Body);
      AddType(editor, "drawn.reserve.cell", new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 1f), EnOccupancy.Body);
      AddType(editor, "drawn.chair", new Vector3(-0.2f, -0.2f, 0f), new Vector3(0.2f, 0.2f, 0.9f), EnOccupancy.Body);
      AddType(editor, "drawn.lamp", new Vector3(-0.15f, -0.15f, 0f), new Vector3(0.15f, 0.15f, 1.6f), EnOccupancy.Body);
      AddType(editor, "drawn.cabinet.wall", new Vector3(-0.3f, 0f, -0.2f), new Vector3(0.3f, 0.3f, 0.2f), EnOccupancy.Surface | EnOccupancy.Body);
      editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "drawn.book", BoxMin = new Vector3(-0.125f, -0.09f, 0f), BoxMax = new Vector3(0.125f, 0.09f, 0.05f), Occupancy = EnOccupancy.Body,
        RestFaces = EnRestFaces.Bottom,
      });
      AddType(editor, "drawn.table.big", new Vector3(-0.95f, -1.25f, 0f), new Vector3(0.95f, 1.25f, TableTop), EnOccupancy.Body,
        [new(new Vector3(-0.95f, -1.25f, TableTop), new Vector3(0.95f, 1.25f, TableTop))]);
      return editor;
    }

    /// <summary>Add a wall (or slab) of a thickness through the whole room, on an inner plane.</summary>
    public static void AddInnerWall(LevelMapEditor editor, EnDimension axis, int plane, float thickness)
    {
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "wall.inner", Kind = EnBoundaryKind.Wall, Flags = SolidMountable, Thickness = thickness,
      });
      var (sizeU, sizeV) = axis == EnDimension.X ? (3, 3) : (4, 3);
      editor.FillFaces(Space, new LilFaceRect(axis, plane, 0, 0, sizeU, sizeV), new LilFace(wall, 0, 0, 0));
    }

    /// <summary>Add the type of a 0.6 × 0.6 × 0.4 m body, its pivot at its center.</summary>
    public static ushort AddBoxType(LevelMapEditor editor) =>
      editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "drawn.box", BoxMin = new Vector3(-0.3f, -0.3f, -0.2f), BoxMax = new Vector3(0.3f, 0.3f, 0.2f), Occupancy = EnOccupancy.Body,
      });

    /// <summary>
    /// The room with an inner wall, and a box (<see cref="AddBoxType"/>) logically flush with each side of its plane, so
    /// each is drawn against its side's surface.
    /// </summary>
    public static (LevelMapEditor Editor, LilEntitySpec Below, LilEntitySpec Above) CreateBoxesAcrossWall(EnDimension axis, float thickness)
    {
      var editor = CreateEditor();
      var plane = axis == EnDimension.X ? 2 : 1;
      AddInnerWall(editor, axis, plane, thickness);
      var box = AddBoxType(editor);
      var half = axis == EnDimension.Z ? 0.2f : 0.3f;
      return (editor, At(plane - half), At(plane + half));

      LilEntitySpec At(float along)
      {
        var position = DrawnFit.With(new Vector3(1.5f, 1.5f, 1.5f), axis, along);
        return Grid(box, position, new LilPoint((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), (int)MathF.Floor(position.Z)));
      }
    }

    /// <summary>
    /// The room's column (0, 1) between its west wall and a wall on X = 1, one of them 0.6 m thick in the lowest cell and
    /// 0.15 m above, the other 0.15 m. A body whose outer box may clip into walls is drawn 0.2 m into the thick part; a
    /// 0.08 m deep picture hangs on the thin part of the same wall and reaches 0.055 m into the body.
    /// </summary>
    /// <param name="thickEast">Whether the mixed wall is the east one (X = 1), else the west one (X = 0).</param>
    public static (LevelMapEditor Editor, LilEntitySpec Body, LilEntitySpec Picture) CreateClippedColumn(bool thickEast)
    {
      var editor = CreateEditor();
      foreach (var plane in new[] { 0, 1 }) editor.FillFaces(Space, new LilFaceRect(EnDimension.X, plane, 0, 0, 3, 3), new LilFace(Wall, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, thickEast ? 1 : 0, 0, 0, 3, 1), new LilFace(ThickWall, 0, 0, 0));
      var body = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "drawn.clipping", BoxMin = new Vector3(-0.45f, -0.3f, 0f), BoxMax = new Vector3(0.45f, 0.3f, 1.8f),
        InnerMin = new Vector3(-0.15f, -0.3f, 0f), InnerMax = new Vector3(0.15f, 0.3f, 1.8f), Occupancy = EnOccupancy.Body,
      });
      var picture = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "drawn.picture.deep", BoxMin = new Vector3(-PictureHalfWidth, 0f, -PictureHalfHeight),
        BoxMax = new Vector3(PictureHalfWidth, 0.08f, PictureHalfHeight), Occupancy = EnOccupancy.Surface,
      });
      return (editor, OnFloor(body, 0.5f, 1.5f), OnXWall(picture, thickEast ? 1 : 0, !thickEast));
    }

    /// <summary>Spec of a picture-like type hung on a wall across X at (1.5, 1.5) in (y, z), on its east or its west side.</summary>
    public static LilEntitySpec OnXWall(ushort type, int plane, bool onEastSide) =>
      Grid(type, new Vector3(plane, 1.5f, 1.5f), new LilPoint(onEastSide ? plane : plane - 1, 1, 1), onEastSide ? EnMount.XMinus : EnMount.XPlus,
        Quaternion.CreateFromAxisAngle(Vector3.UnitZ, onEastSide ? -MathF.PI / 2 : MathF.PI / 2));

    /// <summary>Spec of a prop on the grid, free-standing unless a mount is given.</summary>
    public static LilEntitySpec Grid(ushort type, Vector3 position, LilPoint anchor, EnMount mount = EnMount.None, Quaternion? rotation = null) =>
      new()
      {
        Kind = EnEntityKind.Prop, Type = type, SpaceId = Space, Position = position, Anchor = anchor, Mount = mount, Rotation = rotation ?? Quaternion.Identity,
      };

    /// <summary>Spec of a picture-like type hung on the south wall (plane Y = 0) at (x, z), anchored in column x.</summary>
    public static LilEntitySpec OnSouthWall(ushort type, float x, float z, int anchorX) =>
      Grid(type, new Vector3(x, 0f, z), new LilPoint(anchorX, 0, (int)MathF.Floor(z)), EnMount.YMinus);

    /// <summary>Spec of a type standing on the floor at (x, y), anchored in the cell holding it.</summary>
    public static LilEntitySpec OnFloor(ushort type, float x, float y) =>
      Grid(type, new Vector3(x, y, 0f), new LilPoint((int)MathF.Floor(x), (int)MathF.Floor(y), 0), EnMount.Floor);

    /// <summary>Spec of a prop carried by a support.</summary>
    public static LilEntitySpec On(int support, ushort type, Vector3 position, LilPoint anchor, Quaternion? rotation = null) =>
      Grid(type, position, anchor, EnMount.None, rotation) with { Support = support };

    /// <summary>Add an entity type.</summary>
    private static void AddType(LevelMapEditor editor, string key, Vector3 min, Vector3 max, EnOccupancy occupancy, LilEntitySurface[]? surfaces = null) =>
      editor.AddEntityType(new LilEntityTypeSpec { Key = key, BoxMin = min, BoxMax = max, Occupancy = occupancy, Surfaces = surfaces ?? [] });
  }
}
