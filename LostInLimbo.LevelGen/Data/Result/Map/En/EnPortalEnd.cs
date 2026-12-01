namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>One of the two ends of a portal. Stored in map data as one byte.</summary>
public enum EnPortalEnd : byte
{
  /// <summary>The end the player walks into (<see cref="LilPortal.From"/>).</summary>
  From = 0,
  /// <summary>The end the player comes out of (<see cref="LilPortal.To"/>).</summary>
  To = 1,
}
