namespace LostInLimbo.LevelGen.Data.Status;

/// <summary>
/// Stable, machine-readable identifier of the kind of a <see cref="LilIssue"/>. Tests and tooling
/// should match on the code; <see cref="LilIssue.Message"/> is for humans and may change.
/// </summary>
/// <remarks>
/// <para>There is deliberately no value 0, so a <see langword="default"/> code is detectably invalid.</para>
/// <para>
/// Declared <c>ushort</c> (not <c>byte</c> like map-data enums) so map codes fit their ranges:
/// 200-299 for structural map checks (200-219 fundamentals, 220-239 references, 240-299 structure),
/// 300-399 for map-graph consistency checks.
/// </para>
/// </remarks>
public enum EnIssueCode : ushort
{
  #region Generic

  /// <summary>A graph or map builder failed.</summary>
  BuildFailure = 1,
  /// <summary>Deliberate failure requested by a debug hook (see <see cref="Config.CnfDebug"/>).</summary>
  DebugFailure = 2,
  /// <summary>Deliberate warning requested by a debug hook (see <see cref="Config.CnfDebug"/>).</summary>
  DebugWarning = 3,

  #endregion

  #region Graph: fundamentals and indexes

  /// <summary>The graph is <see langword="null"/>.</summary>
  GraphNull = 10,
  /// <summary>The graph has no nodes.</summary>
  GraphEmpty,
  /// <summary>A node has an empty id.</summary>
  NodeIdEmpty,
  /// <summary>Two nodes share an id.</summary>
  NodeIdDuplicate,
  /// <summary>A POI has an empty id.</summary>
  PoiIdEmpty,
  /// <summary>Two POIs share an id.</summary>
  PoiIdDuplicate,
  /// <summary>The graph has no Start POI.</summary>
  StartPoiMissing,
  /// <summary>The graph has no Exit POI.</summary>
  ExitPoiMissing,

  #endregion

  #region Graph: structure

  /// <summary>A mandatory Goal POI sits in a secret node.</summary>
  GoalInSecretNode = 30,
  /// <summary>An edge has an empty id.</summary>
  EdgeIdEmpty,
  /// <summary>Two edges share an id.</summary>
  EdgeIdDuplicate,
  /// <summary>An edge references a node that does not exist.</summary>
  EdgeMissingNode,
  /// <summary>An edge connects a node to itself.</summary>
  EdgeSelfLoop,
  /// <summary>A condition has an empty RequiresPoi.</summary>
  ConditionPoiEmpty,
  /// <summary>A condition references a POI that does not exist.</summary>
  ConditionPoiMissing,
  /// <summary>A solution condition references a POI that is not a Solution.</summary>
  ConditionPoiNotSolution,
  /// <summary>A node has more relationships than its MaxEdges cap.</summary>
  NodeOverMaxEdges,

  #endregion

  #region Graph: reachability

  /// <summary>A reachable conditioned passage can never be opened (softlock).</summary>
  ConditionUnsatisfiable = 50,
  /// <summary>A Goal POI is trapped behind a one-way passage whose far side never reaches an exit.</summary>
  GoalTrapped,
  /// <summary>A needed Solution POI is trapped behind a one-way passage whose far side never reaches an exit.</summary>
  SolutionTrapped,
  /// <summary>A one-way passage leads into a region that never reaches an exit.</summary>
  OneWayPointOfNoReturn,
  /// <summary>A Goal POI is left behind by a one-way passage the player must cross to reach the exit.</summary>
  GoalStranded,
  /// <summary>An exit node is not reachable from any start.</summary>
  ExitUnreachable,
  /// <summary>A start node cannot reach any exit.</summary>
  StartCannotReachExit,
  /// <summary>Some nodes are not reachable from any start.</summary>
  NodesUnreachable,

  #endregion

  #region Map: fundamentals

  /// <summary>The map is <see langword="null"/>.</summary>
  MapNull = 200,
  /// <summary>A list of the map, or a list inside a map object, is <see langword="null"/>.</summary>
  MapListNull,
  /// <summary>An object, table entry, string or lock in a map list is <see langword="null"/>.</summary>
  MapEntryNull,
  /// <summary>An object's id is not its list index + 1, or a table entry's id is not its index.</summary>
  MapIdNotDense,
  /// <summary>A boundary type or finish table holds more than <see cref="Result.Map.LilMap.MaxTableCount"/> entries.</summary>
  MapTableTooLarge,
  /// <summary>A grid chunk key lies outside the key range of the coordinate limits.</summary>
  MapChunkKeyOutOfLimits,

  #endregion

  #region Map: references

  /// <summary>A string id lies outside the string table.</summary>
  MapStringIdOutOfRange = 220,
  /// <summary>An object's id reference names no object (beyond its list, or 0 where 0 is not allowed).</summary>
  MapReferenceMissing,
  /// <summary>An object's id reference names a removed object.</summary>
  MapReferenceRemoved,
  /// <summary>A cell's material or a face's boundary type or finish lies outside its table.</summary>
  MapTableIndexOutOfRange,
  /// <summary>A cell's feature, a face's opening or an owner entry names no object.</summary>
  MapGridReferenceMissing,
  /// <summary>A cell's feature, a face's opening or an owner entry names a removed object.</summary>
  MapGridReferenceRemoved,

  #endregion
}
