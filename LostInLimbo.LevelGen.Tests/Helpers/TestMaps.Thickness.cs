using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>The storey of the boundary thickness tests.</summary>
internal static partial class TestMaps
{
  /// <summary>
  /// A storey for boundary thickness: space 1, area Room owning (0..4, 0..2, 0..height − 1), 0.25 m slabs on plane Z = 0
  /// and on plane Z = height (5 × 3 faces), a 0.15 m wall on plane Y = 0 (south), 0.15 m walls on planes X = 3 and X = 4
  /// (so cell column x = 3 is a 1 m corridor), and a 0.4 m railing that doesn't block movement on plane Y = 3 over
  /// x 0..2 (north). Entity types: see the constants. <see cref="Create"/> is the 3 m storey with a table.
  /// </summary>
  public static class Thickness
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 23;

    /// <summary>The space and the area.</summary>
    public const int Space = 1, Room = 1;

    /// <summary>Boundary thicknesses, meters.</summary>
    public const float SlabThickness = 0.25f, WallThickness = 0.15f, RailingThickness = 0.4f;

    /// <summary>Boundary type indices, in the order added.</summary>
    public const ushort Slab = 1, Wall = 2, Railing = 3;

    /// <summary>Entity type indices, in the order added.</summary>
    public const ushort Table = 1, Dresser = 2, Keys = 3, Crate = 4, NarrowCrate = 5, Bookcase = 6, Nightstand = 7, Painting = 8,
      Bench = 9, Book = 10;

    /// <summary>Heights: the table's top (open), the dresser, the bookcase's compartment and open top, the nightstand's top.</summary>
    public const float TableTop = 0.75f, DresserHeight = 0.9f, CompartmentBottom = 0.05f, CompartmentTop = 0.45f, BookcaseTop = 1.2f,
      NightstandTop = 0.5f;

    /// <summary>The book (<see cref="Book"/>): 0.05 m thick lying, 0.25 m high standing on its −X edge; its cover carries.</summary>
    public const float BookThickness = 0.05f, BookHalfHeight = 0.125f;

    /// <summary>A rotation that turns the book's −X face down, so it stands on its edge.</summary>
    public static readonly Quaternion BookStanding = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2);

    /// <summary>The 3 m storey with a table in cells (0..1, 1, 0).</summary>
    public static LilMap Create()
    {
      var editor = CreateEditor(3);
      editor.AddEntity(Grid(Table, new Vector3(1f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor));
      return editor.Map;
    }

    /// <summary>Create an editor over a storey of a height (cells) with its types and no entities.</summary>
    public static LevelMapEditor CreateEditor(int height)
    {
      var editor = new LevelMapEditor(new LilMap(), WorldSeed);
      editor.AddSpace();
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = SolidMountable, Thickness = SlabThickness });
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = SolidMountable, Thickness = WallThickness });
      editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "railing", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksSight, Thickness = RailingThickness,
      });
      editor.AddArea(new LilAreaSpec { SpaceId = Space });
      editor.FillOwners(Space, Box(0, 0, 0, 4, 2, height - 1), Room);
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Z, 0, 0, 0, 5, 3), new LilFace(Slab, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Z, height, 0, 0, 5, 3), new LilFace(Slab, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Y, 0, 0, 0, 5, height), new LilFace(Wall, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, 3, 0, 0, 3, height), new LilFace(Wall, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, 4, 0, 0, 3, height), new LilFace(Wall, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Y, 3, 0, 0, 3, height), new LilFace(Railing, 0, 0, 0));

      AddBody(editor, "thick.table", new Vector3(-0.4f, -0.3f, 0f), new Vector3(0.4f, 0.3f, TableTop),
        surfaces: [new(new Vector3(-0.4f, -0.3f, TableTop), new Vector3(0.4f, 0.3f, TableTop))]);
      AddBody(editor, "thick.dresser", new Vector3(-0.5f, -0.3f, 0f), new Vector3(0.5f, 0.3f, DresserHeight));
      AddBody(editor, "thick.keys", new Vector3(-0.05f, -0.03f, 0f), new Vector3(0.05f, 0.03f, 0.02f), restFaces: EnRestFaces.Bottom);
      AddBody(editor, "thick.crate", new Vector3(-0.5f, -0.3f, 0f), new Vector3(0.5f, 0.3f, 0.5f));
      AddBody(editor, "thick.crate.narrow", new Vector3(-0.35f, -0.3f, 0f), new Vector3(0.35f, 0.3f, 0.5f));
      AddBody(editor, "thick.bookcase", new Vector3(-0.4f, -0.15f, 0f), new Vector3(0.4f, 0.15f, BookcaseTop),
        surfaces:
        [
          new(new Vector3(-0.38f, -0.14f, CompartmentBottom), new Vector3(0.38f, 0.14f, CompartmentTop)),
          new(new Vector3(-0.4f, -0.15f, BookcaseTop), new Vector3(0.4f, 0.15f, BookcaseTop)),
        ]);
      AddBody(editor, "thick.nightstand", new Vector3(-0.25f, -0.25f, 0f), new Vector3(0.25f, 0.25f, NightstandTop),
        surfaces: [new(new Vector3(-0.25f, -0.25f, NightstandTop), new Vector3(0.25f, 0.25f, NightstandTop))]);
      editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "thick.painting", BoxMin = new Vector3(-0.4f, 0f, -0.3f), BoxMax = new Vector3(0.4f, 0.05f, 0.3f), Occupancy = EnOccupancy.Surface,
      });
      AddBody(editor, "thick.bench", new Vector3(-1f, -0.3f, 0f), new Vector3(1f, 0.3f, 0.5f));
      AddBody(editor, "thick.book", new Vector3(-BookHalfHeight, -0.09f, 0f), new Vector3(BookHalfHeight, 0.09f, BookThickness),
        surfaces: [new(new Vector3(-BookHalfHeight, -0.09f, BookThickness), new Vector3(BookHalfHeight, 0.09f, BookThickness))],
        restFaces: EnRestFaces.Bottom | EnRestFaces.XMinus);
      return editor;
    }

    /// <summary>Spec of a prop on the grid, free-standing unless a mount is given.</summary>
    public static LilEntitySpec Grid(ushort type, Vector3 position, LilPoint anchor, EnMount mount = EnMount.None, Quaternion? rotation = null) =>
      new()
      {
        Kind = EnEntityKind.Prop, Type = type, SpaceId = Space, Position = position, Anchor = anchor, Mount = mount, Rotation = rotation ?? Quaternion.Identity,
      };

    /// <summary>Spec of a prop carried by a support.</summary>
    public static LilEntitySpec On(int support, ushort type, Vector3 position, LilPoint anchor) =>
      Grid(type, position, anchor) with { Support = support };

    /// <summary>Add a body type.</summary>
    private static void AddBody(LevelMapEditor editor, string key, Vector3 min, Vector3 max, LilEntitySurface[]? surfaces = null,
      EnRestFaces restFaces = EnRestFaces.None) =>
      editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = key, BoxMin = min, BoxMax = max, Occupancy = EnOccupancy.Body, Surfaces = surfaces ?? [], RestFaces = restFaces,
      });
  }
}
