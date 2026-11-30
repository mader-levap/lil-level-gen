using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>One side of one face in one space; key of the portal index.</summary>
/// <param name="SpaceId">Id of the space.</param>
/// <param name="Face">The face.</param>
/// <param name="Side">Side of the face.</param>
public readonly record struct LilFaceSideRef(int SpaceId, LilFaceRef Face, EnFaceSide Side);

/// <summary>One end of one portal; value of the portal index.</summary>
/// <param name="PortalId">Id of the portal.</param>
/// <param name="End">Which end.</param>
public readonly record struct LilPortalEndRef(int PortalId, EnPortalEnd End);

/// <summary>
/// Effective theme path of an area after inheritance (string ids); 0 = unset. A subtheme or zone only
/// means something within its theme.
/// </summary>
/// <param name="Theme">Theme string id; 0 when no ancestor sets one.</param>
/// <param name="Subtheme">Subtheme string id; 0 = none.</param>
/// <param name="Zone">Zone string id; 0 = none.</param>
public readonly record struct LilThemePath(int Theme, int Subtheme, int Zone);

/// <summary>What an opening of some kind lets through.</summary>
/// <param name="Movement">Players and monsters can pass.</param>
/// <param name="Sight">Light and sight pass.</param>
public readonly record struct LilOpeningPasses(bool Movement, bool Sight);
