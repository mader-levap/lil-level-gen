using LostInLimbo.LevelGen.Pictures.Drawing;

namespace LostInLimbo.LevelGen.Pictures.TopDown;

/// <summary>The things room plans show and their colors, the same in every plan. A new room's furniture is added here.</summary>
internal static class RoomFurniture
{
  /// <summary>What is drawn, by tag of its asset: name in the legend and color. The first tag an asset has counts.</summary>
  private static readonly (string Tag, string Text, string Color)[] Things =
  [
    ("t.toilet", "toilet", "#4f8fd0"), ("t.bidet", "bidet", "#8fd3f4"), ("t.sink", "sink", "#3aa6a0"), ("t.tub", "bath", "#7d6fd1"), ("t.shower", "shower", "#b06fd1"),
    ("t.wallcabinet", "wall cabinet", "#e07b39"), ("t.wallshelf", "wall shelf", "#c9a227"),
    ("t.paperholder", "paper holder", "#d62728"), ("t.paperroll.tube", "empty paper tube", "#a48c6c"), ("t.paperroll.hung", "toilet paper", "#ffb3b3"), ("t.paperroll", "spare toilet paper", "#ffe0e0"),
    ("t.towelrail", "towel rail", "#2f8f4e"), ("t.laundrybasket", "laundry basket", "#8c5a3c"),
    ("t.mat", "mat", "#b9e4d0"), ("t.washingmachine", "washing machine", "#f4f4f4"),
    ("t.mirror.large", "large mirror", "#00b8d9"), ("t.radiator.bath", "radiator", "#e377c2"),
    ("t.lamp.spot", "halogen lamp", "#ffffff"),
  ];

  /// <summary>Color of an asset with some tags; null for what isn't drawn.</summary>
  public static string? ColorOf(IReadOnlyList<string> tags) =>
    Things.Where(thing => tags.Contains(thing.Tag)).Select(thing => thing.Color).FirstOrDefault();

  /// <summary>Legend entries of all things, doors and windows.</summary>
  public static IReadOnlyList<LegendEntry> Legend() =>
  [
    .. Things.Select(thing => new LegendEntry(thing.Text, thing.Color)),
    new LegendEntry("door", Palette.Of("door").Top), new LegendEntry("window", Palette.Of("window").Top),
  ];
}
