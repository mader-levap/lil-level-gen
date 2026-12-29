using System.Reflection;
using System.Text.Json;

using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Config.Graph.Builder;
using LostInLimbo.LevelGen.Data.Config.Graph.Proc;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Tests.Generator.Graph;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api.Serializers;

/// <summary>
/// Tests the canonical JSON (de)serialization of level generation config and properties, grouped into
/// suites by type, by direction (serialize, deserialize) and by success vs. error paths.
/// </summary>
public sealed class LevelGenSerializerTests
{
  /// <summary>Tests <see cref="CnfLevelGeneration"/>.</summary>
  public sealed class CnfLevelGenerationTests
  {
    /// <summary>Tests <see cref="LevelGenSerializer.SerializeConfig"/>: canonical output, validation and the roundtrip.</summary>
    public sealed class SerializeTests
    {
      [Fact]
      public void Serialize_WithNullConfig_ThrowsArgumentNullException()
      {
        // Act/Assert: Null config is rejected, naming the parameter.
        Assert.Throws<ArgumentNullException>("config", () => LevelGenSerializer.SerializeConfig(null!));
      }

      [Fact]
      public void Serialize_WithValidConfig_WritesCamelCaseIndentedJson()
      {
        // Arrange: Default configuration.
        var config = CnfLevelGeneration.Default;

        // Act: Serialize to canonical JSON.
        var json = LevelGenSerializer.SerializeConfig(config);

        // Assert: Property names are camelCase and every key starts a new indented line.
        Assert.Contains("\"configVersion\": 1", json);
        Assert.Matches(@"\r?\n +""general""", json);

        // Assert: The graph section is part of the canonical format and the builder enum
        // is written as its member name, not as a number.
        Assert.Matches(@"\r?\n +""graph""", json);
        Assert.Contains("\"builder\": \"OneNode\"", json);
      }

      [Fact]
      public void Serialize_WithInvalidConfig_ThrowsBeforeWriting()
      {
        // Arrange: Config violating its own invariants.
        var config = CnfLevelGeneration.Default with
        {
          General = new CnfGeneral { Degeneration = -1.0f },
        };

        // Act/Assert: Serialization validates before producing output.
        Assert.Throws<ArgumentOutOfRangeException>(() => LevelGenSerializer.SerializeConfig(config));
      }

      [Fact]
      public void Serialize_WithNonDefaultBuilder_WritesEnumNameNotNumber()
      {
        // Arrange: Config selecting the non-default graph builder.
        var config = CnfLevelGeneration.Default with
        {
          Graph = new CnfGraph { GraphBuilder = GraphTestSupport.CreateDefBuilder(EnGraphBuilder.Linear) },
        };

        // Act: Serialize to canonical JSON.
        var json = LevelGenSerializer.SerializeConfig(config);

        // Assert: The builder crosses the boundary as its member name, never as a number.
        Assert.Contains("\"builder\": \"Linear\"", json);
        Assert.DoesNotMatch("\"builder\":\\s*\\d", json);
      }

      [Fact]
      public void Serialize_WithUndefinedBuilder_ThrowsArgumentOutOfRangeException()
      {
        // Arrange: Programmatic config carrying an enum value no member defines.
        var config = CnfLevelGeneration.Default with
        {
          Graph = new CnfGraph { GraphBuilder = CnfGraphBuilder.Default with { Builder = (EnGraphBuilder)99 } },
        };

        // Act/Assert: Validation runs before any JSON is produced and names the property.
        Assert.Throws<ArgumentOutOfRangeException>("Builder",
          () => LevelGenSerializer.SerializeConfig(config));
      }

      [Fact]
      public void Roundtrip_PreservesConfiguration()
      {
        // Arrange: Config with non-default general and graph sections and a debug section.
        var config = CnfLevelGeneration.Default with
        {
          General = new CnfGeneral { Seed = 1234, Degeneration = 0.5f, Wear = 0.25f },
          Graph = new CnfGraph { GraphBuilder = GraphTestSupport.CreateDefBuilder(EnGraphBuilder.Linear), Complexity = 5 },
          Debug = new CnfDebug { TestBuilderSleep = 42 },
        };

        // Act: Serialize then deserialize.
        var roundtripped = LevelGenSerializer.DeserializeConfig(
          LevelGenSerializer.SerializeConfig(config));

        // Assert: The roundtrip is lossless (structural record equality).
        Assert.Equal(config, roundtripped);
      }

      [Fact]
      public void Serialize_WithCustomProcOpts_WritesCamelCaseSections()
      {
        // Arrange: Config with non-default secret and node-style processor options.
        var config = CnfLevelGeneration.Default with
        {
          Graph = new CnfGraph
          {
            ProcOpts = CnfProcOpt.Default with
            {
              RelSecrets = new CnfProcRelSecretsOpt { Amount = 2, ChanceSecretInSecret = 0.25f },
              NodeStyle = new CnfProcNodeStyleOpt { GroupCount = 4 },
            },
          },
        };

        // Act: Serialize to canonical JSON.
        var json = LevelGenSerializer.SerializeConfig(config);

        // Assert: The proc options cross the boundary as nested camelCase objects.
        Assert.Contains("\"procOpts\"", json);
        Assert.Contains("\"relSecrets\"", json);
        Assert.Contains("\"chanceSecretInSecret\": 0.25", json);
        Assert.Contains("\"nodeStyle\"", json);
        Assert.Contains("\"groupCount\": 4", json);
      }

      [Fact]
      public void Roundtrip_PreservesProcessorOptions()
      {
        // Arrange: Config with a non-default value in every processor option.
        var config = CnfLevelGeneration.Default with
        {
          Graph = new CnfGraph
          {
            GraphBuilder = GraphTestSupport.CreateDefBuilder(EnGraphBuilder.Linear),
            ProcOpts = new CnfProcOpt
            {
              RelSecrets = new CnfProcRelSecretsOpt
              {
                Amount = 3,
                MaxEdges = 5,
                ChanceSecretInSecret = 0.75f,
                ChanceTwoPassages = 0.35f,
                ChanceReturnToHost = 0.15f,
                ChanceIgnoreConditionals = 0.45f,
                MaxExitDistance = 6,
              },
              NodeObjectives = new CnfProcNodeObjectivesOpt
              {
                GoalAmount = 2,
                OptGoalAmount = 4,
                WeightNoPoi = 9,
                WeightOtherPoi = 6,
                WeightStartExitPoi = 3,
              },
              ObstaclePlacer = new CnfProcObstaclePlacerOpt
              {
                MaxConditionsPerEdge = 2,
                MaxEdgesPerObstacle = 5,
                MaxEdgesPerObstacleFallback = 9,
                MainShare = 0.6f,
                SmallComplexityMax = 4,
                ChanceReserveSide = 0.65f,
                ChanceReserveSideOnly = 0.15f,
                ChanceNestSolution = 0.3f,
                ChanceStack = 0.55f,
                MaxStackLoad = 0.5f,
                FreeStackedConditions = 1,
                CutCostHalving = 3f,
                ChanceSecretBypass = 0.85f,
                ChanceBypass = 0.05f,
              },
              NodeRelSize = new CnfProcNodeRelSizeOpt
              {
                Steps = 5,
                Skew = 0.9f,
                Curve = EnRelSizeCurve.Linear,
                MinSize = 2,
                Growth = 1.5f,
                BiasRelationships = 0.1f,
                BiasPois = 0.2f,
              },
              NodeStyle = new CnfProcNodeStyleOpt { GroupCount = 7 },
            },
          },
        };
        AssertNoDefaults(config.Graph.ProcOpts);

        // Act: Serialize then deserialize.
        var roundtripped = LevelGenSerializer.DeserializeConfig(
          LevelGenSerializer.SerializeConfig(config));

        // Assert: The roundtrip is lossless (structural record equality).
        Assert.Equal(config, roundtripped);
      }

      /// <summary>
      /// Asserts that every option of every processor section differs from its default. An option at its default would
      /// survive a roundtrip that loses it; this also catches options added later.
      /// </summary>
      private static void AssertNoDefaults(CnfProcOpt options)
      {
        const BindingFlags instance = BindingFlags.Public | BindingFlags.Instance;
        foreach (var section in typeof(CnfProcOpt).GetProperties(instance))
          foreach (var option in section.PropertyType.GetProperties(instance))
          {
            var (value, byDefault) = (option.GetValue(section.GetValue(options)), option.GetValue(section.GetValue(CnfProcOpt.Default)));
            Assert.True(!Equals(value, byDefault), $"{section.Name}.{option.Name} has its default value {byDefault}; set another one.");
          }
      }
    }

    /// <summary>Tests <see cref="LevelGenSerializer.DeserializeConfig"/> error paths: rejected inputs, parse failures and validation failures.</summary>
    public sealed class DeserializeErrorTests
    {
      [Fact]
      public void Deserialize_WithNull_ThrowsArgumentNullException()
      {
        // Act/Assert: Null input is rejected.
        Assert.Throws<ArgumentNullException>(() => LevelGenSerializer.DeserializeConfig(null!));
      }

      [Theory]
      [InlineData("")]
      [InlineData("   ")]
      public void Deserialize_WithEmptyJson_ThrowsArgumentException(string json)
      {
        // Act/Assert: Empty input is rejected before parsing, naming the parameter.
        Assert.Throws<ArgumentException>("json", () => LevelGenSerializer.DeserializeConfig(json));
      }

      [Fact]
      public void Deserialize_WithMalformedJson_ThrowsArgumentExceptionWrappingJsonException()
      {
        // Act/Assert: Parse failure surfaces as ArgumentException naming the parameter,
        // keeping the original JsonException as the inner exception.
        var exception = Assert.Throws<ArgumentException>("json",
          () => LevelGenSerializer.DeserializeConfig("{ not json }"));
        Assert.Contains(nameof(CnfLevelGeneration), exception.Message);
        Assert.IsType<JsonException>(exception.InnerException);
      }

      [Fact]
      public void Deserialize_WithJsonNullLiteral_ThrowsArgumentException()
      {
        // Act/Assert: Valid JSON that decodes to nothing is rejected.
        Assert.Throws<ArgumentException>("json",
          () => LevelGenSerializer.DeserializeConfig("null"));
      }

      [Fact]
      public void Deserialize_WithUnsupportedConfigVersion_ThrowsArgumentException()
      {
        // Arrange: JSON declaring a version this library does not support.
        var json = "{ \"configVersion\": 999 }";

        // Act/Assert: The version gate rejects it and names the offending version.
        var exception = Assert.Throws<ArgumentException>(() => LevelGenSerializer.DeserializeConfig(json));
        Assert.Contains("Config version 999", exception.Message);
        Assert.Contains($"supported version {CnfLevelGeneration.CurrentConfigVersion}", exception.Message);
      }

      [Theory]
      [InlineData("{ \"general\": { \"degeneration\": -1 } }", "Degeneration")]
      [InlineData("{ \"debug\": { \"testBuilderSleep\": -1 } }", "TestBuilderSleep")]
      [InlineData("{ \"debug\": { \"testBuilderSteps\": 0 } }", "TestBuilderSteps")]
      [InlineData("{ \"graph\": { \"procOpts\": { \"relSecrets\": { \"amount\": -1 } } } }", "Amount")]
      [InlineData("{ \"graph\": { \"procOpts\": { \"nodeStyle\": { \"groupCount\": 0 } } } }", "GroupCount")]
      public void Deserialize_WithOutOfRangeValue_ThrowsNamingProperty(string json, string property)
      {
        // Act/Assert: Well-formed JSON carrying an out-of-range value, possibly deep in a nested
        // section; validation runs on the deserialized result and names the property.
        Assert.Throws<ArgumentOutOfRangeException>(property, () => LevelGenSerializer.DeserializeConfig(json));
      }

      [Theory]
      [InlineData("{ \"graph\": null }", "Graph")]
      [InlineData("{ \"graph\": { \"procOpts\": null } }", "ProcOpts")]
      [InlineData("{ \"graph\": { \"procOpts\": { \"relSecrets\": null } } }", "RelSecrets")]
      public void Deserialize_WithNullSection_ThrowsArgumentExceptionNamingSection(string json, string section)
      {
        // Act/Assert: Well-formed JSON explicitly nulling a section; validation cascades after
        // parsing and names the offending section.
        Assert.Throws<ArgumentException>(section, () => LevelGenSerializer.DeserializeConfig(json));
      }

      [Fact]
      public void Deserialize_WithUnknownEnumName_ThrowsArgumentExceptionWrappingJsonException()
      {
        // Arrange: Well-formed JSON naming a builder that does not exist.
        var json = "{ \"graph\": { \"graphBuilder\": { \"builder\": \"Bogus\" } } }";

        // Act/Assert: The parse fails and surfaces as ArgumentException naming the parameter,
        // keeping the original JsonException as the inner exception.
        var exception = Assert.Throws<ArgumentException>("json",
          () => LevelGenSerializer.DeserializeConfig(json));
        Assert.IsType<JsonException>(exception.InnerException);
      }

      [Fact]
      public void Deserialize_WithNumericEnum_ThrowsArgumentExceptionWrappingJsonException()
      {
        // Arrange: Well-formed JSON carrying a numeric builder - even one that names a
        // defined member - because numeric values depend on enum member ordering.
        var json = "{ \"graph\": { \"graphBuilder\": { \"builder\": 1 } } }";

        // Act/Assert: Numbers are rejected during parsing, before validation ever runs.
        var exception = Assert.Throws<ArgumentException>("json",
          () => LevelGenSerializer.DeserializeConfig(json));
        Assert.IsType<JsonException>(exception.InnerException);
      }

      [Fact]
      public void Deserialize_WithRepeatedKey_ThrowsArgumentExceptionWrappingJsonException()
      {
        // Arrange: The same key twice; reading only the last one would lose data without a word.
        const string json = """{ "general": { "degeneration": 1, "degeneration": 2 } }""";

        // Act: Read the config.
        var exception = Assert.Throws<ArgumentException>("json", () => LevelGenSerializer.DeserializeConfig(json));

        // Assert: The cause is kept.
        Assert.IsType<JsonException>(exception.InnerException);
      }

      [Fact]
      public void Deserialize_WithUnknownMember_ThrowsArgumentExceptionWrappingJsonException()
      {
        // Arrange: Well-formed JSON carrying a typo'd key that names no config property.
        var json = "{ \"general\": { \"seed\": 7, \"seedd\": 42 } }";

        // Act/Assert: The unknown member is rejected during parsing instead of silently dropped.
        var ex = Assert.Throws<ArgumentException>("json",
          () => LevelGenSerializer.DeserializeConfig(json));
        Assert.IsType<JsonException>(ex.InnerException);
      }
    }

    /// <summary>Tests <see cref="LevelGenSerializer.DeserializeConfig"/> success paths: defaults, case-insensitive keys and enum-name parsing.</summary>
    public sealed class DeserializeParsingTests
    {
      [Fact]
      public void Deserialize_WithoutConfigVersion_DefaultsToCurrentVersion()
      {
        // Arrange: Hand-written JSON omitting the version field.
        var json = "{ \"general\": { \"seed\": 42 } }";

        // Act: Deserialize.
        var config = LevelGenSerializer.DeserializeConfig(json);

        // Assert: Missing properties keep their defaults; missing version counts as current.
        Assert.Equal(CnfLevelGeneration.CurrentConfigVersion, config.ConfigVersion);
        Assert.Equal(42, config.General.Seed);
        Assert.Equal(CnfGeneral.DefaultDegeneration, config.General.Degeneration);
        Assert.Equal(CnfGraph.Default, config.Graph);
        Assert.Null(config.Debug);
      }

      [Fact]
      public void Deserialize_IsCaseInsensitive()
      {
        // Arrange: JSON written with all-caps keys.
        var json = "{ \"CONFIGVERSION\": 1, \"GENERAL\": { \"SEED\": 7 } }";

        // Act: Deserialize.
        var config = LevelGenSerializer.DeserializeConfig(json);

        // Assert: Property matching ignores case on read.
        Assert.Equal(7, config.General.Seed);
      }

      [Fact]
      public void Deserialize_WithEnumName_ParsesEnum()
      {
        // Arrange: Hand-written JSON naming the graph builder.
        var json = "{ \"graph\": { \"graphBuilder\": { \"builder\": \"Simple\", " +
          "\"CnfSimple\": { \"ChokepointChance\": 0.5, \"MaxExtraDegree\": 4, \"MaxExtraDegreeStar\": 7 } } } }";

        // Act: Deserialize.
        var config = LevelGenSerializer.DeserializeConfig(json);

        // Assert: The enum member name maps back to its value.
        Assert.Equal(EnGraphBuilder.Simple, config.Graph.GraphBuilder.Builder);
      }

      [Fact]
      public void Deserialize_WithEnumNameInDifferentCase_ParsesEnum()
      {
        // Arrange: Hand-written JSON using a different case than the enum member name.
        var json = "{ \"graph\": { \"graphBuilder\": { \"builder\": \"simple\", " +
          "\"CnfSimple\": { \"ChokepointChance\": 0.5, \"MaxExtraDegree\": 4, \"MaxExtraDegreeStar\": 7 } } } }";

        // Act: Deserialize.
        var config = LevelGenSerializer.DeserializeConfig(json);

        // Assert: Enum name matching on read forgives casing, like property names do.
        Assert.Equal(EnGraphBuilder.Simple, config.Graph.GraphBuilder.Builder);
      }

      [Fact]
      public void Deserialize_WithoutProcOpts_KeepsDefaultOptions()
      {
        // Arrange: Hand-written JSON omitting the processor options entirely.
        var json = "{ \"graph\": { \"graphBuilder\": { \"builder\": \"Simple\", " +
          "\"CnfSimple\": { \"ChokepointChance\": 0.5, \"MaxExtraDegree\": 4, \"MaxExtraDegreeStar\": 7 } } } }";

        // Act: Deserialize.
        var config = LevelGenSerializer.DeserializeConfig(json);

        // Assert: Missing proc options keep their defaults.
        Assert.Equal(CnfProcOpt.Default, config.Graph.ProcOpts);
      }

      [Fact]
      public void Deserialize_WithPartialProcOpts_KeepsUnsetSectionDefaults()
      {
        // Arrange: Hand-written JSON overriding only one processor's section.
        var json = "{ \"graph\": { \"procOpts\": { \"relSecrets\": { \"amount\": 0 } } } }";

        // Act: Deserialize.
        var config = LevelGenSerializer.DeserializeConfig(json);

        // Assert: The overridden section carries the custom value, every other section its
        // default.
        Assert.Equal(0, config.Graph.ProcOpts.RelSecrets.Amount);
        Assert.Equal(
          CnfProcRelSecretsOpt.Default.ChanceSecretInSecret,
          config.Graph.ProcOpts.RelSecrets.ChanceSecretInSecret);
        Assert.Equal(CnfProcNodeObjectivesOpt.Default, config.Graph.ProcOpts.NodeObjectives);
        Assert.Equal(CnfProcObstaclePlacerOpt.Default, config.Graph.ProcOpts.ObstaclePlacer);
        Assert.Equal(CnfProcNodeRelSizeOpt.Default, config.Graph.ProcOpts.NodeRelSize);
        Assert.Equal(CnfProcNodeStyleOpt.Default, config.Graph.ProcOpts.NodeStyle);
      }

      [Fact]
      public void Deserialize_WithProcOptsCurveName_ParsesEnum()
      {
        // Arrange: Hand-written JSON naming the rel-size curve.
        var json = "{ \"graph\": { \"procOpts\": { \"nodeRelSize\": { \"curve\": \"linear\" } } } }";

        // Act: Deserialize.
        var config = LevelGenSerializer.DeserializeConfig(json);

        // Assert: The enum member name maps back to its value, case-insensitively like
        // every other name on read.
        Assert.Equal(EnRelSizeCurve.Linear, config.Graph.ProcOpts.NodeRelSize.Curve);
      }
    }
  }

  /// <summary>Tests <see cref="PropMain"/>.</summary>
  public sealed class PropMainTests
  {
    /// <summary>Tests <see cref="LevelGenSerializer.SerializeProperties"/>.</summary>
    public sealed class SerializeTests
    {
      [Fact]
      public void Serialize_WithNullProps_ThrowsArgumentNullException()
      {
        // Act/Assert: Null props are rejected, naming the parameter.
        Assert.Throws<ArgumentNullException>("props", () => LevelGenSerializer.SerializeProperties(null!));
      }

      [Fact]
      public void Serialize_WithValidProps_WritesCamelCaseIndentedJson()
      {
        // Arrange: Default properties dataset.
        var props = PropMain.Default;

        // Act: Serialize to canonical JSON.
        var json = LevelGenSerializer.SerializeProperties(props);

        // Assert: Property names are camelCase and every key starts a new indented line.
        Assert.Contains($"\"configVersion\": {CnfLevelGeneration.CurrentConfigVersion}", json);
        Assert.Matches(@"\r?\n +""textSeed""", json);
        Assert.Matches(@"\r?\n +""difficulty""", json);
        Assert.Matches(@"\r?\n +""manyThemes""", json);
      }

      [Fact]
      public void Serialize_WithInvalidProps_ThrowsBeforeWriting()
      {
        // Arrange: Props violating their own invariants.
        var props = PropMain.Default with { Difficulty = -1 };

        // Act/Assert: Serialization validates before producing output.
        Assert.Throws<ArgumentOutOfRangeException>(() => LevelGenSerializer.SerializeProperties(props));
      }

      [Fact]
      public void Roundtrip_PreservesProperties()
      {
        // Arrange: Properties with a non-default value in every field except the version.
        var props = PropMain.Default with
        {
          TextSeed = "abc",
          Difficulty = 15,
          ManyThemes = true,
        };

        // Act: Serialize then deserialize.
        var roundtripped = LevelGenSerializer.DeserializeProperties(
          LevelGenSerializer.SerializeProperties(props));

        // Assert: The roundtrip is lossless (structural record equality).
        Assert.Equal(props, roundtripped);
      }

      [Theory]
      [MemberData(nameof(BrokenTexts.Names), MemberType = typeof(BrokenTexts))]
      public void Serialize_WithBrokenTextSeed_ThrowsArgumentException(string name)
      {
        // Arrange: An invalid text seed; JSON can't even store a lone surrogate unchanged.
        var props = new PropMain { TextSeed = BrokenTexts.Get(name) };

        // Act/Assert: Refused instead of saved changed.
        Assert.Throws<ArgumentException>(nameof(PropMain.TextSeed), () => LevelGenSerializer.SerializeProperties(props));
      }
    }

    /// <summary>Tests <see cref="LevelGenSerializer.DeserializeProperties"/> error paths: rejected inputs, parse failures and validation failures.</summary>
    public sealed class DeserializeErrorTests
    {
      [Fact]
      public void Deserialize_WithNull_ThrowsArgumentNullException()
      {
        // Act/Assert: Null input is rejected.
        Assert.Throws<ArgumentNullException>(() => LevelGenSerializer.DeserializeProperties(null!));
      }

      [Theory]
      [InlineData("")]
      [InlineData("   ")]
      public void Deserialize_WithEmptyJson_ThrowsArgumentException(string json)
      {
        // Act/Assert: Empty input is rejected before parsing, naming the parameter.
        Assert.Throws<ArgumentException>("json", () => LevelGenSerializer.DeserializeProperties(json));
      }

      [Fact]
      public void Deserialize_WithMalformedJson_ThrowsArgumentExceptionWrappingJsonException()
      {
        // Act/Assert: Parse failure surfaces as ArgumentException naming the parameter,
        // keeping the original JsonException as the inner exception.
        var exception = Assert.Throws<ArgumentException>("json",
          () => LevelGenSerializer.DeserializeProperties("{ not json }"));
        Assert.Contains(nameof(PropMain), exception.Message);
        Assert.IsType<JsonException>(exception.InnerException);
      }

      [Fact]
      public void Deserialize_WithJsonNullLiteral_ThrowsArgumentException()
      {
        // Act/Assert: Valid JSON that decodes to nothing is rejected.
        Assert.Throws<ArgumentException>("json",
          () => LevelGenSerializer.DeserializeProperties("null"));
      }

      [Fact]
      public void Deserialize_WithUnsupportedConfigVersion_ThrowsArgumentException()
      {
        // Arrange: JSON declaring a version this library does not support.
        var json = "{ \"configVersion\": 999 }";

        // Act/Assert: The version gate rejects it and names the offending version.
        var exception = Assert.Throws<ArgumentException>(() => LevelGenSerializer.DeserializeProperties(json));
        Assert.Contains("Config version 999", exception.Message);
        Assert.Contains($"supported version {CnfLevelGeneration.CurrentConfigVersion}", exception.Message);
      }

      [Fact]
      public void Deserialize_WithInvalidDifficulty_ThrowsAfterParsing()
      {
        // Arrange: Well-formed JSON carrying an out-of-range difficulty.
        var json = "{ \"difficulty\": -1 }";

        // Act/Assert: Validation runs on the deserialized result.
        Assert.Throws<ArgumentOutOfRangeException>(() => LevelGenSerializer.DeserializeProperties(json));
      }

      [Fact]
      public void Deserialize_WithInvalidConfigVersion_ThrowsArgumentExceptionNamingJson()
      {
        // Arrange: Well-formed JSON whose config version is not the supported version.
        var json = "{ \"configVersion\": 0 }";

        // Act/Assert: The version gate rejects it before validation runs, naming the parameter.
        Assert.Throws<ArgumentException>("json",
          () => LevelGenSerializer.DeserializeProperties(json));
      }

      [Fact]
      public void Deserialize_WithDifficultyAboveMax_ThrowsNamingDifficulty()
      {
        // Arrange: Well-formed JSON asking for difficulty one above the allowed maximum.
        var json = $"{{ \"difficulty\": {PropMain.MaxDifficulty + 1} }}";

        // Act/Assert: Validation runs on the deserialized result and names the offending property.
        Assert.Throws<ArgumentOutOfRangeException>(nameof(PropMain.Difficulty),
          () => LevelGenSerializer.DeserializeProperties(json));
      }

      [Fact]
      public void Deserialize_WithRepeatedKey_ThrowsArgumentExceptionWrappingJsonException()
      {
        // Arrange: The same key twice; reading only the last one would lose data without a word.
        const string json = """{ "difficulty": 1, "difficulty": 2 }""";

        // Act: Read the properties.
        var exception = Assert.Throws<ArgumentException>("json", () => LevelGenSerializer.DeserializeProperties(json));

        // Assert: The cause is kept.
        Assert.IsType<JsonException>(exception.InnerException);
      }

      [Fact]
      public void Deserialize_WithUnknownMember_ThrowsArgumentExceptionWrappingJsonException()
      {
        // Arrange: Well-formed JSON carrying a key that names no property.
        var json = "{ \"difficulty\": 1, \"bogus\": 2 }";

        // Act/Assert: The unknown member is rejected during parsing instead of silently dropped.
        var ex = Assert.Throws<ArgumentException>("json",
          () => LevelGenSerializer.DeserializeProperties(json));
        Assert.IsType<JsonException>(ex.InnerException);
      }

      [Theory]
      [InlineData("\\ud800")]
      [InlineData("\\ufffe")]
      public void Deserialize_WithBrokenTextSeed_ThrowsArgumentException(string escape)
      {
        // Arrange: Hand-written JSON whose text seed holds an escaped broken character.
        var json = "{ \"textSeed\": \"abc" + escape + "\" }";

        // Act/Assert: Refused with the documented exception type.
        Assert.Throws<ArgumentException>(() => LevelGenSerializer.DeserializeProperties(json));
      }
    }

    /// <summary>Tests <see cref="LevelGenSerializer.DeserializeProperties"/> success paths: defaults, case-insensitive keys and boolean parsing.</summary>
    public sealed class DeserializeParsingTests
    {
      [Fact]
      public void Deserialize_WithoutConfigVersion_DefaultsToCurrentVersion()
      {
        // Arrange: Hand-written JSON omitting the version field.
        var json = "{ \"difficulty\": 5 }";

        // Act: Deserialize.
        var props = LevelGenSerializer.DeserializeProperties(json);

        // Assert: Missing properties keep their defaults; missing version counts as current.
        Assert.Equal(CnfLevelGeneration.CurrentConfigVersion, props.ConfigVersion);
        Assert.Equal(5, props.Difficulty);
        Assert.False(props.ManyThemes, "Missing ManyThemes should default to false.");
        Assert.Null(props.TextSeed);
      }

      [Fact]
      public void Deserialize_IsCaseInsensitive()
      {
        // Arrange: JSON written with all-caps keys.
        var json = "{ \"DIFFICULTY\": 7 }";

        // Act: Deserialize.
        var props = LevelGenSerializer.DeserializeProperties(json);

        // Assert: Property matching ignores case on read.
        Assert.Equal(7, props.Difficulty);
      }

      [Fact]
      public void Deserialize_WithoutDifficulty_KeepsDefaultDifficulty()
      {
        // Arrange: Hand-written JSON omitting difficulty entirely.
        var json = "{}";

        // Act: Deserialize.
        var props = LevelGenSerializer.DeserializeProperties(json);

        // Assert: Missing difficulty keeps the default of zero.
        Assert.Equal(0, props.Difficulty);
        Assert.False(props.ManyThemes, "Missing ManyThemes should default to false.");
        Assert.Null(props.TextSeed);
      }

      [Fact]
      public void Deserialize_WithTextSeed_PreservesTextSeed()
      {
        // Arrange: Hand-written JSON providing a text seed.
        var json = "{ \"textSeed\": \"abc\" }";

        // Act: Deserialize.
        var props = LevelGenSerializer.DeserializeProperties(json);

        // Assert: The text seed roundtrips as a plain string.
        Assert.Equal("abc", props.TextSeed);
      }

      [Fact]
      public void Deserialize_WithManyThemes_ParsesBool()
      {
        // Arrange: Hand-written JSON enabling many themes.
        var json = "{ \"manyThemes\": true }";

        // Act: Deserialize.
        var props = LevelGenSerializer.DeserializeProperties(json);

        // Assert: The boolean value maps back correctly.
        Assert.True(props.ManyThemes, "ManyThemes should read back as true.");
      }
    }
  }
}
