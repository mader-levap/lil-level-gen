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
/// Showers: a cabin in one piece, or a tray with a screen or a curtain standing on it. One set per area, which draws its enclosure once;
/// each tray then gets the version of it for the walls it touches. Deterministic for the same map and random sequence.
/// </summary>
internal sealed class ShowerSet
{
  /// <summary>Role of everything one can shower in.</summary>
  public const string Shower = "t.shower";

  /// <summary>Tag of a shower that needs an enclosure.</summary>
  public const string Tray = "t.shower.tray";

  /// <summary>Role of what goes around a tray.</summary>
  public const string Enclosure = "t.shower.enclosure";

  /// <summary>
  /// Beginning of the tag that says which kind of enclosure one is, such as a screen: all versions of it have the same.
  /// </summary>
  public const string KindPrefix = Enclosure + ".";

  /// <summary>
  /// Beginning of the tags of a version that is open toward walls, and needs them there: back, left (-X) and right (+X). A version without such a tag
  /// is closed all around and fits anywhere.
  /// </summary>
  public const string WallPrefix = "t.shower.wall.";

  /// <summary>The sides of an enclosure that may be open, as in its tags, and where they are in its frame. The front never is.</summary>
  private static readonly (string Tag, Vector3 Toward)[] Sides =
    [(WallPrefix + "back", -Vector3.UnitY), (WallPrefix + "left", -Vector3.UnitX), (WallPrefix + "right", Vector3.UnitX)];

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
  public LayoutItem WithEnclosure(LayoutItem item) => EnclosureFor(item.Key) is { } enclosure ? Enclosed(item, [enclosure]) : item;

  /// <summary>As <see cref="WithEnclosure"/>, but with the space of every enclosure a tray may get, for when none is drawn yet.</summary>
  /// <param name="item">The item; also anything else.</param>
  /// <param name="asset">Its asset.</param>
  /// <param name="enclosuresOf">Finds the enclosures whose boxes are no larger than a size.</param>
  /// <returns>The tray with that space; the item itself when nothing goes around it.</returns>
  public static LayoutItem WithAnyEnclosure(LayoutItem item, ThmAsset asset, Func<Vector3, IReadOnlyList<ThmCandidate<ThmAsset>>> enclosuresOf) =>
    asset.Tags.Contains(Tray) && enclosuresOf(LargestEnclosure(asset)) is { Count: > 0 } enclosures ? Enclosed(item, enclosures) : item;

  /// <summary>A tray that also takes the space of enclosures standing on it.</summary>
  private static LayoutItem Enclosed(LayoutItem tray, IReadOnlyList<ThmCandidate<ThmAsset>> enclosures)
  {
    var up = new Vector3(0, 0, tray.Box.Max.Z);
    return tray with
    {
      MapCollisions =
      [
        .. tray.MapCollisions,
        .. enclosures.SelectMany(enclosure => LayoutItem.Of(enclosure.Key, enclosure.Entry).MapCollisions)
          .Select(collision => collision with { Min = collision.Min + up, Max = collision.Max + up }),
      ],
    };
  }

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
      Position = place.Position + new Vector3(0, 0, place.Item.Box.Max.Z),
    }).Count == 0;
  }

  /// <summary>Put an item in its place, and its enclosure when it is a tray.</summary>
  /// <param name="place">The place.</param>
  /// <returns>Id of the item; null when the map refuses it.</returns>
  public int? Add(LayoutPlace place)
  {
    var id = _planner.Add(place);
    if (id is null || EnclosureFor(place.Item.Key) is not { } enclosure) return id;
    var spec = new LilEntitySpec
    {
      Kind = EnEntityKind.Prop, Rotation = place.Rotation, Anchor = place.Anchor, Mount = EnMount.None, Support = id.Value,
      Position = place.Position + new Vector3(0, 0, place.Item.Box.Max.Z),
    };
    var version = VersionFor(enclosure, WallsAt(id.Value, place.Wall, spec.Position, enclosure.Entry));
    if (_planner.Add(version, spec) is null && version != enclosure.Key) _planner.Add(enclosure.Key, spec);
    return id;
  }

  /// <summary>Tags of the sides at which an enclosure on a tray touches a wall.</summary>
  /// <param name="tray">Id of the tray.</param>
  /// <param name="wall">Side of the room it has its back to; there may be no wall.</param>
  /// <param name="position">Position of the enclosure.</param>
  /// <param name="enclosure">The enclosure.</param>
  private IReadOnlyList<string> WallsAt(int tray, EnMount wall, Vector3 position, ThmAsset enclosure)
  {
    var map = _planner.Context.Map;
    // What stands on something is drawn with the shift of that.
    var pivot = position + DrawnFit.Of(map, map.Entities[tray - 1]).Shift;
    var (a, b) = (pivot + WallFrame.Turn(wall, enclosure.Box!.Min), pivot + WallFrame.Turn(wall, enclosure.Box.Max));
    var (min, max) = (Vector3.Min(a, b), Vector3.Max(a, b));
    return Sides.Where(side => _planner.IsWallAt(MountToward(WallFrame.Turn(wall, side.Toward)), min, max)).Select(side => side.Tag).ToList();
  }

  /// <summary>The wall side in a direction along an axis.</summary>
  private static EnMount MountToward(Vector3 direction) => WallFrame.Walls.Single(wall => Vector3.Dot(DrawnFit.Outward(wall), direction) > 0.5f);

  /// <summary>Key of the version of an enclosure that is open exactly at some sides; that of the enclosure itself when the theme has none.</summary>
  private string VersionFor(ThmCandidate<ThmAsset> enclosure, IReadOnlyList<string> walls)
  {
    if (walls.Count == 0 || enclosure.Entry.Tags.FirstOrDefault(tag => tag.StartsWith(KindPrefix, StringComparison.Ordinal)) is not { } kind)
      return enclosure.Key;
    var versions = _planner.Candidates([kind]).Where(other => other.Entry.Box == enclosure.Entry.Box
      && other.Entry.Tags.Where(IsWallTag).ToHashSet().SetEquals(walls)).ToList();
    return versions.Count > 0 ? versions[0].Key : enclosure.Key;
  }

  /// <summary>Whether a tag says that an enclosure needs a wall.</summary>
  private static bool IsWallTag(string tag) => tag.StartsWith(WallPrefix, StringComparison.Ordinal);

  /// <summary>The enclosure of a tray; null for anything else, and when the theme has none of its size.</summary>
  private ThmCandidate<ThmAsset>? EnclosureFor(string key)
  {
    if (_enclosures.TryGetValue(key, out var known)) return known;
    var asset = _planner.Context.Catalog.Assets.Assets[key];
    ThmCandidate<ThmAsset>? drawn = null;
    if (asset.Tags.Contains(Tray))
      // Only of the versions that fit anywhere: which walls there are isn't known before the tray has its place.
      drawn = _planner.FirstDrawn(_planner.Candidates([Enclosure], LargestEnclosure(asset)).Where(enclosure => !enclosure.Entry.Tags.Any(IsWallTag)).ToList())
        is [var first, ..] ? first : null;
    _enclosures.Add(key, drawn);
    return drawn;
  }
}
