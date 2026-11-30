using System.Collections;
using System.Reflection;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Guards <see cref="MapFixture"/>: every property of every type reachable from <see cref="LilMap"/>
/// (and the grid contents: cells, faces, owners) must be non-default somewhere in the fixture, and
/// every nullable property must be both null and set somewhere. A new field fails this test until the
/// fixture sets it, so serialization and copy tests cover it automatically.
/// </summary>
public sealed class MapFixtureTests
{
  /// <summary>Properties that cannot be non-default yet, with the reason.</summary>
  private static readonly Dictionary<string, string> Exempt = new()
  {
    ["LilCell.Shape"] = "EnCellShape has only Full (0) until diagonal shapes exist.",
    ["LilCondition.Type"] = "EnConditionType has only ReqSolution (0).",
  };

  /// <summary>Pseudo-property for owner ids in the owner grid.</summary>
  private const string OwnerKey = "LilOwnerChunk.Owner";

  [Fact]
  public void Fixture_SetsEveryFieldAndBothStatesOfEveryNullable()
  {
    // Arrange: Every property reachable from LilMap, by type, plus the grid contents.
    var properties = new SortedDictionary<string, PropertyInfo?>(StringComparer.Ordinal);
    CollectProperties(typeof(LilMap), properties, []);
    CollectProperties(typeof(LilCell), properties, []);
    CollectProperties(typeof(LilFace), properties, []);
    properties[OwnerKey] = null;

    // Act: Walk the fixture and record what was observed.
    var observed = new Observations();
    observed.Walk(MapFixture.CreateFullyPopulated());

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
    Assert.True(problems.Count == 0, "Extend MapFixture: " + string.Join("; ", problems));
  }

  [Fact]
  public void Fixture_HasRemovedObjectOfEveryKindAndSeveralChunks()
  {
    // Arrange: The fixture.
    var map = MapFixture.CreateFullyPopulated();

    // Assert: Every object list holds a tombstone, and the main space spans several chunks.
    Assert.Contains(map.Spaces, item => item.Removed);
    Assert.Contains(map.Areas, item => item.Removed);
    Assert.Contains(map.Openings, item => item.Removed);
    Assert.Contains(map.Features, item => item.Removed);
    Assert.Contains(map.Passages, item => item.Removed);
    Assert.Contains(map.Portals, item => item.Removed);
    Assert.Contains(map.Entities, item => item.Removed);
    Assert.True(map.Spaces[0].Geometry.Count > 4);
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
      var baseline = Activator.CreateInstance(type);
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
      foreach (var key in space.Geometry.SortedKeys)
      {
        space.Geometry.TryGet(key, out var chunk);
        foreach (var cell in chunk?.Cells ?? [])
          if (cell != default) Walk(cell);
        foreach (var face in chunk?.Faces ?? [])
          if (face != default) Walk(face);
      }
      foreach (var key in space.Owners.SortedKeys)
      {
        space.Owners.TryGet(key, out var chunk);
        if (chunk != null && chunk.Owner.Any(owner => owner != 0)) NonDefault.Add(OwnerKey);
      }
    }
  }
}
