using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Helpers;

internal static partial class TestMaps
{
  /// <summary>
  /// A room for stacking: space 1, root area Room owning (0..3, 0..3, 0..1) (one storey, 2 m high), a slab floor on
  /// plane Z = 0, a mountable slab ceiling on plane Z = 2 and a mountable brick south wall on plane Y = 0. Entity
  /// types: furniture with surfaces, small items, and items with surfaces that are carried themselves (see the constants). <see cref="Create"/> adds a lamp
  /// (<see cref="LampId"/>) on a nightstand (<see cref="NightstandId"/>), so the map holds one valid stack.
  /// </summary>
  public static class Stacking
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 17;

    /// <summary>The space and the area.</summary>
    public const int Space = 1, Room = 1;

    /// <summary>Entity type indices, in the order added.</summary>
    public const ushort Table = 1, Nightstand = 2, Bookcase = 3, Dresser = 4, Lamp = 5, Keys = 6, Book = 7, Vase = 8,
      Tv = 9, Frame = 10, WallShelf = 11, Statue = 12, Rug = 13, Crate = 14, PileBook = 15, SideCrate = 16, OpenBox = 17;

    /// <summary>Ids of the stack <see cref="Create"/> adds.</summary>
    public const int NightstandId = 1, LampId = 2;

    /// <summary>Height of the table's top surface (open), metres.</summary>
    public const float TableTop = 0.75f;

    /// <summary>Height of the nightstand's top surface (open), metres.</summary>
    public const float NightstandTop = 0.5f;

    /// <summary>The bookcase's compartment: from 0.05 to 0.45 m (0.4 m high); its open top is at 1.3 m, so a vase on it clears the ceiling slab.</summary>
    public const float CompartmentBottom = 0.05f, CompartmentTop = 0.45f, BookcaseTop = 1.3f;

    /// <summary>Height of the dresser's top surface (open), metres.</summary>
    public const float DresserTop = 0.9f;

    /// <summary>Half the height of the book when it stands on its edge (its local X is its height).</summary>
    public const float BookHalfHeight = 0.125f;

    /// <summary>A rotation that turns the book's −X face down, so it stands on its bottom edge.</summary>
    public static readonly Quaternion BookStanding = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2);

    /// <summary>Thickness of a book lying flat: its cover (<see cref="PileBook"/>) is this high above its bottom.</summary>
    public const float BookThickness = 0.05f;

    /// <summary>Size of <see cref="SideCrate"/>'s cube, metres; its pivot is a bottom corner (box 0..size in X, centred in Y).</summary>
    public const float SideCrateSize = 0.6f;

    /// <summary><see cref="OpenBox"/>: 0.3 m high, its compartment from 0.02 to 0.28 m.</summary>
    public const float OpenBoxHeight = 0.3f, OpenBoxFloor = 0.02f, OpenBoxRim = 0.28f;

    /// <summary>A half turn about X: upside down (a nightstand fixed to the ceiling).</summary>
    public static readonly Quaternion UpsideDown = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI);

    /// <summary>Create the map.</summary>
    public static LilMap Create()
    {
      var editor = CreateEditor();
      editor.AddEntity(Grid(Nightstand, new Vector3(0.5f, 2.5f, 0f), new LilPoint(0, 2, 0)));
      editor.AddEntity(On(NightstandId, Lamp, new Vector3(0.5f, 2.5f, NightstandTop), new LilPoint(0, 2, 0)));
      return editor.Map;
    }

    /// <summary>Create an editor over the room with its types and no entities.</summary>
    public static LevelMapEditor CreateEditor()
    {
      var editor = new LevelMapEditor(new LilMap(), WorldSeed);
      editor.AddSpace();
      var brick = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "brick", Kind = EnBoundaryKind.Wall, Flags = SolidMountable, Thickness = 0.2f });
      var slab = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = SolidMountable, Thickness = 0.2f });
      editor.AddArea(new LilAreaSpec { SpaceId = Space });
      editor.FillOwners(Space, Box(0, 0, 0, 3, 3, 1), Room);
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Z, 0, 0, 0, 4, 4), new LilFace(slab, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Z, 2, 0, 0, 4, 4), new LilFace(slab, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Y, 0, 0, 0, 4, 2), new LilFace(brick, 0, 0, 0));

      AddFurniture(editor, "stack.table", new Vector3(-0.4f, -0.3f, 0f), new Vector3(0.4f, 0.3f, TableTop),
        Open(new Vector3(-0.4f, -0.3f, TableTop), new Vector3(0.4f, 0.3f, TableTop)));
      AddFurniture(editor, "stack.nightstand", new Vector3(-0.25f, -0.25f, 0f), new Vector3(0.25f, 0.25f, NightstandTop),
        Open(new Vector3(-0.25f, -0.25f, NightstandTop), new Vector3(0.25f, 0.25f, NightstandTop)));
      AddFurniture(editor, "stack.bookcase", new Vector3(-0.45f, 0f, 0f), new Vector3(0.45f, 0.3f, BookcaseTop),
        new LilEntitySurface(new Vector3(-0.43f, 0.01f, CompartmentBottom), new Vector3(0.43f, 0.29f, CompartmentTop)),
        Open(new Vector3(-0.45f, 0f, BookcaseTop), new Vector3(0.45f, 0.3f, BookcaseTop)));
      AddFurniture(editor, "stack.dresser", new Vector3(-0.5f, -0.3f, 0f), new Vector3(0.5f, 0.3f, DresserTop),
        Open(new Vector3(-0.5f, -0.3f, DresserTop), new Vector3(0.5f, 0.3f, DresserTop)));
      AddItem(editor, "stack.lamp", new Vector3(-0.1f, -0.1f, 0f), new Vector3(0.1f, 0.1f, 0.4f), EnRestFaces.Bottom);
      AddItem(editor, "stack.keys", new Vector3(-0.05f, -0.03f, 0f), new Vector3(0.05f, 0.03f, 0.02f), EnRestFaces.Bottom);
      AddItem(editor, "stack.book", new Vector3(-BookHalfHeight, -0.09f, 0f), new Vector3(BookHalfHeight, 0.09f, 0.05f), EnRestFaces.Bottom | EnRestFaces.XMinus);
      AddItem(editor, "stack.vase", new Vector3(-0.075f, -0.075f, 0f), new Vector3(0.075f, 0.075f, 0.45f), EnRestFaces.Bottom);
      AddItem(editor, "stack.tv", new Vector3(-0.4f, -0.05f, 0f), new Vector3(0.4f, 0.05f, 0.6f), EnRestFaces.Bottom);
      AddItem(editor, "stack.frame", new Vector3(-0.1f, -0.02f, 0f), new Vector3(0.1f, 0.02f, 0.3f), EnRestFaces.Bottom);
      AddItem(editor, "stack.shelf.wall", new Vector3(-0.3f, 0f, 0f), new Vector3(0.3f, 0.2f, 0.1f), EnRestFaces.Bottom);
      AddItem(editor, "stack.statue", new Vector3(-0.1f, -0.1f, 0f), new Vector3(0.1f, 0.1f, 0.3f), EnRestFaces.None);
      editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "stack.rug", BoxMin = new Vector3(-0.5f, -0.5f, 0f), BoxMax = new Vector3(0.5f, 0.5f, 0f), Occupancy = EnOccupancy.Surface,
      });
      AddFurniture(editor, "stack.crate", new Vector3(-0.3f, -0.3f, 0f), new Vector3(0.3f, 0.3f, 0.6f),
        Open(new Vector3(-0.3f, -0.3f, 0.6f), new Vector3(0.3f, 0.3f, 0.6f)));
      AddCarrier(editor, "stack.book.pile", new Vector3(-BookHalfHeight, -0.09f, 0f), new Vector3(BookHalfHeight, 0.09f, BookThickness),
        EnRestFaces.Bottom | EnRestFaces.XMinus, Open(new Vector3(-BookHalfHeight, -0.09f, BookThickness), new Vector3(BookHalfHeight, 0.09f, BookThickness)));
      AddCarrier(editor, "stack.crate.side", new Vector3(0f, -0.3f, 0f), new Vector3(SideCrateSize, 0.3f, SideCrateSize),
        EnRestFaces.Bottom | EnRestFaces.XMinus,
        Open(new Vector3(0f, -0.3f, SideCrateSize), new Vector3(SideCrateSize, 0.3f, SideCrateSize)),
        new LilEntitySurface(new Vector3(SideCrateSize, -0.3f, 0f), new Vector3(SideCrateSize, 0.3f, SideCrateSize), EnRestFaces.XMinus));
      AddCarrier(editor, "stack.box.open", new Vector3(-0.2f, -0.2f, 0f), new Vector3(0.2f, 0.2f, OpenBoxHeight), EnRestFaces.Bottom,
        new LilEntitySurface(new Vector3(-0.18f, -0.18f, OpenBoxFloor), new Vector3(0.18f, 0.18f, OpenBoxRim)));
      return editor;
    }

    /// <summary>Spec of a prop on the grid, free-standing unless a mount is given.</summary>
    public static LilEntitySpec Grid(ushort type, Vector3 position, LilPoint anchor, EnMount mount = EnMount.None, Quaternion? rotation = null) =>
      new() { Kind = EnEntityKind.Prop, Type = type, SpaceId = Space, Position = position, Anchor = anchor, Mount = mount, Rotation = rotation ?? Quaternion.Identity };

    /// <summary>Spec of a prop carried by a support.</summary>
    public static LilEntitySpec On(int support, ushort type, Vector3 position, LilPoint anchor, Quaternion? rotation = null) =>
      Grid(type, position, anchor, rotation: rotation) with { Support = support };

    /// <summary>An open surface (flat box).</summary>
    private static LilEntitySurface Open(Vector3 min, Vector3 max) => new(min, max);

    /// <summary>Add a body type with surfaces, carried upright.</summary>
    private static void AddFurniture(LevelMapEditor editor, string key, Vector3 min, Vector3 max, params LilEntitySurface[] surfaces) =>
      editor.AddEntityType(new LilEntityTypeSpec { Key = key, BoxMin = min, BoxMax = max, Occupancy = EnOccupancy.Body, Surfaces = surfaces });

    /// <summary>Add a body type with surfaces that may itself be carried.</summary>
    private static void AddCarrier(LevelMapEditor editor, string key, Vector3 min, Vector3 max, EnRestFaces restFaces, params LilEntitySurface[] surfaces) =>
      editor.AddEntityType(new LilEntityTypeSpec { Key = key, BoxMin = min, BoxMax = max, Occupancy = EnOccupancy.Body, Surfaces = surfaces, RestFaces = restFaces });

    /// <summary>Add a body type without surfaces.</summary>
    private static void AddItem(LevelMapEditor editor, string key, Vector3 min, Vector3 max, EnRestFaces restFaces) =>
      editor.AddEntityType(new LilEntityTypeSpec { Key = key, BoxMin = min, BoxMax = max, Occupancy = EnOccupancy.Body, RestFaces = restFaces });
  }
}
