using System;

namespace LostInLimbo.LevelGen.Data.Theme.En;

/// <summary>Local axes of an asset's model.</summary>
[Flags]
public enum EnThmAxes : byte
{
  /// <summary>No axis.</summary>
  None = 0,
  /// <summary>Local X.</summary>
  X = 1,
  /// <summary>Local Y; the depth of panels and openings.</summary>
  Y = 2,
  /// <summary>Local Z, up.</summary>
  Z = 4,
}
