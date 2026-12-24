using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Starting maps of the map editor tests.</summary>
internal static partial class TestMaps
{
  /// <summary>
  /// Two spaces. Space 1: root Hall owning (0..3, 0..3, 0..1), root Garden owning (4..5, 0..3, 0..1), root
  /// Cellar owning (0..3, 0..3, −1); a brick wall on <see cref="Wall"/> (finish 1 on both sides); a slab on
  /// plane Z = 0 over X, Y 0..3 between hall and cellar. Space 2: root Annex owning (0..3, 0..3, 0..1).
  /// </summary>
  public static class TwoSpaceHouse
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 31;

    /// <summary>Boundary type indices.</summary>
    public const ushort Brick = 1, Slab = 2;

    /// <summary>Area ids.</summary>
    public const int Hall = 1, Garden = 2, Cellar = 3, Annex = 4;

    /// <summary>The brick wall between hall and garden (plane X = 4, Y 0..3, Z 0..1).</summary>
    public static readonly LilFaceRect Wall = new(EnDimension.X, 4, 0, 0, 4, 2);

    /// <summary>A 1×2 doorway rect in <see cref="Wall"/> at Y = 1.</summary>
    public static readonly LilFaceRect DoorRect = new(EnDimension.X, 4, 1, 0, 1, 2);

    /// <summary>Create the map.</summary>
    public static LilMap Create() => CreateEditor().Map;

    /// <summary>Create an editor over a fresh map.</summary>
    public static LevelMapEditor CreateEditor()
    {
      var editor = new LevelMapEditor(new LilMap(), WorldSeed);
      editor.AddSpace();
      editor.AddSpace();
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "brick", Kind = EnBoundaryKind.Wall, Flags = SolidMountable, Thickness = 0.2f });
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = Solid, Thickness = 0.2f });
      editor.AddFinish("plaster");
      editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      editor.AddArea(new LilAreaSpec { SpaceId = 2 });
      editor.FillOwners(1, Box(0, 0, 0, 3, 3, 1), Hall);
      editor.FillOwners(1, Box(4, 0, 0, 5, 3, 1), Garden);
      editor.FillOwners(1, Box(0, 0, -1, 3, 3, -1), Cellar);
      editor.FillOwners(2, Box(0, 0, 0, 3, 3, 1), Annex);
      editor.FillFaces(1, Wall, new LilFace(Brick, 1, 1, 0));
      editor.FillFaces(1, new LilFaceRect(EnDimension.Z, 0, 0, 0, 4, 4), new LilFace(Slab, 0, 0, 0));
      return editor;
    }
  }

  /// <summary>
  /// Space 1; boundary types brick (blocks movement and sight, mountable), glass (blocks movement and sight),
  /// curtain (blocks nothing) and slab (blocks movement and sight); finish 1; root Hall owning (0..3, 0..3,
  /// 0..1), root Garden owning (4..5, 0..3, 0..1); <see cref="Wall"/> in brick with finish 1 on both sides;
  /// <see cref="HallSlab"/> in slab. Space bounds: (0..5, 0..3, 0..1).
  /// </summary>
  public static class HallGarden
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 11;

    /// <summary>Boundary type indices.</summary>
    public const ushort Brick = 1, Glass = 2, Curtain = 3, Slab = 4;

    /// <summary>Area ids.</summary>
    public const int Hall = 1, Garden = 2;

    /// <summary>The brick wall between hall and garden (plane X = 4, Y 0..3, Z 0..1).</summary>
    public static readonly LilFaceRect Wall = new(EnDimension.X, 4, 0, 0, 4, 2);

    /// <summary>The slab splitting the hall into two storeys (plane Z = 1, X 0..3, Y 0..3).</summary>
    public static readonly LilFaceRect HallSlab = new(EnDimension.Z, 1, 0, 0, 4, 4);

    /// <summary>Create the map.</summary>
    public static LilMap Create() => CreateEditor().Map;

    /// <summary>Create an editor over a fresh map.</summary>
    public static LevelMapEditor CreateEditor()
    {
      var editor = new LevelMapEditor(new LilMap(), WorldSeed);
      editor.AddSpace();
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "brick", Kind = EnBoundaryKind.Wall, Flags = SolidMountable, Thickness = 0.2f });
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "glass", Kind = EnBoundaryKind.Wall, Flags = Solid, Thickness = 0.05f });
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "curtain", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.None, Thickness = 0.05f });
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = Solid, Thickness = 0.2f });
      editor.AddFinish("plaster");
      editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      editor.FillOwners(1, Box(0, 0, 0, 3, 3, 1), Hall);
      editor.FillOwners(1, Box(4, 0, 0, 5, 3, 1), Garden);
      editor.FillFaces(1, Wall, new LilFace(Brick, 1, 1, 0));
      editor.FillFaces(1, HallSlab, new LilFace(Slab, 0, 0, 0));
      return editor;
    }
  }

  /// <summary>
  /// Space 1; boundary types slab (blocks movement and sight), brick (also mountable) and railing (blocks
  /// movement only); root area Hall owning cells (0..3, 0..3, 0..1) and root area Cellar owning
  /// (0..3, 0..3, −1). No geometry.
  /// </summary>
  public static class HallCellar
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 3;

    /// <summary>Boundary type indices.</summary>
    public const ushort Slab = 1, Brick = 2, Railing = 3;

    /// <summary>Area ids.</summary>
    public const int Hall = 1, Cellar = 2;

    /// <summary>Create the map.</summary>
    public static LilMap Create() => CreateEditor().Map;

    /// <summary>Create an editor over a fresh map.</summary>
    public static LevelMapEditor CreateEditor()
    {
      var editor = new LevelMapEditor(new LilMap(), WorldSeed);
      editor.AddSpace();
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = Solid, Thickness = 0.2f });
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "brick", Kind = EnBoundaryKind.Wall, Flags = SolidMountable, Thickness = 0.2f });
      editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "railing", Kind = EnBoundaryKind.Railing, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.1f,
      });
      editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      editor.FillOwners(1, Box(0, 0, 0, 3, 3, 1), Hall);
      editor.FillOwners(1, Box(0, 0, -1, 3, 3, -1), Cellar);
      return editor;
    }
  }

  /// <summary>
  /// Two spaces and the tree House (1) → Kitchen (2), Wing (3) → Bedroom (4), Attic (5, in space 2); root
  /// Yard (6). Owned cells: Kitchen (0..1, 0..3, 0), Bedroom (2..3, 0..3, 0), Attic (0..1, 0..1, 0) in
  /// space 2, Yard (4..5, 0..3, 0). No geometry.
  /// </summary>
  public static class HouseTree
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 41;

    /// <summary>Area ids.</summary>
    public const int House = 1, Kitchen = 2, Wing = 3, Bedroom = 4, Attic = 5, Yard = 6;

    /// <summary>Create the map.</summary>
    public static LilMap Create() => CreateEditor().Map;

    /// <summary>Create an editor over a fresh map.</summary>
    public static LevelMapEditor CreateEditor()
    {
      var editor = new LevelMapEditor(new LilMap(), WorldSeed);
      editor.AddSpace();
      editor.AddSpace();
      editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = House });
      editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = House });
      editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = Wing });
      editor.AddArea(new LilAreaSpec { SpaceId = 2, ParentId = Wing });
      editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      editor.FillOwners(1, Box(0, 0, 0, 1, 3, 0), Kitchen);
      editor.FillOwners(1, Box(2, 0, 0, 3, 3, 0), Bedroom);
      editor.FillOwners(2, Box(0, 0, 0, 1, 1, 0), Attic);
      editor.FillOwners(1, Box(4, 0, 0, 5, 3, 0), Yard);
      return editor;
    }
  }

  /// <summary>
  /// Two spaces, a wall type (1) and a finish (1), and the planned tree Root (1) → LeafA (2), NodeB (3) →
  /// LeafB1 (4), LeafB2 (5), all in space 1, owning no cells.
  /// </summary>
  public static class PlannedTree
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 77;

    /// <summary>Area ids.</summary>
    public const int Root = 1, LeafA = 2, NodeB = 3, LeafB1 = 4, LeafB2 = 5;

    /// <summary>Create the map.</summary>
    public static LilMap Create() => CreateEditor().Map;

    /// <summary>Create an editor over a fresh map.</summary>
    public static LevelMapEditor CreateEditor()
    {
      var editor = new LevelMapEditor(new LilMap(), WorldSeed);
      editor.AddSpace();
      editor.AddSpace();
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.2f });
      editor.AddFinish("plaster");
      editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = Root });
      editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = Root });
      editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = NodeB });
      editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = NodeB });
      return editor;
    }
  }

  /// <summary>One empty space (id 1) and nothing else.</summary>
  public static class OneSpace
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 1234;

    /// <summary>Create the map.</summary>
    public static LilMap Create() => CreateEditor().Map;

    /// <summary>Create an editor over a fresh map.</summary>
    public static LevelMapEditor CreateEditor()
    {
      var editor = new LevelMapEditor(new LilMap(), WorldSeed);
      editor.AddSpace();
      return editor;
    }
  }

  /// <summary>One space and a root leaf (1) owning <see cref="ParentBox"/>, ready to be expanded into children.</summary>
  public static class OwnedRoot
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 5;

    /// <summary>Id of the root.</summary>
    public const int Root = 1;

    /// <summary>The root's cells (0..9, 0..3, 0).</summary>
    public static readonly LilBox ParentBox = Box(0, 0, 0, 9, 3, 0);

    /// <summary>Create the map.</summary>
    public static LilMap Create() => CreateEditor().Map;

    /// <summary>Create an editor over a fresh map.</summary>
    public static LevelMapEditor CreateEditor()
    {
      var editor = new LevelMapEditor(new LilMap(), WorldSeed);
      editor.AddSpace();
      editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      editor.FillOwners(1, ParentBox, Root);
      return editor;
    }
  }
}
