using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>Realizes maps in tests of <see cref="MapRealizer"/> and its parts, finds their pieces, and builds small maps.</summary>
internal static class RealizerMaps
{
  /// <summary>Tolerance of vector comparisons.</summary>
  public const float Tolerance = 1e-4f;

  /// <summary>Wall and slab thickness of <see cref="HandMadeRoom"/>, meters.</summary>
  public const float WallThickness = 0.15f, SlabThickness = 0.2f;

  /// <summary>Entity ids of <see cref="HandMadeRoom"/>.</summary>
  public const int Chair = 1, Painting = 2, Wardrobe = 3, Probe = 4, Reserve = 5;

  /// <summary>Opening ids of <see cref="HandMadeRoom"/>.</summary>
  public const int Door = 1, Window = 2;

  #region Realizing

  /// <summary>
  /// Realize a map with the test catalog (<see cref="TestCatalogs.Realizer"/>). Root areas without a theme get
  /// <see cref="TestCatalogs.Realizer.Main"/> first, so plans needn't care.
  /// </summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="catalog">Another catalog.</param>
  /// <param name="style">Style for the knob values; null for the default values.</param>
  /// <returns>Whether anything had to be done.</returns>
  public static bool Realize(LevelMapEditor editor, ThmCatalog? catalog = null, CnfStyle? style = null)
  {
    foreach (var area in editor.Map.Areas)
      if (area is { ParentId: 0, Theme: 0 }) area.Theme = editor.Intern(TestCatalogs.Realizer.Main);
    return MapRealizer.Realize(editor, catalog ?? TestCatalogs.Realizer.Shared, style);
  }

  /// <summary>A copy of a map with no pieces, never realized, then realized.</summary>
  /// <param name="map">The map.</param>
  /// <param name="catalog">Another catalog than the test catalog.</param>
  /// <param name="style">Style for the knob values; null for the default values.</param>
  /// <returns>The copy.</returns>
  public static LilMap FullyRealized(LilMap map, ThmCatalog? catalog = null, CnfStyle? style = null)
  {
    var copy = WorldCopy.Copy(new LilWorld { Map = map })!.Map;
    copy.Pieces.Clear();
    copy.RealizedRevision = -1;
    Realize(new LevelMapEditor(copy, 1), catalog, style);
    return copy;
  }

  /// <summary>Assert that a map has the pieces of its full realization, hidden sides included, in any order, and no new entries in its tables.</summary>
  /// <param name="map">The map.</param>
  /// <param name="catalog">Another catalog than the test catalog.</param>
  /// <param name="style">Style for the knob values; null for the default values.</param>
  public static void AssertLikeFull(LilMap map, ThmCatalog? catalog = null, CnfStyle? style = null) =>
    MapCompare.EqualIgnoringOrderAndRevisions(FullyRealized(map, catalog, style), map);

  /// <summary>A completed placeholder world for a world seed, realized with the debug catalog.</summary>
  /// <param name="seed">The seed.</param>
  /// <returns>The world.</returns>
  public static LilWorld CompletedWorld(long seed)
  {
    var world = MapRunHelpers.NewWorld();
    var generator = NewGenerator(seed, world);
    MapRunHelpers.RunToCompletion(generator);
    generator.Realize();
    return world;
  }

  /// <summary>A generator of placeholder maps.</summary>
  /// <param name="seed">World seed.</param>
  /// <param name="world">The world to fill.</param>
  /// <returns>The generator.</returns>
  public static MapGenerator NewGenerator(long seed, LilWorld world) =>
    new(CnfLevelGeneration.Default with { General = new CnfGeneral { Seed = seed } }, world, new MapBuilderPlaceholder(),
      name => MapBuilderRegistry.TryGet(name, out var builder) ? builder : null);

  #endregion

  #region Pieces

  /// <summary>Key of a piece's asset.</summary>
  public static string KeyOf(LilMap map, LilPiece piece) => map.Strings[piece.AssetKey];

  /// <summary>Key of a finish; "none" for 0.</summary>
  public static string FinishKey(LilMap map, ushort finish) => finish == 0 ? "none" : map.Strings[map.Finishes[finish].Key];

  /// <summary>The single piece with a source.</summary>
  public static LilPiece PieceOf(LilMap map, EnPieceSource kind, int id) =>
    Assert.Single(map.Pieces, piece => piece.Source.Kind == kind && piece.Source.Id == id);

  /// <summary>Whether a piece closes a notch between panels.</summary>
  public static bool IsNotchFiller(LilPiece piece) => piece.Source.Kind == EnPieceSource.Cells && !IsSeam(piece);

  /// <summary>
  /// Whether a piece is a seam between two looks: never scaled, unlike a filler, which is thinner than a cell along two axes.
  /// </summary>
  public static bool IsSeam(LilPiece piece) => piece.Source.Kind == EnPieceSource.Cells && piece.Scale == Vector3.One;

  /// <summary>The seams between looks.</summary>
  public static LilPiece[] SeamsOf(LilMap map) => map.Pieces.Where(IsSeam).ToArray();

  /// <summary>Whether a piece is the threshold of a door.</summary>
  public static bool IsThreshold(LilMap map, LilPiece piece) =>
    KeyOf(map, piece) is DebugKeys.ThresholdSeam or TestCatalogs.Realizer.OtherThreshold or TestCatalogs.Realizer.FloorThreshold;

  /// <summary>Whether a piece is a strip on a visible rim: it lies across the plane it comes from.</summary>
  public static bool IsRimStrip(LilMap map, LilPiece piece) =>
    RectOf(map, piece) is { } rect && PanelFrame.TryRead(piece.Rotation, out var normal, out _) && normal != rect.Axis;

  /// <summary>The rect of the face or opening a piece comes from; null for other pieces.</summary>
  public static LilFaceRect? RectOf(LilMap map, LilPiece piece) =>
    piece.Source.Kind == EnPieceSource.Opening ? map.Openings[piece.Source.Id - 1].Rect : piece.Source.Rect;

  /// <summary>The strips on visible rims.</summary>
  public static LilPiece[] RimStripsOf(LilMap map) => map.Pieces.Where(piece => IsRimStrip(map, piece)).ToArray();

  /// <summary>The panels and half panels on the face of a rect, without strips.</summary>
  public static LilPiece[] PanelsOf(LilMap map, LilFaceRect rect) =>
    map.Pieces.Where(piece => piece.Source.Rect == rect && !IsRimStrip(map, piece)).ToArray();

  /// <summary>All pieces of an opening but strips.</summary>
  public static LilPiece[] PiecesOfOpening(LilMap map, int id) =>
    map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Opening && piece.Source.Id == id && !IsRimStrip(map, piece)).ToArray();

  /// <summary>The single piece of an opening with an asset key.</summary>
  public static LilPiece PartOf(LilMap map, int id, string key) => Assert.Single(PiecesOfOpening(map, id), piece => KeyOf(map, piece) == key);

  /// <summary>An opening's own model, always its first piece.</summary>
  public static LilPiece ModelOf(LilMap map, int id) => PiecesOfOpening(map, id)[0];

  /// <summary>The wall fill beside an opening's frame.</summary>
  public static LilPiece[] WallFillOf(LilMap map, int id) =>
    PiecesOfOpening(map, id).Where(piece => KeyOf(map, piece).EndsWith("fill", StringComparison.Ordinal)).ToArray();

  /// <summary>What an opening's own model covers of its plane, frame included.</summary>
  public static PlaneSpan OutlineOf(LilMap map, int id, ThmCatalog? catalog = null)
  {
    var piece = ModelOf(map, id);
    var asset = (catalog ?? TestCatalogs.Realizer.Shared).Assets.Assets[KeyOf(map, piece)];
    var (clear, frame) = (asset.Clear!.Value, asset.Frame!.Value); // every opening asset has both
    return SpanOf(piece with { Scale = new Vector3(clear.Width + frame.MinU + frame.MaxU, 1, clear.Height + frame.MinV + frame.MaxV) }).Span;
  }

  /// <summary>A fill panel as its side and its rectangle in the opening's plane.</summary>
  public static (EnFaceSide Side, PlaneSpan Span) SpanOf(LilPiece piece)
  {
    Assert.True(PanelFrame.TryRead(piece.Rotation, out var normal, out var isTurned), $"Rotation of {piece}.");
    var end = piece.Position + Vector3.Transform(new Vector3(piece.Scale.X, 0, piece.Scale.Z), piece.Rotation);
    var (_, u1, v1) = PanelFrame.FromWorld(normal, piece.Position);
    var (_, u2, v2) = PanelFrame.FromWorld(normal, end);
    return (PanelFrame.FrontOf(normal, isTurned), new PlaneSpan(MathF.Min(u1, u2), MathF.Max(u1, u2), MathF.Min(v1, v2), MathF.Max(v1, v2)));
  }

  /// <summary>Whether two spans are equal within <see cref="Tolerance"/>.</summary>
  public static bool Near(PlaneSpan a, PlaneSpan b) => MathF.Abs(a.MinU - b.MinU) <= Tolerance && MathF.Abs(a.MaxU - b.MaxU) <= Tolerance
    && MathF.Abs(a.MinV - b.MinV) <= Tolerance && MathF.Abs(a.MaxV - b.MaxV) <= Tolerance;

  /// <summary>Whether two vectors are equal within <see cref="Tolerance"/>.</summary>
  public static bool Near(Vector3 a, Vector3 b) => Vector3.Distance(a, b) <= Tolerance;

  /// <summary>Unit vector of an axis.</summary>
  public static Vector3 Unit(EnDimension axis) => axis switch { EnDimension.X => Vector3.UnitX, EnDimension.Y => Vector3.UnitY, _ => Vector3.UnitZ };

  /// <summary>Which way a panel, model or dressing faces: local +Y in the world.</summary>
  public static Vector3 FacingOf(LilPiece piece) => Vector3.Transform(Vector3.UnitY, piece.Rotation);

  #endregion

  #region Maps

  /// <summary>
  /// A hand-made room in space 1, area 1 owning cells (0..2, 0..2, 0..1): a slab floor on plane Z = 0 (3 × 3 faces), walls
  /// on planes X = 0 and Y = 0 (3 × 2 faces each), a doorway in the −X wall at column Y = 1 (rows 0–1) and a window in the
  /// −Y wall at column X = 2, row 1. Entities: a chair in cell (1, 1, 0); a painting on the −X wall of cell (0, 2, 1); a
  /// 1 m wide wardrobe in corner cell (0, 0, 0) flush with both walls; an unmounted probe floating in cell (2, 2, 0) that
  /// touches nothing; a reservation in cell (2, 1, 0). Not realized yet.
  /// </summary>
  public static LevelMapEditor HandMadeRoom()
  {
    var editor = new LevelMapEditor(new LilMap(), 1);
    var space = editor.AddSpace();
    var area = editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["s.room"] });
    editor.FillOwners(space, new LilBox(new LilPoint(0, 0, 0), new LilPoint(3, 3, 2)), area);
    const EnBoundaryFlags flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;
    var slab = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = flags, Thickness = SlabThickness });
    var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = flags, Thickness = WallThickness });
    editor.FillFaces(space, new LilFaceRect(EnDimension.Z, 0, 0, 0, 3, 3), new LilFace(slab, 0, 0, 0));
    editor.FillFaces(space, new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 2), new LilFace(wall, 0, 0, 0));
    editor.FillFaces(space, new LilFaceRect(EnDimension.Y, 0, 0, 0, 3, 2), new LilFace(wall, 0, 0, 0));
    editor.AddOpening(new LilOpeningSpec
    {
      SpaceId = space, Rect = new LilFaceRect(EnDimension.X, 0, 1, 0, 1, 2), Kind = EnOpeningKind.Doorway, PassableFrom = EnOpeningPass.Both,
      Inset = new LilInset(0.1f, 0.115f, 0.1f, 0.1f),
    });
    editor.AddOpening(new LilOpeningSpec
    {
      SpaceId = space, Rect = new LilFaceRect(EnDimension.Y, 0, 2, 1, 1, 1), Kind = EnOpeningKind.Window, PassableFrom = EnOpeningPass.Both,
      Inset = new LilInset(0.05f, 0.05f, 0.05f, 0.05f),
    });

    var chair = AddType(editor, "chair", new(-0.25f, -0.25f, 0), new(0.25f, 0.25f, 0.9f), EnOccupancy.Body);
    var painting = AddType(editor, "painting", new(-0.4f, 0, -0.3f), new(0.4f, 0.05f, 0.3f), EnOccupancy.Surface);
    var wardrobe = AddType(editor, "wardrobe", new(-0.5f, -0.3f, 0), new(0.5f, 0.3f, 1.5f), EnOccupancy.Body);
    var probe = AddType(editor, "probe", new(-0.1f, -0.1f, 0.2f), new(0.1f, 0.1f, 0.4f), EnOccupancy.Body);
    var reserve = AddType(editor, "reserve.test", new(-0.35f, -0.35f, 0.15f), new(0.35f, 0.35f, 0.85f), EnOccupancy.Body);
    Add(editor, EnEntityKind.Prop, chair, new(1.5f, 1.5f, 0), new(1, 1, 0), EnMount.Floor);
    Add(editor, EnEntityKind.Prop, painting, new(0, 2.5f, 1.5f), new(0, 2, 1), EnMount.XMinus, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.PI / 2));
    Add(editor, EnEntityKind.Prop, wardrobe, new(0.5f, 0.3f, 0), new(0, 0, 0), EnMount.Floor);
    Add(editor, EnEntityKind.Marker, probe, new(2.5f, 2.5f, 0.3f), new(2, 2, 0), EnMount.None);
    Add(editor, EnEntityKind.Reserve, reserve, new(2.5f, 1.5f, 0), new(2, 1, 0), EnMount.None);
    return editor;
  }

  /// <summary>Add a movement-blocking wall type of a thickness and put it on the faces of a rect in space 1.</summary>
  public static void AddWall(LevelMapEditor editor, float thickness, LilFaceRect rect)
  {
    var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = $"wall.{thickness}", Kind = EnBoundaryKind.Wall, Thickness = thickness,
      Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable,
    });
    editor.FillFaces(TestMaps.Stairs.Space, rect, new LilFace(wall, 0, 0, 0));
  }

  /// <summary>Add an entity type.</summary>
  public static ushort AddType(LevelMapEditor editor, string key, Vector3 min, Vector3 max, EnOccupancy occupancy) =>
    editor.AddEntityType(new LilEntityTypeSpec { Key = key, BoxMin = min, BoxMax = max, Occupancy = occupancy });

  /// <summary>Add an entity in space 1.</summary>
  public static void Add(LevelMapEditor editor, EnEntityKind kind, ushort type, Vector3 position, LilPoint anchor, EnMount mount,
    Quaternion? rotation = null) =>
    editor.AddEntity(new LilEntitySpec
    {
      Kind = kind, Type = type, SpaceId = 1, Position = position, Anchor = anchor, Mount = mount, Rotation = rotation ?? Quaternion.Identity,
    });

  /// <summary>
  /// Add a support type (Body box <paramref name="min"/>..<paramref name="max"/> with its whole top an open surface) and a
  /// small item type (keys, 0.1 × 0.1 × 0.02 m, resting on its bottom); returns both.
  /// </summary>
  public static (ushort Support, ushort Item) AddStackTypes(LevelMapEditor editor, Vector3 min, Vector3 max)
  {
    var support = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "support", BoxMin = min, BoxMax = max, Occupancy = EnOccupancy.Body,
      Surfaces = [new LilEntitySurface(new Vector3(min.X, min.Y, max.Z), new Vector3(max.X, max.Y, max.Z))],
    });
    var item = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "keys", BoxMin = new(-0.05f, -0.05f, 0), BoxMax = new(0.05f, 0.05f, 0.02f), Occupancy = EnOccupancy.Body, RestFaces = EnRestFaces.Bottom,
    });
    return (support, item);
  }

  /// <summary>Add an item in space 1 carried by a support: unmounted, anchored in the support's cell.</summary>
  public static int AddCarried(LevelMapEditor editor, ushort type, Vector3 position, LilPoint anchor, int support) =>
    editor.AddEntity(new LilEntitySpec
    {
      Kind = EnEntityKind.Prop, Type = type, SpaceId = 1, Position = position, Anchor = anchor, Mount = EnMount.None, Support = support,
    });

  #endregion
}
