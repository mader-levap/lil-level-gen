using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Images;

/// <summary>Bathrooms and toilets of home from above, at their smallest and at larger sizes, as their builders furnish them.</summary>
internal sealed class FurnishedRooms : IPicture
{
  /// <summary>Seeds drawn per size.</summary>
  private const int Seeds = 5;

  /// <summary>What is drawn, by tag of its asset: name in the legend and color. The first tag an asset has counts.</summary>
  internal static readonly (string Tag, string Text, string Color)[] Things =
  [
    ("t.toilet", "toilet", "#4f8fd0"), ("t.sink", "sink", "#3aa6a0"), ("t.tub", "bath", "#7d6fd1"), ("t.shower", "shower", "#b06fd1"),
    ("t.wallcabinet", "wall cabinet", "#e07b39"), ("t.wallshelf", "wall shelf", "#c9a227"),
    ("t.paperholder", "paper holder", "#d62728"), ("t.towelrail", "towel rail", "#2f8f4e"), ("t.laundrybasket", "laundry basket", "#8c5a3c"),
  ];

  /// <inheritdoc/>
  public string Name => "furnished-rooms";

  /// <inheritdoc/>
  public string Description => "Bathrooms and toilets from above, five seeds of each size.";

  /// <inheritdoc/>
  public IReadOnlyList<Scene> Scenes() => []; // whole rooms, not walls put together by hand

  /// <inheritdoc/>
  public Sheet Layout(PictureBoxes boxes)
  {
    SheetRow Row(string title, string builder, LilPoint size) => new(title, Enumerable.Range(1, Seeds)
      .Select(seed => new Figure($"Seed {seed}", FurnishedRoom.Boxes(builder, size, seed, ColorOf)) { View = EnView.Top, HasGrid = true }).ToList());
    return new Sheet("Bathrooms and toilets of home, seen from above",
      "The grid is 1 m. Walls, door and window as the library cuts them, furniture where it draws it; lamps, and mirrors over the sinks, are left out.",
      [
        Row("1. Bathroom, 2 × 2 m: the smallest", "room.bathroom", new LilPoint(2, 2, 3)),
        Row("2. Bathroom, 2 × 3 m: the usual one", "room.bathroom", new LilPoint(2, 3, 3)),
        Row("3. Bathroom, 3 × 4 m", "room.bathroom", new LilPoint(3, 4, 3)),
        Row("4. Toilet, 1 × 2 m: the smallest and usual one", "room.toilet", new LilPoint(1, 2, 3)),
        Row("5. Toilet, 2 × 2 m", "room.toilet", new LilPoint(2, 2, 3)),
      ],
      [
        .. Things.Select(thing => new LegendEntry(thing.Text, thing.Color)),
        new LegendEntry("door", Palette.Of("door").Top), new LegendEntry("window", Palette.Of("window").Top),
      ])
    {
      FigureHeight = 260,
    };
  }

  /// <summary>Color of an asset with some tags; null for what isn't drawn.</summary>
  internal static string? ColorOf(IReadOnlyList<string> tags) =>
    Things.Where(thing => tags.Contains(thing.Tag)).Select(thing => thing.Color).FirstOrDefault();
}
