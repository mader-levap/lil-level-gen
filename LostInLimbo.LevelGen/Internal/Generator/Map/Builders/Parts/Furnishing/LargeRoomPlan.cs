using System;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>How the furniture of an unnaturally large room is arranged.</summary>
internal enum EnLargeRoomStyle : byte
{
  /// <summary>The furniture of one room, anywhere in it.</summary>
  Spread,

  /// <summary>The furniture of a few rooms close together, the rest empty.</summary>
  Bunched,

  /// <summary>One set of furniture, laid out the same way all over the room.</summary>
  Copies,

  /// <summary>Sets of furniture all over the room, each laid out for itself.</summary>
  Varied,

  /// <summary>Rows of one kind of furniture each, all over the room.</summary>
  Rows,

  /// <summary>Several sets of furniture, each thing anywhere in the room. For rooms too large for one set and too small for the others.</summary>
  Loose,
}

/// <summary>
/// What an unnaturally large room becomes. Drawn from the area's seed alone, so every step of the room gets the same plan, and rooms of
/// ordinary size don't notice.
/// </summary>
/// <param name="Style">How the furniture is arranged.</param>
/// <param name="HasDividers">Whether it gets dividing walls.</param>
/// <param name="IsTurned">Whether its rows run along Y instead of X.</param>
/// <param name="Usual">Usual size of such a room in cells.</param>
/// <param name="Seed">Seed of everything else that is drawn for it.</param>
internal sealed record LargeRoomPlan(EnLargeRoomStyle Style, bool HasDividers, bool IsTurned, LilPoint Usual, long Seed)
{
  /// <summary>Whether furniture stands all over the room.</summary>
  public bool IsFilled => Style is EnLargeRoomStyle.Copies or EnLargeRoomStyle.Varied or EnLargeRoomStyle.Rows or EnLargeRoomStyle.Loose;

  /// <summary>Whether the room is so large that it may also stay empty on purpose.</summary>
  public bool IsHuge => Style != EnLargeRoomStyle.Loose;

  /// <summary>Plan a room.</summary>
  /// <param name="floorCells">Cells of its floor.</param>
  /// <param name="usual">Usual size of such a room in cells; null for one that has no usual size and so is never too large.</param>
  /// <param name="areaSeed">Seed of the area.</param>
  /// <param name="tuning">The tuning.</param>
  /// <returns>The plan; null for a room that isn't unnaturally large.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="tuning"/> is null.</exception>
  public static LargeRoomPlan? Of(int floorCells, LilPoint? usual, long areaSeed, LargeRoomTuning tuning)
  {
    if (tuning is null) throw new ArgumentNullException(nameof(tuning));
    if (usual is not { } size || floorCells <= tuning.OrdinaryFloors * size.X * size.Y) return null;

    var seed = SeedDerivation.Derive(areaSeed, SeedChannels.LargeRoom);
    var random = new SeededRandom(seed);
    if (floorCells < tuning.LeastHugeCells || floorCells < tuning.HugeFloors * size.X * size.Y)
      return new LargeRoomPlan(EnLargeRoomStyle.Loose, random.NextBool(tuning.FilledDividerChance), false, size, seed);

    var style = Draw(random, (EnLargeRoomStyle.Spread, tuning.SpreadWeight), (EnLargeRoomStyle.Bunched, tuning.BunchedWeight),
      (EnLargeRoomStyle.Copies, tuning.FilledWeight));
    if (style == EnLargeRoomStyle.Copies)
      style = Draw(random, (EnLargeRoomStyle.Copies, tuning.CopiesWeight), (EnLargeRoomStyle.Varied, tuning.VariedWeight),
        (EnLargeRoomStyle.Rows, tuning.RowsWeight));
    var plan = new LargeRoomPlan(style, false, random.NextBool(0.5f), size, seed);
    return plan with { HasDividers = random.NextBool(plan.IsFilled ? tuning.FilledDividerChance : tuning.OtherDividerChance) };
  }

  /// <summary>How many sets of furniture to try when each thing may stand anywhere: one per whole usual floor.</summary>
  /// <param name="floorCells">Cells of the room's floor.</param>
  /// <param name="tuning">The tuning.</param>
  /// <returns>The number, from 1 to <see cref="LargeRoomTuning.MostLooseSets"/>.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="tuning"/> is null.</exception>
  public int LooseSets(int floorCells, LargeRoomTuning tuning)
  {
    if (tuning is null) throw new ArgumentNullException(nameof(tuning));
    return Math.Clamp(floorCells / (Usual.X * Usual.Y), 1, tuning.MostLooseSets);
  }

  /// <summary>A random generator for one part of the work, independent of all others.</summary>
  /// <param name="part">Number of the part; not 0 for two parts at once.</param>
  /// <returns>The generator, the same for every call with the same number.</returns>
  public SeededRandom RandomFor(int part) => new(SeedDerivation.Derive(Seed, part));

  /// <summary>Draw a style by weight.</summary>
  private static EnLargeRoomStyle Draw(SeededRandom random, params (EnLargeRoomStyle Style, float Weight)[] choices)
  {
    var sum = 0f;
    foreach (var (_, weight) in choices) sum += weight;
    var point = random.NextFloat(0f, 1f) * sum;
    var last = choices[0].Style;
    foreach (var (style, weight) in choices)
    {
      if (weight <= 0) continue;
      last = style;
      if (point < weight) return style;
      point -= weight;
    }
    return last;
  }
}
