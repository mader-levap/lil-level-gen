using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Internal.Prop.Data;
using LostInLimbo.LevelGen.Internal.Prop.Resolvers;
using LostInLimbo.LevelGen.Internal.Prop.Resolvers.Graph;
using LostInLimbo.LevelGen.Internal.Prop.Resolvers.Map;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Prop.Resolvers;

/// <summary>
/// The contract every config resolver meets, checked over several seeds, difficulties and sizes:
/// the same inputs give the same config, and the config passes its own <c>Validate</c>.
/// The values each resolver draws are tested in its own test class.
/// </summary>
public sealed class ResolverContractTests
{
  /// <summary>Seeds of the inputs, including zero, a negative one and the largest.</summary>
  private static readonly long[] Seeds = [0L, 42L, -1L, long.MaxValue];

  /// <summary>Difficulties of the inputs.</summary>
  private static readonly int[] Difficulties = [0, 3];

  /// <summary>Graph sizes of the inputs (used by the graph and relative-size resolvers).</summary>
  private static readonly int[] Sizes = [2, 30];

  /// <summary>
  /// Every combination of seed, difficulty and size. The text seed stays null, since resolvers never read it;
  /// the world seed follows the internal seed so the general resolver sees varied input too.
  /// </summary>
  private static readonly (PropMain Main, PropData Data)[] Inputs =
  [
    .. from seed in Seeds
       from difficulty in Difficulties
       from size in Sizes
       select (new PropMain { Difficulty = difficulty }, PropData.Default with { Seed = seed, WorldSeed = seed, Size = size }),
  ];

  /// <summary>Resolves a config and returns it with its validation, so configs of unrelated types share one test.</summary>
  private delegate (object Config, Action Validate) Resolve(PropMain main, PropData data);

  /// <summary>Every resolver, by name.</summary>
  private static readonly Dictionary<string, Resolve> Cases = new()
  {
    ["General"] = (main, data) => { var config = new GeneralResolver(main, data).Execute(); return (config, config.Validate); },
    ["Style"] = (main, data) => { var config = new StyleResolver(main, data, TestCatalogs.Styled.Shared, groupCount: 3).Execute(); return (config, config.Validate); },
    ["Map"] = (main, data) => { var config = new MapResolver(main, data).Execute(); return (config, config.Validate); },
    ["BuilderSimple"] = (main, data) => { var config = new BuilderSimpleResolver(main, data).Execute(); return (config, config.Validate); },
    ["BuilderLinear"] = (main, data) => { var config = new BuilderLinearResolver(main, data).Execute(); return (config, config.Validate); },
    ["Graph"] = (main, data) => { var config = new GraphResolver(main, data).Execute(); return (config, config.Validate); },
    ["ProcRelSize"] = (main, data) => { var config = new ProcRelSizeResolver(main, data).Execute(); return (config, config.Validate); },
  };

  /// <summary>Resolver names, one test case each.</summary>
  public static TheoryData<string> Resolvers
  {
    get
    {
      var names = new TheoryData<string>();
      foreach (var name in Cases.Keys.Order(StringComparer.Ordinal)) names.Add(name);
      return names;
    }
  }

  [Theory]
  [MemberData(nameof(Resolvers))]
  public void Execute_WithSameInputs_IsDeterministic(string resolver)
  {
    foreach (var (main, data) in Inputs)
    {
      // Act: Resolve twice, each time with a fresh resolver.
      var first = Cases[resolver](main, data).Config;
      var second = Cases[resolver](main, data).Config;

      // Assert: Identical inputs give identical configs.
      Assert.Equal(first, second);
    }
  }

  [Theory]
  [MemberData(nameof(Resolvers))]
  public void Execute_Result_PassesValidate(string resolver)
  {
    foreach (var (main, data) in Inputs)
    {
      // Act: Resolve.
      var (_, validate) = Cases[resolver](main, data);

      // Assert: Validation passes without throwing.
      validate();
    }
  }
}
