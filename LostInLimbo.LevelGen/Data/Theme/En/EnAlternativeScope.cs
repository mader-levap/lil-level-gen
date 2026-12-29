namespace LostInLimbo.LevelGen.Data.Theme.En;

/// <summary>Which openings share what is drawn among the alternatives of a component.</summary>
public enum EnAlternativeScope : byte
{
  /// <summary>Every opening draws for itself, e.g. leaves with and without glass.</summary>
  Opening = 0,
  /// <summary>
  /// All openings of a unit draw the same, e.g. handles. The unit is the area that holds the room whose theme decides: its flat,
  /// or the storey of a house; a room without a parent is its own. Degeneration makes some differ, as it does with looks.
  /// </summary>
  Unit = 1,
}
