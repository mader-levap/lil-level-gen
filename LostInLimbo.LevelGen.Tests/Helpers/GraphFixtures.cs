using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using static LostInLimbo.LevelGen.Tests.Generator.Graph.GraphTestCreate;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Small graphs made by hand, one for each thing a map builder has to cope with. Every call makes a new graph. All are beatable.
/// Nodes have the ids 1, 2, 3 and so on (<see cref="Id"/>), edges 101 and up, POIs 1001 and up.
/// </summary>
internal static class GraphFixtures
{
  /// <summary>Ids of the POIs: every graph has a start and an exit; the others are there where a graph says so.</summary>
  public const int Start = 1001, Exit = 1002, Goal = 1003, Bonus = 1004, Key = 1005;

  /// <summary>Every graph with its name.</summary>
  public static IReadOnlyList<(string Name, LilGraph Graph)> All =>
  [
    (nameof(OneNode), OneNode()), (nameof(Chain), Chain()), (nameof(Hub), Hub()), (nameof(Locked), Locked()), (nameof(SecretNode), SecretNode()),
    (nameof(OneWay), OneWay()), (nameof(ParallelPlain), ParallelPlain()), (nameof(ParallelLocked), ParallelLocked()), (nameof(SecretLoop), SecretLoop()),
    (nameof(TwoParts), TwoParts().Graph), (nameof(SeveralEntrances), SeveralEntrances().Graph), (nameof(ThreePois), ThreePois()),
  ];

  /// <summary>One node with start and exit.</summary>
  public static LilGraph OneNode() => Graph([Sized(1, 1, Poi(Start, EnPoiType.Start), Poi(Exit, EnPoiType.Exit))]);

  /// <summary>Four nodes in a row, 1 to 4.</summary>
  public static LilGraph Chain() => Graph([StartNode(1, 1), Sized(2, 2), Sized(3, 3), ExitNode(4, 1)],
    Edge(101, 1, 2), Edge(102, 2, 3), Edge(103, 3, 4));

  /// <summary>Node 1 in the middle, joined to 2 (start), 3 (exit), 4 and 5.</summary>
  public static LilGraph Hub() => Graph([Sized(1, 2), StartNode(2, 1), ExitNode(3, 1), Sized(4, 1), Sized(5, 3)],
    Edge(101, 1, 2), Edge(102, 1, 3), Edge(103, 4, 1), Edge(104, 5, 1));

  /// <summary>From node 1, node 2 with the key and node 3 with the exit; the only door to 3 is locked.</summary>
  public static LilGraph Locked() => Graph([StartNode(1, 1), Sized(2, 1, Poi(Key, EnPoiType.Solution)), ExitNode(3, 2)],
    Edge(101, 1, 2), Edge(102, 1, 3, conditions: [Condition(Key)], chokepoint: true));

  /// <summary>Nodes 1 and 2 with a plain edge, and the secret node 3 with an optional goal behind a secret edge from 1.</summary>
  public static LilGraph SecretNode() => Graph(
    [StartNode(1, 1), ExitNode(2, 1), Sized(3, 1, Poi(Bonus, EnPoiType.OptionalGoal)) with { Secret = true }],
    Edge(101, 1, 2), Edge(102, 1, 3, secret: true));

  /// <summary>Three nodes in a row; the second edge leads only from 2 to 3.</summary>
  public static LilGraph OneWay() => Graph([StartNode(1, 1), Sized(2, 1), ExitNode(3, 1)],
    Edge(101, 1, 2), Edge(102, 2, 3, EnPassageDirection.OneWay));

  /// <summary>Two nodes with two plain edges.</summary>
  public static LilGraph ParallelPlain() => Graph([StartNode(1, 1), ExitNode(2, 1)], Edge(101, 1, 2), Edge(102, 1, 2));

  /// <summary>Two nodes with two edges that need the same key, which lies in node 1.</summary>
  public static LilGraph ParallelLocked() => Graph([StartNode(1, 2, Poi(Key, EnPoiType.Solution)), ExitNode(2, 1)],
    Edge(101, 1, 2, conditions: [Condition(Key)]), Edge(102, 1, 2, conditions: [Condition(Key)]));

  /// <summary>Node 1 with start and exit, and the secret node 2: one secret one-way edge leads in, another out.</summary>
  public static LilGraph SecretLoop() => Graph(
    [Sized(1, 2, Poi(Start, EnPoiType.Start), Poi(Exit, EnPoiType.Exit)), Sized(2, 1, Poi(Bonus, EnPoiType.OptionalGoal)) with { Secret = true }],
    Edge(101, 1, 2, EnPassageDirection.OneWay, secret: true), Edge(102, 2, 1, EnPassageDirection.OneWay, secret: true));

  /// <summary>A chain of five nodes, and a group of it that falls into two parts: 1 and 2, and 4 and 5.</summary>
  public static (LilGraph Graph, IReadOnlyList<Guid> Group) TwoParts() => (
    Graph([StartNode(1, 1), Sized(2, 1), Sized(3, 2), Sized(4, 1), ExitNode(5, 1)],
      Edge(101, 1, 2), Edge(102, 2, 3), Edge(103, 3, 4), Edge(104, 4, 5)),
    [Id(1), Id(2), Id(4), Id(5)]);

  /// <summary>A building of the nodes 2 to 5 that is entered from the street, node 1, through 2, 3 and 5.</summary>
  public static (LilGraph Graph, IReadOnlyList<Guid> Group) SeveralEntrances() => (
    Graph([StartNode(1, 1), Sized(2, 1), Sized(3, 1), ExitNode(4, 2), Sized(5, 1)],
      Edge(101, 1, 2), Edge(102, 1, 3), Edge(103, 5, 1), Edge(104, 2, 4), Edge(105, 3, 4), Edge(106, 4, 5)),
    [Id(2), Id(3), Id(4), Id(5)]);

  /// <summary>Two nodes; the second has three POIs: a goal, an optional goal and the exit.</summary>
  public static LilGraph ThreePois() => Graph(
    [StartNode(1, 1), ExitNode(2, 2, Poi(Goal, EnPoiType.Goal), Poi(Bonus, EnPoiType.OptionalGoal))], Edge(101, 1, 2));

  /// <summary>A graph of these nodes and edges.</summary>
  public static LilGraph Graph(LilNode[] nodes, params LilEdge[] edges) => new() { Nodes = [.. nodes], Edges = [.. edges] };

  /// <summary>A node of a relative size.</summary>
  private static LilNode Sized(int id, int relSize, params LilPoi[] pois) => Node(id, pois) with { RelSize = relSize };

  /// <summary>The node with the start, and maybe more POIs.</summary>
  private static LilNode StartNode(int id, int relSize, params LilPoi[] pois) => Sized(id, relSize, [Poi(Start, EnPoiType.Start), .. pois]);

  /// <summary>The node with the exit, and maybe more POIs.</summary>
  private static LilNode ExitNode(int id, int relSize, params LilPoi[] pois) => Sized(id, relSize, [Poi(Exit, EnPoiType.Exit), .. pois]);
}
