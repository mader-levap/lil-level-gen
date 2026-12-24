using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>
/// A grid edge between two faces of one plane, where a seam may lie on either side of the plane. Pure and deterministic.
/// </summary>
/// <param name="Start">Its lower end, a grid vertex.</param>
/// <param name="Along">The axis it runs along, 1 m long.</param>
/// <param name="Normal">Normal of the plane; not <paramref name="Along"/>.</param>
internal readonly record struct SeamEdge(LilPoint Start, EnDimension Along, EnDimension Normal)
{
  /// <summary>The axis from the first face to the second, across the edge.</summary>
  public EnDimension Across => PanelOutline.Third(Along, Normal);

  /// <summary>The face before the edge along <see cref="Across"/>.</summary>
  public LilFaceRef First => new(Start.Move(Across, -1), Normal);

  /// <summary>The face after the edge along <see cref="Across"/>.</summary>
  public LilFaceRef Second => new(Start, Normal);

  /// <summary>The face that stands on the edge at a side of the plane.</summary>
  /// <param name="side">The side.</param>
  /// <returns>Its address.</returns>
  public LilFaceRef Standing(EnFaceSide side) => new(side == EnFaceSide.A ? Start.Move(Normal, -1) : Start, Across);

  /// <summary>The four cells around the edge: those on both sides of both faces.</summary>
  public LilBox Cells => new(Start.Move(Normal, -1).Move(Across, -1), new LilPoint(1, 1, 1).Move(Normal, 1).Move(Across, 1));

  /// <summary>Position of a seam: the edge's lower end, on the surface of one side.</summary>
  /// <param name="side">The side.</param>
  /// <param name="half">How far the surface is from the plane, meters.</param>
  /// <returns>The position.</returns>
  public Vector3 PositionAt(EnFaceSide side, float half)
  {
    var (plane, u, v) = FaceAddressing.FromPoint(Normal, Start);
    return PanelFrame.ToWorld(Normal, plane + PanelFrame.SignOf(side) * half, u, v);
  }

  /// <summary>
  /// Whether the −Z side of a seam's model lies over the first face. Local X runs along the edge and local Y out of the
  /// surface, which leaves local Z only one way.
  /// </summary>
  /// <param name="side">The side of the plane it is on.</param>
  /// <returns>False when it lies over the second one.</returns>
  public bool IsFirstAtMinusZ(EnFaceSide side)
  {
    // Along × Normal points to +Across for the cyclic orders X Y Z, Y Z X and Z X Y.
    var isCyclic = ((int)Along + 1) % 3 == (int)Normal;
    return isCyclic == (side == EnFaceSide.B);
  }
}
