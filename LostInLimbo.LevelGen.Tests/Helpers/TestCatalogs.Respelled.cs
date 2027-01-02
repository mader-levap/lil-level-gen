using System.Text.RegularExpressions;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelGen.Tests.Helpers;

internal static partial class TestCatalogs
{
  /// <summary>
  /// The same catalog with other spellings: a key is in capitals where its entry is, and as it was wherever another entry refers to
  /// it. Keys that are also names of the format or of material slots stay as they are.
  /// </summary>
  /// <param name="catalog">A catalog with keys in lower case.</param>
  /// <param name="keys">The keys that are spelled in two ways now, in lower case.</param>
  /// <returns>A new catalog, made with all checks.</returns>
  public static ThmCatalog Respelled(ThmCatalog catalog, out IReadOnlyList<string> keys)
  {
    var ofThemes = catalog.Themes.Values.SelectMany(theme => theme.Subthemes.Keys.Concat(theme.Zones.Keys).Concat(theme.Knobs.Keys)
      .Concat(theme.Knobs.Values.SelectMany(knob => knob.Values.Keys)));
    var types = typeof(ThmCatalog).Assembly.GetTypes();
    var names = types.Where(type => type.Namespace?.StartsWith(typeof(ThmCatalog).Namespace!, StringComparison.Ordinal) == true)
      .SelectMany(type => type.GetProperties()).Select(property => property.Name)
      .Concat(types.Where(type => type.IsEnum).SelectMany(Enum.GetNames))
      .Concat(catalog.Assets.Assets.Values.SelectMany(asset => asset.MaterialSlots).Select(slot => slot.Slot)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    var known = catalog.Assets.Assets.Keys.Concat(catalog.Assets.Materials.Keys).Concat(catalog.Assets.BoundaryTypes.Keys)
      .Concat(catalog.Assets.ColorSets.Keys).Concat(catalog.Assets.TextureSets.Keys).Concat(catalog.Assets.WearSets.Keys).Concat(ofThemes)
      .Where(key => !names.Contains(key)).ToHashSet();
    keys = known.ToList();

    // In JSON, the key of an entry is the name of a property.
    string Respell(string json) => Regex.Replace(json, "\"([^\"]+)\"(?=\\s*:)", match =>
      known.Contains(match.Groups[1].Value) ? match.Value.ToUpperInvariant() : match.Value);
    return ThmCatalog.Create(
      LevelGenSerializer.DeserializeAssets(Respell(LevelGenSerializer.SerializeAssets(catalog.Assets))),
      LevelGenSerializer.DeserializeDegeneration(LevelGenSerializer.SerializeDegeneration(catalog.Degeneration)),
      catalog.Themes.Values.Select(theme => LevelGenSerializer.DeserializeTheme(Respell(LevelGenSerializer.SerializeTheme(theme)))));
  }
}
