using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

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
  /// Tags of what may hang on the room's side of its windows, such as curtains or blinds; one is drawn for all of them. Empty: they
  /// stay bare.
  /// </summary>
  public IReadOnlyList<string> WindowDressing { get; init; } = [];
}
