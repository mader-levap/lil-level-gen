using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Theme;

/// <summary>
/// Deep copies of theme data that nobody can change afterwards: every collection becomes a read-only one of its own, and
/// dictionaries enumerate in key order (<see cref="CatalogKeys"/> for keys, enums by value), whatever order they were given in.
/// Records without collections are shared, since they are immutable. Deterministic.
/// </summary>
/// <remarks>
/// <para>
/// Upper and lower case make no difference in keys, but the copy settles on one spelling: that of the table an entry is in.
/// Wherever another entry refers to it, the copy has that spelling, so keys of a catalog can be compared as they are. A key no
/// known table has stays as it is. Tags, slots and parameters are no keys; they compare exactly.
/// </para>
/// <para>
/// Null where the data doesn't allow it (a collection, an entry, a required text) throws an <see cref="ArgumentException"/>
/// naming the place, e.g. <c>Assets[home.tv].Tags</c>. So does an undefined enum value as a dictionary key: it would be
/// written to JSON as a number, which can't be read back. So do two keys of one table that differ only in case. Nothing else is
/// checked.
/// </para>
/// </remarks>
internal sealed class ThemeCopy
{
  /// <summary>Name of the public parameter the data came in through, for exceptions.</summary>
  private readonly string _paramName;

  /// <summary>Spellings of the boundary types' keys, as far as known.</summary>
  private Dictionary<string, string> _boundaryTypes = [];

  /// <summary>Spellings of the color sets' keys, as far as known.</summary>
  private Dictionary<string, string> _colorSets = [];

  /// <summary>Spellings of the texture sets' keys, as far as known.</summary>
  private Dictionary<string, string> _textureSets = [];

  /// <summary>Spellings of the wear sets' keys, as far as known.</summary>
  private Dictionary<string, string> _wearSets = [];

  /// <summary>Spellings of the materials' keys, as far as known.</summary>
  private Dictionary<string, string> _materials = [];

  /// <summary>Spellings of the assets' keys, as far as known.</summary>
  private Dictionary<string, string> _assets = [];

  /// <summary>Spellings of the themes' keys, as far as known.</summary>
  private Dictionary<string, string> _themes = [];

  /// <summary>Spellings of the keys of the subthemes of the theme being copied.</summary>
  private Dictionary<string, string> _subthemes = [];

  /// <summary>Spellings of the keys of the zones of the theme being copied.</summary>
  private Dictionary<string, string> _zones = [];

  /// <summary>Create for one parameter, with the shared tables its keys refer to, if they are known.</summary>
  private ThemeCopy(string paramName, ThmAssets? assets = null)
  {
    _paramName = paramName;
    if (assets != null) LearnKeysOf(assets);
  }

  /// <summary>Learn how the shared tables spell their keys. A missing table is reported when it is copied.</summary>
  private void LearnKeysOf(ThmAssets assets)
  {
    _boundaryTypes = KeyTable.SpellingsOf(assets.BoundaryTypes?.Keys ?? []);
    _colorSets = KeyTable.SpellingsOf(assets.ColorSets?.Keys ?? []);
    _textureSets = KeyTable.SpellingsOf(assets.TextureSets?.Keys ?? []);
    _wearSets = KeyTable.SpellingsOf(assets.WearSets?.Keys ?? []);
    _materials = KeyTable.SpellingsOf(assets.Materials?.Keys ?? []);
    _assets = KeyTable.SpellingsOf(assets.Assets?.Keys ?? []);
  }

  #region Entry points

  /// <summary>Copy all parts of a catalog, so that they refer to each other's entries as those are spelled.</summary>
  /// <param name="assets">Shared tables; not null.</param>
  /// <param name="degeneration">Degeneration data; not null.</param>
  /// <param name="themes">Themes; not null.</param>
  /// <returns>The copies; the themes as from <see cref="All"/>.</returns>
  /// <exception cref="ArgumentException">Something in them is null that must not be; names the parameter here.</exception>
  public static (ThmAssets Assets, ThmDegeneration Degeneration, IReadOnlyList<ThmTheme> Themes) Parts(
    ThmAssets assets, ThmDegeneration degeneration, IEnumerable<ThmTheme> themes)
  {
    var assetsCopy = Of(assets, nameof(assets));
    var themesCopy = All(themes, nameof(themes), assetsCopy);
    var copy = new ThemeCopy(nameof(degeneration), assetsCopy) { _themes = KeyTable.SpellingsOf(themesCopy.Select(theme => theme.Key)) };
    return (assetsCopy, copy.Degeneration(degeneration), themesCopy);
  }

  /// <summary>Copy the shared tables.</summary>
  /// <param name="assets">Source; not null.</param>
  /// <param name="paramName">Name of the parameter for exceptions.</param>
  /// <returns>The copy.</returns>
  /// <exception cref="ArgumentException">Something in it is null that must not be.</exception>
  public static ThmAssets Of(ThmAssets assets, string paramName)
  {
    var copy = new ThemeCopy(paramName, assets);
    return assets with
    {
      Id = copy.Require(assets.Id, "Id"),
      Meta = assets.Meta is not { } meta ? null : meta with
      {
        TriangleBudget = copy.Exact(meta.TriangleBudget, "Meta.TriangleBudget", (triangles, _) => triangles),
      },
      BoundaryTypes = copy.Map(assets.BoundaryTypes, "BoundaryTypes", (type, _) => type),
      ColorSets = copy.Map(assets.ColorSets, "ColorSets", (colors, path) => copy.List(colors, path, copy.Color)),
      TextureSets = copy.Map(assets.TextureSets, "TextureSets",
        (set, path) => set with { Textures = copy.List(set.Textures, path + ".Textures", (texture, _) => texture) }),
      WearSets = copy.Map(assets.WearSets, "WearSets", copy.Wear),
      Materials = copy.Map(assets.Materials, "Materials", copy.Material),
      Assets = copy.Map(assets.Assets, "Assets", copy.Asset),
    };
  }

  /// <summary>Copy the degeneration data.</summary>
  /// <param name="degeneration">Source; not null.</param>
  /// <param name="paramName">Name of the parameter for exceptions.</param>
  /// <returns>The copy.</returns>
  /// <exception cref="ArgumentException">Something in it is null that must not be.</exception>
  public static ThmDegeneration Of(ThmDegeneration degeneration, string paramName) => new ThemeCopy(paramName).Degeneration(degeneration);

  /// <summary>Copy a theme.</summary>
  /// <param name="theme">Source; not null.</param>
  /// <param name="paramName">Name of the parameter for exceptions.</param>
  /// <returns>The copy.</returns>
  /// <exception cref="ArgumentException">Something in it is null that must not be.</exception>
  public static ThmTheme Of(ThmTheme theme, string paramName) => new ThemeCopy(paramName).Theme(theme, "");

  /// <summary>Copy themes.</summary>
  /// <param name="themes">Source; not null.</param>
  /// <param name="paramName">Name of the parameter for exceptions.</param>
  /// <param name="assets">The shared tables, copied, if the keys in the themes are to be spelled as there.</param>
  /// <returns>The copies in key order; those with the same key in ordinal order, then in the order they came in.</returns>
  /// <exception cref="ArgumentException">Something in it is null that must not be.</exception>
  public static IReadOnlyList<ThmTheme> All(IEnumerable<ThmTheme> themes, string paramName, ThmAssets? assets = null)
  {
    var copy = new ThemeCopy(paramName, assets);
    return themes.Select((theme, index) => copy.Theme(copy.Require(theme, Invariant($"[{index}]")), Invariant($"[{index}].")))
      .OrderBy(theme => theme.Key, CatalogKeys.Comparer).ThenBy(theme => theme.Key, StringComparer.Ordinal).ToArray();
  }

  /// <summary>Put copied themes into a dictionary by their keys.</summary>
  /// <param name="themes">Themes copied by <see cref="All"/>.</param>
  /// <param name="paramName">Name of the parameter for exceptions.</param>
  /// <returns>The themes by key, in key order.</returns>
  /// <exception cref="ArgumentException">Two themes share a key.</exception>
  public static IReadOnlyDictionary<string, ThmTheme> ByKey(IReadOnlyList<ThmTheme> themes, string paramName)
  {
    var result = new SortedDictionary<string, ThmTheme>(CatalogKeys.Comparer);
    foreach (var theme in themes)
      if (!result.TryAdd(theme.Key, theme)) throw new ArgumentException($"Two themes have the key '{theme.Key}'.", paramName);
    return new KeyTable<ThmTheme>(result);
  }

  #endregion

  #region Assets

  /// <summary>Copy a color of a set.</summary>
  private ThmColor Color(ThmColor source, string path) => source with { Color = Require(source.Color, path + ".Color") };

  /// <summary>Copy a wear set.</summary>
  private ThmWearSet Wear(ThmWearSet source, string path)
  {
    if (source.Loss is { } loss) Require(loss.Color, path + ".Loss.Color");
    if (source.Deposit is { } deposit) Require(deposit.Color, path + ".Deposit.Color");
    if (source.Age is { } age) Require(age.Color, path + ".Age.Color");
    return source;
  }

  /// <summary>Copy a material.</summary>
  private ThmMaterial Material(ThmMaterial source, string path) => source with
  {
    Tags = Texts(source.Tags, path + ".Tags"),
    Params = WithSpelled(MaterialWearSets.WearParameter, _wearSets, WithSpelled(MaterialTextureSets.TextureSetParameter, _textureSets,
      WithSpelled(MaterialColorSets.ColorParameter, _colorSets, TextMap(source.Params, path + ".Params")))),
  };

  /// <summary>Parameters in which the key of a color, texture or wear set is spelled as in its table.</summary>
  private static IReadOnlyDictionary<string, string> WithSpelled(string name, Dictionary<string, string> table, IReadOnlyDictionary<string, string> parameters)
  {
    if (!parameters.TryGetValue(name, out var text) || Spelled(table, text) is var spelled && spelled == text) return parameters;
    return new ReadOnlyDictionary<string, string>(new SortedDictionary<string, string>(
      parameters.ToDictionary(pair => pair.Key, pair => pair.Key == name ? spelled : pair.Value), StringComparer.Ordinal));
  }

  /// <summary>Copy an asset.</summary>
  private ThmAsset Asset(ThmAsset source, string path) => source with
  {
    Tags = Texts(source.Tags, path + ".Tags"),
    MaterialSlots = List(source.MaterialSlots, path + ".MaterialSlots", MaterialSlot),
    Variants = List(source.Variants, path + ".Variants", Variant),
    Light = source.Light is null ? null : Light(source.Light, path + ".Light"),
    Surfaces = List(source.Surfaces, path + ".Surfaces", (surface, _) => surface),
    Holds = List(source.Holds, path + ".Holds", (hold, itemPath) => hold with { Takes = Require(hold.Takes, itemPath + ".Takes") }),
    MapCollisions = List(source.MapCollisions, path + ".MapCollisions", (collision, _) => collision),
    Clearance = List(source.Clearance, path + ".Clearance", Clearance),
    MovingParts = List(source.MovingParts, path + ".MovingParts", (part, itemPath) => part with { Asset = KeyIn(_assets)(part.Asset, itemPath + ".Asset") }),
    VersionOf = Spelled(_assets, source.VersionOf),
    Fits = source.Fits is null ? null : Fits(source.Fits, path + ".Fits"),
    Components = List(source.Components, path + ".Components", Component),
    Mirror = Spelled(_assets, source.Mirror),
    Threshold = Spelled(_assets, source.Threshold),
    Parts = source.Parts is null ? null : Parts(source.Parts, path + ".Parts"),
  };

  /// <summary>Copy a material slot.</summary>
  private ThmMaterialSlot MaterialSlot(ThmMaterialSlot source, string path)
  {
    Require(source.Slot, path + ".Slot");
    return source with { Material = Spelled(_materials, source.Material) };
  }

  /// <summary>Copy a variant.</summary>
  private ThmVariant Variant(ThmVariant source, string path) => source with
  {
    Tags = Texts(source.Tags, path + ".Tags"),
    Materials = Exact(source.Materials, path + ".Materials", KeyIn(_materials)),
  };

  /// <summary>Copy a light.</summary>
  private ThmLight Light(ThmLight source, string path)
  {
    Require(source.Color, path + ".Color");
    return source with { Profile = Values(source.Profile, path + ".Profile") };
  }

  /// <summary>Copy what an asset fits.</summary>
  private ThmFits Fits(ThmFits source, string path) => source with
  {
    BoundaryTypes = List(source.BoundaryTypes, path + ".BoundaryTypes", KeyIn(_boundaryTypes)),
    BoundaryKinds = Values(source.BoundaryKinds, path + ".BoundaryKinds"),
    Openings = EnumMap(source.Openings, path + ".Openings", Values),
    FeatureKinds = Values(source.FeatureKinds, path + ".FeatureKinds"),
    Shapes = Values(source.Shapes, path + ".Shapes"),
    Dresses = Values(source.Dresses, path + ".Dresses"),
  };

  /// <summary>Copy a component of an opening.</summary>
  private ThmOpeningComponent Component(ThmOpeningComponent source, string path) => source with
  {
    Asset = KeyIn(_assets)(source.Asset, path + ".Asset"),
    Alternatives = List(source.Alternatives, path + ".Alternatives",
      (alternative, itemPath) => alternative with { Asset = KeyIn(_assets)(alternative.Asset, itemPath + ".Asset") }),
  };

  /// <summary>Copy the parts of a joined opening.</summary>
  private ThmOpeningParts Parts(ThmOpeningParts source, string path)
  {
    var key = KeyIn(_assets);
    return source with { Left = key(source.Left, path + ".Left"), Middle = key(source.Middle, path + ".Middle"), Right = key(source.Right, path + ".Right") };
  }

  #endregion

  #region Themes

  /// <summary>Copy a theme; <paramref name="prefix"/> comes before the names of its fields.</summary>
  private ThmTheme Theme(ThmTheme source, string prefix)
  {
    // A missing table is reported when it is copied.
    _subthemes = KeyTable.SpellingsOf(source.Subthemes?.Keys ?? []);
    _zones = KeyTable.SpellingsOf(source.Zones?.Keys ?? []);
    return source with
    {
      Key = Require(source.Key, prefix + "Key"),
      Name = Require(source.Name, prefix + "Name"),
      Description = Require(source.Description, prefix + "Description"),
      Builder = Require(source.Builder, prefix + "Builder"),
      Context = Context(source.Context, prefix + "Context"),
      Defaults = Defaults(source.Defaults, prefix + "Defaults"),
      Assets = List(source.Assets, prefix + "Assets", (include, path) => Include(include, path, _assets)),
      Materials = List(source.Materials, prefix + "Materials", (include, path) => Include(include, path, _materials)),
      Subthemes = Map(source.Subthemes, prefix + "Subthemes", Subtheme),
      Zones = Map(source.Zones, prefix + "Zones", Zone),
      Knobs = Map(source.Knobs, prefix + "Knobs", Knob),
    };
  }

  /// <summary>Copy the degeneration data.</summary>
  private ThmDegeneration Degeneration(ThmDegeneration source) => source with
  {
    Context = Context(source.Context, "Context"),
    Assets = List(source.Assets, "Assets", (include, path) => DegenerationInclude(include, path, _assets)),
    Materials = List(source.Materials, "Materials", (include, path) => DegenerationInclude(include, path, _materials)),
  };

  /// <summary>Copy a subtheme.</summary>
  private ThmSubtheme Subtheme(ThmSubtheme source, string path) => source with
  {
    Name = Require(source.Name, path + ".Name"),
    Context = Context(source.Context, path + ".Context"),
    Defaults = Defaults(source.Defaults, path + ".Defaults"),
    Zones = List(source.Zones, path + ".Zones", KeyIn(_zones)),
  };

  /// <summary>Copy a zone.</summary>
  private ThmZone Zone(ThmZone source, string path) => source with
  {
    Name = Require(source.Name, path + ".Name"),
    Context = Context(source.Context, path + ".Context"),
    Defaults = Defaults(source.Defaults, path + ".Defaults"),
    Graph = source.Graph is null ? null : source.Graph with { PoiKinds = Values(source.Graph.PoiKinds, path + ".Graph.PoiKinds") },
  };

  /// <summary>Copy a knob.</summary>
  private ThmKnob Knob(ThmKnob source, string path) => source with
  {
    Default = KeyIn(KeyTable.SpellingsOf(source.Values?.Keys ?? []))(source.Default, path + ".Default"),
    Values = Map(source.Values, path + ".Values", KnobValue),
  };

  /// <summary>Copy a knob value.</summary>
  private ThmKnobValue KnobValue(ThmKnobValue source, string path) => source with
  {
    Context = Context(source.Context, path + ".Context"),
    Defaults = Defaults(source.Defaults, path + ".Defaults"),
    Exclude = Texts(source.Exclude, path + ".Exclude"),
  };

  /// <summary>Copy preferences, if any.</summary>
  private ThmContext? Context(ThmContext? source, string path) =>
    source is null ? null : source with { Prefer = Exact(source.Prefer, path + ".Prefer", (factor, _) => factor) };

  /// <summary>Copy an include of entries of <paramref name="table"/>.</summary>
  private ThmInclude Include(ThmInclude source, string path, Dictionary<string, string> table) => source with
  {
    Keys = List(source.Keys, path + ".Keys", KeyIn(table)),
    Tags = Texts(source.Tags, path + ".Tags"),
    Exclude = Texts(source.Exclude, path + ".Exclude"),
    Subthemes = List(source.Subthemes, path + ".Subthemes", KeyIn(_subthemes)),
    Zones = List(source.Zones, path + ".Zones", KeyIn(_zones)),
  };

  /// <summary>Copy a degeneration include of entries of <paramref name="table"/>.</summary>
  private ThmDegenerationInclude DegenerationInclude(ThmDegenerationInclude source, string path, Dictionary<string, string> table) => source with
  {
    Keys = List(source.Keys, path + ".Keys", KeyIn(table)),
    Tags = Texts(source.Tags, path + ".Tags"),
    Exclude = Texts(source.Exclude, path + ".Exclude"),
    Themes = List(source.Themes, path + ".Themes", KeyIn(_themes)),
  };

  /// <summary>Copy a default look, if any.</summary>
  private ThmDefaults? Defaults(ThmDefaults? source, string path) => source is null ? null : source with
  {
    Finishes = EnumMap(source.Finishes, path + ".Finishes", KeyIn(_materials)),
    BoundaryTypes = EnumMap(source.BoundaryTypes, path + ".BoundaryTypes", KeyIn(_boundaryTypes)),
    Panels = source.Panels is null ? null : source.Panels with
    {
      ByType = Map(source.Panels.ByType, path + ".Panels.ByType", PanelSet, _boundaryTypes),
      ByKind = EnumMap(source.Panels.ByKind, path + ".Panels.ByKind", PanelSet),
    },
    Mass = Spelled(_assets, source.Mass),
    Openings = EnumMap(source.Openings, path + ".Openings", ByRole),
    SecretOpenings = EnumMap(source.SecretOpenings, path + ".SecretOpenings", ByRole),
    Filler = Spelled(_assets, source.Filler),
    Seams = source.Seams is not { } seams ? null : seams with
    {
      Floor = Spelled(_assets, seams.Floor),
      Wall = Spelled(_assets, seams.Wall),
      Ceiling = Spelled(_assets, seams.Ceiling),
      Threshold = Spelled(_assets, seams.Threshold),
      Seamless = seams.Seamless is null ? null : Texts(seams.Seamless, path + ".Seams.Seamless"),
    },
    Features = source.Features is null ? null : source.Features with
    {
      ByShape = EnumMap(source.Features.ByShape, path + ".Features.ByShape", KeyIn(_assets)),
      ByKind = EnumMap(source.Features.ByKind, path + ".Features.ByKind", KeyIn(_assets)),
    },
  };

  /// <summary>Copy a set of panels.</summary>
  private ThmPanelSet PanelSet(ThmPanelSet source, string path) => source with
  {
    TwoSided = Spelled(_assets, source.TwoSided), Half = Spelled(_assets, source.Half), Fill = Spelled(_assets, source.Fill),
  };

  /// <summary>Copy the asset keys of one opening kind.</summary>
  private IReadOnlyDictionary<TRole, string> ByRole<TRole>(IReadOnlyDictionary<TRole, string> source, string path) where TRole : struct, Enum =>
    EnumMap(source, path, KeyIn(_assets));

  #endregion

  #region Keys

  /// <summary>A key that may be missing, as its table spells it; as given when the table is unknown or lacks it.</summary>
  [return: NotNullIfNotNull("key")]
  private static string? Spelled(Dictionary<string, string> table, string? key) =>
    key != null && table.TryGetValue(key, out var spelling) ? spelling : key;

  /// <summary>Copies keys of a table that must not be missing: gets a key and its path, gives it as the table spells it.</summary>
  private Func<string, string, string> KeyIn(Dictionary<string, string> table) => (key, path) => Spelled(table, Require(key, path));

  #endregion

  #region Collections

  /// <summary>The space an asset keeps clear; it has a box.</summary>
  private ThmClearance Clearance(ThmClearance source, string path)
  {
    Require(source.Box, path + ".Box");
    return source;
  }

  /// <summary>The value itself; throws when it is null.</summary>
  private T Require<T>(T? value, string path) where T : class =>
    value ?? throw new ArgumentException($"{path} must not be null.", _paramName);

  /// <summary>Copy a list, with a function that gets each item and its path.</summary>
  private IReadOnlyList<T> List<T>(IReadOnlyList<T>? source, string path, Func<T, string, T> copy) where T : class
  {
    source = Require(source, path);
    var result = new T[source.Count];
    for (var index = 0; index < result.Length; index++)
    {
      var itemPath = Invariant($"{path}[{index}]");
      result[index] = copy(Require(source[index], itemPath), itemPath);
    }
    return Array.AsReadOnly(result);
  }

  /// <summary>Copy a list of texts.</summary>
  private IReadOnlyList<string> Texts(IReadOnlyList<string>? source, string path) => List(source, path, (text, _) => text);

  /// <summary>Copy a list of plain values.</summary>
  private IReadOnlyList<T> Values<T>(IReadOnlyList<T>? source, string path) where T : struct
  {
    source = Require(source, path);
    var result = new T[source.Count];
    for (var index = 0; index < result.Length; index++) result[index] = source[index];
    return Array.AsReadOnly(result);
  }

  /// <summary>Copy a dictionary by key, in key order; <paramref name="spellings"/> when its keys are those of another table.</summary>
  private IReadOnlyDictionary<string, T> Map<T>(IReadOnlyDictionary<string, T>? source, string path, Func<T, string, T> copy,
    Dictionary<string, string>? spellings = null) =>
    new KeyTable<T>(Sorted(source, path, CatalogKeys.Comparer, copy, spellings is null ? null : key => Spelled(spellings, key)));

  /// <summary>Copy a dictionary by text that is no key (tags, slots, names), in ordinal order.</summary>
  private IReadOnlyDictionary<string, T> Exact<T>(IReadOnlyDictionary<string, T>? source, string path, Func<T, string, T> copy) =>
    new ReadOnlyDictionary<string, T>(Sorted(source, path, StringComparer.Ordinal, copy));

  /// <summary>Copy a dictionary from text to text.</summary>
  private IReadOnlyDictionary<string, string> TextMap(IReadOnlyDictionary<string, string>? source, string path) => Exact(source, path, (text, _) => text);

  /// <summary>Copy a dictionary by enum, in the order of the enum's values. Every key must be a defined value.</summary>
  private IReadOnlyDictionary<TKey, T> EnumMap<TKey, T>(IReadOnlyDictionary<TKey, T>? source, string path, Func<T, string, T> copy)
    where TKey : struct, Enum
  {
    var result = Sorted(source, path, Comparer<TKey>.Default, copy);
    foreach (var key in result.Keys)
      if (!Enum.IsDefined(typeof(TKey), key)) throw new ArgumentException($"{path} has the undefined key {key}.", _paramName);
    return new ReadOnlyDictionary<TKey, T>(result);
  }

  /// <summary>
  /// Copy a dictionary in the order of a comparer, with a function that gets each value and its path, and one for the keys, if they
  /// change.
  /// </summary>
  private SortedDictionary<TKey, T> Sorted<TKey, T>(IReadOnlyDictionary<TKey, T>? source, string path, IComparer<TKey> order,
    Func<T, string, T> copy, Func<TKey, TKey>? copyKey = null) where TKey : notnull
  {
    var result = new SortedDictionary<TKey, T>(order);
    foreach (var (key, value) in Require(source, path))
    {
      var itemPath = $"{path}[{key}]";
      if (value is null) throw new ArgumentException($"{itemPath} must not be null.", _paramName);
      if (!result.TryAdd(copyKey is null ? key : copyKey(key), copy(value, itemPath)))
        throw new ArgumentException($"{itemPath} is there twice: upper and lower case make no difference in keys.", _paramName);
    }
    return result;
  }

  #endregion
}
