using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.SeedSweep.Cli;
using LostInLimbo.LevelGen.SeedSweep.Data;

namespace LostInLimbo.LevelGen.Tests.SeedSweep.Cli;

/// <summary>Tests <see cref="SweepOptionsParser"/>.</summary>
public sealed class SweepOptionsParserTests
{
  #region Valid input

  /// <summary>Arguments that parse: defaults, every option, dumps and help.</summary>
  public sealed class ValidTests
  {
    [Fact]
    public void Parse_NoArguments_ReturnsDefaults()
    {
      // Act: Parse nothing.
      var result = SweepOptionsParser.Parse([]);

      // Assert: Default sweep.
      Assert.True(result.Success, string.Join("; ", result.Errors));
      Assert.Equal(EnSweepCommand.Sweep, result.Options.Command);
      Assert.Equal(SweepOptions.DefaultRuns, result.Options.Runs);
      Assert.Equal(0, result.Options.DifficultyMin);
      Assert.Equal(PropMain.MaxDifficulty, result.Options.DifficultyMax);
      Assert.Equal(420, result.Options.WarmupRuns);
      Assert.Null(result.Options.EndAtPhase);
      Assert.Equal(EnRunKind.All, result.Options.RunKind);
      Assert.Null(result.Options.StartBuilder);
    }

    [Fact]
    public void Parse_AllOptions_AppliesEveryValue()
    {
      // Arrange: Every sweep option.
      string[] args =
      [
        "--runs", "50", "--difficulty", "3-7", "--many-themes", "on", "--seed-prefix", "x",
        "--start-index", "100", "--determinism-every", "0", "--parallel", "2", "--timeout-seconds", "5", "--warmup", "5", "--out", "dir",
        "--end-at-phase", "graph", "--run-kind", "step", "--start", "placeholder", "--catalog", "themes",
      ];

      // Act: Parse.
      var result = SweepOptionsParser.Parse(args);

      // Assert: All values applied.
      Assert.True(result.Success, string.Join("; ", result.Errors));
      var options = result.Options;
      Assert.Equal(50, options.Runs);
      Assert.Equal(3, options.DifficultyMin);
      Assert.Equal(7, options.DifficultyMax);
      Assert.Equal(EnManyThemesMode.On, options.ManyThemes);
      Assert.Equal("x", options.SeedPrefix);
      Assert.Equal(100, options.StartIndex);
      Assert.Equal(0, options.DeterminismEvery);
      Assert.Equal(2, options.Parallelism);
      Assert.Equal(5, options.TimeoutSeconds);
      Assert.Equal(5, options.WarmupRuns);
      Assert.Equal("dir", options.OutputRoot);
      Assert.Equal("placeholder", options.StartBuilder);
      Assert.Equal("themes", options.CatalogFolder);
      Assert.Equal(EnPhase.Graph, options.EndAtPhase);
      Assert.Equal(EnRunKind.Step, options.RunKind);
    }

    [Theory]
    [InlineData("graph", EnPhase.Graph)]
    [InlineData("MAP", EnPhase.Map)]
    [InlineData("all", null)]
    public void Parse_EndAtPhase_SetsPhase(string value, EnPhase? expected)
    {
      // Act: Parse the end phase.
      var result = SweepOptionsParser.Parse(["--end-at-phase", value]);

      // Assert: Phase applied, case-insensitively; "all" means no end phase.
      Assert.True(result.Success, string.Join("; ", result.Errors));
      Assert.Equal(expected, result.Options.EndAtPhase);
    }

    [Theory]
    [InlineData("all", EnRunKind.All)]
    [InlineData("area", EnRunKind.Area)]
    [InlineData("STEP", EnRunKind.Step)]
    public void Parse_RunKind_SetsRunKind(string value, EnRunKind expected)
    {
      // Act: Parse the run kind.
      var result = SweepOptionsParser.Parse(["--run-kind", value]);

      // Assert: Run kind applied, case-insensitively.
      Assert.True(result.Success, string.Join("; ", result.Errors));
      Assert.Equal(expected, result.Options.RunKind);
    }

    [Fact]
    public void Parse_SingleDifficulty_SetsBothEnds()
    {
      // Act: Parse one difficulty.
      var result = SweepOptionsParser.Parse(["--difficulty", "5"]);

      // Assert: Range of one.
      Assert.True(result.Success, string.Join("; ", result.Errors));
      Assert.Equal(5, result.Options.DifficultyMin);
      Assert.Equal(5, result.Options.DifficultyMax);
    }

    [Fact]
    public void Parse_DumpIndices_ReturnsDumpCommand()
    {
      // Act: Parse a dump of two runs.
      var result = SweepOptionsParser.Parse(["dump", "924", "967"]);

      // Assert: Dump with both indices.
      Assert.True(result.Success, string.Join("; ", result.Errors));
      Assert.Equal(EnSweepCommand.Dump, result.Options.Command);
      Assert.Equal([924, 967], result.Options.DumpIndices);
    }

    [Fact]
    public void Parse_DumpTextSeed_ReturnsDumpCommand()
    {
      // Act: Parse a seed dump.
      var result = SweepOptionsParser.Parse(["dump", "--text-seed", "148", "--difficulty", "5", "--many-themes", "on"]);

      // Assert: Seed dump.
      Assert.True(result.Success, string.Join("; ", result.Errors));
      Assert.Equal(EnSweepCommand.Dump, result.Options.Command);
      Assert.Equal("148", result.Options.DumpTextSeed);
      Assert.Empty(result.Options.DumpIndices);
    }

    [Fact]
    public void Parse_Help_ReturnsHelpCommand()
    {
      // Act: Parse help after other options.
      var result = SweepOptionsParser.Parse(["--runs", "5", "--help"]);

      // Assert: Help wins.
      Assert.True(result.Success, string.Join("; ", result.Errors));
      Assert.Equal(EnSweepCommand.Help, result.Options.Command);
    }
  }

  #endregion

  #region ToArguments

  /// <summary>Options written back as arguments, and the quoting of a joined command line.</summary>
  public sealed class ToArgumentsTests
  {
    [Fact]
    public void ToArguments_DefaultSweep_ListsEveryOptionExplicitly()
    {
      // Act: Write out default options.
      var args = SweepOptionsParser.ToArguments(new SweepOptions());

      // Assert: Defaults spelled out, no output root when none is set.
      Assert.Equal(
        "--runs 10000 --difficulty 0-20 --many-themes both --seed-prefix sweep --start-index 0 --determinism-every 25 --parallel 0 " +
        "--end-at-phase all --run-kind all --timeout-seconds 20 --warmup 420",
        SweepOptionsParser.JoinArguments(args));
    }

    [Fact]
    public void ToArguments_CustomSweep_ParsesBackToSameOptions()
    {
      // Arrange: Non-default sweep options, output root with a space.
      var options = new SweepOptions
      {
        Runs = 50, DifficultyMin = 3, DifficultyMax = 7, ManyThemes = EnManyThemesMode.Off, SeedPrefix = "x",
        StartIndex = 100, DeterminismEvery = 0, Parallelism = 2, TimeoutSeconds = 5, WarmupRuns = 7, OutputRoot = "my dir",
        EndAtPhase = EnPhase.Map, RunKind = EnRunKind.Area, StartBuilder = "test", CatalogFolder = "my themes",
      };

      // Act: Round trip.
      var parsed = SweepOptionsParser.Parse(SweepOptionsParser.ToArguments(options));

      // Assert: Same options.
      Assert.True(parsed.Success, string.Join("; ", parsed.Errors));
      Assert.Equal(options with { DumpIndices = parsed.Options.DumpIndices }, parsed.Options);
    }

    [Fact]
    public void ToArguments_DumpIndices_ParsesBackToSameDump()
    {
      // Arrange: Dump of two runs with a single difficulty.
      var options = new SweepOptions
      {
        Command = EnSweepCommand.Dump, DumpIndices = [924, 967], DifficultyMin = 5, DifficultyMax = 5, EndAtPhase = EnPhase.Graph,
        RunKind = EnRunKind.Step, StartBuilder = "test", CatalogFolder = "themes",
      };

      // Act: Round trip.
      var args = SweepOptionsParser.ToArguments(options);
      var parsed = SweepOptionsParser.Parse(args);

      // Assert: Dump command first, indices, difficulty, end phase and run kind preserved.
      Assert.Equal(
        "dump 924 967 --difficulty 5 --many-themes both --seed-prefix sweep --end-at-phase graph --run-kind step --start test --catalog themes " +
        "--timeout-seconds 20 --warmup 420",
        SweepOptionsParser.JoinArguments(args));
      Assert.True(parsed.Success, string.Join("; ", parsed.Errors));
      Assert.Equal([924, 967], parsed.Options.DumpIndices);
      Assert.Equal(EnPhase.Graph, parsed.Options.EndAtPhase);
      Assert.Equal(EnRunKind.Step, parsed.Options.RunKind);
      Assert.Equal("test", parsed.Options.StartBuilder);
      Assert.Equal("themes", parsed.Options.CatalogFolder);
    }

    [Fact]
    public void ToArguments_DumpTextSeed_ParsesBackToSameDump()
    {
      // Arrange: Seed dump.
      var options = new SweepOptions
      {
        Command = EnSweepCommand.Dump, DumpTextSeed = "148", DifficultyMin = 5, DifficultyMax = 5, ManyThemes = EnManyThemesMode.On,
      };

      // Act: Round trip.
      var parsed = SweepOptionsParser.Parse(SweepOptionsParser.ToArguments(options));

      // Assert: Seed, difficulty and themes preserved.
      Assert.True(parsed.Success, string.Join("; ", parsed.Errors));
      Assert.Equal("148", parsed.Options.DumpTextSeed);
      Assert.Equal(5, parsed.Options.DifficultyMin);
      Assert.Equal(EnManyThemesMode.On, parsed.Options.ManyThemes);
    }

    [Fact]
    public void JoinArguments_ArgumentWithSpace_IsQuoted()
    {
      // Act: Join a path with a space.
      var line = SweepOptionsParser.JoinArguments(["--out", "C:\\my dir"]);

      // Assert: Quoted.
      Assert.Equal("--out \"C:\\my dir\"", line);
    }

    [Fact]
    public void JoinArguments_EmptyArgument_IsQuoted()
    {
      // Act: Join an empty value.
      var line = SweepOptionsParser.JoinArguments(["--seed", ""]);

      // Assert: The empty argument stays visible as "".
      Assert.Equal("--seed \"\"", line);
    }

    [Fact]
    public void JoinArguments_EmbeddedQuote_UsesSingleQuotes()
    {
      // Act: Join a value containing a quote.
      var line = SweepOptionsParser.JoinArguments(["--seed", "a\"b"]);

      // Assert: In single quotes, where the inner quote needs no escaping.
      Assert.Equal("--seed 'a\"b'", line);
    }

    [Fact]
    public void JoinArguments_Tab_IsQuoted()
    {
      // Act: Join a value containing a tab.
      var line = SweepOptionsParser.JoinArguments(["--seed", "a\tb"]);

      // Assert: Any whitespace, not only spaces, triggers quoting.
      Assert.Equal("--seed \"a\tb\"", line);
    }

    [Theory]
    [InlineData("sweep_1-2", "sweep_1-2")]
    [InlineData("some/folder:v1.0", "some/folder:v1.0")]
    [InlineData("a|b", "\"a|b\"")]
    [InlineData("it's", "\"it's\"")]
    [InlineData("C:\\results", "\"C:\\results\"")]
    [InlineData("C:\\", "'C:\\'")]
    [InlineData("\\\\server", "'\\\\server'")]
    [InlineData("a$b", "'a$b'")]
    [InlineData("a`b", "'a`b'")]
    [InlineData("a!b", "'a!b'")]
    [InlineData("it's $5", "'it'\\''s $5'")]
    public void JoinArguments_SpecialCharacters_ChooseTheQuotes(string argument, string expected)
    {
      // Act: Write one argument.
      var line = SweepOptionsParser.JoinArguments([argument]);

      // Assert: No quotes when safe, double ones when those are enough, else single ones.
      Assert.True(line == expected, $"Written: {line}, expected {expected}.");
    }

    [Fact]
    public void JoinArguments_EveryAsciiCharacter_ReadsBackInBash()
    {
      // Arrange: Every printable character alone and at each place of an argument, then combinations.
      var arguments = Enumerable.Range(' ', '~' - ' ' + 1).Select(code => (char)code)
        .SelectMany(ch => new[] { $"{ch}", $"{ch}a", $"a{ch}b", $"a{ch}", $"{ch}{ch}" })
        .Concat(["", "$'\"", "'", "''", "\\'", "'\\", "\\\"", "a\\\\'b", "$(x)", "Poznań 日本語", "tab\there"])
        .ToList();

      // Act: Write them as one line and read it like bash.
      var read = ReadBash(SweepOptionsParser.JoinArguments(arguments));

      // Assert: The shell passes on the same arguments.
      Assert.True(read.Count == arguments.Count, $"Arguments: {read.Count}, expected {arguments.Count}.");
      var wrong = arguments.Zip(read).Where(pair => pair.First != pair.Second).Select(pair => $"'{pair.First}' as '{pair.Second}'").ToList();
      Assert.True(wrong.Count == 0, $"Changed: {string.Join("; ", wrong)}.");
    }

    [Fact]
    public void ToArguments_SpecialSeedPrefix_SurvivesTheShell()
    {
      // Arrange: A prefix with characters that bash acts on.
      var options = new SweepOptions { SeedPrefix = "a|b $x" };

      // Act: Write the command, read it like bash and parse it.
      var parsed = SweepOptionsParser.Parse(ReadBash(SweepOptionsParser.JoinArguments(SweepOptionsParser.ToArguments(options))));

      // Assert: It parses, with the same prefix.
      Assert.True(parsed.Success, $"Errors: {string.Join(" | ", parsed.Errors)}");
      Assert.True(parsed.Options.SeedPrefix == options.SeedPrefix, $"Seed prefix: {parsed.Options.SeedPrefix}.");
    }

    /// <summary>
    /// Splits a line into arguments like bash. Fails on characters bash would act on instead of
    /// passing them on; outside quotes that is anything but letters, digits, <c>_ - . / :</c> and <c>\'</c>.
    /// </summary>
    private static List<string> ReadBash(string line)
    {
      var arguments = new List<string>();
      var argument = new System.Text.StringBuilder();
      var quote = '\0';
      for (var i = 0; i < line.Length; i++)
      {
        var ch = line[i];
        var next = i + 1 < line.Length ? line[i + 1] : '\0';
        if (quote == '\'')
        {
          if (ch == '\'') quote = '\0';
          else argument.Append(ch);
        }
        else if (quote == '"')
        {
          Assert.False(ch is '$' or '`' or '!', $"Bash acts on '{ch}' at {i} in: {line}");
          if (ch == '"') quote = '\0';
          else if (ch == '\\' && next is ('\\' or '"' or '$' or '`')) argument.Append(line[++i]);
          else argument.Append(ch);
        }
        else if (ch is '\'' or '"') quote = ch;
        else if (ch == '\\' && next == '\'') argument.Append(line[++i]);
        else if (ch == ' ')
        {
          arguments.Add(argument.ToString());
          argument.Clear();
        }
        else
        {
          Assert.True(char.IsLetterOrDigit(ch) || ch is '_' or '-' or '.' or '/' or ':', $"Bash acts on '{ch}' at {i} in: {line}");
          argument.Append(ch);
        }
      }

      Assert.True(quote == '\0', $"Unclosed quote in: {line}");
      arguments.Add(argument.ToString());
      return arguments;
    }
  }

  #endregion

  #region Invalid input

  /// <summary>Arguments that are rejected, and their errors.</summary>
  public sealed class InvalidTests
  {
    [Theory]
    [InlineData("--runs", "-1")]
    [InlineData("--runs", "0")]
    [InlineData("--runs", "many")]
    [InlineData("--difficulty", "21")]
    [InlineData("--difficulty", "7-3")]
    [InlineData("--difficulty", "1-2-3")]
    [InlineData("--many-themes", "maybe")]
    [InlineData("--start-index", "-5")]
    [InlineData("--determinism-every", "-1")]
    [InlineData("--parallel", "-1")]
    [InlineData("--timeout-seconds", "0")]
    [InlineData("--warmup", "-1")]
    [InlineData("--seed-prefix", " ")]
    [InlineData("--unknown", "1")]
    [InlineData("--text-seed", "148")]
    [InlineData("--end-at-phase", "prepass")]
    [InlineData("--end-at-phase", "finalization")]
    [InlineData("--end-at-phase", "1")]
    [InlineData("--run-kind", "steps")]
    [InlineData("--run-kind", "1")]
    public void Parse_InvalidOption_ReturnsError(string name, string value)
    {
      // Act: Parse one bad option.
      var result = SweepOptionsParser.Parse([name, value]);

      // Assert: Rejected.
      Assert.False(result.Success, "Parsing should fail.");
    }

    [Fact]
    public void Parse_OptionWithoutValue_ReturnsError()
    {
      // Act: Option at the end without value.
      var result = SweepOptionsParser.Parse(["--runs"]);

      // Assert: Rejected with a clear message.
      Assert.Contains("Option --runs needs a value.", result.Errors);
    }

    [Fact]
    public void Parse_BareIndexWithoutDump_ReturnsError()
    {
      // Act: Index without the dump command.
      var result = SweepOptionsParser.Parse(["924"]);

      // Assert: Rejected.
      Assert.Contains("Unexpected argument '924'.", result.Errors);
    }

    [Fact]
    public void Parse_DumpWithoutTarget_ReturnsError()
    {
      // Act: Dump without index or seed.
      var result = SweepOptionsParser.Parse(["dump"]);

      // Assert: Rejected.
      Assert.False(result.Success, "Parsing should fail.");
    }

    [Fact]
    public void Parse_DumpTextSeedWithRange_ReturnsErrors()
    {
      // Act: Seed dump with a difficulty range and alternating themes.
      var result = SweepOptionsParser.Parse(["dump", "--text-seed", "148"]);

      // Assert: Both missing specifics reported.
      Assert.Equal(2, result.Errors.Count);
    }

    [Theory]
    [InlineData("dump", "5", "--text-seed", "")]
    [InlineData("dump", "5", "--text-seed", " ")]
    [InlineData("dump", "--text-seed", "", "--difficulty", "5", "--many-themes", "on")]
    public void Parse_BlankTextSeed_ReturnsError(params string[] args)
    {
      // Act: Text seed given but blank, with and without an index.
      var result = SweepOptionsParser.Parse(args);

      // Assert: The error names the option, instead of the seed counting as not given.
      Assert.True(result.Errors.Contains("--text-seed must not be empty."), $"Errors: {string.Join(" | ", result.Errors)}");
    }

    [Theory]
    [InlineData("2147483647", "1", true)]
    [InlineData("2147483638", "10", true)]
    [InlineData("2147483647", "2", false)]
    [InlineData("2147483638", "11", false)]
    [InlineData("2147483647", "2147483647", false)]
    public void Parse_LastRunIndex_MustFitInt(string startIndex, string runs, bool accepted)
    {
      // Act: A sweep whose last index is at or above the largest integer.
      var result = SweepOptionsParser.Parse(["--start-index", startIndex, "--runs", runs]);

      // Assert: Only an index above it is refused, naming both options.
      Assert.True(result.Success == accepted, $"Errors: {string.Join(" | ", result.Errors)}");
      if (!accepted) Assert.True(result.Errors.Single().Contains("--start-index plus --runs"), $"Error: {result.Errors[0]}");
    }

    [Theory]
    [InlineData("--runs", "7")]
    [InlineData("--runs", "10000")] // The default: refused because it was typed.
    [InlineData("--start-index", "3")]
    [InlineData("--start-index", "0")]
    [InlineData("--determinism-every", "2")]
    [InlineData("--determinism-every", "25")]
    public void Parse_DumpWithSweepOption_ReturnsError(string name, string value)
    {
      // Act: A dump with an option that only a sweep uses.
      var result = SweepOptionsParser.Parse(["dump", "5", name, value]);

      // Assert: The only error names the option.
      Assert.Equal([$"{name} has no effect with dump."], result.Errors);
    }

    [Fact]
    public void Parse_DumpTextSeedWithSeedPrefix_ReturnsError()
    {
      // Act: A text seed is used as it is, so the prefix has no use.
      var result = SweepOptionsParser.Parse(["dump", "--text-seed", "148", "--difficulty", "5", "--many-themes", "on", "--seed-prefix", "x"]);

      // Assert: The only error names the option.
      Assert.Equal(["--seed-prefix has no effect with dump --text-seed."], result.Errors);
    }

    [Theory]
    [InlineData("--parallel", "2")] // Used by the warm-up.
    [InlineData("--seed-prefix", "x")]
    public void Parse_DumpIndexWithUsedOption_IsAccepted(string name, string value)
    {
      // Act: A dump of an index with an option it uses.
      var result = SweepOptionsParser.Parse(["dump", "5", name, value]);

      // Assert: Accepted.
      Assert.True(result.Success, $"Errors: {string.Join(" | ", result.Errors)}");
    }

    [Theory]
    [InlineData("--out", "")]
    [InlineData("--out", " ")]
    [InlineData("--catalog", "")]
    [InlineData("--catalog", " ")]
    public void Parse_BlankFolder_ReturnsError(string name, string value)
    {
      // Act: A folder without a name.
      var result = SweepOptionsParser.Parse([name, value]);

      // Assert: Refused.
      Assert.Equal([$"{name} must not be empty."], result.Errors);
    }

    [Theory]
    [InlineData("nope")]
    [InlineData("")]
    public void Parse_UnknownStart_ReturnsErrorWithKnownBuilders(string value)
    {
      // Act: Start with a builder nobody has.
      var result = SweepOptionsParser.Parse(["--start", value]);

      // Assert: The only error names the option, and the builders to choose from.
      var error = Assert.Single(result.Errors);
      Assert.StartsWith("--start: ", error);
      Assert.Contains("placeholder", error);
    }

    [Fact]
    public void Parse_SeveralProblems_ReportsAll()
    {
      // Act: Two bad values.
      var result = SweepOptionsParser.Parse(["--runs", "0", "--parallel", "-1"]);

      // Assert: Both reported.
      Assert.Equal(2, result.Errors.Count);
    }
  }

  #endregion
}
