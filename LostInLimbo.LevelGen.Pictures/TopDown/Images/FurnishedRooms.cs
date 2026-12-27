using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Images;

namespace LostInLimbo.LevelGen.Pictures.TopDown.Images;

/// <summary>Bathrooms and toilets of home from above, at their smallest and at larger sizes, as their builders furnish them.</summary>
internal sealed class FurnishedRooms : IPicture
{
  /// <summary>Seeds drawn per size.</summary>
  private const int Seeds = 5;

  /// <inheritdoc/>
  public string Name => "furnished-rooms";

  /// <inheritdoc/>
  public string Description => "Bathrooms and toilets from above, five seeds of each size.";

  /// <inheritdoc/>
  public Sheet Layout()
  {
    SheetRow Row(string title, AMapBuilder builder, LilPoint size) => new(title, Enumerable.Range(1, Seeds)
      .Select(seed => new TopDownFigure($"Seed {seed}", FurnishedRoom.Boxes(builder, size, seed, RoomFurniture.ColorOf))).ToList());
    var (bathroom, toilet) = (new BathroomBuilder(RoomTuning.Default), new ToiletBuilder(RoomTuning.Default));
    var withWindow = new BathroomBuilder(RoomTuning.Default with { BathroomWindowChance = 1f });
    return new Sheet("Bathrooms and toilets of home, seen from above",
      "The grid is 1 m. Walls, door and window as the library cuts them, furniture where it draws it; lamps, and mirrors over the sinks, are left out.",
      [
        Row("1. Bathroom, 2 × 2 m: the smallest", bathroom, new LilPoint(2, 2, 3)),
        Row("2. Bathroom, 2 × 3 m: the usual one", bathroom, new LilPoint(2, 3, 3)),
        Row("3. Bathroom, 2 × 3 m, always with a window, which is rare otherwise", withWindow, new LilPoint(2, 3, 3)),
        Row("4. Bathroom, 3 × 4 m", bathroom, new LilPoint(3, 4, 3)),
        Row("5. Toilet, 1 × 2 m: the smallest and usual one", toilet, new LilPoint(1, 2, 3)),
        Row("6. Toilet, 2 × 2 m", toilet, new LilPoint(2, 2, 3)),
      ],
      RoomFurniture.Legend())
    {
      FigureHeight = 260,
    };
  }
}
