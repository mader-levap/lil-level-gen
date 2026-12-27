using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>
/// What a builder would like an area to be (<see cref="AMapBuilder.Demand"/>). It describes normal results and is no limit: a
/// builder copes with any size it gets.
/// </summary>
internal sealed record RoomDemand
{
  /// <summary>Any size, no windows.</summary>
  public static RoomDemand Any { get; } = new();

  /// <summary>Size in cells of the smallest box of a normal result; X and Y may be swapped. Null: any.</summary>
  public LilPoint? Smallest { get; init; }

  /// <summary>Size in cells of the preferred box; X and Y may be swapped. Null: any.</summary>
  public LilPoint? Preferred { get; init; }

  /// <summary>Windows it wants.</summary>
  public EnWindowWish Windows { get; init; }

  /// <summary>
  /// Chance, from 0 to 1, that it gets them at all; otherwise it has none. Whoever creates the area draws it, once, with
  /// <see cref="DrawWindows"/>.
  /// </summary>
  public float WindowChance { get; init; } = 1f;

  /// <summary>
  /// Tags of what may hang on the room's side of its windows, such as curtains or blinds; one is drawn for all of them. Empty: they
  /// stay bare.
  /// </summary>
  public IReadOnlyList<string> WindowDressing { get; init; } = [];

  /// <summary>Draw whether an area with this demand gets windows.</summary>
  /// <param name="random">Random sequence; used only when there is something to draw.</param>
  /// <returns>This demand, or the same without windows.</returns>
  public RoomDemand DrawWindows(SeededRandom random) =>
    Windows == EnWindowWish.None || random.NextBool(WindowChance) ? this : this with { Windows = EnWindowWish.None };
}
