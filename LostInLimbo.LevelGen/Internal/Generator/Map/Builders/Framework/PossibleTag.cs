namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>
/// An area tag that a parent gives to only some areas of a kind, such as the one for the room of a home with the washing machine. An area
/// generated alone has no parent, so there it is drawn.
/// </summary>
/// <param name="Tag">The tag.</param>
/// <param name="Chance">Chance, from 0 to 1, that an area generated alone has it.</param>
internal readonly record struct PossibleTag(string Tag, float Chance);
