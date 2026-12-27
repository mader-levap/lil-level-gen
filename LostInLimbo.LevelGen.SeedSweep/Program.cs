using System.Diagnostics;
using System.Text;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.SeedSweep.Cli;
using LostInLimbo.LevelGen.SeedSweep.Data;
using LostInLimbo.LevelGen.SeedSweep.Export;
using LostInLimbo.LevelGen.SeedSweep.Runner;
using LostInLimbo.LevelGen.Support.Catalogs;

namespace LostInLimbo.LevelGen.SeedSweep;

/// <summary>
/// Entry point of the seed sweep: parses arguments, runs a sweep or a dump and writes results to
/// a timestamped folder under <see cref="ResultPaths.DefaultRoot"/> (or <c>--out</c>).
/// </summary>
internal static class Program
{
  /// <summary>Exit code: no run had errors.</summary>
  public const int ExitOk = 0;
  /// <summary>Exit code: at least one run had errors, warm-up runs included.</summary>
  public const int ExitErrors = 1;
  /// <summary>Exit code: invalid arguments, or a theme catalog that can't be used.</summary>
  public const int ExitBadArguments = 2;
  /// <summary>Exit code: the output folder or a file in it can't be written.</summary>
  public const int ExitOutputError = 3;

  /// <summary>Report progress every this many finished runs.</summary>
  private const int ProgressEvery = 500;

  /// <summary>Entry point.</summary>
  /// <param name="args">Command-line arguments.</param>
  /// <returns>
  /// Exit code, see <see cref="ExitOk"/>, <see cref="ExitErrors"/>, <see cref="ExitBadArguments"/> and
  /// <see cref="ExitOutputError"/>.
  /// </returns>
  internal static int Main(string[] args)
  {
    var parsed = SweepOptionsParser.Parse(args);
    if (!parsed.Success)
    {
      foreach (var error in parsed.Errors) Console.Error.WriteLine($"error: {error}");
      Console.Error.WriteLine();
      Console.Error.WriteLine(SweepOptionsParser.Usage);
      return ExitBadArguments;
    }

    // Resolve the output root up front so options.md can list it explicitly.
    var outputRoot = parsed.Options.OutputRoot ?? ResultPaths.DefaultRoot;
    var options = parsed.Options with { OutputRoot = outputRoot };
    var commandLine = SweepOptionsParser.JoinArguments(args);
    if (options.Command == EnSweepCommand.Help)
    {
      Console.WriteLine(SweepOptionsParser.Usage);
      return ExitOk;
    }

    ThmCatalog? catalog;
    try
    {
      catalog = options.CatalogFolder is null ? null : CatalogFolder.Load(options.CatalogFolder);
    }
    catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
    {
      Console.Error.WriteLine($"error: Can't use the catalog: {exception.Message}");
      return ExitBadArguments;
    }

    try
    {
      // Without it, waiting for the runs takes about half of a sweep on Windows.
      using var timer = TimerResolution.Raise();
      return options.Command == EnSweepCommand.Dump
        ? RunDump(options, catalog, outputRoot, commandLine)
        : RunSweep(options, catalog, outputRoot, commandLine);
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      // Exceptions of a generation are errors of its run (see SweepRunner), so only the output can cause these.
      Console.Error.WriteLine($"error: Can't write the results: {exception.Message}");
      return ExitOutputError;
    }
  }

  /// <summary>Runs a sweep, prints its main report and writes the files named in <see cref="SweepReports"/>.</summary>
  /// <param name="options">Parsed options.</param>
  /// <param name="catalog">Theme catalog; <see langword="null"/> for the debug catalog.</param>
  /// <param name="outputRoot">Resolved output root; the timestamped run folder is created under it.</param>
  /// <param name="commandLine">The command line as typed, for the reports.</param>
  /// <returns><see cref="ExitErrors"/> when a measured or warm-up run had errors, else <see cref="ExitOk"/>.</returns>
  private static int RunSweep(SweepOptions options, ThmCatalog? catalog, string outputRoot, string commandLine)
  {
    var folder = ResultPaths.CreateRunFolder(outputRoot, DateTime.Now);
    Console.WriteLine($"LevelGen assembly: {typeof(LevelGenConfig).Assembly.Location}");
    Console.WriteLine($"Output: {folder}");
    Console.WriteLine($"Runs: {options.Runs}, parallelism {options.EffectiveParallelism}");

    if (options.WarmupRuns > 0) Console.WriteLine($"Warming up ({options.WarmupRuns} untimed runs)...");

    // The sweep's wall time includes the warm-up; per-run timings do not.
    var stopwatch = Stopwatch.StartNew();
    var result = SweepRunner.RunAll(options, finished =>
    {
      if (finished % ProgressEvery == 0 || finished == options.Runs) Console.WriteLine($"  {finished}/{options.Runs}");
    }, catalog);
    stopwatch.Stop();

    var reports = SweepReport.BuildReports(result, stopwatch.Elapsed, commandLine);
    // Printed before the files are written, so a write error doesn't lose the main report.
    Console.WriteLine();
    Console.WriteLine(reports.Main);
    var written = new List<string>();
    void Write(string name, string text)
    {
      File.WriteAllText(Path.Combine(folder, name), text);
      written.Add(name);
    }

    Write(SweepReports.MainFileName, reports.Main);
    Write(SweepReports.GraphFileName, reports.Graph);
    if (reports.Map is not null) Write(SweepReports.MapFileName, reports.Map);
    Write(SweepReports.CsvFileName, SweepReport.BuildCsv(result.Records));
    Write(SweepReports.OptionsFileName, SweepReport.BuildOptions(options, commandLine, typeof(LevelGenConfig).Assembly.Location));

    Console.WriteLine($"Results written to {folder}: {string.Join(", ", written)}");
    var anyErrors = result.Records.Concat(result.WarmupRecords).Any(r => r.HasErrors);
    return anyErrors ? ExitErrors : ExitOk;
  }

  /// <summary>Dumps the selected runs to the console and to <c>dump-*.md</c>, and writes <c>options.md</c>.</summary>
  /// <param name="options">Parsed options.</param>
  /// <param name="catalog">Theme catalog; <see langword="null"/> for the debug catalog.</param>
  /// <param name="outputRoot">Resolved output root; the timestamped run folder is created under it.</param>
  /// <param name="commandLine">The command line as typed, for the written files.</param>
  /// <returns><see cref="ExitErrors"/> when a dumped or warm-up run had errors, else <see cref="ExitOk"/>.</returns>
  private static int RunDump(SweepOptions options, ThmCatalog? catalog, string outputRoot, string commandLine)
  {
    // Created first, so an unusable output root shows before anything is generated.
    var folder = ResultPaths.CreateRunFolder(outputRoot, DateTime.Now);
    var specs = options.DumpTextSeed is not null
      ? [RunSpec.ForTextSeed(options)]
      : options.DumpIndices.Select(i => RunSpec.ForIndex(i, options)).ToList();

    // Warm up so the generation time shown for the dumped runs excludes JIT compilation.
    var warmup = SweepRunner.WarmUp(options.WarmupRuns, options.EffectiveParallelism, options.Timeout, options.EndAtPhase, options.RunKind, catalog,
      options.StartBuilder);
    var text = new StringBuilder();
    var hasErrors = warmup.Any(r => r.HasErrors);
    foreach (var failed in warmup.Where(r => r.HasErrors))
      Console.Error.WriteLine($"warm-up run {failed.Label} {failed.Seed}: {string.Join("; ", failed.Issues)}");
    foreach (var spec in specs)
    {
      var (record, config, world) = SweepRunner.RunDetailed(spec, checkDeterminism: false, options.Timeout, options.EndAtPhase,
        options.RunKind, catalog: catalog,
        startBuilder: options.StartBuilder);
      hasErrors |= record.HasErrors;
      if (config is null) text.AppendLine($"## {spec}").AppendLine().AppendLine($"No config: {string.Join("; ", record.Issues)}").AppendLine();
      else text.Append(GraphDumper.Dump(spec, config, world?.Graph, record));
    }

    // Printed before the files are written, so a write error doesn't lose the dump.
    Console.Write(text);
    var fileName = ResultPaths.DumpFileName(options);
    File.WriteAllText(Path.Combine(folder, fileName),
      $"# Seed sweep dump{Environment.NewLine}{Environment.NewLine}" +
      $"Command line: `{commandLine}`{Environment.NewLine}{Environment.NewLine}{text}");
    File.WriteAllText(Path.Combine(folder, SweepReports.OptionsFileName),
      SweepReport.BuildOptions(options, commandLine, typeof(LevelGenConfig).Assembly.Location));

    Console.WriteLine($"Dump written to {Path.Combine(folder, fileName)}");
    return hasErrors ? ExitErrors : ExitOk;
  }
}
