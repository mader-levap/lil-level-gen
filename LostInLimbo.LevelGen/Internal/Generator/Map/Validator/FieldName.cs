using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

/// <summary>
/// Name of one field of a map object or table entry in an issue message, such as "Area 3 SpaceId" or
/// "Piece at index 4 Source.Id". Checks pass it unformatted and format it only when they report, so a check that
/// passes allocates no string.
/// </summary>
/// <param name="Head">What holds the field, e.g. "Area" or "Piece at index".</param>
/// <param name="Id">Id or index of the holder.</param>
/// <param name="Tail">The field, e.g. "SpaceId" or "Source.Id".</param>
internal readonly record struct FieldName(string Head, int Id, string Tail)
{
  /// <summary>The name as messages show it: head, id and tail, separated by spaces.</summary>
  /// <returns>For example "Area 3 SpaceId".</returns>
  public override string ToString() => Invariant($"{Head} {Id} {Tail}");
}
