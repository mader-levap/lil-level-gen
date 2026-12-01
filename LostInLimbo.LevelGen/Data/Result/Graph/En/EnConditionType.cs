namespace LostInLimbo.LevelGen.Data.Result.Graph.En;

/// <summary>
/// Kind of condition that must be met before a passage (<see cref="LilEdge"/>) can be used.
/// </summary>
/// <remarks>
/// Currently only solution-based conditions exist (door that requires a key). More kinds
/// (e.g. item, state flag) can be added later without changing the edge shape.
/// <para>Values are explicit because saved worlds store them (see <see cref="Api.Serializers.LevelGenWorldSerializer"/>).
/// Until Early Access they may change freely (no saved-data compatibility yet);
/// from Early Access on never change or reuse a value, add new members with new values.</para>
/// </remarks>
public enum EnConditionType : byte
{
  /// <summary>Specific solution POI must be collected first (e.g. particular key for a door).</summary>
  ReqSolution = 0,
}
