using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// A seamless link between two face rectangles, in different spaces or distant parts of one space.
/// The player walks into <see cref="From"/> from its side and comes out of <see cref="To"/> on
/// its side; the two ends define a rigid transform (no scaling or mirroring).
/// </summary>
public sealed record LilPortal : IMapObject
{
  /// <inheritdoc/>
  public int Id { get; set; }

  /// <inheritdoc/>
  public bool Removed { get; set; }

  /// <summary>Entry end.</summary>
  public LilPortalEnd From { get; set; }

  /// <summary>Exit end (also an entry when bidirectional).</summary>
  public LilPortalEnd To { get; set; }

  /// <summary>In-plane rotation of <see cref="To"/> relative to <see cref="From"/>, counter-clockwise seen from <see cref="To"/>'s side.</summary>
  public EnQuarterTurn Turn { get; set; }

  /// <summary>Bidirectional, or one-way (<see cref="From"/> → <see cref="To"/>).</summary>
  public EnPassageDirection Direction { get; set; }
}

/// <summary>One end of a <see cref="LilPortal"/>.</summary>
/// <param name="SpaceId">Id of the space the end lies in.</param>
/// <param name="Rect">Faces of the end.</param>
/// <param name="Side">Side of the faces the player stands on at this end.</param>
public readonly record struct LilPortalEnd(int SpaceId, LilFaceRect Rect, EnFaceSide Side);
