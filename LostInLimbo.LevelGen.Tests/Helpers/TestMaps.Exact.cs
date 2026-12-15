using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Helpers;

internal static partial class TestMaps
{
  /// <summary>
  /// A room for exact placement: space 1, area Room owning (0..3, 0..2, 0..2), 0.2 m slabs on planes Z = 0 and Z = 3,
  /// 0.6 m walls on planes X = 0 (west), X = 4 (east) and Y = 3 (north), and a 0.15 m wall on plane Y = 0 (south) over
  /// x 0..2 only, so the south face of column x = 3 has no boundary. A window cuts the south wall at (2, 0, 1); a hole
  /// cuts the floor of cell (3, 1, 0). Entity types: see the constants. No entities.
  /// </summary>
  public static class Exact
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 29;

    /// <summary>The space and the area.</summary>
    public const int Space = 1, Room = 1;

    /// <summary>Boundary thicknesses, metres.</summary>
    public const float SlabThickness = 0.2f, ThickWallThickness = 0.6f, WallThickness = 0.15f;

    /// <summary>Boundary type indices, in the order added.</summary>
    public const ushort Slab = 1, ThickWall = 2, Wall = 3;

    /// <summary>Entity type indices, in the order added.</summary>
    public const ushort Picture = 1, PlainPicture = 2, FlatPicture = 3, Carpet = 4, Wardrobe = 5, LowBookcase = 6, Table = 7,
      LongTable = 8, Crate = 9, CellReserve = 10;

    /// <summary>Picture half width and half height, metres (0.3 × 0.4).</summary>
    public const float PictureHalfWidth = 0.15f, PictureHalfHeight = 0.2f;

    /// <summary>Carpet half size, metres (0.4 × 0.4, flat).</summary>
    public const float CarpetHalf = 0.2f;

    /// <summary>
    /// The room with exact neighbours: two pictures side by side on the south face of (0, 0, 1), two carpets side by side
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
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall.thick", Kind = EnBoundaryKind.Wall, Flags = SolidMountable, Thickness = ThickWallThickness });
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

      AddType(editor, "exact.picture", new Vector3(-PictureHalfWidth, 0f, -PictureHalfHeight), new Vector3(PictureHalfWidth, 0.02f, PictureHalfHeight),
        EnOccupancy.Surface | EnOccupancy.Exact);
      AddType(editor, "exact.picture.plain", new Vector3(-PictureHalfWidth, 0f, -PictureHalfHeight), new Vector3(PictureHalfWidth, 0.02f, PictureHalfHeight),
        EnOccupancy.Surface);
      AddType(editor, "exact.picture.flat", new Vector3(-PictureHalfWidth, 0f, -PictureHalfHeight), new Vector3(PictureHalfWidth, 0f, PictureHalfHeight),
        EnOccupancy.Surface | EnOccupancy.Exact);
      AddType(editor, "exact.carpet", new Vector3(-CarpetHalf, -CarpetHalf, 0f), new Vector3(CarpetHalf, CarpetHalf, 0f), EnOccupancy.Surface | EnOccupancy.Exact);
      AddType(editor, "exact.wardrobe", new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0.6f, 2f), EnOccupancy.Body | EnOccupancy.Exact);
      AddType(editor, "exact.bookcase.low", new Vector3(-0.4f, 0f, 0f), new Vector3(0.4f, 0.3f, 1.2f), EnOccupancy.Body | EnOccupancy.Exact);
      AddType(editor, "exact.table", new Vector3(-0.4f, -0.4f, 0f), new Vector3(0.4f, 0.4f, 0.75f), EnOccupancy.Body);
      AddType(editor, "exact.table.long", new Vector3(-0.8f, -0.4f, 0f), new Vector3(0.8f, 0.4f, 0.75f), EnOccupancy.Body);
      AddType(editor, "exact.crate", new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0.5f), EnOccupancy.Body);
      AddType(editor, "exact.reserve.cell", new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 1f), EnOccupancy.Body);
      return editor;
    }

    /// <summary>Spec of a prop on the grid, free-standing unless a mount is given.</summary>
    public static LilEntitySpec Grid(ushort type, Vector3 position, LilPoint anchor, EnMount mount = EnMount.None, Quaternion? rotation = null) =>
      new() { Kind = EnEntityKind.Prop, Type = type, SpaceId = Space, Position = position, Anchor = anchor, Mount = mount, Rotation = rotation ?? Quaternion.Identity };

    /// <summary>Spec of a picture-like type hung on the south wall (plane Y = 0) at (x, z), anchored in column x.</summary>
    public static LilEntitySpec OnSouthWall(ushort type, float x, float z, int anchorX) =>
      Grid(type, new Vector3(x, 0f, z), new LilPoint(anchorX, 0, (int)MathF.Floor(z)), EnMount.YMinus);

    /// <summary>Spec of a type standing on the floor at (x, y), anchored in the cell holding it.</summary>
    public static LilEntitySpec OnFloor(ushort type, float x, float y) =>
      Grid(type, new Vector3(x, y, 0f), new LilPoint((int)MathF.Floor(x), (int)MathF.Floor(y), 0), EnMount.Floor);

    /// <summary>Add an entity type.</summary>
    private static void AddType(LevelMapEditor editor, string key, Vector3 min, Vector3 max, EnOccupancy occupancy) =>
      editor.AddEntityType(new LilEntityTypeSpec { Key = key, BoxMin = min, BoxMax = max, Occupancy = occupancy });
  }
}
