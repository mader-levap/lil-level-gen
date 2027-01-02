using System.Collections;
using System.Numerics;
using System.Reflection;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Hand-made theme data with every field set to something other than its default, for tests of copying and serialization.
/// It is not meaningful: an asset has the fields of every kind at once. All its collections are plain mutable ones, so
/// tests can change them. Every dictionary has two entries or more.
/// </summary>
internal static partial class TestCatalogs
{
  #region Data

  /// <summary>Shared tables with every field set.</summary>
  /// <param name="reversed">Whether dictionaries are filled in the opposite order; the data is the same.</param>
  /// <returns>New data.</returns>
  public static ThmAssets Assets(bool reversed = false) => new()
  {
    Id = "tests.all",
    Description = "Assets for tests.",
    Meta = new ThmCatalogMeta { TextureRes = 128, TriangleBudget = Map(reversed, ("t.lamp", 300), ("t.door", 1000)) },
    BoundaryTypes = Map(reversed,
      ("wall.a", new ThmBoundaryType { Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.Mountable, Thickness = 0.12f }),
      ("Wall.b", new ThmBoundaryType { Kind = EnBoundaryKind.Railing, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.05f })),
    ColorSets = Map<string, IReadOnlyList<ThmColor>>(reversed,
      ("cloth", List(new ThmColor { Color = "#a0B0c0", Weight = 2.5f }, new ThmColor { Color = "#FFFFFF", Weight = 0.5f })),
      ("Towel", List(new ThmColor()))),
    TextureSets = Map(reversed,
      ("label", new ThmTextureSet
      {
        Image = new ThmPixelSize(512, 256), Size = new Vector2(0.06f, 0.08f),
        Textures = List(new ThmTexture { Rect = new ThmPixelRect(8, 16, 120, 160), Weight = 2.5f, Description = "A lemon." }, new ThmTexture()),
      }),
      ("Poster", new ThmTextureSet())),
    WearSets = Map(reversed,
      ("Cracks", new ThmWearSet()),
      ("dust", new ThmWearSet
      {
        Description = "Dust in the corners.", TextureSize = 256, Repeat = 0.5f, CorruptionFollowsImage = true,
        Loss = new ThmWearLoss { Start = 0.1f, Share = 0.2f, Depth = -0.003f, Color = "#a0B0c0", OwnColor = 0.4f },
        Deposit = new ThmWearDeposit { Start = 0.05f, Share = 0.6f, Softness = 0.7f, Opacity = 0.8f, Color = "#102030", Roughness = 0.9f },
        Age = new ThmWearAge { Color = "#F0E0D0", Roughness = 0.25f },
      })),
    Materials = Map(reversed,
      ("paint.b", new ThmMaterial { Description = "Flat paint.", Tags = List("t.paint", "c.cheap"), Params = Map(reversed, ("texture", "paint_b"), ("color", "#102030")) }),
      ("paint.a", new ThmMaterial()),
      ("terry", new ThmMaterial { Params = Map(reversed, ("repeat", "0.5"), ("color", "cloth"), ("textureSet", "label"), ("wear", "dust")) })),
    Assets = Map(reversed, ("test.full", FullAsset(reversed)), ("test.empty", new ThmAsset())),
  };

  /// <summary>Degeneration data with every field set.</summary>
  /// <param name="reversed">Whether dictionaries are filled in the opposite order; the data is the same.</param>
  /// <returns>New data.</returns>
  public static ThmDegeneration Degeneration(bool reversed = false) => new()
  {
    StartDegeneration = 10f,
    FullDegeneration = 150f,
    Context = Context(reversed),
    ComponentMismatch = 0.25f,
    StartCorruption = 30f,
    FullCorruption = 120f,
    Assets = List(DegenerationInclude("x.asset")),
    Materials = List(DegenerationInclude("x.material")),
  };

  /// <summary>A theme with every field set.</summary>
  /// <param name="reversed">Whether dictionaries are filled in the opposite order; the data is the same.</param>
  /// <param name="key">Key of the theme.</param>
  /// <returns>New data.</returns>
  public static ThmTheme Theme(bool reversed = false, string key = "test") => new()
  {
    Key = key,
    Name = "Test",
    Description = "A theme for tests.",
    Weight = 2f,
    Enclosure = EnEnclosure.Attached,
    StructuralRank = 10,
    Builder = "test.builder",
    Context = Context(reversed),
    Defaults = Defaults(reversed),
    Assets = List(Include("test.full")),
    Materials = List(Include("paint.a")),
    Subthemes = Map(reversed,
      ("small", new ThmSubtheme
      {
        Name = "Small",
        Enclosure = EnEnclosure.Attached,
        Rank = 1,
        Weight = 3f,
        Context = Context(reversed),
        Defaults = Defaults(reversed),
        Zones = List("bath", "hall"),
        Graph = new ThmSubthemeGraph { NodesMin = 2, NodesMax = 9 },
        Builder = "test.small",
      }),
      ("big", new ThmSubtheme())),
    Zones = Map(reversed,
      ("hall", new ThmZone
      {
        Name = "Hall",
        Enclosure = EnEnclosure.Attached,
        Rank = 2,
        Context = Context(reversed),
        Defaults = Defaults(reversed),
        Graph = new ThmZoneGraph
        {
          PoiKinds = List(EnPoiType.Goal, EnPoiType.Exit),
          Secret = true,
        },
      }),
      ("bath", new ThmZone())),
    Knobs = Map(reversed,
      ("era", new ThmKnob
      {
        Default = "new",
        Values = Map(reversed,
          ("old", new ThmKnobValue { Weight = 0.5f, Context = Context(reversed), Defaults = Defaults(reversed), Exclude = List("t.new") }),
          ("new", new ThmKnobValue())),
      }),
      ("class", new ThmKnob())),
  };

  /// <summary>An unchecked catalog of the data above, with the themes <c>test</c> and <c>other</c>.</summary>
  /// <param name="reversed">Whether dictionaries and themes come in the opposite order; the data is the same.</param>
  /// <returns>New catalog.</returns>
  public static ThmCatalog Catalog(bool reversed = false)
  {
    var themes = List(Theme(reversed), Theme(reversed, "other"));
    if (reversed) themes.Reverse();
    return ThmCatalog.CreateUnchecked(Assets(reversed), Degeneration(reversed), themes);
  }

  /// <summary>An asset with the fields of every kind.</summary>
  private static ThmAsset FullAsset(bool reversed) => new()
  {
    Kind = EnThmAssetKind.Opening,
    Description = "An old door.",
    TopDown = "rect 0 0 1 1",
    Meta = new ThmAssetMeta { Triangles = 500, TextureSize = new ThmPixelSize(256, 128) },
    Tags = List("t.door", "c.old"),
    Box = new(new Vector3(-0.5f, 0.1f, 0.2f), new Vector3(0.5f, 0.4f, 2.1f)),
    Stretch = EnThmAxes.X | EnThmAxes.Z,
    MaterialSlots = List(
      new ThmMaterialSlot { Slot = "body", From = EnThmMaterialSource.Piece, Material = "paint.a", Index = 2 },
      new ThmMaterialSlot { Slot = "trim", Material = "paint.b" }),
    Variants = List(new ThmVariant { Weight = 0f, Tags = List("w.worn"), Materials = Map(reversed, ("trim", "paint.a"), ("body", "paint.b")) }),
    VariantScope = EnVariantScope.Piece,
    Light = new ThmLight
    {
      Kind = EnThmLightKind.Spot,
      Color = "#FFEEDD",
      Intensity = 2.5f,
      Range = 4f,
      Offset = new Vector3(0f, 0.1f, 1.5f),
      Direction = new Vector3(0f, 0f, -1f),
      Angle = 45f,
      Profile = List(1f, 0.5f, 0f),
    },
    Model = "props/test",
    Occupancy = EnOccupancy.Body | EnOccupancy.Surface,
    InnerBox = new(new Vector3(-0.4f, 0.15f, 0.3f), new Vector3(0.4f, 0.35f, 2f)),
    MapCollisions = List(new LilMapCollision(new Vector3(-0.7f, 0f, 0f), new Vector3(0.7f, 0.6f, 2.4f), true)),
    Surfaces = List(new ThmSurface { Min = new Vector3(-0.3f, 0.2f, 1f), Max = new Vector3(0.3f, 0.3f, 1.1f), Face = EnRestFaces.Top, AllowPoi = false }),
    Holds = List(new ThmHold { Position = new Vector3(0.1f, 0.2f, 0.3f), Takes = "t.held" }),
    RestFaces = EnRestFaces.Bottom | EnRestFaces.YPlus,
    Mount = EnThmMount.Wall,
    Clearance = List(new ThmClearance { Box = new(new Vector3(-1f, 0.4f, 0.1f), new Vector3(1f, 1.4f, 2f)), Occupancy = EnOccupancy.Surface }),
    MovingParts = List(new ThmMovingPart
    {
      Asset = "part.other", Position = new Vector3(0.1f, 0.2f, 0.3f), Slide = new Vector3(0.4f, -0.5f, 0.6f), Axis = EnDimension.X, OpenAngle = -45f,
    }),
    NeedsWalls = EnThmSides.XPlus | EnThmSides.YMinus,
    VersionOf = "test.base",
    Fits = new ThmFits
    {
      BoundaryTypes = List("wall.a"),
      BoundaryKinds = List(EnBoundaryKind.Wall, EnBoundaryKind.Railing),
      Openings = Map<EnOpeningKind, IReadOnlyList<EnBoundaryKind>>(reversed,
        (EnOpeningKind.Window, List(EnBoundaryKind.Wall)), (EnOpeningKind.Doorway, List(EnBoundaryKind.Slab))),
      FeatureKinds = List(EnFeatureKind.Ladder),
      Shapes = List(EnFeatureShape.Spiral),
      Dresses = List(EnOpeningKind.Hatch),
    },
    Relief = 0.02f,
    Clear = new ThmClear(0.8f, 2f),
    Frame = new LilInset(0.1f, 0.01f, 0.11f, 0.05f),
    FrameProtrusion = 0.03f,
    Depth = 0.2f,
    Place = EnOpeningPlace.Through,
    Components = List(new ThmOpeningComponent
    {
      Asset = "test.empty",
      Place = EnOpeningPlace.Back,
      Closes = EnOpeningEdges.MinU | EnOpeningEdges.MaxV,
      Anchor = new Vector2(0.25f, 0.5f),
      Moves = true,
      Hinge = new ThmHinge { Offset = new Vector3(0.01f, -0.02f, 0.03f), Axis = EnDimension.X, OpenAngle = -45f },
      Alternatives = List(new ThmAlternative { Asset = "part.other", Weight = 0.5f }),
      AlternativeScope = EnAlternativeScope.Unit,
    }),
    Parts = new ThmOpeningParts { Left = "part.left", Middle = "part.middle", Right = "part.right" },
    Mirror = "test.mirror",
    Threshold = "test.threshold",
    OpeningClearance = new ThmOpeningClearance { Front = 0.9f, Back = 0.6f },
    Anchor = new Vector2(0.5f, 1f),
  };

  /// <summary>Preferences for two tags.</summary>
  private static ThmContext Context(bool reversed) => new() { Prefer = Map(reversed, ("c.old", 2f), ("c.cheap", 0.5f)) };

  /// <summary>An include with every field set.</summary>
  private static ThmInclude Include(string key) => new()
  {
    Keys = List(key),
    Tags = List("t.a", "t.b"),
    Exclude = List("t.c"),
    Weight = 0.5f,
    Subthemes = List("small"),
    Zones = List("hall"),
    MinDegeneration = 20f,
    MaxDegeneration = 80f,
  };

  /// <summary>A degeneration include with every field set.</summary>
  private static ThmDegenerationInclude DegenerationInclude(string key) => new()
  {
    Keys = List(key),
    Tags = List("t.a", "t.b"),
    Exclude = List("t.c"),
    Weight = 0.5f,
    Themes = List("test"),
    MinDegeneration = 30f,
    MaxDegeneration = 90f,
  };

  /// <summary>A default look with every field set.</summary>
  private static ThmDefaults Defaults(bool reversed) => new()
  {
    Finishes = Map(reversed, (EnSurfaceRole.Mass, "paint.a"), (EnSurfaceRole.WallInterior, "paint.b")),
    BoundaryTypes = Map(reversed, (EnBoundaryRole.Railing, "Wall.b"), (EnBoundaryRole.InteriorWall, "wall.a")),
    Panels = new ThmPanelDefaults
    {
      ByType = Map(reversed, ("wall.a", PanelSet()), ("Wall.b", PanelSet())),
      ByKind = Map(reversed, (EnBoundaryKind.Slab, PanelSet()), (EnBoundaryKind.Wall, PanelSet())),
    },
    Mass = "mass",
    Openings = Openings(reversed, "open"),
    SecretOpenings = Openings(reversed, "secret"),
    Filler = "filler",
    Seams = new ThmSeamDefaults { Floor = "seam.floor", Wall = "seam.wall", Ceiling = "seam.ceiling", Threshold = "seam.threshold", Seamless = List("t.tile", "t.lino") },
    Features = new ThmFeatureDefaults
    {
      ByShape = Map(reversed, (EnFeatureShape.Spiral, "stairs.spiral"), (EnFeatureShape.Straight, "stairs.straight")),
      ByKind = Map(reversed, (EnFeatureKind.Rope, "rope"), (EnFeatureKind.Ladder, "ladder")),
    },
  };

  /// <summary>Panels with every field set.</summary>
  private static ThmPanelSet PanelSet() => new() { TwoSided = "panel.two", Half = "panel.half", Fill = "panel.fill" };

  /// <summary>Opening assets by kind and boundary role.</summary>
  private static Dictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>> Openings(bool reversed, string prefix) =>
    Map<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>>(reversed,
      (EnOpeningKind.Window, Map(reversed, (EnBoundaryRole.ExteriorWall, prefix + ".window.outer"), (EnBoundaryRole.InteriorWall, prefix + ".window"))),
      (EnOpeningKind.Doorway, Map(reversed, (EnBoundaryRole.ExteriorWall, prefix + ".door.outer"), (EnBoundaryRole.InteriorWall, prefix + ".door"))));

  /// <summary>A plain mutable list.</summary>
  private static List<T> List<T>(params T[] items) => new(items);

  /// <summary>A plain mutable dictionary, filled in the given or the opposite order.</summary>
  private static Dictionary<TKey, T> Map<TKey, T>(bool reversed, params (TKey Key, T Value)[] entries) where TKey : notnull
  {
    var result = new Dictionary<TKey, T>();
    foreach (var (key, value) in reversed ? entries.Reverse() : entries) result.Add(key, value);
    return result;
  }

  #endregion

  #region Walking

  /// <summary>
  /// Calls a function for every property of theme data below a value, and for every collection inside a collection.
  /// </summary>
  /// <param name="root">Value to start from: a record, or a collection.</param>
  /// <param name="visit">Gets the owning record (null for a collection inside a collection), the property (null likewise) and the value.</param>
  public static void Walk(object root, Action<object?, PropertyInfo?, object?> visit)
  {
    if (root is IDictionary dictionary)
    {
      foreach (var value in dictionary.Values) WalkItem(value, visit);
    }
    else if (root is IEnumerable items)
    {
      foreach (var item in items) WalkItem(item, visit);
    }
    else
    {
      foreach (var property in DataProperties(root.GetType()))
      {
        var value = property.GetValue(root);
        visit(root, property, value);
        if (value != null && IsWalked(value.GetType())) Walk(value, visit);
      }
    }
  }

  /// <summary>Public instance properties of a type, without computed ones of plain values.</summary>
  /// <param name="type">Type of theme data.</param>
  /// <returns>The properties.</returns>
  public static IEnumerable<PropertyInfo> DataProperties(Type type) =>
    type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
      .Where(property => property.GetMethod is { IsPublic: true } && property.GetIndexParameters().Length == 0);

  /// <summary>Whether a type is a collection or a type of theme data, rather than a plain value.</summary>
  /// <param name="type">Type to test.</param>
  /// <returns>True when it has something inside.</returns>
  public static bool IsWalked(Type type) =>
    type != typeof(string) && (typeof(IEnumerable).IsAssignableFrom(type) || IsThemeData(type));

  /// <summary>Whether a type is a record of theme data: any but an enum in a namespace below the catalog's.</summary>
  /// <param name="type">Type to test.</param>
  /// <returns>True for a record of theme data.</returns>
  public static bool IsThemeData(Type type) =>
    !type.IsEnum && type.Namespace?.StartsWith(typeof(ThmCatalog).Namespace + ".", StringComparison.Ordinal) == true;

  /// <summary>Visits an item of a collection.</summary>
  private static void WalkItem(object? item, Action<object?, PropertyInfo?, object?> visit)
  {
    if (item == null || !IsWalked(item.GetType())) return;
    if (item is IEnumerable) visit(null, null, item);
    Walk(item, visit);
  }

  #endregion
}
