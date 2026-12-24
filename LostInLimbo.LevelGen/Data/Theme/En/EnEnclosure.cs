namespace LostInLimbo.LevelGen.Data.Theme.En;

/// <summary>
/// How closed a space is, in rising order: where two spaces meet, the more enclosed one decides about what they share, so a
/// facade belongs to its building and not to the street.
/// </summary>
public enum EnEnclosure : byte
{
  /// <summary>Land that belongs to no structure: a street, a field, a forest.</summary>
  Open = 0,
  /// <summary>The outdoor parts of a structure: a balcony, terrace, porch, garden or courtyard.</summary>
  Attached = 1,
  /// <summary>Inside: a room, a corridor, a cave.</summary>
  Enclosed = 2,
}
