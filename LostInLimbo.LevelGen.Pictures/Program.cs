using System.Reflection;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Pictures.Cli;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Images;
using LostInLimbo.LevelGen.Pictures.Isometric;

namespace LostInLimbo.LevelGen.Pictures;

/// <summary>Entry point of the picture tool: parses arguments and writes a picture, its boxes or its map to a file.</summary>
internal static class Program
{
  /// <summary>Exit code: done, also when only the PNG could not be made.</summary>
  public const int ExitOk = 0;

  /// <summary>Exit code: invalid arguments, or a file that can't be read or written.</summary>
  public const int ExitErrors = 1;

  /// <summary>Empty cells between two scenes in a map file (the gap of <see cref="Scene.BuildWorld"/>).</summary>
  public const int MapGap = 10;

  /// <summary>Entry point.</summary>
  /// <param name="args">Command-line arguments.</param>
  /// <returns>Exit code, see <see cref="ExitOk"/> and <see cref="ExitErrors"/>.</returns>
  internal static int Main(string[] args)
  {
    Console.OutputEncoding = System.Text.Encoding.UTF8;
    var (options, errors) = PictureOptionsParser.Parse(args);
    if (errors.Count > 0)
    {
      foreach (var error in errors) Console.Error.WriteLine($"error: {error}");
      Console.Error.WriteLine();
      Console.Error.WriteLine(PictureOptionsParser.Usage);
      return ExitErrors;
    }
    switch (options.Command)
    {
      case EnPictureCommand.Help:
        Console.WriteLine(PictureOptionsParser.Usage);
        return ExitOk;
      case EnPictureCommand.List:
        foreach (var picture in PictureCatalog.All) Console.WriteLine($"{picture.Name}: {picture.Description}");
        return ExitOk;
      default:
        return Write(options);
    }
  }

  /// <summary>Write a picture, its boxes or its map, and print the paths of the files written.</summary>
  /// <param name="options">Options without errors, for a command that writes.</param>
  /// <returns>Exit code; file problems are printed, not thrown.</returns>
  private static int Write(PictureOptions options)
  {
    var picture = PictureCatalog.Find(options.Picture)!; // the parser accepts known names only, and only scene pictures where scenes are needed
    var extension = options.Command switch
    {
      EnPictureCommand.Draw => ".svg",
      EnPictureCommand.Map => ".lilmap",
      _ => ".boxes.txt",
    };
    var path = Path.GetFullPath((options.Out ?? Path.Combine(DefaultFolder, picture.Name)) + extension);
    try
    {
      Directory.CreateDirectory(Path.GetDirectoryName(path)!); // a file's full path always has a folder
      if (options.Command == EnPictureCommand.Boxes)
      {
        File.WriteAllText(path, BoxFile.Write(PictureBoxes.Of((IScenePicture)picture)));
        Console.WriteLine(path);
        return ExitOk;
      }
      if (options.Command == EnPictureCommand.Map)
      {
        using (var stream = File.Create(path)) LevelGenWorldSerializer.Write(Scene.BuildWorld(((IScenePicture)picture).Scenes(), MapGap), stream);
        Console.WriteLine(path);
        return ExitOk;
      }
      var sheet = options.Before is null ? PictureCatalog.Draw(picture)
        : PictureCatalog.Draw((IScenePicture)picture, BoxFile.Read(File.ReadAllText(options.Before)));
      var png = Path.ChangeExtension(path, ".png");
      // An old PNG must not pass for the new picture. First, so that when this fails the old SVG still matches it.
      if (!options.WithPng) File.Delete(png);
      File.WriteAllText(path, sheet.Svg);
      Console.WriteLine(path);
      if (!options.WithPng) return ExitOk;
      Console.WriteLine(BrowserPng.TryRender(path, png, sheet.Width, sheet.Height) is { } problem ? $"No PNG: {problem}." : png);
      return ExitOk;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException or ArgumentException)
    {
      Console.Error.WriteLine($"error: {exception.Message}");
      return ExitErrors;
    }
  }

  /// <summary>
  /// Folder for results: <c>Out</c> in this project's folder (known from the build), or in the working directory when that
  /// isn't known.
  /// </summary>
  private static string DefaultFolder
  {
    get
    {
      var project = typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(attribute => attribute.Key == "ProjectDirectory")?.Value;
      return Path.Combine(string.IsNullOrEmpty(project) ? Directory.GetCurrentDirectory() : project, "Out");
    }
  }
}
