using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Images;

/// <summary>Unnaturally large bathrooms and toilets of home from above, one row per way to arrange their furniture.</summary>
internal sealed class LargeRooms : IPicture
{
  /// <summary>Sizes of the bathrooms drawn, cells.</summary>
  private static readonly LilPoint Smaller = new(8, 8, 3), Larger = new(16, 12, 3);

  /// <inheritdoc/>
  public string Name => "large-rooms";

  /// <inheritdoc/>
  public string Description => "Unnaturally large bathrooms and toilets from above, with every arrangement, with and without dividing walls.";

  /// <inheritdoc/>
  public IReadOnlyList<Scene> Scenes() => []; // whole rooms, not walls put together by hand

  /// <inheritdoc/>
  public Sheet Layout(PictureBoxes boxes)
  {
    var off = new LargeRoomTuning { FilledWeight = 0, SpreadWeight = 0, BunchedWeight = 0, CopiesWeight = 0, VariedWeight = 0, RowsWeight = 0 };
    return new Sheet("Unnaturally large bathrooms and toilets of home, seen from above",
      "The grid is 1 m. The arrangement and whether there are dividing walls are set by hand here; the builder draws both. Lamps and mirrors are left out.",
      [
        Row("1. Copies: one set of furniture, the same all over the room", off with { FilledWeight = 1, CopiesWeight = 1 }),
        Row("2. Varied: sets of furniture all over the room, each laid out for itself", off with { FilledWeight = 1, VariedWeight = 1 }),
        Row("3. Rows: one kind of furniture per row", off with { FilledWeight = 1, RowsWeight = 1 }),
        Row("4. Bunched up: one to three sets in one place", off with { BunchedWeight = 1 }),
        Row("5. Spread out: one set, anywhere", off with { SpreadWeight = 1 }),
        new SheetRow("6. Toilet, 6 × 8 m, as its builder draws it",
          Enumerable.Range(1, 4).Select(seed => Figure($"Seed {seed}", new ToiletBuilder(RoomTuning.Default), new LilPoint(8, 6, 3), seed)).ToList()),
      ],
      [
        .. FurnishedRooms.Things.Select(thing => new LegendEntry(thing.Text, thing.Color)),
        new LegendEntry("door", Palette.Of("door").Top), new LegendEntry("window", Palette.Of("window").Top),
        new LegendEntry("dividing wall below the ceiling", FurnishedRoom.LowWallColor),
      ])
    {
      FigureHeight = 340,
    };
  }

  /// <summary>Bathrooms of one arrangement: two sizes, each without and with dividing walls.</summary>
  private static SheetRow Row(string title, LargeRoomTuning tuning)
  {
    var figures = new List<Figure>();
    foreach (var (size, seed) in new[] { (Smaller, 1), (Larger, 2) })
      foreach (var chance in new[] { 0f, 1f })
      {
        var builder = new BathroomBuilder(RoomTuning.Default with { Large = tuning with { FilledDividerChance = chance, OtherDividerChance = chance } });
        figures.Add(Figure($"{size.X} × {size.Y} m{(chance > 0 ? ", divided" : "")}", builder, size, seed));
      }
    return new SheetRow(title, figures);
  }

  /// <summary>One room.</summary>
  private static Figure Figure(string caption, AMapBuilder builder, LilPoint size, long seed) =>
    new(caption, FurnishedRoom.Boxes(builder, size, seed, FurnishedRooms.ColorOf)) { View = EnView.Top, HasGrid = true };
}
