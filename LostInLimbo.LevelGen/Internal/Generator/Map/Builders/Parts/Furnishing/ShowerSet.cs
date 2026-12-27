using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// Showers: a cabin in one piece, or a tray with a screen or a curtain standing on it. One set per area, which draws its enclosure once.
/// Deterministic for the same map and random sequence.
/// </summary>
internal sealed class ShowerSet
{
  /// <summary>Role of everything one can shower in.</summary>
  public const string Shower = "t.shower";

  /// <summary>Tag of a shower that needs an enclosure.</summary>
  public const string Tray = "t.shower.tray";

  /// <summary>Role of what goes around a tray.</summary>
  public const string Enclosure = "t.shower.enclosure";

  /// <summary>The planner of the area.</summary>
  private readonly PlacementPlanner _planner;

  /// <summary>Enclosures by the tray they were drawn for; null when the tray stays open.</summary>
  private readonly Dictionary<string, ThmCandidate<ThmAsset>?> _enclosures = [];

  /// <summary>Prepare an area.</summary>
  /// <param name="planner">Its planner.</param>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public ShowerSet(PlacementPlanner planner) => _planner = planner ?? throw new ArgumentNullException(nameof(planner));

  /// <summary>Whether the map takes an item at a place; a tray needs room for its enclosure as well, which may not cover a window.</summary>
  /// <param name="place">The place; also of anything else.</param>
  /// <returns>True when nothing forbids it.</returns>
  public bool Accepts(LayoutPlace place)
  {
    if (!_planner.Accepts(place)) return false;
    if (EnclosureFor(place.Item.Key) is not { } enclosure) return true;
    var type = CatalogEntries.AddEntityType(_planner.Editor, _planner.Context.Catalog, enclosure.Key);
    return _planner.Editor.FindEntityConflicts(new LilEntitySpec
    {
      Kind = EnEntityKind.Prop, Type = type, SpaceId = _planner.SpaceId, Rotation = place.Rotation, Anchor = place.Anchor, Mount = EnMount.None,
      Position = place.Position + new Vector3(0, 0, place.Item.BoxMax.Z),
    }).Count == 0;
  }

  /// <summary>Put an item in its place, and its enclosure when it is a tray.</summary>
  /// <param name="place">The place.</param>
  /// <returns>Id of the item; null when the map refuses it.</returns>
  public int? Add(LayoutPlace place)
  {
    var id = _planner.Add(place);
    if (id is null || EnclosureFor(place.Item.Key) is not { } enclosure) return id;
    _planner.Add(enclosure.Key, new LilEntitySpec
    {
      Kind = EnEntityKind.Prop, Rotation = place.Rotation, Anchor = place.Anchor, Mount = EnMount.None, Support = id.Value,
      Position = place.Position + new Vector3(0, 0, place.Item.BoxMax.Z),
    });
    return id;
  }

  /// <summary>The enclosure of a tray; null for anything else, and when the theme has none of its size.</summary>
  private ThmCandidate<ThmAsset>? EnclosureFor(string key)
  {
    if (_enclosures.TryGetValue(key, out var known)) return known;
    var asset = _planner.Context.Catalog.Assets.Assets[key];
    ThmCandidate<ThmAsset>? drawn = null;
    if (asset.Tags.Contains(Tray))
    {
      var size = asset.BoxMax!.Value - asset.BoxMin!.Value;
      drawn = _planner.Choose([Enclosure], size with { Z = float.MaxValue }) is [var first, ..] ? first : null;
    }
    _enclosures.Add(key, drawn);
    return drawn;
  }
}
