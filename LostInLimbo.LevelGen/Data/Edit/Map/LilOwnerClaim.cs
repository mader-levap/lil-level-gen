using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Edit.Map;

/// <summary>
/// Input of <see cref="Api.Editor.LevelMapEditor.FillChildren"/>: a child area and the box of cells it claims in
/// its parent's space. A child may claim several boxes.
/// </summary>
/// <param name="AreaId">Id of a live leaf child of the parent being filled.</param>
/// <param name="Box">Claimed cells; within the coordinate limits.</param>
public readonly record struct LilOwnerClaim(int AreaId, LilBox Box);
