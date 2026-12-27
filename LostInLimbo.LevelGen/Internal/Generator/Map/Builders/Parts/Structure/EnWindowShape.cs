namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;

/// <summary>What a window takes of a bay (<see cref="FacadeBays.Window"/>).</summary>
internal enum EnWindowShape : byte
{
  /// <summary>One window in all cells of the bay, two rows high.</summary>
  Large = 0,

  /// <summary>Joined windows side by side in all cells of the bay, two rows high.</summary>
  Row = 1,

  /// <summary>One window in the middle, two rows high: both cells of a bay of 2, the middle cell of a bay of 3.</summary>
  Narrow = 2,

  /// <summary>One window in the same cells as a narrow one, but only one row high, in the room's third row.</summary>
  Small = 3,

  /// <summary>One window in all cells of the bay, but only one row high, in the room's third row.</summary>
  High = 4,
}
