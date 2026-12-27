using LostInLimbo.LevelGen.Api.Map;
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Guards <see cref="TestMaps"/>, the hand-made maps the tests start from.
/// </summary>
/// <remarks>
/// <para>
/// <b>Every map in <see cref="TestMaps"/> must be valid</b>: validation succeeds with exactly the warnings its
/// registry entry lists. When later work adds a validation check that one of these maps fails, fix the map
/// (and the tests that rely on its layout); never weaken the check, drop the map or list the new issue as
/// expected. A warning may be listed only with the reason it is expected, next to its entry.
/// </para>
/// <para>
/// The fully populated map is also guarded field by field: every property of every type reachable from
/// <see cref="LilMap"/> (and the grid contents: cells, faces, owners) must be non-default somewhere in it, and
/// every nullable property must be both null and set somewhere. A new field fails this test until that map
/// sets it, so serialization and copy tests cover it automatically.
/// </para>
/// </remarks>
public sealed class TestMapsTests
{
  /// <summary>Names of every registered map, for theories.</summary>
  public static TheoryData<string> Maps
  {
    get
    {
      var data = new TheoryData<string>();
      foreach (var entry in TestMaps.All) data.Add(entry.Name);
      return data;
    }
  }

  /// <summary>The registry entry of a map.</summary>
  private static TestMaps.Entry Find(string name) => TestMaps.All.Single(entry => entry.Name == name);

  [Theory]
  [MemberData(nameof(Maps))]
  public void Map_IsValid_WithExactlyTheExpectedWarnings(string name)
  {
    // Arrange: The map's registry entry.
    var entry = Find(name);

    // Act: Validate the map with every issue reported.
    var result = LevelMapValidation.Validate(new LilWorld { Map = entry.Create() }, CnfValidMapOpt.DefEnabled with { MaxIssuesPerCode = 0 });

    // Assert: No error, and exactly the expected warnings.
    var listing = string.Join("; ", result.Issues.Select(issue => $"{issue.Severity} {issue.Code}: {issue.Message}"));
    Assert.True(result.Success, $"{entry.Name} is invalid; fix the map: {listing}");
    Assert.True(entry.ExpectedWarnings.SequenceEqual(result.Issues.Select(issue => issue.Code)), $"{entry.Name} has unexpected issues: {listing}");
    Assert.All(result.Issues, issue => Assert.Equal(EnIssueSeverity.Warning, issue.Severity));
  }

  [Theory]
  [MemberData(nameof(Maps))]
  public void Create_ReturnsFreshEqualInstances(string name)
  {
    // Arrange: Two instances of the map.
    var entry = Find(name);
    var first = entry.Create();
    var second = entry.Create();

    // Act: Change the first.
    first.Strings.Add("changed");

    // Assert: The second is untouched and equals a third instance.
    Assert.DoesNotContain("changed", second.Strings);
    DeepAssert.Equal(entry.Create(), second);
  }

  [Fact]
  public void Registry_NamesAreUnique()
  {
    // Act/Assert: One entry per map.
    Assert.Equal(TestMaps.All.Count, TestMaps.All.Select(entry => entry.Name).Distinct().Count());
  }

  [Fact]
  public void Registry_ListsEveryMap()
  {
    // Arrange: The maps are the nested static classes (static: abstract and sealed).
    var maps = typeof(TestMaps).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic).Where(type => type.IsAbstract && type.IsSealed)
      .Select(type => type.Name);

    // Act/Assert: Each is registered, so the tests above validate it.
    Assert.Equal(maps.Order(StringComparer.Ordinal), TestMaps.All.Select(entry => entry.Name).Order(StringComparer.Ordinal));
  }

  /// <summary>Properties that cannot be non-default yet, with the reason.</summary>
  private static readonly Dictionary<string, string> Exempt = new()
  {
    ["LilCell.Shape"] = "EnCellShape has only Full (0) until diagonal shapes exist.",
    ["LilCondition.Type"] = "EnConditionType has only ReqSolution (0).",
  };

  /// <summary>Pseudo-property for owner ids in the owner grid.</summary>
  private const string OwnerKey = "LilOwnerChunk.Owner";

  /// <summary>Pseudo-property for chunk revisions above 0.</summary>
  private const string ChunkRevisionKey = "LilSpace.ChunkRevisions";

  [Fact]
  public void FullyPopulated_SetsEveryFieldAndBothStatesOfEveryNullable()
  {
    // Arrange: Every property reachable from LilMap, by type, plus the grid contents.
    var properties = new SortedDictionary<string, PropertyInfo?>(StringComparer.Ordinal);
    CollectProperties(typeof(LilMap), properties, []);
    CollectProperties(typeof(LilCell), properties, []);
    CollectProperties(typeof(LilFace), properties, []);
    properties[OwnerKey] = null;
    properties[ChunkRevisionKey] = null;

    // Act: Walk the map and record what was observed.
    var observed = new Observations();
    observed.Walk(TestMaps.FullyPopulated.Create());

    // Assert: Nothing left at its default, and every nullable seen both null and set.
    var problems = new List<string>();
    foreach (var (key, property) in properties)
    {
      if (Exempt.ContainsKey(key)) continue;
      if (!observed.NonDefault.Contains(key)) problems.Add($"{key} is never non-default");
      if (property != null && Nullable.GetUnderlyingType(property.PropertyType) != null)
      {
        if (!observed.SeenNull.Contains(key)) problems.Add($"{key} is never null");
        if (!observed.SeenSet.Contains(key)) problems.Add($"{key} is never set");
      }
    }
    Assert.True(problems.Count == 0, "Extend TestMaps.FullyPopulated: " + string.Join("; ", problems));
  }

  [Fact]
  public void FullyPopulated_HasRemovedObjectOfEveryKindAndSeveralChunks()
  {
    // Arrange: The fully populated map.
    var map = TestMaps.FullyPopulated.Create();

    // Act/Assert: Every object list holds a tombstone, the main space spans several chunks, and two spaces are live.
    Assert.Contains(map.Spaces, item => item.Removed);
    Assert.Contains(map.Areas, item => item.Removed);
    Assert.Contains(map.Openings, item => item.Removed);
    Assert.Contains(map.Features, item => item.Removed);
    Assert.Contains(map.Passages, item => item.Removed);
    Assert.Contains(map.Portals, item => item.Removed);
    Assert.Contains(map.Entities, item => item.Removed);
    Assert.Contains(map.ObjectLinks, item => item.Removed);
    Assert.True(map.Spaces[0].Geometry.Count > 4, $"Expected more than 4 geometry chunks, got {map.Spaces[0].Geometry.Count}.");
    Assert.Equal(2, map.Spaces.Live().Count());
  }

  /// <summary>Collects the properties of <paramref name="type"/> and of every library type it reaches.</summary>
  private static void CollectProperties(Type type, IDictionary<string, PropertyInfo?> properties, HashSet<Type> visited)
  {
    if (!visited.Add(type)) return;
    foreach (var property in ReadableProperties(type))
    {
      properties[$"{type.Name}.{property.Name}"] = property;
      var inner = InnerType(property.PropertyType);
      if (IsWalked(inner)) CollectProperties(inner, properties, visited);
    }
  }

  /// <summary>Element type of a list, underlying type of a nullable, or the type itself.</summary>
  private static Type InnerType(Type type)
  {
    if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)) return type.GetGenericArguments()[0];
    return Nullable.GetUnderlyingType(type) ?? type;
  }

  /// <summary>Library types (records, structs) are walked; enums, primitives and framework types are leaves.</summary>
  private static bool IsWalked(Type type) => type.Assembly == typeof(LilMap).Assembly && !type.IsEnum;

  /// <summary>
  /// Stored data properties: public instance properties with a public getter, a setter (settable or
  /// init-only) and no index parameters. Computed properties (e.g. <c>LilBox.Max</c>) have no setter.
  /// </summary>
  private static IEnumerable<PropertyInfo> ReadableProperties(Type type) =>
    type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
      .Where(property => property.GetMethod is { IsPublic: true } && property.SetMethod != null && property.GetIndexParameters().Length == 0);

  /// <summary>What the walk saw, per <c>Type.Property</c> key.</summary>
  private sealed class Observations
  {
    /// <summary>Keys seen with a value different from a fresh instance's.</summary>
    public HashSet<string> NonDefault { get; } = [];

    /// <summary>Nullable keys seen null.</summary>
    public HashSet<string> SeenNull { get; } = [];

    /// <summary>Nullable keys seen with a value.</summary>
    public HashSet<string> SeenSet { get; } = [];

    /// <summary>Walks an object, comparing each property with a freshly constructed instance of its type.</summary>
    public void Walk(object value)
    {
      var type = value.GetType();
      // A type that needs values to be made, such as a box, is compared with one whose fields are all zero.
      var baseline = type.IsValueType || type.GetConstructor(Type.EmptyTypes) is not null
        ? Activator.CreateInstance(type) : RuntimeHelpers.GetUninitializedObject(type);
      foreach (var property in ReadableProperties(type))
      {
        var key = $"{type.Name}.{property.Name}";
        var current = property.GetValue(value);
        var initial = baseline == null ? null : property.GetValue(baseline);
        if (Nullable.GetUnderlyingType(property.PropertyType) != null)
          (current == null ? SeenNull : SeenSet).Add(key);

        if (current is IList list)
        {
          if (list.Count > ((IList?)initial)?.Count) NonDefault.Add(key);
          foreach (var item in list)
            if (item != null && IsWalked(item.GetType())) Walk(item);
          continue;
        }

        if (current != null && !Equals(current, initial)) NonDefault.Add(key);
        if (current != null && IsWalked(current.GetType())) Walk(current);
      }

      if (value is LilSpace space) WalkGrids(space);
    }

    /// <summary>Walks the non-default cells, faces and owners of a space's grids.</summary>
    private void WalkGrids(LilSpace space)
    {
      foreach (var (_, chunk) in space.Geometry.SortedChunks())
      {
        foreach (var cell in chunk.Cells)
          if (cell != default) Walk(cell);
        foreach (var face in chunk.Faces)
          if (face != default) Walk(face);
      }
      foreach (var (_, chunk) in space.Owners.SortedChunks())
      {
        if (!chunk.IsDefault()) NonDefault.Add(OwnerKey);
      }
      if (space.ChunkRevisions.Values.Any(revision => revision > 0)) NonDefault.Add(ChunkRevisionKey);
    }
  }
}
