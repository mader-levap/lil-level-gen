using System.Globalization;
using System.Reflection;
using LostInLimbo.LevelGen.SeedSweep.Data;

namespace LostInLimbo.LevelGen.SeedSweep.Export;

/// <summary>Locations of sweep output.</summary>
internal static class ResultPaths
{
  /// <summary>Name of the output root folder inside the project folder (gitignored).</summary>
  public const string ResultsFolderName = "TestResults";
  /// <summary>Folder name format of one invocation, local time.</summary>
  public const string FolderTimestampFormat = "yyyyMMdd-HHmmss";

  /// <summary>
  /// Longest text seed or index list used in a dump's file name, in UTF-16 units. File systems
  /// allow 255 characters or bytes; UTF-8 needs at most 3 bytes per unit.
  /// </summary>
  public const int MaxDumpNameLength = 60;

  /// <summary>
  /// Default output root: <c>&lt;project folder&gt;/TestResults</c>. The project folder is baked
  /// into the assembly at build time, so the result does not depend on the working directory.
  /// Falls back to <c>TestResults</c> under the working directory if the metadata is missing.
  /// </summary>
  public static string DefaultRoot
  {
    get
    {
      var projectDirectory = typeof(ResultPaths).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == "ProjectDirectory")?.Value;
      return Path.Combine(string.IsNullOrEmpty(projectDirectory) ? Directory.GetCurrentDirectory() : projectDirectory, ResultsFolderName);
    }
  }

  /// <summary>
  /// Creates a new timestamped folder under <paramref name="root"/>. Adds <c>-2</c>, <c>-3</c>…
  /// when a folder with the same timestamp exists.
  /// </summary>
  /// <param name="root">Output root; created when missing.</param>
  /// <param name="now">Timestamp for the folder name.</param>
  /// <returns>Full path of the created folder.</returns>
  /// <exception cref="ArgumentException"><paramref name="root"/> is empty or blank.</exception>
  public static string CreateRunFolder(string root, DateTime now)
  {
    if (string.IsNullOrWhiteSpace(root)) throw new ArgumentException("Output root must not be empty.", nameof(root));

    var name = now.ToString(FolderTimestampFormat, CultureInfo.InvariantCulture);
    var path = Path.GetFullPath(Path.Combine(root, name));
    for (var suffix = 2; Directory.Exists(path); suffix++)
      path = Path.GetFullPath(Path.Combine(root, $"{name}-{suffix}"));

    Directory.CreateDirectory(path);
    return path;
  }

  /// <summary>
  /// File name of a dump: <c>dump-seed-&lt;text seed&gt;.md</c> or <c>dump-&lt;index&gt;-&lt;index&gt;….md</c>.
  /// </summary>
  /// <remarks>
  /// A seed or index list longer than <see cref="MaxDumpNameLength"/> is shortened, so different
  /// dumps may share a name; each has its own folder, and the file holds the whole seeds.
  /// </remarks>
  /// <param name="options">Dump options with a text seed or run indices.</param>
  /// <returns>File name valid on this system.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="options"/> is null.</exception>
  public static string DumpFileName(SweepOptions options)
  {
    if (options is null) throw new ArgumentNullException(nameof(options));
    if (options.DumpTextSeed is not null) return $"dump-seed-{SafeFileName(Shorten(options.DumpTextSeed))}.md";

    var indices = string.Join("-", options.DumpIndices);
    if (indices.Length > MaxDumpNameLength) indices = $"{options.DumpIndices[0]}-and-{options.DumpIndices.Count - 1}-more";
    return $"dump-{indices}.md";
  }

  /// <summary>Cuts a long text to <see cref="MaxDumpNameLength"/>, never inside a surrogate pair, and marks it as cut.</summary>
  private static string Shorten(string text)
  {
    if (text.Length <= MaxDumpNameLength) return text;

    var length = char.IsHighSurrogate(text[MaxDumpNameLength - 1]) ? MaxDumpNameLength - 1 : MaxDumpNameLength;
    return text[..length] + "-cut";
  }

  /// <summary>Replaces characters not allowed in file names.</summary>
  private static string SafeFileName(string text)
  {
    var invalid = Path.GetInvalidFileNameChars();
    return new string(text.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
  }
}
