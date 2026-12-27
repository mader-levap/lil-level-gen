using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;

/// <summary>A bay of a facade as one area behind it sees it (<see cref="FacadeBays.InFrontOf"/>).</summary>
/// <param name="Facade">The facade.</param>
/// <param name="MinU">First column of the bay.</param>
/// <param name="Columns">
/// Per column of the bay, the lowest row in which the area lies behind the facade, and how many rows it goes up from there without
/// a gap; a height of 0 where the area isn't behind the column at all.
/// </param>
internal sealed record RoomBay(LilFacade Facade, int MinU, IReadOnlyList<(int Floor, int Height)> Columns);
