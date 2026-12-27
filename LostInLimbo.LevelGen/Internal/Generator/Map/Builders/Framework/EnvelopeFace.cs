using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>One outer face of an area: a face between one of its cells and a cell that isn't.</summary>
/// <param name="Face">The face.</param>
/// <param name="Inside">Side of the face the area lies on.</param>
/// <param name="Beyond">What lies on the other side.</param>
/// <param name="AreaId">Leaf area that owns the cell on the other side, also a solid one; 0 for none.</param>
/// <param name="BoundaryType">Boundary on the face, an index into the map's boundary types; 0 for none.</param>
/// <param name="OpeningId">Opening that cuts the face; 0 for none.</param>
internal readonly record struct EnvelopeFace(LilFaceRef Face, EnFaceSide Inside, EnBeyond Beyond, int AreaId, ushort BoundaryType, int OpeningId);
