using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>The room of the walking path tests.</summary>
internal static partial class TestMaps
{
  /// <summary>
  /// A room for walking paths: space 1, root area Room owning (0..6, 0..4, 0..2) (7 × 5 cells, 3 cells high), a slab
  /// floor on plane Z = 0, a slab ceiling on plane Z = 3 and brick walls on all four sides. Entity types: a crate filling
  /// most of one cell, a rug (floor surface only) and a chair (the default box). No entities.
  /// </summary>
  public static class Paths
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 23;

    /// <summary>The space and the area.</summary>
    public const int Space = 1, Room = 1;

    /// <summary>Room size in cells.</summary>
    public const int SizeX = 7, SizeY = 5, SizeZ = 3;

    /// <summary>Boundary type indices, in the order added.</summary>
    public const ushort Brick = 1, Slab = 2;

    /// <summary>Entity type indices, in the order added.</summary>
    public const ushort Crate = 1, Rug = 2, Chair = 3;

    /// <summary>Create the map.</summary>
    public static LilMap Create() => CreateEditor().Map;

    /// <summary>Create an editor over the room with its types and no entities.</summary>
    public static LevelMapEditor CreateEditor()
    {
      var editor = new LevelMapEditor(new LilMap(), WorldSeed);
      editor.AddSpace();
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "brick", Kind = EnBoundaryKind.Wall, Flags = SolidMountable, Thickness = 0.2f });
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = SolidMountable, Thickness = 0.2f });
      editor.AddArea(new LilAreaSpec { SpaceId = Space });
      editor.FillOwners(Space, Box(0, 0, 0, SizeX - 1, SizeY - 1, SizeZ - 1), Room);
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Z, 0, 0, 0, SizeX, SizeY), new LilFace(Slab, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Z, SizeZ, 0, 0, SizeX, SizeY), new LilFace(Slab, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, 0, 0, 0, SizeY, SizeZ), new LilFace(Brick, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, SizeX, 0, 0, SizeY, SizeZ), new LilFace(Brick, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Y, 0, 0, 0, SizeX, SizeZ), new LilFace(Brick, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Y, SizeY, 0, 0, SizeX, SizeZ), new LilFace(Brick, 0, 0, 0));

      editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "path.crate", BoxMin = new Vector3(-0.45f, -0.45f, 0f), BoxMax = new Vector3(0.45f, 0.45f, 0.9f), Occupancy = EnOccupancy.Body,
      });
      editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "path.rug", BoxMin = new Vector3(-0.5f, -0.5f, 0f), BoxMax = new Vector3(0.5f, 0.5f, 0f), Occupancy = EnOccupancy.Surface,
      });
      EntityType(editor, "path.chair");
      return editor;
    }

    /// <summary>Spec of a prop standing on the floor of a cell, at its center.</summary>
    public static LilEntitySpec OnFloor(ushort type, LilPoint cell) => new()
    {
      Kind = EnEntityKind.Prop, Type = type, SpaceId = Space, Position = new Vector3(cell.X + 0.5f, cell.Y + 0.5f, cell.Z),
      Anchor = cell, Mount = EnMount.Floor, Rotation = Quaternion.Identity,
    };
  }
}
