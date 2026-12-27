using LostInLimbo.LevelGen.Pictures.Images;
using LostInLimbo.LevelGen.Pictures.Isometric;

namespace LostInLimbo.LevelGen.Pictures.Cli;

/// <summary>Parses the tool's command line. Pure: no console output, no file access.</summary>
internal static class PictureOptionsParser
{
  /// <summary>Usage text printed by <c>--help</c> and after invalid arguments.</summary>
  public const string Usage =
    """
    Pictures of small Lost in Limbo scenes and of rooms, drawn from the library's own boxes and colors.

    Usage:
      dotnet run --project LostInLimbo.LevelGen.Pictures -- list
      dotnet run --project LostInLimbo.LevelGen.Pictures -- draw <picture> [options]
      dotnet run --project LostInLimbo.LevelGen.Pictures -- boxes <picture> [--out PATH]
      dotnet run --project LostInLimbo.LevelGen.Pictures -- map <picture> [--out PATH]

    Commands:
      list             Names and descriptions of the pictures.
      draw             Write the picture as SVG, and as PNG beside it when Chrome or Edge is found.
      boxes            Write the boxes of the picture's scenes, to compare library versions. Not for room plans.
      map              Write the picture's scenes as one realized map (.lilmap) to open in the editor,
                       in a row along +X with 10 empty cells between them. Not for room plans.

    Options:
      --out PATH       File to write, without extension (default <project>/Out/<picture>). The file name may contain
                       only a-z, 0-9, '_' and '-'. The tool adds .svg and .png, .boxes.txt for boxes, .lilmap for map.
      --before FILE    draw only: boxes of an older library version. Refused for pictures that show only one version.
      --no-png         draw only: make no PNG, and delete the one an earlier run left beside the SVG.
      --help, -h       Show this text.

    Boxes of an older version: build the tool against that version's LostInLimbo.LevelGen folder (absolute path):
      dotnet run --project LostInLimbo.LevelGen.Pictures -p:LibraryDir=<folder> -- boxes <picture> --out before
    It writes before.boxes.txt, for --before.

    Exit codes: 0 = done, also when only the PNG could not be made; 1 = invalid arguments or files.
    """;

  /// <summary>Parse the arguments.</summary>
  /// <param name="args">Command-line arguments, without the program name.</param>
  /// <returns>Options and the list of problems; never throws for bad input.</returns>
  public static PictureParseResult Parse(IReadOnlyList<string> args)
  {
    ArgumentNullException.ThrowIfNull(args);
    if (args.Contains("--help") || args.Contains("-h")) return new PictureParseResult(new PictureOptions { Command = EnPictureCommand.Help }, []);
    var errors = new List<string>();
    var options = new PictureOptions();
    switch (args.Count > 0 ? args[0] : null)
    {
      case null: errors.Add("A command is missing."); break;
      case "list": options = options with { Command = EnPictureCommand.List }; break;
      case "draw": options = options with { Command = EnPictureCommand.Draw }; break;
      case "boxes": options = options with { Command = EnPictureCommand.Boxes }; break;
      case "map": options = options with { Command = EnPictureCommand.Map }; break;
      default: errors.Add($"Unknown command '{args[0]}'."); break;
    }
    if (errors.Count > 0) return new PictureParseResult(options, errors);

    var isDraw = options.Command == EnPictureCommand.Draw;
    var hasPicture = options.Command is EnPictureCommand.Draw or EnPictureCommand.Boxes or EnPictureCommand.Map;
    for (var position = 1; position < args.Count; position++)
    {
      var arg = args[position];
      switch (arg)
      {
        case "--no-png" when isDraw:
          options = options with { WithPng = false };
          break;
        case "--out" when hasPicture:
        case "--before" when isDraw:
          if (position + 1 >= args.Count || args[position + 1].StartsWith("--", StringComparison.Ordinal)) errors.Add($"Option {arg} needs a value.");
          else if (arg == "--out")
          {
            options = options with { Out = args[++position] };
            CheckFileName(options.Out, errors);
          }
          else options = options with { Before = args[++position] };
          break;
        default:
          if (hasPicture && options.Picture.Length == 0 && !arg.StartsWith('-')) options = options with { Picture = arg };
          else errors.Add($"Unexpected argument '{arg}'.");
          break;
      }
    }
    if (hasPicture) CheckPicture(options, errors);
    return new PictureParseResult(options, errors);
  }

  /// <summary>Report a missing or unknown picture, and what a picture can't do: only some have scenes, and fewer show an older version.</summary>
  /// <param name="options">Options of a command that needs a picture.</param>
  /// <param name="errors">Receives the problem, if any.</param>
  private static void CheckPicture(PictureOptions options, List<string> errors)
  {
    if (options.Picture.Length == 0) errors.Add("The name of a picture is missing.");
    else if (PictureCatalog.Find(options.Picture) is not { } picture)
      errors.Add($"Unknown picture '{options.Picture}'. Known: {string.Join(", ", PictureCatalog.All.Select(known => known.Name))}.");
    else if (picture is not IScenePicture scenes)
    {
      if (options.Command != EnPictureCommand.Draw) errors.Add($"Picture '{picture.Name}' shows whole rooms and has no scenes, so only draw is for it.");
      else if (options.Before is not null) errors.Add($"Picture '{picture.Name}' shows whole rooms and has no scenes, so --before isn't for it.");
    }
    else if (options.Before is not null && !scenes.ShowsBefore)
      errors.Add($"Picture '{picture.Name}' shows only one library version, so --before isn't for it.");
  }

  /// <summary>
  /// Whether a text may name a file this tool writes: one or more of a-z, 0-9, '_' and '-'. Without a
  /// dot there is no extension, so files of different formats never share a path.
  /// </summary>
  /// <param name="name">File name without folder and extension.</param>
  /// <returns>True if the name is allowed.</returns>
  internal static bool IsFileName(string name) =>
    name.Length > 0 && name.All(character => char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character) || character is '_' or '-');

  /// <summary>Report an <c>--out</c> path whose file name isn't allowed; its folder may be anything.</summary>
  /// <param name="path">Value of <c>--out</c>.</param>
  /// <param name="errors">Receives the problem, if any.</param>
  private static void CheckFileName(string path, List<string> errors)
  {
    var name = Path.GetFileName(path);
    if (name.Length == 0) errors.Add("--out needs a file name, not only a folder.");
    else if (!IsFileName(name)) errors.Add($"--out: file name '{name}' may contain only a-z, 0-9, '_' and '-'; the extension is added automatically.");
  }
}
