using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Theme.Selection;

/// <summary>A place in a wall or slab an opening asset has to fit.</summary>
/// <param name="Kind">Kind of the opening.</param>
/// <param name="Boundary">Kind of the boundary it is in.</param>
/// <param name="Thickness">Thickness of that boundary, meters.</param>
/// <param name="SizeU">Width of the opening's rect, cells (1 m each).</param>
/// <param name="SizeV">Height of the opening's rect, cells.</param>
/// <param name="Margins">
/// What the frame has to keep clear of at each edge, meters: walls and slabs reaching into the rect, and the floor with the
/// threshold under a doorway.
/// </param>
internal readonly record struct OpeningSlot(EnOpeningKind Kind, EnBoundaryKind Boundary, float Thickness, int SizeU, int SizeV, LilInset Margins);
