using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>One side of one face in one space; key of the portal index.</summary>
/// <param name="SpaceId">Id of the space.</param>
/// <param name="Face">The face.</param>
/// <param name="Side">Side of the face.</param>
public readonly record struct LilFaceSideRef(int SpaceId, LilFaceRef Face, EnFaceSide Side);

/// <summary>
/// One collision slot of one cell in one space: the cell's volume, or the surface of one of its six faces
/// on the cell's side. Entities claim sets of slots; a reservation and another live entity may not hold the same slot,
/// while other entities share slots and are tested by their drawn boxes.
/// </summary>
/// <param name="SpaceId">Id of the space.</param>
/// <param name="Cell">The cell.</param>
/// <param name="Slot"><see cref="EnMount.None"/> = the cell's volume; a face value = that face's surface, on the cell's side.</param>
public readonly record struct LilSlotRef(int SpaceId, LilPoint Cell, EnMount Slot);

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

/// <summary>
/// Rigid transform (rotation, then translation; no scaling or mirroring) carrying positions and
/// directions from a portal's <c>From</c> end to its <c>To</c> end, in the frames of their spaces (metres).
/// </summary>
/// <param name="Rotation">Unit quaternion, applied first.</param>
/// <param name="Translation">Translation in metres, applied after the rotation.</param>
public readonly record struct LilPortalTransform(System.Numerics.Quaternion Rotation, System.Numerics.Vector3 Translation)
{
  /// <summary>Map a position from the <c>From</c> space to the <c>To</c> space.</summary>
  /// <param name="point">Position in the <c>From</c> end's space, metres.</param>
  /// <returns>The position in the <c>To</c> end's space.</returns>
  public System.Numerics.Vector3 TransformPoint(System.Numerics.Vector3 point) => System.Numerics.Vector3.Transform(point, Rotation) + Translation;

  /// <summary>Map a direction (rotation only) from the <c>From</c> space to the <c>To</c> space.</summary>
  /// <param name="direction">Direction in the <c>From</c> end's space.</param>
  /// <returns>The rotated direction.</returns>
  public System.Numerics.Vector3 TransformDirection(System.Numerics.Vector3 direction) => System.Numerics.Vector3.Transform(direction, Rotation);
}
