using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>A line on the floor between two rows of cells where things may stand back to back, as at a wall that isn't there.</summary>
/// <param name="Axis">The axis across the line: X or Y.</param>
/// <param name="Plane">Its coordinate along that axis.</param>
internal readonly record struct FreeLine(EnDimension Axis, int Plane);
