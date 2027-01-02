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
/// Showers: a cabin in one piece, or a tray with a screen or a curtain on it. The tray holds it, where it has a hold for it; otherwise it stands on the
/// tray, which then needs a surface all over its top. One set per area, which draws its enclosure once;
/// the planner then gives each tray the version of it for the walls it touches. Deterministic for the same map and random sequence.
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

  /// <summary>
  /// An item as the search for places has to see it: a tray takes the space of its enclosure too, which is much higher and is put on it
  /// only after everything has a place.
  /// </summary>
  /// <param name="item">The item; also anything else.</param>
  /// <returns>The tray with that space; the item itself when nothing goes around it.</returns>
  public LayoutItem WithEnclosure(LayoutItem item) => EnclosureFor(item.Key) is { } enclosure ? Enclosed(item, AssetOf(item.Key), [enclosure]) : item;

  /// <summary>As <see cref="WithEnclosure"/>, but with the space of every enclosure a tray may get, for when none is drawn yet.</summary>
  /// <param name="item">The item; also anything else.</param>
  /// <param name="asset">Its asset.</param>
  /// <param name="enclosuresOf">Finds the enclosures whose boxes are no larger than a size.</param>
  /// <returns>The tray with that space; the item itself when nothing goes around it.</returns>
  public static LayoutItem WithAnyEnclosure(LayoutItem item, ThmAsset asset, Func<Vector3, IReadOnlyList<ThmCandidate<ThmAsset>>> enclosuresOf) =>
    asset.Tags.Contains(Tray) && enclosuresOf(LargestEnclosure(asset)) is { Count: > 0 } enclosures ? Enclosed(item, asset, enclosures) : item;

  /// <summary>A tray that also takes the space of enclosures standing on it.</summary>
  private static LayoutItem Enclosed(LayoutItem tray, ThmAsset asset, IReadOnlyList<ThmCandidate<ThmAsset>> enclosures)
  {
    var offset = PlaceOn(asset).Offset;
    return tray with
    {
      MapCollisions =
      [
        .. tray.MapCollisions,
        .. enclosures.SelectMany(enclosure => LayoutItem.Of(enclosure.Key, enclosure.Entry).MapCollisions)
          .Select(collision => collision with { Min = collision.Min + offset, Max = collision.Max + offset }),
      ],
    };
  }

  /// <summary>Where the enclosure of a tray goes: to the first place that holds enclosures, or else on top of the tray.</summary>
  /// <param name="tray">Asset of the tray.</param>
  /// <returns>Index of the hold, null without one; and where the pivot of the enclosure is, meters, in the frame of the tray.</returns>
  private static (int? Hold, Vector3 Offset) PlaceOn(ThmAsset tray)
  {
    for (var index = 0; index < tray.Holds.Count; index++)
      if (tray.Holds[index].Takes == Enclosure) return (index, tray.Holds[index].Position);
    return (null, new Vector3(0, 0, tray.Box!.Max.Z));
  }

  /// <summary>An asset of the area's catalog.</summary>
  private ThmAsset AssetOf(string key) => _planner.Context.Catalog.Assets.Assets[key];

  /// <summary>Size of the largest box that fits on a tray, however high.</summary>
  private static Vector3 LargestEnclosure(ThmAsset tray) => (tray.Box!.Max - tray.Box.Min) with { Z = float.MaxValue };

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
      Position = place.Position + Vector3.Transform(PlaceOn(AssetOf(place.Item.Key)).Offset, place.Rotation),
    }).Count == 0;
  }

  /// <summary>Put an item in its place, and its enclosure when it is a tray.</summary>
  /// <param name="place">The place.</param>
  /// <returns>Id of the item; null when the map refuses it.</returns>
  public int? Add(LayoutPlace place)
  {
    var id = _planner.Add(place);
    if (id is null || EnclosureFor(place.Item.Key) is not { } enclosure) return id;
    var (hold, offset) = PlaceOn(AssetOf(place.Item.Key));
    _planner.Add(enclosure.Key, new LilEntitySpec
    {
      Kind = EnEntityKind.Prop, Rotation = place.Rotation, Anchor = place.Anchor, Mount = EnMount.None, Support = id.Value, Hold = hold,
      Position = place.Position + Vector3.Transform(offset, place.Rotation),
    });
    return id;
  }

  /// <summary>The enclosure of a tray; null for anything else, and when the theme has none of its size.</summary>
  private ThmCandidate<ThmAsset>? EnclosureFor(string key)
  {
    if (_enclosures.TryGetValue(key, out var known)) return known;
    var asset = AssetOf(key);
    ThmCandidate<ThmAsset>? drawn = null;
    if (asset.Tags.Contains(Tray))
      drawn = _planner.FirstDrawn(_planner.Candidates([Enclosure], LargestEnclosure(asset))) is [var first, ..] ? first : null;
    _enclosures.Add(key, drawn);
    return drawn;
  }
}
