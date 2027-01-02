using System.Numerics;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Helpers;

internal static partial class TestCatalogs
{
  /// <summary>
  /// Parts of a small catalog that makes sense: every kind of asset, a theme <c>home</c> with subthemes, zones and a knob, and
  /// an open theme <c>yard</c>. It has no issues at all, warnings included. Tests change one thing in it and see what is reported.
  /// </summary>
  internal sealed class Valid
  {
    /// <summary>Id of the catalog.</summary>
    public string Id { get; set; } = "tests.valid";

    /// <summary>Technical facts, with a budget for a tag that nothing has.</summary>
    public ThmCatalogMeta? Meta { get; set; } = new() { TextureRes = 1, TriangleBudget = new Dictionary<string, int> { ["t.unused"] = 1 } };

    /// <summary>Boundary types.</summary>
    public Dictionary<string, ThmBoundaryType> BoundaryTypes { get; } = new()
    {
      ["wall.inner"] = new() { Kind = EnBoundaryKind.Wall, Flags = Opaque, Thickness = 0.15f },
      ["wall.outer"] = new() { Kind = EnBoundaryKind.Wall, Flags = Opaque, Thickness = 0.3f },
      ["wall.glass"] = new() { Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.02f },
      ["slab.floor"] = new() { Kind = EnBoundaryKind.Slab, Flags = Opaque, Thickness = 0.2f },
      ["railing"] = new() { Kind = EnBoundaryKind.Railing, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.05f },
    };

    /// <summary>Color sets.</summary>
    public Dictionary<string, IReadOnlyList<ThmColor>> ColorSets { get; } = new()
    {
      ["towels"] = [new ThmColor { Color = "#A0b0C0", Weight = 2f }, new ThmColor { Color = "#405060" }],
    };

    /// <summary>Texture sets.</summary>
    public Dictionary<string, ThmTextureSet> TextureSets { get; } = new()
    {
      ["label"] = new()
      {
        Image = new ThmPixelSize(64, 32), Size = new Vector2(0.1f, 0.1f),
        Textures = [new ThmTexture { Rect = new ThmPixelRect(0, 0, 32, 32), Weight = 2f }, new ThmTexture { Rect = new ThmPixelRect(32, 0, 32, 32) }],
      },
    };

    /// <summary>Wear sets.</summary>
    public Dictionary<string, ThmWearSet> WearSets { get; } = new()
    {
      ["threadbare"] = new()
      {
        TextureSize = 64, Repeat = 0.5f, Loss = new ThmWearLoss { Share = 0.4f, Depth = 0.001f, Color = "#6B5f4E" },
        Deposit = new ThmWearDeposit { Share = 0.6f, Opacity = 0.5f }, Age = new ThmWearAge { Roughness = 0.1f },
      },
    };

    /// <summary>Materials.</summary>
    public Dictionary<string, ThmMaterial> Materials { get; } = new()
    {
      ["paint.white"] = new() { Tags = ["t.paint"] },
      ["paint.red"] = new() { Tags = ["t.paint", "c.old"] },
      ["paint.neon"] = new() { Tags = ["t.paint", "c.modern"] },
      ["wood"] = new() { Tags = ["t.wood"] },
      ["terry"] = new() { Tags = ["t.cloth"], Params = new Dictionary<string, string> { ["color"] = "towels" } },
      ["paper"] = new() { Tags = ["t.paper"], Params = new Dictionary<string, string> { ["textureSet"] = "label" } },
      ["rug"] = new() { Params = new Dictionary<string, string> { ["wear"] = "threadbare" } },
    };

    /// <summary>Assets.</summary>
    public Dictionary<string, ThmAsset> Assets { get; } = CreateAssets();

    /// <summary>Degeneration data.</summary>
    public ThmDegeneration Degeneration { get; set; } = new()
    {
      Context = new ThmContext { Prefer = new Dictionary<string, float> { ["w.worn"] = 3f } },
      ComponentMismatch = 0.1f,
      Assets = [new ThmDegenerationInclude { Tags = ["t.rubble"], MinDegeneration = 100f, Themes = ["home"] }],
      Materials = [new ThmDegenerationInclude { Keys = ["paint.red"], MinDegeneration = 50f, MaxDegeneration = 150f }],
    };

    /// <summary>Themes: <c>home</c>, then <c>yard</c>.</summary>
    public List<ThmTheme> Themes { get; } = [CreateHome(), CreateYard()];

    /// <summary>The theme <c>home</c>.</summary>
    public ThmTheme Home
    {
      get => Themes[0];
      set => Themes[0] = value;
    }

    /// <summary>The theme's own defaults.</summary>
    public ThmDefaults HomeDefaults
    {
      get => Home.Defaults!;
      set => Home = Home with { Defaults = value };
    }

    /// <summary>The shared tables.</summary>
    public ThmAssets Tables => new()
    {
      Id = Id, Meta = Meta, BoundaryTypes = BoundaryTypes, ColorSets = ColorSets, TextureSets = TextureSets, WearSets = WearSets,
      Materials = Materials, Assets = Assets,
    };

    /// <summary>Change one asset.</summary>
    public void Asset(string key, Func<ThmAsset, ThmAsset> change) => Assets[key] = change(Assets[key]);

    /// <summary>Change the subtheme <c>flat</c>.</summary>
    public void Flat(Func<ThmSubtheme, ThmSubtheme> change) =>
      Home = Home with { Subthemes = new Dictionary<string, ThmSubtheme>(Home.Subthemes) { ["flat"] = change(Home.Subthemes["flat"]) } };

    /// <summary>Change the zone <c>bath</c>.</summary>
    public void Bath(Func<ThmZone, ThmZone> change) =>
      Home = Home with { Zones = new Dictionary<string, ThmZone>(Home.Zones) { ["bath"] = change(Home.Zones["bath"]) } };

    /// <summary>Change the value <c>old</c> of the knob <c>era</c>.</summary>
    public void Old(Func<ThmKnobValue, ThmKnobValue> change)
    {
      var era = Home.Knobs["era"];
      var values = new Dictionary<string, ThmKnobValue>(era.Values) { ["old"] = change(era.Values["old"]) };
      Home = Home with { Knobs = new Dictionary<string, ThmKnob>(Home.Knobs) { ["era"] = era with { Values = values } } };
    }

    /// <summary>Check the parts.</summary>
    public LilResult Validate() => ThemeCatalogValidation.Validate(Tables, Degeneration, Themes);

    /// <summary>Build the catalog, with its checks.</summary>
    public ThmCatalog Create() => ThmCatalog.Create(Tables, Degeneration, Themes);

    /// <summary>Flags of an ordinary wall or slab.</summary>
    private const EnBoundaryFlags Opaque = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;

    #region Assets

    /// <summary>The assets.</summary>
    private static Dictionary<string, ThmAsset> CreateAssets() => new()
    {
      ["sofa"] = new()
      {
        Kind = EnThmAssetKind.Entity, Tags = ["t.seat", "c.modern"], Occupancy = EnOccupancy.Body, Mount = EnThmMount.Floor,
        Box = new(new Vector3(-1f, 0f, 0f), new Vector3(1f, 0.8f, 0.9f)),
        MaterialSlots = [new ThmMaterialSlot { Slot = "body", Material = "wood" }],
        Variants = [new ThmVariant { Tags = ["w.worn"], Materials = new Dictionary<string, string> { ["body"] = "paint.red" } }],
        Clearance = [new ThmClearance { Box = new(new Vector3(-0.8f, 0.8f, 0.1f), new Vector3(0.8f, 1.5f, 1.8f)) }],
      },
      ["sofa.old"] = Box("t.seat", "c.old"),
      ["sofa.old.back"] = Box("t.seat", "c.old") with { VersionOf = "sofa.old", NeedsWalls = EnThmSides.YMinus },
      ["sofa.old.corner"] = Box("t.seat", "c.old") with { VersionOf = "sofa.old", NeedsWalls = EnThmSides.YMinus | EnThmSides.XMinus },
      ["shelf"] = Box("t.storage") with
      {
        InnerBox = new(new Vector3(-0.4f, 0f, 0f), new Vector3(0.4f, 0.4f, 1f)),
        MapCollisions = [new(new Vector3(-0.6f, 0f, 0f), new Vector3(0.6f, 0.7f, 1.3f)), new(new Vector3(0f, 0f, 0f), new Vector3(0.1f, 0.1f, 0.1f), true)],
        Surfaces = [new ThmSurface { Min = new Vector3(-0.4f, 0f, 1f), Max = new Vector3(0.4f, 0.4f, 1f) }],
        Holds = [new ThmHold { Position = new Vector3(0.5f, 0.2f, 0.9f), Takes = "t.towel" }],
        MovingParts =
        [
          new ThmMovingPart { Asset = "shelf.drawer", Position = new Vector3(0f, 0.4f, 0.1f), Slide = new Vector3(0f, 0.3f, 0f) },
          new ThmMovingPart { Asset = "shelf.door", Position = new Vector3(-0.5f, 0.4f, 0.4f), OpenAngle = 110f },
        ],
      },
      ["shelf.drawer"] = new() { Kind = EnThmAssetKind.EntityPart, Box = new(new Vector3(-0.5f, -0.4f, 0f), new Vector3(0.5f, 0f, 0.2f)) },
      ["shelf.door"] = new() { Kind = EnThmAssetKind.EntityPart, Box = new(new Vector3(0f, -0.02f, 0f), new Vector3(0.5f, 0f, 0.6f)) },
      ["book"] = Box("t.book") with
      {
        RestFaces = EnRestFaces.Bottom | EnRestFaces.XMinus,
        Surfaces = [new ThmSurface { Min = new Vector3(0.5f, 0f, 0f), Max = new Vector3(0.5f, 0.4f, 1f), Face = EnRestFaces.XMinus }],
      },
      ["vase"] = Box("t.vase", "t.tabletop"),
      ["towel"] = Box("t.towel"),
      ["rubble"] = Box("t.rubble"),
      ["lamp"] = Box("t.lamp") with
      {
        Light = new ThmLight { Kind = EnThmLightKind.Spot, Color = "#ffEE00", Range = 4f, Direction = -Vector3.UnitZ, Angle = 60f },
      },
      ["start"] = new() { Kind = EnThmAssetKind.Entity, Tags = ["g.poi.start"], Box = new(Vector3.Zero, Vector3.Zero )},
      ["panel"] = new()
      {
        Kind = EnThmAssetKind.Panel, Stretch = EnThmAxes.Y, Fits = new ThmFits { BoundaryKinds = [EnBoundaryKind.Wall, EnBoundaryKind.Slab] },
        MaterialSlots = PieceSlots(2),
      },
      ["pane"] = new()
      {
        Kind = EnThmAssetKind.Panel, Stretch = EnThmAxes.Y,
        Fits = new ThmFits { BoundaryTypes = ["wall.glass"], BoundaryKinds = [EnBoundaryKind.Railing] },
      },
      ["half"] = new()
      {
        Kind = EnThmAssetKind.HalfPanel, Relief = 0.02f, Fits = new ThmFits { BoundaryKinds = [EnBoundaryKind.Wall, EnBoundaryKind.Slab] },
        MaterialSlots = PieceSlots(1),
      },
      ["fill"] = new()
      {
        Kind = EnThmAssetKind.HalfPanel, Stretch = EnThmAxes.X | EnThmAxes.Z,
        Fits = new ThmFits { BoundaryKinds = [EnBoundaryKind.Wall, EnBoundaryKind.Slab] }, MaterialSlots = PieceSlots(1),
      },
      ["mass"] = new() { Kind = EnThmAssetKind.HalfPanel, MaterialSlots = PieceSlots(1) },
      ["filler"] = new() { Kind = EnThmAssetKind.Filler, Stretch = EnThmAxes.X | EnThmAxes.Y | EnThmAxes.Z, MaterialSlots = PieceSlots(3) },
      ["seam"] = new() { Kind = EnThmAssetKind.Seam, MaterialSlots = PieceSlots(2) },
      ["threshold"] = new() { Kind = EnThmAssetKind.Seam, MaterialSlots = PieceSlots(2), Stretch = EnThmAxes.X | EnThmAxes.Y | EnThmAxes.Z },
      ["stairs"] = new()
      {
        Kind = EnThmAssetKind.Feature, Stretch = EnThmAxes.X, Box = new(Vector3.Zero, new Vector3(1f, 3f, 3f)),
        Fits = new ThmFits { FeatureKinds = [EnFeatureKind.Stairs], Shapes = [EnFeatureShape.Straight] },
      },
      ["ladder"] = new()
      {
        Kind = EnThmAssetKind.Feature, Stretch = EnThmAxes.Z, Box = new(Vector3.Zero, new Vector3(0.5f, 0.1f, 3f)),
        Fits = new ThmFits { FeatureKinds = [EnFeatureKind.Ladder] },
      },
      ["door"] = Door(new LilInset(0.1f, 0f, 0.12f, 0.1f)) with { Mirror = "door.mirrored" },
      ["door.mirrored"] = Door(new LilInset(0.12f, 0f, 0.1f, 0.1f)) with { Mirror = "door" },
      ["door.secret"] = Door(new LilInset(0f, 0f, 0f, 0f)) with { Tags = ["t.door", "g.secret"] },
      ["door.back"] = new() { Kind = EnThmAssetKind.OpeningPart, Depth = 0.02f },
      ["door.lining"] = new() { Kind = EnThmAssetKind.OpeningPart, Stretch = EnThmAxes.Y },
      ["door.leaf"] = new()
      {
        Kind = EnThmAssetKind.OpeningPart, Depth = 0.04f, MaterialSlots = [new ThmMaterialSlot { Slot = "wood", Material = "wood" }],
        Variants = [new ThmVariant { Materials = new Dictionary<string, string> { ["wood"] = "paint.red" } }],
      },
      ["window"] = Window() with { Parts = new ThmOpeningParts { Left = "window.side", Middle = "window.middle", Right = "window.side" } },
      ["window.side"] = Window(),
      ["window.middle"] = Window() with { Frame = new LilInset(0f, 0.05f, 0f, 0.05f) },
      ["curtain"] = new()
      {
        Kind = EnThmAssetKind.Dressing, Stretch = EnThmAxes.X | EnThmAxes.Z, Fits = new ThmFits { Dresses = [EnOpeningKind.Window] },
      },
      ["sign"] = new() { Kind = EnThmAssetKind.Dressing, Anchor = new Vector2(0.5f, 1f), Fits = new ThmFits { Dresses = [EnOpeningKind.Doorway] } },
    };

    /// <summary>A piece of furniture 1 m wide, 0.4 m deep and 1 m high.</summary>
    private static ThmAsset Box(params string[] tags) => new()
    {
      Kind = EnThmAssetKind.Entity, Tags = tags, Occupancy = EnOccupancy.Body, Box = new(new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0.4f, 1f)),
    };

    /// <summary>A door with a back face, a lining and a leaf.</summary>
    private static ThmAsset Door(LilInset frame) => new()
    {
      Kind = EnThmAssetKind.Opening, Tags = ["t.door"], Fits = Fitting(EnOpeningKind.Doorway), Clear = new ThmClear(0.8f, 2f), Frame = frame,
      FrameProtrusion = 0.02f, Depth = 0.02f, Place = EnOpeningPlace.Front, OpeningClearance = new ThmOpeningClearance { Front = 0.9f, Back = 0.9f },
      MaterialSlots = [new ThmMaterialSlot { Slot = "wood", Material = "wood" }],
      Variants = [new ThmVariant { Materials = new Dictionary<string, string> { ["wood"] = "paint.red" } }],
      Components =
      [
        new ThmOpeningComponent { Asset = "door.back", Place = EnOpeningPlace.Back },
        new ThmOpeningComponent { Asset = "door.lining", Place = EnOpeningPlace.Through, Closes = EnOpeningEdges.MinU | EnOpeningEdges.MaxU | EnOpeningEdges.MaxV },
        new ThmOpeningComponent { Asset = "door.leaf", Place = EnOpeningPlace.Front, Anchor = Vector2.Zero, Moves = true },
      ],
    };

    /// <summary>A window.</summary>
    private static ThmAsset Window() => new()
    {
      Kind = EnThmAssetKind.Opening, Fits = Fitting(EnOpeningKind.Window), Clear = new ThmClear(0.9f, 0.9f), Frame = new LilInset(0.05f, 0.05f, 0.05f, 0.05f),
      FrameProtrusion = 0.02f, Depth = 0.07f,
    };

    /// <summary>What an opening of one kind in walls fits.</summary>
    public static ThmFits Fitting(EnOpeningKind kind, params EnBoundaryKind[] boundaries) => new()
    {
      Openings = new Dictionary<EnOpeningKind, IReadOnlyList<EnBoundaryKind>> { [kind] = boundaries.Length > 0 ? boundaries : [EnBoundaryKind.Wall] },
    };

    /// <summary>Slots that read the first materials of the piece.</summary>
    private static ThmMaterialSlot[] PieceSlots(int count) =>
      Enumerable.Range(0, count).Select(index => new ThmMaterialSlot { Slot = $"side{index}", From = EnThmMaterialSource.Piece, Index = index }).ToArray();

    #endregion

    #region Themes

    /// <summary>The theme with everything.</summary>
    private static ThmTheme CreateHome() => new()
    {
      Key = "home",
      Name = "Home",
      Builder = "home.flat",
      Context = new ThmContext { Prefer = new Dictionary<string, float> { ["c.modern"] = 2f } },
      Defaults = CreateDefaults(),
      Assets =
      [
        new ThmInclude { Tags = ["t.seat"] },
        new ThmInclude { Keys = ["start", "vase"], Tags = ["t.storage"], Exclude = ["c.old"] },
        new ThmInclude { Tags = ["t.rubble"], MinDegeneration = 80f, MaxDegeneration = 120f, Zones = ["bath"], Subthemes = ["flat"] },
      ],
      Materials = [new ThmInclude { Tags = ["t.paint"] }],
      Subthemes = new Dictionary<string, ThmSubtheme>
      {
        ["flat"] = new() { Zones = ["bath"], Graph = new ThmSubthemeGraph { NodesMin = 1, NodesMax = 4 } },
        ["villa"] = new() { Rank = 1, Builder = "home.villa", Graph = new ThmSubthemeGraph { NodesMin = 3 } },
      },
      Zones = new Dictionary<string, ThmZone>
      {
        ["bath"] = new()
        {
          Graph = new ThmZoneGraph { PoiKinds = [EnPoiType.Goal] },
          Defaults = new ThmDefaults { Finishes = new Dictionary<EnSurfaceRole, string> { [EnSurfaceRole.Floor] = "wood" } },
        },
        ["balcony"] = new() { Enclosure = EnEnclosure.Attached },
      },
      Knobs = new Dictionary<string, ThmKnob>
      {
        ["era"] = new()
        {
          Default = "modern",
          Values = new Dictionary<string, ThmKnobValue>
          {
            ["modern"] = new(),
            ["old"] = new()
            {
              Weight = 0.5f,
              Exclude = ["c.modern"],
              Defaults = new ThmDefaults { Finishes = new Dictionary<EnSurfaceRole, string> { [EnSurfaceRole.WallInterior] = "paint.red" } },
            },
          },
        },
      },
    };

    /// <summary>An open theme, without what only the inside of a building has.</summary>
    private static ThmTheme CreateYard()
    {
      var defaults = CreateDefaults();
      return new ThmTheme
      {
        Key = "yard",
        Builder = "yard",
        Weight = 0f,
        Enclosure = EnEnclosure.Open,
        Defaults = defaults with
        {
          Finishes = Without(defaults.Finishes, EnSurfaceRole.WallInterior, EnSurfaceRole.Ceiling),
          BoundaryTypes = Without(defaults.BoundaryTypes, EnBoundaryRole.InteriorWall, EnBoundaryRole.RoofSlab),
        },
      };
    }

    /// <summary>A complete default look.</summary>
    private static ThmDefaults CreateDefaults() => new()
    {
      Finishes = Enum.GetValues<EnSurfaceRole>().ToDictionary(role => role, _ => "paint.white"),
      BoundaryTypes = new Dictionary<EnBoundaryRole, string>
      {
        [EnBoundaryRole.InteriorWall] = "wall.inner", [EnBoundaryRole.ExteriorWall] = "wall.outer", [EnBoundaryRole.FloorSlab] = "slab.floor",
        [EnBoundaryRole.RoofSlab] = "slab.floor", [EnBoundaryRole.Railing] = "railing",
      },
      Panels = new ThmPanelDefaults
      {
        ByType = new Dictionary<string, ThmPanelSet> { ["wall.glass"] = new() { TwoSided = "pane" } },
        ByKind = new Dictionary<EnBoundaryKind, ThmPanelSet>
        {
          [EnBoundaryKind.Wall] = new() { TwoSided = "panel", Half = "half", Fill = "fill" },
          [EnBoundaryKind.Slab] = new() { Half = "half", Fill = "fill" },
          [EnBoundaryKind.Railing] = new() { TwoSided = "pane" },
        },
      },
      Mass = "mass",
      Openings = Openings((EnOpeningKind.Doorway, "door"), (EnOpeningKind.Window, "window")),
      SecretOpenings = Openings((EnOpeningKind.Doorway, "door.secret")),
      Filler = "filler",
      Seams = new ThmSeamDefaults { Floor = "seam", Threshold = "threshold" },
      Features = new ThmFeatureDefaults
      {
        ByShape = new Dictionary<EnFeatureShape, string> { [EnFeatureShape.Straight] = "stairs" },
        ByKind = new Dictionary<EnFeatureKind, string> { [EnFeatureKind.Ladder] = "ladder" },
      },
    };

    /// <summary>Default openings in exterior walls.</summary>
    public static IReadOnlyDictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>> Openings(params (EnOpeningKind Kind, string Key)[] entries) =>
      entries.ToDictionary(entry => entry.Kind,
        entry => (IReadOnlyDictionary<EnBoundaryRole, string>)new Dictionary<EnBoundaryRole, string> { [EnBoundaryRole.ExteriorWall] = entry.Key });

    /// <summary>A copy of a dictionary without some keys.</summary>
    public static Dictionary<TKey, T> Without<TKey, T>(IReadOnlyDictionary<TKey, T> source, params TKey[] keys) where TKey : notnull =>
      source.Where(entry => !keys.Contains(entry.Key)).ToDictionary(entry => entry.Key, entry => entry.Value);

    /// <summary>A copy of a dictionary with one entry set.</summary>
    public static Dictionary<TKey, T> With<TKey, T>(IReadOnlyDictionary<TKey, T> source, TKey key, T value) where TKey : notnull =>
      new(source) { [key] = value };

    #endregion
  }
}
