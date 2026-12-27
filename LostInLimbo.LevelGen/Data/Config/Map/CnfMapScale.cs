using System;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Data.Config.Map;

/// <summary>
/// How large a level's rooms and buildings normally are. These are guidelines for ordinary results, not hard limits: builders
/// must cope with anything outside them.
/// </summary>
/// <remarks>No builder reads these settings yet.</remarks>
public sealed record CnfMapScale
{
  /// <summary>Most cells the coordinate limits allow along one axis.</summary>
  private const int MaxCells = 2 * CoordinateLimits.MaxCoordinate;

  #region Defaults

  /// <summary>Default instance.</summary>
  public static CnfMapScale Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>Normal floor area of the smallest graph node, m²; greater than 0. Larger nodes get it times their relative size.</summary>
  public float RoomArea { get; init; } = 12f;

  /// <summary>How far a node's floor area may be from its normal one, as a share of it, 0 to 1; 0.5 allows half to one and a half times.</summary>
  public float SizeTolerance { get; init; } = 0.5f;

  /// <summary>Most storeys of one building above the ground; at least 1.</summary>
  public int MaxStoreys { get; init; } = 8;

  /// <summary>Largest length of one building in cells, along its longer side; at least 1.</summary>
  public int MaxFootprintLength { get; init; } = 48;

  /// <summary>Largest width of one building in cells, along its shorter side; at least 1 and at most <see cref="MaxFootprintLength"/>.</summary>
  public int MaxFootprintWidth { get; init; } = 24;

  /// <summary>
  /// Largest share of a building nobody can enter (sealed flats that only fill its shape), 0 to 1. The smallest building of its
  /// type is allowed whatever its share.
  /// </summary>
  public float MaxSealedShare { get; init; } = 0.5f;

  #endregion

  #region Helpers

  /// <summary>Checks that these settings can be used for map generation.</summary>
  /// <exception cref="ArgumentOutOfRangeException">A value is out of the range given at it, or too large for the coordinate limits.</exception>
  public void Validate()
  {
    ConfigChecks.FinitePositive(RoomArea, nameof(RoomArea), nameof(RoomArea));
    ConfigChecks.Chance(SizeTolerance, nameof(SizeTolerance));
    ConfigChecks.AtLeast(MaxStoreys, 1, nameof(MaxStoreys));
    ConfigChecks.AtMost(MaxStoreys, MaxCells, nameof(MaxStoreys));
    ConfigChecks.AtLeast(MaxFootprintLength, 1, nameof(MaxFootprintLength));
    ConfigChecks.AtMost(MaxFootprintLength, MaxCells, nameof(MaxFootprintLength));
    ConfigChecks.AtLeast(MaxFootprintWidth, 1, nameof(MaxFootprintWidth));
    ConfigChecks.AtMost(MaxFootprintWidth, MaxFootprintLength, nameof(MaxFootprintWidth));
    ConfigChecks.Chance(MaxSealedShare, nameof(MaxSealedShare));
  }

  #endregion
}
