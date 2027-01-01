using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Internal.Serialization;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;
using LostInLimbo.LevelGen.Tests.Generator.Graph;

namespace LostInLimbo.LevelGen.Tests.Api.Serializers;

/// <summary>
/// Tests the binary world format of <see cref="LevelGenWorldSerializer"/>: lossless round trips of
/// generated worlds and of the saved properties and config, deterministic bytes, the stream contract and
/// rejection of invalid arguments and data.
/// </summary>
public sealed class LevelGenWorldSerializerTests
{
  #region Offsets

  // Byte offsets in the data of a world (see WorldBinaryFormat): header, then sections with
  // a 1-byte id and a 4-byte payload length.

  /// <summary>Offset of the format version (after the 4-byte signature).</summary>
  private const int VersionOffset = 4;
  /// <summary>Offset of the World section id.</summary>
  private const int WorldSectionOffset = 6;
  /// <summary>Offset of the World section payload length.</summary>
  private const int WorldLengthOffset = 7;
  /// <summary>Offset of the phase byte (World section payload).</summary>
  private const int PhaseOffset = 11;
  /// <summary>Offset of the Meta section id.</summary>
  private const int MetaSectionOffset = 12;
  /// <summary>Offset of the Meta section payload (presence flag of the props).</summary>
  private const int MetaPayloadOffset = 17;
  /// <summary>Offset of the Stats section id, when the world has neither props, config nor catalog.</summary>
  private const int StatsSectionOffset = 20;
  /// <summary>Offset of the Graph section payload length.</summary>
  private const int GraphLengthOffset = 58;
  /// <summary>Offset of the node count (first value of the Graph section payload).</summary>
  private const int NodeCountOffset = 62;
  /// <summary>Offset of the first node's secret flag (after its id, RelSize and MaxEdges).</summary>
  private const int FirstNodeSecretOffset = 90;
  /// <summary>Offset of the first node's style-group length prefix (after its presence flag).</summary>
  private const int FirstGroupLengthOffset = 92;

  #endregion

  #region Helpers

  /// <summary>Generates a world with a filled graph (including reach metadata) from a text seed.</summary>
  private static LilWorld GenerateWorld(string textSeed, int difficulty)
  {
    var config = GraphTestSupport.Resolve(new PropMain { TextSeed = textSeed, Difficulty = difficulty });
    var world = new LilWorld { Phase = EnPhase.Map };
    (world.Stats.Steps, world.Stats.GraphFallbacks, world.Stats.PortalFallbacks, world.Stats.FixturesLeftOut) = (7, 8, 9, 10);
    GraphTestSupport.Generate(config, world);
    return world;
  }

  /// <summary>Creates a small hand-built world exercising every serialized graph field (the map stays empty).</summary>
  private static LilWorld CreateTinyWorld()
  {
    var nodeA = new Guid("00000000-0000-0000-0000-00000000000a");
    var nodeB = new Guid("00000000-0000-0000-0000-00000000000b");
    var poiStart = new Guid("00000000-0000-0000-0000-000000000001");
    var poiKey = new Guid("00000000-0000-0000-0000-000000000002");

    var world = new LilWorld { Phase = EnPhase.Graph };
    (world.Stats.Steps, world.Stats.GraphFallbacks, world.Stats.PortalFallbacks, world.Stats.FixturesLeftOut) = (3, 4, 5, 6);
    world.Graph.Nodes.Add(new LilNode
    {
      Id = nodeA,
      RelSize = 2,
      MaxEdges = -1,
      Style = new LilStyle { Group = "g1" },
      Pois = [new LilPoi { Id = poiStart, Type = EnPoiType.Start }],
      Reach = { [poiStart] = [nodeA] },
      OpenReach = [nodeA],
    });
    world.Graph.Nodes.Add(new LilNode
    {
      Id = nodeB,
      RelSize = 1,
      MaxEdges = 4,
      Secret = true,
      BuildOrder = 7,
      Pois = [new LilPoi { Id = poiKey, Type = EnPoiType.Solution, Name = "key" }],
    });
    world.Graph.Edges.Add(new LilEdge
    {
      Id = new Guid("00000000-0000-0000-0000-0000000000e1"),
      From = nodeA,
      To = nodeB,
      Direction = EnPassageDirection.OneWay,
      Chokepoint = true,
      Conditions = [new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = poiKey }],
    });
    return world;
  }

  /// <summary>Saves the world into a byte array.</summary>
  private static byte[] Save(LilWorld world)
  {
    using var stream = new MemoryStream();
    LevelGenWorldSerializer.Write(world, stream);
    return stream.ToArray();
  }

  /// <summary>Loads a world from a byte array.</summary>
  private static LilWorld Load(byte[] data)
  {
    using var stream = new MemoryStream(data);
    return LevelGenWorldSerializer.Read(stream);
  }

  #endregion

  #region Tests

  /// <summary>Tests of lossless save/load round trips.</summary>
  public sealed class RoundTripTests
  {
    [Theory]
    [InlineData("mordor", 1)]
    [InlineData("mordor", 7)]
    [InlineData("gondor", 4)]
    [InlineData("rohan", 10)]
    [InlineData("shire", 2)]
    public void Read_OfWrittenGeneratedWorld_PreservesAllData(string textSeed, int difficulty)
    {
      // Arrange: A generated world with a full graph and reach metadata.
      var world = GenerateWorld(textSeed, difficulty);

      // Act: Save and load it.
      var loaded = Load(Save(world));

      // Assert: Every value survived; the graph really carries data to compare.
      Assert.NotEmpty(world.Graph.Nodes);
      Assert.NotEmpty(world.Graph.Edges);
      DeepAssert.Equal(world, loaded);
    }

    [Fact]
    public void Read_OfWrittenStackingMap_KeepsSurfaceFaces()
    {
      // Arrange: The stacking room, whose side crate offers a surface for resting on its −X face.
      var world = new LilWorld { Map = TestMaps.Stacking.Create() };

      // Act: Save and load it.
      var loaded = Load(Save(world));

      // Assert: Every value survived, the faces included.
      DeepAssert.Equal(world, loaded);
      Assert.Equal(EnRestFaces.XMinus, loaded.Map.EntityTypes[TestMaps.Stacking.SideCrate].Surfaces[1].Face);
    }

    [Fact]
    public void Read_OfWrittenGeneratedWorlds_CoversOpenAndConditionalGraphs()
    {
      // Arrange: Generated worlds across a seed sweep. Every difficulty above 0 asks for at
      // least one obstacle, so difficulty 0 (Complexity 0 or 1) supplies the open graphs.
      var kinds = new HashSet<string>();
      for (var seed = 0; seed < 32; seed++)
      {
        var difficulty = seed % 2 == 0 ? 0 : 5;
        var world = GenerateWorld($"sweep-{seed}", difficulty);
        kinds.Add(world.Graph.Edges.Any(edge => edge.Conditions.Count > 0) ? "conditional" : "open");

        // Act/Assert: Every world round-trips, conditional and open graphs alike.
        DeepAssert.Equal(world, Load(Save(world)));
      }

      // Assert: The sweep covered graphs with and without conditions.
      Assert.Equal(2, kinds.Count);
    }

    [Fact]
    public void Write_OfLoadedWorld_ReproducesIdenticalBytes()
    {
      // Arrange: Bytes of a generated world.
      var data = Save(GenerateWorld("mordor", 6));

      // Act: Load and save again.
      var again = Save(Load(data));

      // Assert: The format is canonical, so a round trip changes no byte.
      Assert.Equal(data, again);
    }

    [Fact]
    public void Read_OfWrittenDefaultWorld_ReturnsEmptyWorld()
    {
      // Act: Round-trip a freshly created world.
      var loaded = Load(Save(new LilWorld()));

      // Assert: Empty graph, default phase and statistics.
      DeepAssert.Equal(new LilWorld(), loaded);
      Assert.NotNull(loaded.Map);
    }

    [Fact]
    public void Read_OfWrittenTinyWorld_PreservesNullAndNonNullStrings()
    {
      // Arrange: Hand-built world with both null and set optional strings.
      var world = CreateTinyWorld();

      // Act: Save and load it.
      var loaded = Load(Save(world));

      // Assert: Nulls stay null, values stay values.
      DeepAssert.Equal(world, loaded);
      Assert.Equal("g1", loaded.Graph.Nodes[0].Style.Group);
      Assert.Null(loaded.Graph.Nodes[1].Style.Group);
      Assert.Null(loaded.Graph.Nodes[0].Pois[0].Name);
      Assert.Equal("key", loaded.Graph.Nodes[1].Pois[0].Name);
    }

    [Fact]
    public void Read_OfWrittenLongString_PreservesIt()
    {
      // Arrange: A style group longer than one read chunk, with multi-byte UTF-8 characters
      // so a character may straddle a chunk boundary.
      var world = CreateTinyWorld();
      var group = string.Concat(Enumerable.Repeat("ab€", WorldBinaryFormat.StringChunkSize));
      world.Graph.Nodes[0] = world.Graph.Nodes[0] with { Style = new LilStyle { Group = group } };

      // Act: Save and load it.
      var loaded = Load(Save(world));

      // Assert: The string survived the chunked read unchanged.
      Assert.Equal(group, loaded.Graph.Nodes[0].Style.Group);
    }
  }

  /// <summary>Tests of the saved properties and configuration.</summary>
  public sealed class MetaTests
  {
    /// <summary>Props with every field changed; the seed needs escaping and has multi-byte characters.</summary>
    private static readonly PropMain Props = new() { TextSeed = "a \"b\"\r\n\\ żółw 🐢", Difficulty = 7, ManyThemes = true };

    /// <summary>Config generated from <see cref="Props"/>, with a debug section.</summary>
    private static CnfLevelGeneration Config() =>
      LevelGenConfig.Execute(Props, DebugThemeCatalog.Shared) with { Debug = new CnfDebug { EndAtPhase = EnPhase.Map, TestBuilderSteps = 3 } };

    /// <summary>The tiny world's data with its (empty) Meta payload replaced by the given texts.</summary>
    /// <param name="props">Props text; null for absent.</param>
    /// <param name="config">Config text; null for absent.</param>
    private static byte[] DataWithMeta(string? props, string? config, (string Assets, string Degeneration, string[] Themes)? catalog = null)
    {
      using var payload = new MemoryStream();
      using (var writer = new BinaryWriter(payload, new UTF8Encoding(false), leaveOpen: true))
      {
        foreach (var text in new[] { props, config })
        {
          writer.Write((byte)(text is null ? 0 : 1));
          if (text is not null) writer.Write(text);
        }
        writer.Write((byte)(catalog is null ? 0 : 1));
        if (catalog is { } parts)
        {
          writer.Write(parts.Assets);
          writer.Write(parts.Degeneration);
          writer.Write(parts.Themes.Length);
          foreach (var theme in parts.Themes) writer.Write(theme);
        }
      }

      var data = Save(CreateTinyWorld());
      var length = new byte[4];
      BinaryPrimitives.WriteInt32LittleEndian(length, (int)payload.Length);
      return [.. data[..(MetaSectionOffset + 1)], .. length, .. payload.ToArray(), .. data[StatsSectionOffset..]];
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Read_OfWrittenMeta_PreservesIt(bool withProps, bool withConfig)
    {
      // Arrange: A world with props, config, both or neither.
      var world = CreateTinyWorld();
      world.Meta.Props = withProps ? Props : null;
      world.Meta.Config = withConfig ? Config() : null;

      // Act: Save and load it.
      var loaded = Load(Save(world));

      // Assert: Everything is the same, what is absent included.
      DeepAssert.Equal(world, loaded);
      Assert.Equal(world.Meta.Props, loaded.Meta.Props);
      Assert.Equal(world.Meta.Config, loaded.Meta.Config);
    }

    [Fact]
    public void Read_OfManyGeneratedConfigs_PreservesThem()
    {
      for (var seed = 0; seed < 50; seed++)
      {
        // Arrange: A generated config: random floats, either graph builder.
        var props = new PropMain { TextSeed = $"seed{seed}", Difficulty = seed % (PropMain.MaxDifficulty + 1) };
        var world = new LilWorld { Meta = new LilWorldMeta { Props = props, Config = LevelGenConfig.Execute(props, DebugThemeCatalog.Shared) } };

        // Act/Assert: The same values, bit for bit.
        DeepAssert.Equal(world, Load(Save(world)));
      }
    }

    [Fact]
    public void Write_Meta_HasNoLineBreaks()
    {
      // Arrange: A world with props, config and a catalog.
      var world = CreateTinyWorld();
      world.Meta.Props = Props;
      world.Meta.Config = Config();
      world.Meta.Catalog = TestCatalogs.Catalog();

      // Act: Read both texts back from the bytes.
      using var reader = new BinaryReader(new MemoryStream(Save(world)[MetaPayloadOffset..]), Encoding.UTF8);
      Assert.Equal(1, reader.ReadByte());
      var props = reader.ReadString();
      Assert.Equal(1, reader.ReadByte());
      var config = reader.ReadString();
      Assert.Equal(1, reader.ReadByte());
      var (assets, degeneration) = (reader.ReadString(), reader.ReadString());
      var themes = Enumerable.Range(0, reader.ReadInt32()).Select(_ => reader.ReadString()).ToList();

      // Assert: No line breaks, which would differ between platforms; still the canonical JSON.
      Assert.True(themes.Count > 0, "The catalog should have themes.");
      Assert.All([props, config, assets, degeneration, .. themes],
        json => Assert.True(json.IndexOfAny(['\r', '\n']) < 0, $"The saved JSON has line breaks: {json}"));
      Assert.Equal(world.Meta.Props, LevelGenSerializer.DeserializeProperties(props));
      Assert.Equal(world.Meta.Config, LevelGenSerializer.DeserializeConfig(config));
    }

    [Fact]
    public void Read_WithAcceptedMeta_LoadsWorld()
    {
      // Act/Assert: The helper builds loadable data, so the rejections below are about the texts.
      var loaded = Load(DataWithMeta("""{"difficulty":3}""", """{"general":{"seed":5}}"""));
      Assert.Equal(3, loaded.Meta.Props?.Difficulty);
      Assert.Equal(5, loaded.Meta.Config?.General.Seed);
    }

    [Fact]
    public void Read_OfWrittenCatalog_PreservesIt_ErrorsAndUnusedThemesIncluded()
    {
      // Arrange: A catalog with every field set, which the checks would not accept; the same in another order.
      var world = CreateTinyWorld();
      world.Meta.Catalog = TestCatalogs.Catalog();
      var reversed = CreateTinyWorld();
      reversed.Meta.Catalog = TestCatalogs.Catalog(reversed: true);

      // Act: Save, load and save again.
      var data = Save(world);
      var catalog = Load(data).Meta.Catalog;

      // Assert: The same assets, degeneration data and themes; the order of the source doesn't show in the bytes.
      Assert.True(catalog is not null, "The catalog was lost.");
      Assert.Equal(LevelGenSerializer.SerializeAssets(world.Meta.Catalog.Assets), LevelGenSerializer.SerializeAssets(catalog!.Assets));
      Assert.Equal(LevelGenSerializer.SerializeDegeneration(world.Meta.Catalog.Degeneration), LevelGenSerializer.SerializeDegeneration(catalog.Degeneration));
      Assert.Equal(world.Meta.Catalog.Themes.Values.Select(LevelGenSerializer.SerializeTheme).Order(),
        catalog.Themes.Values.Select(LevelGenSerializer.SerializeTheme).Order());
      Assert.Equal(["other", "test"], catalog.Themes.Keys.Order());
      Assert.True(Save(Load(data)).SequenceEqual(data), "Saving the loaded world gives other bytes.");
      Assert.True(Save(reversed).SequenceEqual(data), "The order of the catalog's source shows in the bytes.");
    }

    [Fact]
    public void Read_WithCatalogJson_ParsesIt()
    {
      // Act: The base case of the refusals below.
      var catalog = Load(DataWithMeta(null, null, ("{}", "{}", [Home]))).Meta.Catalog;

      // Assert: One theme.
      Assert.Equal(["home"], catalog?.Themes.Keys);
    }

    [Theory]
    [InlineData("null", "{}", new[] { Home })]
    [InlineData("{ not json }", "{}", new[] { Home })]
    [InlineData("{}", """{"bogus":1}""", new[] { Home })]
    [InlineData("{}", "{}", new[] { "" })]
    [InlineData("{}", "{}", new[] { """{"key":"home","catalogVersion":999}""" })]
    [InlineData("{}", "{}", new[] { Home, Home })]
    public void Read_WithInvalidCatalog_ThrowsInvalidDataException(string assets, string degeneration, string[] themes)
    {
      // Act: Load a world with such a catalog; the last one has a theme twice.
      var exception = Assert.Throws<InvalidDataException>(() => Load(DataWithMeta(null, null, (assets, degeneration, themes))));

      // Assert: The message says what is wrong.
      Assert.Contains("catalog", exception.Message);
    }

    /// <summary>A theme with nothing but its key.</summary>
    private const string Home = """{"key":"home"}""";

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{ not json }")]
    [InlineData("""{"configVersion":999}""")]
    [InlineData("""{"bogus":1}""")]
    [InlineData("""{"difficulty":-1}""")]
    public void Read_WithInvalidProps_ThrowsInvalidDataException(string json)
    {
      // Act: Load a world with these props and no config.
      var exception = Assert.Throws<InvalidDataException>(() => Load(DataWithMeta(json, null)));

      // Assert: The message says what is wrong.
      Assert.Contains("properties", exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{ not json }")]
    [InlineData("""{"configVersion":999}""")]
    [InlineData("""{"bogus":1}""")]
    [InlineData("""{"general":{"degeneration":-1}}""")]
    [InlineData("""{"general":{"wear":2}}""")]
    [InlineData("""{"graph":null}""")]
    public void Read_WithInvalidConfig_ThrowsInvalidDataException(string json)
    {
      // Act: Load a world with this config and no props.
      var exception = Assert.Throws<InvalidDataException>(() => Load(DataWithMeta(null, json)));

      // Assert: The message says what is wrong.
      Assert.Contains("configuration", exception.Message);
    }

    [Fact]
    public void Write_WithInvalidMeta_ThrowsArgumentException()
    {
      // Act/Assert: What could not be loaded back is not written.
      Assert.ThrowsAny<ArgumentException>(() => Save(new LilWorld { Meta = new LilWorldMeta { Props = new PropMain { Difficulty = -1 } } }));
      Assert.ThrowsAny<ArgumentException>(() => Save(new LilWorld { Meta = new LilWorldMeta { Config = new CnfLevelGeneration { Graph = null! } } }));
    }
  }

  /// <summary>Tests of deterministic, canonical output.</summary>
  public sealed class DeterminismTests
  {
    [Fact]
    public void Write_SameWorldTwice_ProducesIdenticalBytes()
    {
      // Arrange: One generated world.
      var world = GenerateWorld("mordor", 5);

      // Act: Save it twice.
      var first = Save(world);
      var second = Save(world);

      // Assert: Same world, same bytes.
      Assert.Equal(first, second);
    }

    [Fact]
    public void Write_WorldsDifferingOnlyInReachInsertionOrder_ProduceIdenticalBytes()
    {
      // Arrange: Two copies of a world whose reach entries are inserted in opposite orders.
      var poi1 = new Guid("00000000-0000-0000-0000-000000000001");
      var poi2 = new Guid("00000000-0000-0000-0000-000000000002");
      var node = new Guid("00000000-0000-0000-0000-00000000000a");
      LilWorld Create(bool reversed)
      {
        var world = new LilWorld();
        var reach = new Dictionary<Guid, List<Guid>>();
        if (reversed) { reach[poi2] = [node]; reach[poi1] = [node]; }
        else { reach[poi1] = [node]; reach[poi2] = [node]; }
        world.Graph.Nodes.Add(new LilNode { Id = node, RelSize = 1, MaxEdges = -1, Reach = reach });
        return world;
      }

      // Act: Save both.
      var forward = Save(Create(reversed: false));
      var backward = Save(Create(reversed: true));

      // Assert: Reach entries are written sorted, so insertion order leaves no trace.
      Assert.Equal(forward, backward);
    }

    [Fact]
    public void Write_TinyWorld_MatchesPinnedBytes()
    {
      // Act: Save the hand-built world.
      var hex = Convert.ToHexString(Save(CreateTinyWorld()));

      // Assert: The bytes match the pinned format, so the format cannot change without a
      // deliberate test update (versioning rule: see WorldBinaryFormat).
      Assert.Equal(PinnedTinyWorldHex, hex);
    }

    /// <summary>Pinned bytes of <see cref="CreateTinyWorld"/> in the current format (version 1).</summary>
    private const string PinnedTinyWorldHex =
      "4C494C570100010100000001020300000000000003200000000300000000000000040000000000000005000000000000" +
      "0006000000000000000403010000020000000000000000000000000000000000000A02000000FFFFFFFF000102673101" +
      "000000000000000000000000000000000000010000010000000000000000000000000000000000000101000000000000" +
      "0000000000000000000000000A010000000000000000000000000000000000000A000000000000000000000000000000" +
      "000000000B0100000004000000010001000000000000000000000000000000000000020401036B657900000000000000" +
      "000700000001000000000000000000000000000000000000E10000000000000000000000000000000A00000000000000" +
      "00000000000000000B010100010000000000000000000000000000000000000002059D00000001000000000100000000" +
      "000000000000000000010000000000000001000000000000000000000000000000000000000000000000000000000000" +
      "000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000" +
      "00000000000000000000000000000000000000000000000000000000000000000000000000000000000000FFFFFFFFFF" +
      "FFFFFF00";
  }

  /// <summary>Tests of the stream contract.</summary>
  public sealed class StreamTests
  {
    [Fact]
    public void WriteAndRead_LeaveStreamOpenAndPositionedAfterWorld()
    {
      // Arrange: A stream holding a world followed by one trailing byte.
      const byte trailer = 0x5A;
      using var stream = new MemoryStream();
      LevelGenWorldSerializer.Write(CreateTinyWorld(), stream);
      stream.WriteByte(trailer);
      stream.Position = 0;

      // Act: Read the world.
      var loaded = LevelGenWorldSerializer.Read(stream);

      // Assert: The stream is still usable and the next byte is the trailer.
      Assert.Equal(2, loaded.Graph.Nodes.Count);
      Assert.Equal(trailer, stream.ReadByte());
      Assert.Equal(-1, stream.ReadByte());
    }
  }

  /// <summary>Tests of streams that can't seek, such as compressed or network ones.</summary>
  public sealed class NonSeekableStreamTests
  {
    /// <summary>Loads a world through a decompressing stream, which knows neither its length nor its position.</summary>
    private static LilWorld LoadCompressed(byte[] data)
    {
      using var compressed = new MemoryStream();
      using (var zip = new GZipStream(compressed, CompressionLevel.Fastest, leaveOpen: true)) zip.Write(data);
      compressed.Position = 0;
      using var stream = new GZipStream(compressed, CompressionMode.Decompress);
      Assert.False(stream.CanSeek, "The test needs a stream that can't seek.");
      return LevelGenWorldSerializer.Read(stream);
    }

    [Fact]
    public void Read_FromNonSeekableStream_LoadsSameWorld()
    {
      // Arrange: Bytes of a world.
      var data = Save(CreateTinyWorld());

      // Act: Load them from a stream that can't seek.
      var loaded = LoadCompressed(data);

      // Assert: Saving it again gives the same bytes.
      Assert.Equal(data, Save(loaded));
    }

    [Fact]
    public void Read_SectionLengthBeyondNonSeekableData_ThrowsInvalidDataException()
    {
      // Arrange: A Graph section that declares more bytes than follow, which can't be known up front here.
      var data = Save(CreateTinyWorld());
      BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(GraphLengthOffset), int.MaxValue);

      // Act/Assert: Still reported as invalid data.
      Assert.Throws<InvalidDataException>(() => LoadCompressed(data));
    }
  }

  /// <summary>Tests of argument validation.</summary>
  public sealed class ArgumentTests
  {
    [Fact]
    public void Write_WithNullArguments_ThrowsArgumentNullException()
    {
      // Act/Assert: Each missing argument is named.
      using var stream = new MemoryStream();
      Assert.Throws<ArgumentNullException>("world", () => LevelGenWorldSerializer.Write(null!, stream));
      Assert.Throws<ArgumentNullException>("stream", () => LevelGenWorldSerializer.Write(new LilWorld(), null!));
    }

    [Fact]
    public void Read_WithNullStream_ThrowsArgumentNullException()
    {
      // Act/Assert: The missing stream is named.
      Assert.Throws<ArgumentNullException>("stream", () => LevelGenWorldSerializer.Read(null!));
    }

    [Fact]
    public void Write_WithReadOnlyStream_ThrowsArgumentException()
    {
      // Arrange: A stream that cannot be written.
      using var stream = new MemoryStream([], writable: false);

      // Act/Assert: The stream is rejected.
      Assert.Throws<ArgumentException>("stream", () => LevelGenWorldSerializer.Write(new LilWorld(), stream));
    }

    [Fact]
    public void Read_WithUnreadableStream_ThrowsArgumentException()
    {
      // Arrange: A disposed stream reports that it cannot be read.
      var stream = new MemoryStream();
      stream.Dispose();

      // Act/Assert: The stream is rejected.
      Assert.Throws<ArgumentException>("stream", () => LevelGenWorldSerializer.Read(stream));
    }

    [Fact]
    public void Write_WorldWithNullContainer_ThrowsArgumentException()
    {
      // Arrange: Worlds with null meta data, graph, node list and POI list.
      var nullMeta = new LilWorld { Meta = null! };
      var nullGraph = new LilWorld { Graph = null! };
      var nullNodes = new LilWorld();
      nullNodes.Graph.Nodes = null!;
      var nullPois = new LilWorld();
      nullPois.Graph.Nodes.Add(new LilNode { Id = new Guid("00000000-0000-0000-0000-00000000000a"), RelSize = 1, MaxEdges = -1, Pois = null! });

      // Act/Assert: Each is rejected naming the world.
      foreach (var world in new[] { nullMeta, nullGraph, nullNodes, nullPois })
      {
        using var stream = new MemoryStream();
        Assert.Throws<ArgumentException>("world", () => LevelGenWorldSerializer.Write(world, stream));
      }
    }

    [Fact]
    public void Write_WorldWithUndefinedEnum_ThrowsArgumentException()
    {
      // Arrange: World with a phase outside the enum members.
      var world = new LilWorld { Phase = (EnPhase)99 };
      using var stream = new MemoryStream();

      // Act/Assert: The value is rejected instead of producing unreadable data.
      Assert.Throws<ArgumentException>("world", () => LevelGenWorldSerializer.Write(world, stream));
    }
  }

  /// <summary>Tests of rejecting data that is not a valid saved world.</summary>
  public sealed class InvalidDataTests
  {
    /// <summary>
    /// Saves the tiny world, lets <paramref name="corrupt"/> change the bytes and asserts the load fails, with a message
    /// containing <paramref name="expected"/>.
    /// </summary>
    private static void AssertCorruptionRejected(Action<byte[]> corrupt, string expected = "")
    {
      var data = Save(CreateTinyWorld());
      corrupt(data);
      Assert.Contains(expected, Assert.Throws<InvalidDataException>(() => Load(data)).Message);
    }

    [Fact]
    public void Read_WithWrongSignature_ThrowsInvalidDataException()
    {
      // Act/Assert: Data not starting with "LILW" is rejected.
      AssertCorruptionRejected(data => data[0] = (byte)'X');
    }

    [Fact]
    public void Read_WithOtherFormatVersion_ThrowsInvalidDataException()
    {
      // Act/Assert: Only the library's own version is accepted.
      AssertCorruptionRejected(data => data[VersionOffset] = WorldBinaryFormat.FormatVersion + 1);
    }

    [Fact]
    public void Read_WithUnknownSectionId_ThrowsInvalidDataException()
    {
      // Act/Assert: An undefined section id is rejected.
      AssertCorruptionRejected(data => data[WorldSectionOffset] = 9, "unknown section id 9");
    }

    [Fact]
    public void Read_WithRepeatedSection_ThrowsInvalidDataException()
    {
      // Act/Assert: A World section where Meta or Stats must follow is rejected.
      AssertCorruptionRejected(data => data[MetaSectionOffset] = data[WorldSectionOffset], "expected section Meta, found section World");
      AssertCorruptionRejected(data => data[StatsSectionOffset] = data[WorldSectionOffset]);
    }

    [Theory]
    [InlineData(0, "shorter than its content")]
    [InlineData(2, "1 unread bytes")]
    [InlineData(-1, "negative length")]
    public void Read_WithWrongPayloadLength_ThrowsInvalidDataException(int length, string expected)
    {
      // Act/Assert: A payload length that does not match the payload is rejected, saying how.
      AssertCorruptionRejected(data => BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(WorldLengthOffset), length), expected);
    }

    [Fact]
    public void Read_WithInvalidUtf8_ThrowsInvalidDataException()
    {
      // Act/Assert: A string holding a byte UTF-8 never uses is rejected, not read as a replacement character.
      AssertCorruptionRejected(data => data[FirstGroupLengthOffset + 1] = 0xFF, "UTF-8");
    }

    [Fact]
    public void Read_WithUndefinedEnumValue_ThrowsInvalidDataException()
    {
      // Act/Assert: A phase byte outside the enum members is rejected.
      AssertCorruptionRejected(data => data[PhaseOffset] = 200);
    }

    [Fact]
    public void Read_WithNegativeCount_ThrowsInvalidDataException()
    {
      // Act/Assert: A negative node count is rejected.
      AssertCorruptionRejected(data => BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(NodeCountOffset), -1));
    }

    [Fact]
    public void Read_WithInvalidFlagByte_ThrowsInvalidDataException()
    {
      // Act/Assert: A flag byte other than 0 or 1 is rejected.
      AssertCorruptionRejected(data => data[FirstNodeSecretOffset] = 2);
    }

    [Fact]
    public void Read_WithWrongEndMarker_ThrowsInvalidDataException()
    {
      // Act/Assert: Data not closed by the end marker is rejected.
      AssertCorruptionRejected(data => data[^1] = 7);
    }

    [Fact]
    public void Read_WithHugeStringLength_ThrowsInvalidDataExceptionBeforeAllocating()
    {
      // Arrange: The first style group's 1-byte length prefix replaced by the 5-byte 7-bit
      // encoding of int.MaxValue; the Graph section length grows by the 4 inserted bytes, so
      // only the string length is wrong.
      var data = Save(CreateTinyWorld());
      byte[] hugeLength = [0xFF, 0xFF, 0xFF, 0xFF, 0x07];
      var corrupt = data[..FirstGroupLengthOffset].Concat(hugeLength).Concat(data[(FirstGroupLengthOffset + 1)..]).ToArray();
      var graphLength = BinaryPrimitives.ReadInt32LittleEndian(corrupt.AsSpan(GraphLengthOffset));
      BinaryPrimitives.WriteInt32LittleEndian(corrupt.AsSpan(GraphLengthOffset), graphLength + hugeLength.Length - 1);

      // Act: Load it.
      var exception = Assert.Throws<InvalidDataException>(() => Load(corrupt));

      // Assert: The length is rejected against the bytes left, not by running out of memory.
      Assert.Contains("style group length", exception.Message);
    }

    [Fact]
    public void Read_WithHugeCount_ThrowsInvalidDataExceptionBeforeAllocating()
    {
      // Act: Load data whose node count is int.MaxValue.
      var data = Save(CreateTinyWorld());
      BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(NodeCountOffset), int.MaxValue);
      var exception = Assert.Throws<InvalidDataException>(() => Load(data));

      // Assert: The count is rejected up front, against the bytes left in the section.
      Assert.Contains("node count", exception.Message);
    }

    [Fact]
    public void Read_WithCountJustAboveSectionCapacity_ThrowsInvalidDataException()
    {
      // Arrange: A node count one above what the rest of the Graph section could hold even with
      // minimal nodes.
      var data = Save(CreateTinyWorld());
      var graphLength = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(GraphLengthOffset));
      var capacity = (graphLength - WorldBinaryFormat.CountSize) / WorldBinaryFormat.MinNodeSize;
      BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(NodeCountOffset), capacity + 1);

      // Act: Load it.
      var exception = Assert.Throws<InvalidDataException>(() => Load(data));

      // Assert: The count check, not a later read, rejects it.
      Assert.Contains("node count", exception.Message);
    }

    [Fact]
    public void Read_WithSectionLengthBeyondData_ThrowsInvalidDataException()
    {
      // Act: Load data whose Graph section declares more bytes than the stream holds.
      var data = Save(CreateTinyWorld());
      BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(GraphLengthOffset), int.MaxValue);
      var exception = Assert.Throws<InvalidDataException>(() => Load(data));

      // Assert: The declared length is checked against the stream before reading the payload.
      Assert.Contains("declares", exception.Message);
    }

    [Fact]
    public void Read_WithReachKeyTwiceInOneNode_ThrowsInvalidDataException()
    {
      // Arrange: A node with two reach entries, whose second key is then overwritten with the first.
      var first = new Guid("11111111-2222-3333-4444-555555555501");
      var second = new Guid("11111111-2222-3333-4444-555555555502");
      var world = new LilWorld();
      world.Graph.Nodes.Add(new LilNode { Id = new Guid("00000000-0000-0000-0000-00000000000a"), RelSize = 1, MaxEdges = -1, Reach = { [first] = [], [second] = [] } });
      var data = Save(world);
      first.ToByteArray().CopyTo(data, data.AsSpan().IndexOf(second.ToByteArray()));

      // Act: Load it.
      var exception = Assert.Throws<InvalidDataException>(() => Load(data));

      // Assert: The repeated key is reported, not silently merged.
      Assert.Contains($"reach key {first} appears twice", exception.Message);
    }

    [Fact]
    public void Read_WithTruncatedData_ThrowsInvalidDataException()
    {
      // Arrange: Bytes of a world.
      var data = Save(CreateTinyWorld());

      // Act/Assert: Every truncation point is rejected - never another exception type.
      for (var length = 0; length < data.Length; length++)
      {
        var truncated = data[..length];
        Assert.Throws<InvalidDataException>(() => Load(truncated));
      }
    }
  }

  #endregion
}
