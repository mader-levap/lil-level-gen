namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>Settings of rooms that are far larger than they should be. Immutable. Chances are from 0 to 1.</summary>
internal sealed record LargeRoomTuning
{
  /// <summary>Up to how many times its usual floor a room is ordinary; any larger one counts as large. At least 1.</summary>
  public float OrdinaryFloors { get; init; } = 2f;

  /// <summary>How many times its usual floor a large room needs to be huge. A smaller one always gets several sets of furniture.</summary>
  public float HugeFloors { get; init; } = 5f;

  /// <summary>Least floor of a huge room, cells.</summary>
  public int LeastHugeCells { get; init; } = 26;

  /// <summary>
  /// Most sets of furniture that stand anywhere in a room, at least 1. A filled huge room with place for fewer patches than this is furnished
  /// that way too.
  /// </summary>
  public int MostLooseSets { get; init; } = 4;

  #region Outcomes of huge rooms

  /// <summary>Weight of a room full of repeating furniture; the weights are at least 0, and one of them is above 0.</summary>
  public float FilledWeight { get; init; } = 0.6f;

  /// <summary>Weight of an empty room with its few things spread out.</summary>
  public float SpreadWeight { get; init; } = 0.2f;

  /// <summary>Weight of an empty room with its things close together in one place.</summary>
  public float BunchedWeight { get; init; } = 0.2f;

  /// <summary>Weight of a filled room where one set is copied; the same rules as above.</summary>
  public float CopiesWeight { get; init; } = 1f;

  /// <summary>Weight of a filled room where every set is laid out anew.</summary>
  public float VariedWeight { get; init; } = 1f;

  /// <summary>Weight of a filled room with a kind of furniture per row.</summary>
  public float RowsWeight { get; init; } = 1f;

  /// <summary>Least part of its places a filled room uses, above 0 up to 1; the most is all of them.</summary>
  public float LeastFilled { get; init; } = 0.7f;

  /// <summary>Most sets that stand together in a bunched room; the least is one.</summary>
  public int MostBunched { get; init; } = 3;

  #endregion

  #region Dividers

  /// <summary>Chance of dividing walls in a filled room, huge or not.</summary>
  public float FilledDividerChance { get; init; } = 0.6f;

  /// <summary>Chance of dividing walls in any other huge room.</summary>
  public float OtherDividerChance { get; init; } = 0.25f;

  /// <summary>Cells of floor per dividing wall; every started one counts. Above 0.</summary>
  public int CellsPerDivider { get; init; } = 30;

  /// <summary>Chance that a dividing wall starts at a wall of the room; the others stand alone.</summary>
  public float AttachedChance { get; init; } = 0.75f;

  /// <summary>Chance that a dividing wall reaches the ceiling.</summary>
  public float FullHeightChance { get; init; } = 0.6f;

  /// <summary>Least length of a dividing wall, cells.</summary>
  public int LeastDividerLength { get; init; } = 2;

  /// <summary>Largest part of the way across the room a dividing wall takes, below 1.</summary>
  public float LongestDivider { get; init; } = 0.6f;

  /// <summary>Least and most height of a dividing wall that doesn't reach the ceiling, cells.</summary>
  public (int Least, int Most) LowDividerHeight { get; init; } = (2, 3);

  #endregion
}
