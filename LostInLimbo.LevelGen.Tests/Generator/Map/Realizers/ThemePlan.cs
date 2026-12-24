using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>
/// A map of one space whose areas, walls and openings a test sets by hand, realized with the test catalog. All cells are free void
/// at first.
/// </summary>
internal sealed class ThemePlan
{
  /// <summary>Thicknesses of the boundary types, meters.</summary>
  public const float WallThickness = 0.2f, ThickWallThickness = 0.5f, SlabThickness = 0.2f, ThickSlabThickness = 0.4f;

  /// <summary>Boundary types: walls and slabs of two thicknesses, and a see-through wall and a railing as thick as the thin one.</summary>
  public readonly ushort Wall, ThickWall, Slab, ThickSlab, Glass, Railing;

  /// <summary>The catalog.</summary>
  private readonly ThmCatalog _catalog;

  /// <summary>Style for the knob values; null for the default values.</summary>
  private readonly CnfStyle? _style;

  /// <summary>Create without areas and faces.</summary>
  /// <param name="catalog">The catalog; null for the test catalog.</param>
  /// <param name="worldSeed">Seed the areas derive theirs from.</param>
  /// <param name="style">Style for the knob values; null for the default values.</param>
  public ThemePlan(ThmCatalog? catalog = null, long worldSeed = 1, CnfStyle? style = null)
  {
    _style = style;
    _catalog = catalog ?? TestCatalogs.Realizer.Shared;
    Editor = new LevelMapEditor(new LilMap(), worldSeed);
    Editor.AddSpace();
    const EnBoundaryFlags opaque = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;
    ushort Type(string key, EnBoundaryKind kind, float thickness, EnBoundaryFlags flags) =>
      Editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = key, Kind = kind, Flags = flags, Thickness = thickness });
    Wall = Type("wall", EnBoundaryKind.Wall, WallThickness, opaque);
    ThickWall = Type("wall.thick", EnBoundaryKind.Wall, ThickWallThickness, opaque);
    Slab = Type("slab", EnBoundaryKind.Slab, SlabThickness, opaque);
    ThickSlab = Type("slab.thick", EnBoundaryKind.Slab, ThickSlabThickness, opaque);
    Glass = Type("glass", EnBoundaryKind.Wall, WallThickness, EnBoundaryFlags.BlocksMovement);
    Railing = Type("railing", EnBoundaryKind.Railing, WallThickness, EnBoundaryFlags.BlocksMovement);
  }

  /// <summary>Editor of the map.</summary>
  public LevelMapEditor Editor { get; }

  /// <summary>The map.</summary>
  public LilMap Map => Editor.Map;

  /// <summary>Add an area owning a box of cells.</summary>
  /// <returns>Its id.</returns>
  public int Area(LilBox cells, string? theme = TestCatalogs.Realizer.Main, string? subtheme = null, string? zone = null, int parent = 0,
    float? degeneration = null, EnAreaRole role = EnAreaRole.Normal)
  {
    var area = Editor.AddArea(new LilAreaSpec
    {
      SpaceId = 1, ParentId = parent, Theme = theme, Subtheme = subtheme, Zone = zone, Degeneration = degeneration, Role = role, Tags = ["s.room"],
    });
    Editor.FillOwners(1, cells, area);
    return area;
  }

  /// <summary>Two areas that meet at plane 0 of an axis, 8 cells to each side.</summary>
  /// <param name="axis">The axis.</param>
  /// <param name="themeA">Theme on side A; null for free void.</param>
  /// <param name="themeB">Theme on side B; null for free void.</param>
  /// <returns>The plan.</returns>
  public ThemePlan Split(EnDimension axis, string? themeA, string? themeB)
  {
    var size = new LilPoint(axis == EnDimension.X ? 8 : 16, axis == EnDimension.Y ? 8 : 16, axis == EnDimension.Z ? 8 : 16);
    var low = new LilPoint(-8, -8, -8);
    if (themeA is not null) Area(new LilBox(low, size), themeA);
    if (themeB is not null) Area(new LilBox(low.Move(axis, 8), size), themeB);
    return this;
  }

  /// <summary>Put a boundary on a rect of faces.</summary>
  public ThemePlan Fill(EnDimension axis, int plane, int minU, int minV, int sizeU, int sizeV, ushort type, ushort finishA = 0, ushort finishB = 0,
    EnFaceSide? dominant = null)
  {
    Editor.FillFaces(1, new LilFaceRect(axis, plane, minU, minV, sizeU, sizeV), new LilFace(type, finishA, finishB, 0) { Dominant = dominant });
    return this;
  }

  /// <summary>Add an opening passable from both sides.</summary>
  /// <param name="rect">Its rect.</param>
  /// <param name="kind">Its kind.</param>
  /// <param name="change">Sets what else it has.</param>
  /// <returns>Its id.</returns>
  public int Open(LilFaceRect rect, EnOpeningKind kind = EnOpeningKind.Doorway, Func<LilOpeningSpec, LilOpeningSpec>? change = null)
  {
    var spec = new LilOpeningSpec { SpaceId = 1, Rect = rect, Kind = kind, PassableFrom = EnOpeningPass.Both };
    return Editor.AddOpening(change is null ? spec : change(spec));
  }

  /// <summary>Join two openings into one wide one.</summary>
  public void Join(int a, int b) =>
    Editor.AddLink(new LilObjectLinkSpec { Kind = EnObjectLinkKind.Joined, A = LilMapObjectRef.Opening(a), B = LilMapObjectRef.Opening(b) });

  /// <summary>Realize what changed.</summary>
  public ThemePlan Realize()
  {
    RealizerMaps.Realize(Editor, _catalog, _style);
    return this;
  }

  /// <summary>Realize what changed and assert that the pieces are those of a full realization.</summary>
  public void RealizeAndCompare()
  {
    Realize();
    RealizerMaps.AssertLikeFull(Map, _catalog, _style);
  }

  /// <summary>The single panel or half panel on a face, without strips.</summary>
  public LilPiece Panel(EnDimension axis, int plane, int u, int v) => Assert.Single(Panels(axis, plane, u, v));

  /// <summary>The panels and half panels on a face, without strips.</summary>
  public LilPiece[] Panels(EnDimension axis, int plane, int u, int v) => RealizerMaps.PanelsOf(Map, new LilFaceRect(axis, plane, u, v, 1, 1));

  /// <summary>Key of a piece's asset.</summary>
  public string KeyOf(LilPiece piece) => RealizerMaps.KeyOf(Map, piece);

  /// <summary>Key of a piece's material on the side facing a direction: of its only side, or of one of its two.</summary>
  public string MaterialToward(LilPiece piece, System.Numerics.Vector3 direction)
  {
    var isFront = System.Numerics.Vector3.Dot(RealizerMaps.FacingOf(piece), direction) > 0.5f;
    var isTwoSided = KeyOf(piece) is not (TestCatalogs.Realizer.Half or TestCatalogs.Realizer.OtherHalf or TestCatalogs.Realizer.Fill
      or TestCatalogs.Realizer.OtherFill or TestCatalogs.Realizer.Mass or TestCatalogs.Realizer.ReliefHalf);
    return RealizerMaps.FinishKey(Map, isTwoSided && isFront ? piece.Materials.M1 : piece.Materials.M0);
  }
}
