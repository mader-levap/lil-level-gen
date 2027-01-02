using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Support.DebugCatalog;

namespace LostInLimbo.LevelGen.Tests.Helpers;

internal static partial class TestCatalogs
{
  /// <summary>
  /// Parts of a catalog for realizing hand-made maps: the debug theme and its assets as they are, and three themes whose panels
  /// go by boundary kind, so maps may name their boundary types as they like. The enclosed <see cref="Main"/> is dominant over
  /// the enclosed <see cref="Other"/>, both over the open <see cref="Yard"/>. Tests may change it before <see cref="Create"/>.
  /// </summary>
  internal sealed class Realizer
  {
    /// <summary>Theme keys.</summary>
    public const string Main = "test", Other = "other", Yard = "yard";

    /// <summary>Subtheme of <see cref="Main"/>, and its zones: one with its own wallpaper, one open.</summary>
    public const string Flat = "flat", Bath = "bath", Balcony = "balcony";

    /// <summary>Panels of <see cref="Main"/>.</summary>
    public const string Wall = "test.wall", Slab = "test.slab", Railing = "test.railing", Half = "test.half", Fill = "test.fill", Mass = "test.mass";

    /// <summary>Panels of <see cref="Other"/> and <see cref="Yard"/>.</summary>
    public const string OtherWall = "other.wall", OtherSlab = "other.slab", OtherHalf = "other.half", OtherFill = "other.fill";

    /// <summary>A half panel that stands out of the wall.</summary>
    public const string ReliefHalf = "test.half.relief";

    /// <summary>A door without components for secret passages; a pair of mirrored doors whose frames are wider at one side.</summary>
    public const string SecretDoor = "test.door.secret", LeftDoor = "test.door.left", RightDoor = "test.door.right";

    /// <summary>A door frame in the middle of the wall, whose lining and leaf share its looks.</summary>
    public const string WideDoor = "test.door.wide", WideLining = "test.door.wide.lining", WideLeaf = "test.door.wide.leaf";

    /// <summary>A row of windows whose parts have mirrored twins.</summary>
    public const string RowWindow = "test.window", RowLeft = "test.window.left", RowMiddle = "test.window.middle", RowRight = "test.window.right";

    /// <summary>Twins of the row's parts, by the part they mirror.</summary>
    public const string RowLeftTwin = "test.window.left.twin", RowMiddleTwin = "test.window.middle.twin", RowRightTwin = "test.window.right.twin";

    /// <summary>A dressing stretched over the width at a quarter of the height; one whose row has parts of its own.</summary>
    public const string Bar = "test.bar", RowCurtain = "test.curtain", RowCurtainLeft = "test.curtain.left", RowCurtainMiddle = "test.curtain.middle",
      RowCurtainRight = "test.curtain.right";

    /// <summary>Seams of <see cref="Other"/> and <see cref="Yard"/>, the same on every surface, and their threshold.</summary>
    public const string OtherSeam = "other.seam", OtherThreshold = "other.seam.threshold";

    /// <summary>A threshold no theme uses: it continues the floors on both sides in their own materials.</summary>
    public const string FloorThreshold = "test.threshold";

    /// <summary>Finishes of <see cref="Other"/> and <see cref="Yard"/>, and the wallpaper of <see cref="Bath"/>.</summary>
    public const string OtherWallpaper = "other.fin.wallpaper", OtherFacade = "other.fin.facade", OtherFloor = "other.fin.floor", OtherCeiling = "other.fin.ceiling",
      OtherUnderside = "other.fin.underside", OtherRoof = "other.fin.roof", OtherMass = "other.fin.mass", Tiles = "test.fin.tiles";

    /// <summary>Clear area and frame of the mirrored doors, meters.</summary>
    public const float LeftDoorWidth = 0.7f, LeftDoorHeight = 1.8f, NarrowJamb = 0.05f, WideJamb = 0.2f, Lintel = 0.1f;

    /// <summary>Clear area of <see cref="WideDoor"/>, meters.</summary>
    public const float WideDoorWidth = 0.8f, WideDoorHeight = 1.7f;

    /// <summary>Tag of everything here that isn't from the debug catalog.</summary>
    private const string Tag = "o.test";

    /// <summary>The catalog as it is without changes.</summary>
    public static readonly ThmCatalog Shared = new Realizer().Create();

    /// <summary>Assets.</summary>
    public Dictionary<string, ThmAsset> Assets { get; } = CreateAssets();

    /// <summary>Default look of <see cref="Main"/>.</summary>
    public ThmDefaults Defaults { get; set; } = CreateDefaults();

    /// <summary>Default look of <see cref="Other"/> and <see cref="Yard"/>.</summary>
    public ThmDefaults OtherDefaults { get; set; } = CreateOtherDefaults();

    /// <summary>Enclosure of <see cref="Main"/> and <see cref="Other"/>.</summary>
    public EnEnclosure MainEnclosure { get; set; } = EnEnclosure.Enclosed;

    /// <inheritdoc cref="MainEnclosure"/>
    public EnEnclosure OtherEnclosure { get; set; } = EnEnclosure.Enclosed;

    /// <summary>Structural rank of <see cref="Other"/>; that of <see cref="Main"/> is 10.</summary>
    public int OtherRank { get; set; }

    /// <summary>Further subthemes of <see cref="Main"/>.</summary>
    public Dictionary<string, ThmSubtheme> MoreSubthemes { get; } = new();

    /// <summary>Further zones of <see cref="Main"/>.</summary>
    public Dictionary<string, ThmZone> MoreZones { get; } = new();

    /// <summary>Further materials with their tags.</summary>
    public Dictionary<string, string[]> MoreMaterials { get; } = new();

    /// <summary>Color sets.</summary>
    public Dictionary<string, IReadOnlyList<ThmColor>> ColorSets { get; } = new();

    /// <summary>Further materials that name a color set, by key.</summary>
    public Dictionary<string, string> ColorSetMaterials { get; } = new();

    /// <summary>Texture sets.</summary>
    public Dictionary<string, ThmTextureSet> TextureSets { get; } = new();

    /// <summary>Further materials that name a texture set, by key.</summary>
    public Dictionary<string, string> TextureSetMaterials { get; } = new();

    /// <summary>Knobs of <see cref="Main"/>.</summary>
    public Dictionary<string, ThmKnob> Knobs { get; } = new();

    /// <summary>Preferences of <see cref="Bath"/>.</summary>
    public ThmContext? BathContext { get; set; }

    /// <summary>Degeneration data.</summary>
    public ThmDegeneration Degeneration { get; set; } = new() { FullDegeneration = 100f };

    /// <summary>Change one asset.</summary>
    public Realizer Change(string key, Func<ThmAsset, ThmAsset> change)
    {
      Assets[key] = change(Assets[key]);
      return this;
    }

    /// <summary>Give assets three more looks beside the base look, all with the same weight.</summary>
    public Realizer AddLooks(EnVariantScope scope, params string[] keys)
    {
      foreach (var key in keys)
        Change(key, asset => asset with { Variants = [new ThmVariant(), new ThmVariant(), new ThmVariant { Tags = ["w.worn"] }], VariantScope = scope });
      return this;
    }

    /// <summary>Change the panels of <see cref="Main"/>'s walls.</summary>
    public Realizer ChangeWalls(Func<ThmPanelSet, ThmPanelSet> change)
    {
      var panels = Defaults.Panels!;
      var kinds = new Dictionary<EnBoundaryKind, ThmPanelSet>(panels.ByKind) { [EnBoundaryKind.Wall] = change(panels.ByKind[EnBoundaryKind.Wall]) };
      Defaults = Defaults with { Panels = panels with { ByKind = kinds } };
      return this;
    }

    /// <summary>The tables.</summary>
    public ThmAssets Tables => new()
    {
      Id = "tests.realizer",
      BoundaryTypes = DebugThemeCatalog.Shared.Assets.BoundaryTypes,
      ColorSets = ColorSets,
      TextureSets = TextureSets,
      Materials = new Dictionary<string, ThmMaterial>(DebugThemeCatalog.Shared.Assets.Materials.Concat(
        new[] { OtherWallpaper, OtherFacade, OtherFloor, OtherCeiling, OtherUnderside, OtherRoof, OtherMass, Tiles }
          .Select(key => new KeyValuePair<string, ThmMaterial>(key, new ThmMaterial { Tags = [Tag] })))
        .Concat(MoreMaterials.Select(pair => new KeyValuePair<string, ThmMaterial>(pair.Key, new ThmMaterial { Tags = pair.Value })))
        .Concat(ColorSetMaterials.Select(pair => new KeyValuePair<string, ThmMaterial>(pair.Key,
          new ThmMaterial { Tags = [Tag], Params = new Dictionary<string, string> { [MaterialColorSets.ColorParameter] = pair.Value } })))
        .Concat(TextureSetMaterials.Select(pair => new KeyValuePair<string, ThmMaterial>(pair.Key,
          new ThmMaterial { Tags = [Tag], Params = new Dictionary<string, string> { [MaterialTextureSets.TextureSetParameter] = pair.Value } })))),
      Assets = Assets,
    };

    /// <summary>The themes.</summary>
    public IReadOnlyList<ThmTheme> Themes =>
    [
      DebugThemeCatalog.Shared.Themes[DebugKeys.Theme],
      Theme(Main, "Main", Defaults, MainEnclosure, rank: 10) with
      {
        Subthemes = new Dictionary<string, ThmSubtheme>(MoreSubthemes) { [Flat] = new() { Name = "Flat" } },
        Zones = new Dictionary<string, ThmZone>(MoreZones)
        {
          [Bath] = new()
          {
            Name = "Bath", Context = BathContext ?? new ThmContext(),
            Defaults = new ThmDefaults { Finishes = new Dictionary<EnSurfaceRole, string> { [EnSurfaceRole.WallInterior] = Tiles } },
          },
          [Balcony] = new() { Name = "Balcony", Enclosure = EnEnclosure.Open },
        },
        Knobs = new Dictionary<string, ThmKnob>(Knobs),
      },
      Theme(Other, "Other", OtherDefaults, OtherEnclosure, OtherRank),
      Theme(Yard, "Yard", OtherDefaults, EnEnclosure.Open, rank: 20),
    ];

    /// <summary>Build the catalog without its checks, so tests may break it.</summary>
    public ThmCatalog Create() => ThmCatalog.CreateUnchecked(Tables, Degeneration, Themes);

    /// <summary>A theme.</summary>
    private static ThmTheme Theme(string key, string name, ThmDefaults defaults, EnEnclosure enclosure, int rank) => new()
    {
      Key = key, Name = name, Description = "For tests.", Builder = "test", Enclosure = enclosure, StructuralRank = rank, Defaults = defaults,
      Assets = [new ThmInclude { Tags = [Tag] }, new ThmInclude { Tags = [DebugKeys.OriginTag] }],
      Materials = [new ThmInclude { Tags = [Tag] }, new ThmInclude { Tags = [DebugKeys.OriginTag] }],
    };

    #region Assets

    /// <summary>The assets.</summary>
    private static Dictionary<string, ThmAsset> CreateAssets()
    {
      const EnThmAxes flat = EnThmAxes.X | EnThmAxes.Z;
      var assets = new Dictionary<string, ThmAsset>(DebugThemeCatalog.Shared.Assets.Assets)
      {
        [Wall] = Panel(EnBoundaryKind.Wall), [Slab] = Panel(EnBoundaryKind.Slab), [Railing] = Panel(EnBoundaryKind.Railing),
        [OtherWall] = Panel(EnBoundaryKind.Wall), [OtherSlab] = Panel(EnBoundaryKind.Slab),
        [Half] = HalfPanel(EnThmAxes.None), [OtherHalf] = HalfPanel(EnThmAxes.None), [Mass] = HalfPanel(EnThmAxes.None),
        [Fill] = HalfPanel(flat), [OtherFill] = HalfPanel(flat),
        [ReliefHalf] = HalfPanel(EnThmAxes.None) with { Relief = 0.05f },
        [OtherSeam] = DebugThemeCatalog.Shared.Assets.Assets[DebugKeys.WallSeam] with { Tags = [Tag] },
        [OtherThreshold] = DebugThemeCatalog.Shared.Assets.Assets[DebugKeys.ThresholdSeam] with { Tags = [Tag] },
        [FloorThreshold] = DebugThemeCatalog.Shared.Assets.Assets[DebugKeys.ThresholdSeam] with { Tags = [Tag], MaterialSlots = DebugMaterials.FromPiece("back", "front") },
        [SecretDoor] = Door(0.6f, 1.6f, new LilInset(0.1f, 0f, 0.1f, 0.05f)) with { Tags = [Tag, "g.secret"] },
        [LeftDoor] = Door(LeftDoorWidth, LeftDoorHeight, new LilInset(NarrowJamb, 0f, WideJamb, Lintel)) with { Mirror = RightDoor },
        [RightDoor] = Door(LeftDoorWidth, LeftDoorHeight, new LilInset(WideJamb, 0f, NarrowJamb, Lintel)) with { Mirror = LeftDoor },
        [WideDoor] = Door(WideDoorWidth, WideDoorHeight, new LilInset(Lintel, 0f, Lintel, Lintel)) with
        {
          Components =
          [
            new ThmOpeningComponent
            {
              Asset = WideLining, Place = EnOpeningPlace.Through, Closes = EnOpeningEdges.MinU | EnOpeningEdges.MaxU | EnOpeningEdges.MaxV,
            },
            new ThmOpeningComponent { Asset = WideLeaf, Place = EnOpeningPlace.Middle, Anchor = Vector2.Zero, Moves = true },
          ],
        },
        [WideLining] = Part(null, EnThmAxes.Y), [WideLeaf] = Part(0.04f, EnThmAxes.None),
        [RowWindow] = Window() with { Parts = new ThmOpeningParts { Left = RowLeft, Middle = RowMiddle, Right = RowRight } },
        [RowLeft] = Window() with { Mirror = RowLeftTwin }, [RowMiddle] = Window() with { Mirror = RowMiddleTwin }, [RowRight] = Window() with { Mirror = RowRightTwin },
        [RowLeftTwin] = Window(), [RowMiddleTwin] = Window(), [RowRightTwin] = Window(),
        [Bar] = Dressing(EnThmAxes.X, EnOpeningKind.Doorway) with
        {
          Box = new(new Vector3(-0.5f, 0f, 0f), new Vector3(1.5f, 0.05f, 0.1f)), Anchor = new Vector2(0.9f, 0.25f),
        },
        [RowCurtain] = Dressing(flat, EnOpeningKind.Window) with
        {
          Parts = new ThmOpeningParts { Left = RowCurtainLeft, Middle = RowCurtainMiddle, Right = RowCurtainRight },
        },
        [RowCurtainLeft] = Dressing(flat, EnOpeningKind.Window), [RowCurtainMiddle] = Dressing(flat, EnOpeningKind.Window),
        [RowCurtainRight] = Dressing(flat, EnOpeningKind.Window),
      };
      return assets;
    }

    /// <summary>A two-sided panel for a boundary kind.</summary>
    private static ThmAsset Panel(EnBoundaryKind kind) => new()
    {
      Kind = EnThmAssetKind.Panel, Tags = [Tag], Stretch = EnThmAxes.Y, Fits = new ThmFits { BoundaryKinds = [kind] },
      MaterialSlots = DebugMaterials.FromPiece("back", "front"),
    };

    /// <summary>A half panel for walls and slabs.</summary>
    private static ThmAsset HalfPanel(EnThmAxes stretch) => new()
    {
      Kind = EnThmAssetKind.HalfPanel, Tags = [Tag], Stretch = stretch, MaterialSlots = DebugMaterials.FromPiece("front"),
      Fits = new ThmFits { BoundaryKinds = [EnBoundaryKind.Wall, EnBoundaryKind.Slab] },
    };

    /// <summary>A door frame in the middle of the wall.</summary>
    private static ThmAsset Door(float width, float height, LilInset frame) => new()
    {
      Kind = EnThmAssetKind.Opening, Tags = [Tag], Fits = InWalls(EnOpeningKind.Doorway), Clear = new ThmClear(width, height), Frame = frame,
      Depth = 0.08f, Place = EnOpeningPlace.Middle, MaterialSlots = DebugMaterials.Fixed(DebugMaterials.DoorFrame),
    };

    /// <summary>A window with a frame of 5 cm all round.</summary>
    private static ThmAsset Window() => new()
    {
      Kind = EnThmAssetKind.Opening, Tags = [Tag], Fits = InWalls(EnOpeningKind.Window), Clear = new ThmClear(0.9f, 0.9f),
      Frame = new LilInset(0.05f, 0.05f, 0.05f, 0.05f), Depth = 0.08f, Place = EnOpeningPlace.Middle,
      MaterialSlots = DebugMaterials.Fixed(DebugMaterials.WindowFrame),
    };

    /// <summary>A component of an opening.</summary>
    private static ThmAsset Part(float? depth, EnThmAxes stretch) => new()
    {
      Kind = EnThmAssetKind.OpeningPart, Tags = [Tag], Depth = depth, Stretch = stretch, MaterialSlots = DebugMaterials.Fixed(DebugMaterials.DoorFrame),
    };

    /// <summary>A dressing.</summary>
    private static ThmAsset Dressing(EnThmAxes stretch, EnOpeningKind kind) => new()
    {
      Kind = EnThmAssetKind.Dressing, Tags = [Tag], Stretch = stretch, Fits = new ThmFits { Dresses = [kind] },
      MaterialSlots = DebugMaterials.Fixed(DebugMaterials.Curtain),
    };

    /// <summary>An opening kind in walls.</summary>
    private static ThmFits InWalls(EnOpeningKind kind) => new()
    {
      Openings = new Dictionary<EnOpeningKind, IReadOnlyList<EnBoundaryKind>> { [kind] = [EnBoundaryKind.Wall] },
    };

    #endregion

    #region Defaults

    /// <summary>The debug theme's look, with own panels by boundary kind, and a door for secret passages.</summary>
    private static ThmDefaults CreateDefaults()
    {
      var debug = DebugThemeCatalog.Shared.Themes[DebugKeys.Theme].Defaults!;
      return debug with
      {
        Panels = Panels(Wall, Slab, Half, Fill), Mass = Mass,
        SecretOpenings = new Dictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>>
        {
          [EnOpeningKind.Doorway] = new Dictionary<EnBoundaryRole, string>
          {
            [EnBoundaryRole.InteriorWall] = SecretDoor, [EnBoundaryRole.ExteriorWall] = SecretDoor,
          },
        },
      };
    }

    /// <summary>The same with other panels, finishes and seams.</summary>
    private static ThmDefaults CreateOtherDefaults() => CreateDefaults() with
    {
      Panels = Panels(OtherWall, OtherSlab, OtherHalf, OtherFill),
      Seams = new ThmSeamDefaults { Floor = OtherSeam, Wall = OtherSeam, Ceiling = OtherSeam, Threshold = OtherThreshold },
      Finishes = new Dictionary<EnSurfaceRole, string>
      {
        [EnSurfaceRole.WallInterior] = OtherWallpaper, [EnSurfaceRole.WallExterior] = OtherFacade, [EnSurfaceRole.Floor] = OtherFloor,
        [EnSurfaceRole.Ceiling] = OtherCeiling, [EnSurfaceRole.Roof] = OtherRoof, [EnSurfaceRole.Underside] = OtherUnderside,
        [EnSurfaceRole.Railing] = DebugKeys.RailingFinish, [EnSurfaceRole.Mass] = OtherMass,
      },
    };

    /// <summary>Panels by boundary kind.</summary>
    private static ThmPanelDefaults Panels(string wall, string slab, string half, string fill) => new()
    {
      ByKind = new Dictionary<EnBoundaryKind, ThmPanelSet>
      {
        [EnBoundaryKind.Wall] = new() { TwoSided = wall, Half = half, Fill = fill },
        [EnBoundaryKind.Slab] = new() { TwoSided = slab, Half = half, Fill = fill },
        [EnBoundaryKind.Railing] = new() { TwoSided = Railing },
      },
    };

    #endregion
  }
}
