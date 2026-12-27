using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Images;

namespace LostInLimbo.LevelGen.Pictures.TopDown.Images;

/// <summary>
/// Bathrooms and toilets of home from above that are more than twice as large as usual but not huge, so they get several sets of furniture. See
/// <see cref="LargeRooms"/> for the huge ones.
/// </summary>
internal sealed class LargerRooms : IPicture
{
  /// <summary>Sizes of the bathrooms, cells.</summary>
  private static readonly LilPoint[] Bathrooms = [new(3, 5, 3), new(4, 4, 3), new(4, 5, 3), new(4, 7, 3)];

  /// <summary>Sizes of the bathrooms that are large on purpose, cells; the last two are too large even so.</summary>
  private static readonly LilPoint[] GrandBathrooms = [new(4, 4, 3), new(5, 6, 3), new(6, 6, 3), new(7, 7, 3)];

  /// <summary>Sizes of the toilets, cells.</summary>
  private static readonly LilPoint[] Toilets = [new(2, 3, 3), new(3, 3, 3), new(4, 4, 3), new(4, 5, 3)];

  /// <inheritdoc/>
  public string Name => "larger-rooms";

  /// <inheritdoc/>
  public string Description => "Bathrooms and toilets from above that get several sets of furniture, with and without a dividing wall.";

  /// <inheritdoc/>
  public Sheet Layout() => new("Bathrooms and toilets of home that are larger than they should be, seen from above",
    "The grid is 1 m. Whether there is a dividing wall is set by hand; the builder draws it. Of lamps only halogens are shown, and no small mirrors over sinks.",
    [
      Row("1. Bathrooms: one set of furniture per 6 m², at most four", tuning => new BathroomBuilder(tuning), Bathrooms, false),
      Row("2. Other bathrooms, with a dividing wall", tuning => new BathroomBuilder(tuning), Bathrooms, true),
      Row("3. Toilets: one set per 2 m², at most four", tuning => new ToiletBuilder(tuning), Toilets, false),
      Row("4. Other toilets, with a dividing wall where there is room for one", tuning => new ToiletBuilder(tuning), Toilets, true),
      Row("5. Bathrooms that are large on purpose, as in a mansion: one set per 16 m²", tuning => new BathroomBuilder(tuning), GrandBathrooms, true,
        BathroomBuilder.GrandTag),
    ],
    [
      .. RoomFurniture.Legend(), new LegendEntry("dividing wall below the ceiling", FurnishedRoom.LowWallColor),
    ])
  {
    FigureHeight = 300,
  };

  /// <summary>One room of each size, each with a seed of its own.</summary>
  private static SheetRow Row(string title, Func<RoomTuning, AMapBuilder> builderOf, IReadOnlyList<LilPoint> sizes, bool isDivided,
    params string[] tags)
  {
    var builder = builderOf(RoomTuning.Default with { Large = new LargeRoomTuning { FilledDividerChance = isDivided ? 1 : 0 } });
    return new SheetRow(title, sizes.Select((size, index) => new TopDownFigure($"{size.X} × {size.Y} m",
      FurnishedRoom.Plan(builder, size, index + (isDivided ? 5 : 1), RoomFurniture.ColorOf, tags))).ToList());
  }
}
