using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.Themes;

namespace LostInLimbo.LevelGen.Internal.Theme;

/// <summary>
/// Deep copies of theme data that nobody can change afterwards: every collection becomes a read-only one of its own, and
/// dictionaries enumerate in key order (strings ordinal, enums by value), whatever order they were given in. Records without
/// collections are shared, since they are immutable. Deterministic.
/// </summary>
/// <remarks>
/// Null where the data doesn't allow it (a collection, an entry, a required text) throws an <see cref="ArgumentException"/>
/// naming the place, e.g. <c>Assets[home.tv].Tags</c>. So does an undefined enum value as a dictionary key: it would be
/// written to JSON as a number, which can't be read back. Nothing else is checked.
/// </remarks>
internal sealed class ThemeCopy
{
  /// <summary>Name of the public parameter the data came in through, for exceptions.</summary>
  private readonly string _paramName;

  /// <summary>Create for one parameter.</summary>
  private ThemeCopy(string paramName) => _paramName = paramName;

  #region Entry points

  /// <summary>Copy the shared tables.</summary>
  /// <param name="assets">Source; not null.</param>
  /// <param name="paramName">Name of the parameter for exceptions.</param>
  /// <returns>The copy.</returns>
  /// <exception cref="ArgumentException">Something in it is null that must not be.</exception>
  public static ThmAssets Of(ThmAssets assets, string paramName)
  {
    var copy = new ThemeCopy(paramName);
    return assets with
    {
      BoundaryTypes = copy.Map(assets.BoundaryTypes, "BoundaryTypes", (type, _) => type),
      Materials = copy.Map(assets.Materials, "Materials", copy.Material),
      Assets = copy.Map(assets.Assets, "Assets", copy.Asset),
    };
  }

  /// <summary>Copy the degeneration data.</summary>
  /// <param name="degeneration">Source; not null.</param>
  /// <param name="paramName">Name of the parameter for exceptions.</param>
  /// <returns>The copy.</returns>
  /// <exception cref="ArgumentException">Something in it is null that must not be.</exception>
  public static ThmDegeneration Of(ThmDegeneration degeneration, string paramName)
  {
    var copy = new ThemeCopy(paramName);
    return degeneration with
    {
      Context = copy.Context(degeneration.Context, "Context"),
      Assets = copy.List(degeneration.Assets, "Assets", copy.DegenerationInclude),
      Materials = copy.List(degeneration.Materials, "Materials", copy.DegenerationInclude),
    };
  }

  /// <summary>Copy a theme.</summary>
  /// <param name="theme">Source; not null.</param>
  /// <param name="paramName">Name of the parameter for exceptions.</param>
  /// <returns>The copy.</returns>
  /// <exception cref="ArgumentException">Something in it is null that must not be.</exception>
  public static ThmTheme Of(ThmTheme theme, string paramName) => new ThemeCopy(paramName).Theme(theme, "");

  /// <summary>Copy themes.</summary>
  /// <param name="themes">Source; not null.</param>
  /// <param name="paramName">Name of the parameter for exceptions.</param>
  /// <returns>The copies in ordinal key order; those with the same key keep the order they came in.</returns>
  /// <exception cref="ArgumentException">Something in it is null that must not be.</exception>
  public static IReadOnlyList<ThmTheme> All(IEnumerable<ThmTheme> themes, string paramName)
  {
    var copy = new ThemeCopy(paramName);
    return themes.Select((theme, index) => copy.Theme(copy.Require(theme, $"[{index}]"), $"[{index}]."))
      .OrderBy(theme => theme.Key, StringComparer.Ordinal).ToArray();
  }

  /// <summary>Put copied themes into a dictionary by their keys.</summary>
  /// <param name="themes">Themes copied by <see cref="All"/>.</param>
  /// <param name="paramName">Name of the parameter for exceptions.</param>
  /// <returns>The themes by key, in ordinal key order.</returns>
  /// <exception cref="ArgumentException">Two themes share a key.</exception>
  public static IReadOnlyDictionary<string, ThmTheme> ByKey(IReadOnlyList<ThmTheme> themes, string paramName)
  {
    var result = new SortedDictionary<string, ThmTheme>(StringComparer.Ordinal);
    foreach (var theme in themes)
      if (!result.TryAdd(theme.Key, theme)) throw new ArgumentException($"Two themes have the key '{theme.Key}'.", paramName);
    return new ReadOnlyDictionary<string, ThmTheme>(result);
  }

  #endregion

  #region Assets

  /// <summary>Copy a material.</summary>
  private ThmMaterial Material(ThmMaterial source, string path) => source with
  {
    Tags = Texts(source.Tags, path + ".Tags"),
    Params = TextMap(source.Params, path + ".Params"),
  };

  /// <summary>Copy an asset.</summary>
  private ThmAsset Asset(ThmAsset source, string path) => source with
  {
    Tags = Texts(source.Tags, path + ".Tags"),
    MaterialSlots = List(source.MaterialSlots, path + ".MaterialSlots", MaterialSlot),
    Variants = List(source.Variants, path + ".Variants", Variant),
    Light = source.Light is null ? null : Light(source.Light, path + ".Light"),
    Surfaces = List(source.Surfaces, path + ".Surfaces", (surface, _) => surface),
    Clearance = List(source.Clearance, path + ".Clearance", (clearance, _) => clearance),
    Fits = source.Fits is null ? null : Fits(source.Fits, path + ".Fits"),
    Components = List(source.Components, path + ".Components", Component),
    Parts = source.Parts is null ? null : Parts(source.Parts, path + ".Parts"),
  };

  /// <summary>Check a material slot.</summary>
  private ThmMaterialSlot MaterialSlot(ThmMaterialSlot source, string path)
  {
    Require(source.Slot, path + ".Slot");
    return source;
  }

  /// <summary>Copy a variant.</summary>
  private ThmVariant Variant(ThmVariant source, string path) => source with
  {
    Tags = Texts(source.Tags, path + ".Tags"),
    Materials = TextMap(source.Materials, path + ".Materials"),
  };

  /// <summary>Check a light.</summary>
  private ThmLight Light(ThmLight source, string path)
  {
    Require(source.Color, path + ".Color");
    return source;
  }

  /// <summary>Copy what an asset fits.</summary>
  private ThmFits Fits(ThmFits source, string path) => source with
  {
    BoundaryTypes = Texts(source.BoundaryTypes, path + ".BoundaryTypes"),
    BoundaryKinds = Values(source.BoundaryKinds, path + ".BoundaryKinds"),
    Openings = EnumMap(source.Openings, path + ".Openings", Values),
    FeatureKinds = Values(source.FeatureKinds, path + ".FeatureKinds"),
    Shapes = Values(source.Shapes, path + ".Shapes"),
    Dresses = Values(source.Dresses, path + ".Dresses"),
  };

  /// <summary>Check a component of an opening.</summary>
  private ThmOpeningComponent Component(ThmOpeningComponent source, string path)
  {
    Require(source.Asset, path + ".Asset");
    return source;
  }

  /// <summary>Check the parts of a joined opening.</summary>
  private ThmOpeningParts Parts(ThmOpeningParts source, string path)
  {
    Require(source.Left, path + ".Left");
    Require(source.Middle, path + ".Middle");
    Require(source.Right, path + ".Right");
    return source;
  }

  #endregion

  #region Themes

  /// <summary>Copy a theme; <paramref name="prefix"/> comes before the names of its fields.</summary>
  private ThmTheme Theme(ThmTheme source, string prefix) => source with
  {
    Key = Require(source.Key, prefix + "Key"),
    Name = Require(source.Name, prefix + "Name"),
    Description = Require(source.Description, prefix + "Description"),
    Builder = Require(source.Builder, prefix + "Builder"),
    Context = Context(source.Context, prefix + "Context"),
    Defaults = Defaults(source.Defaults, prefix + "Defaults"),
    Assets = List(source.Assets, prefix + "Assets", Include),
    Materials = List(source.Materials, prefix + "Materials", Include),
    Subthemes = Map(source.Subthemes, prefix + "Subthemes", Subtheme),
    Zones = Map(source.Zones, prefix + "Zones", Zone),
    Knobs = Map(source.Knobs, prefix + "Knobs", Knob),
  };

  /// <summary>Copy a subtheme.</summary>
  private ThmSubtheme Subtheme(ThmSubtheme source, string path) => source with
  {
    Name = Require(source.Name, path + ".Name"),
    Context = Context(source.Context, path + ".Context"),
    Defaults = Defaults(source.Defaults, path + ".Defaults"),
    Zones = Texts(source.Zones, path + ".Zones"),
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
    Default = Require(source.Default, path + ".Default"),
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
    source is null ? null : source with { Prefer = Map(source.Prefer, path + ".Prefer", (factor, _) => factor) };

  /// <summary>Copy an include.</summary>
  private ThmInclude Include(ThmInclude source, string path) => source with
  {
    Keys = Texts(source.Keys, path + ".Keys"),
    Tags = Texts(source.Tags, path + ".Tags"),
    Exclude = Texts(source.Exclude, path + ".Exclude"),
    Subthemes = Texts(source.Subthemes, path + ".Subthemes"),
    Zones = Texts(source.Zones, path + ".Zones"),
  };

  /// <summary>Copy a degeneration include.</summary>
  private ThmDegenerationInclude DegenerationInclude(ThmDegenerationInclude source, string path) => source with
  {
    Keys = Texts(source.Keys, path + ".Keys"),
    Tags = Texts(source.Tags, path + ".Tags"),
    Exclude = Texts(source.Exclude, path + ".Exclude"),
    Themes = Texts(source.Themes, path + ".Themes"),
  };

  /// <summary>Copy a default look, if any.</summary>
  private ThmDefaults? Defaults(ThmDefaults? source, string path) => source is null ? null : source with
  {
    Finishes = EnumMap(source.Finishes, path + ".Finishes", Require),
    BoundaryTypes = EnumMap(source.BoundaryTypes, path + ".BoundaryTypes", Require),
    Panels = source.Panels is null ? null : source.Panels with
    {
      ByType = Map(source.Panels.ByType, path + ".Panels.ByType", (set, _) => set),
      ByKind = EnumMap(source.Panels.ByKind, path + ".Panels.ByKind", (set, _) => set),
    },
    Openings = EnumMap(source.Openings, path + ".Openings", ByRole),
    SecretOpenings = EnumMap(source.SecretOpenings, path + ".SecretOpenings", ByRole),
    Features = source.Features is null ? null : source.Features with
    {
      ByShape = EnumMap(source.Features.ByShape, path + ".Features.ByShape", Require),
      ByKind = EnumMap(source.Features.ByKind, path + ".Features.ByKind", Require),
    },
  };

  /// <summary>Copy the asset keys of one opening kind.</summary>
  private IReadOnlyDictionary<TRole, string> ByRole<TRole>(IReadOnlyDictionary<TRole, string> source, string path) where TRole : struct, Enum =>
    EnumMap(source, path, Require);

  #endregion

  #region Collections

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
      var itemPath = $"{path}[{index}]";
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

  /// <summary>Copy a dictionary by text, in ordinal order.</summary>
  private IReadOnlyDictionary<string, T> Map<T>(IReadOnlyDictionary<string, T>? source, string path, Func<T, string, T> copy) =>
    Sorted(source, path, StringComparer.Ordinal, copy);

  /// <summary>Copy a dictionary from text to text.</summary>
  private IReadOnlyDictionary<string, string> TextMap(IReadOnlyDictionary<string, string>? source, string path) => Map(source, path, (text, _) => text);

  /// <summary>Copy a dictionary by enum, in the order of the enum's values. Every key must be a defined value.</summary>
  private IReadOnlyDictionary<TKey, T> EnumMap<TKey, T>(IReadOnlyDictionary<TKey, T>? source, string path, Func<T, string, T> copy)
    where TKey : struct, Enum
  {
    var result = Sorted(source, path, Comparer<TKey>.Default, copy);
    foreach (var key in result.Keys)
      if (!Enum.IsDefined(typeof(TKey), key)) throw new ArgumentException($"{path} has the undefined key {key}.", _paramName);
    return result;
  }

  /// <summary>Copy a dictionary in the order of a comparer, with a function that gets each value and its path.</summary>
  private IReadOnlyDictionary<TKey, T> Sorted<TKey, T>(
    IReadOnlyDictionary<TKey, T>? source, string path, IComparer<TKey> order, Func<T, string, T> copy) where TKey : notnull
  {
    var result = new SortedDictionary<TKey, T>(order);
    foreach (var (key, value) in Require(source, path))
    {
      var itemPath = $"{path}[{key}]";
      if (value is null) throw new ArgumentException($"{itemPath} must not be null.", _paramName);
      result.Add(key, copy(value, itemPath));
    }
    return new ReadOnlyDictionary<TKey, T>(result);
  }

  #endregion
}
