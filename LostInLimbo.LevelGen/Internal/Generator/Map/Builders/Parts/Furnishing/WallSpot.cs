using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>A spot along a wall where something could hang.</summary>
/// <param name="Wall">Side of the room the wall is on.</param>
/// <param name="Cell">A floor cell at the wall.</param>
/// <param name="Along">Coordinate along the wall, meters.</param>
internal readonly record struct WallSpot(EnMount Wall, LilPoint Cell, float Along);
