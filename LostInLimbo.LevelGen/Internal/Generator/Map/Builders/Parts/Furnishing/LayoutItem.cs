using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Something that stands on the floor with its back against a wall, as <see cref="FixtureLayout"/> sees it.</summary>
/// <param name="Key">Key of its asset.</param>
/// <param name="Box">Its box; its back is at the lowest Y.</param>
/// <param name="Clearances">The boxes of floor it keeps clear, in the same frame; only X and Y count.</param>
internal sealed record LayoutItem(string Key, LilLocalBox Box, IReadOnlyList<LilLocalBox> Clearances)
{
  /// <summary>Size along the wall, meters.</summary>
  public float Width => Box.Max.X - Box.Min.X;

  /// <summary>Size away from the wall, meters.</summary>
  public float Depth => Box.Max.Y - Box.Min.Y;

  /// <summary>Its map collision box, the space other items leave free; its box unless its asset says otherwise.</summary>
  public LilLocalBox MapCollision { get; init; } = Box;

  /// <summary>Whether it looks best at the end of a wall, like a bath or a shower.</summary>
  public bool PrefersCorner { get; init; }

  /// <summary>
  /// How well a place suits it, lower is better; null when every place is as good. Only the order of the search follows it.
  /// </summary>
  public Func<LayoutPlace, int>? Rank { get; init; }

  /// <summary>The item of an entity asset.</summary>
  /// <param name="key">Key of the asset.</param>
  /// <param name="asset">The asset; it has a box, as every checked entity asset.</param>
  /// <returns>The item.</returns>
  public static LayoutItem Of(string key, ThmAsset asset) => new(key, asset.Box!,
    asset.Clearance.Where(clearance => (clearance.Occupancy & EnOccupancy.Body) != 0).Select(clearance => clearance.Box).ToArray())
  {
    MapCollision = asset.MapCollisions.Count == 0 ? asset.Box! : new LilLocalBox(asset.MapCollisions[0].Min, asset.MapCollisions[0].Max),
  };

  /// <summary>Whether another item takes the same space, so that one fits exactly where the other does.</summary>
  /// <param name="other">The other item.</param>
  /// <returns>True when boxes, map collision boxes and clearances are equal.</returns>
  public bool TakesSameSpace(LayoutItem other) =>
    Box == other.Box && MapCollision == other.MapCollision && Clearances.SequenceEqual(other.Clearances);
}
