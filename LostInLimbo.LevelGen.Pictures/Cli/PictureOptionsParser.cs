using LostInLimbo.LevelGen.Pictures.Images;

namespace LostInLimbo.LevelGen.Pictures.Cli;

/// <summary>Parses the tool's command line. Pure: no console output, no file access.</summary>
internal static class PictureOptionsParser
{
  /// <summary>Usage text printed by <c>--help</c> and after invalid arguments.</summary>
  public const string Usage =
    """
    Pictures of small Lost in Limbo scenes, drawn from the library's own boxes and colours.

    Usage:
      dotnet run --project LostInLimbo.LevelGen.Pictures -- list
      dotnet run --project LostInLimbo.LevelGen.Pictures -- draw <picture> [options]
      dotnet run --project LostInLimbo.LevelGen.Pictures -- boxes <picture> [--out FILE]
      dotnet run --project LostInLimbo.LevelGen.Pictures -- map <picture> [--out FILE]

    Commands:
      list             Names and descriptions of the pictures.
      draw             Write the picture as SVG, and as PNG beside it when Chrome or Edge is found.
      boxes            Write the boxes of the picture's scenes, to compare library versions.
      map              Write the picture's scenes as one realized map (.lilmap) to open in the editor,
                       in a row along +X with 10 empty cells between them.

    Options:
      --out FILE       File to write (default <project>/Out/<picture>.svg, .boxes.txt for boxes, .lilmap for map).
      --before FILE    draw only: boxes of an older library version, for pictures that show both.
      --no-png         draw only: no PNG.
      --help           Show this text.

    Boxes of an older version: build the tool against that version's LostInLimbo.LevelGen folder (absolute path):
      dotnet run --project LostInLimbo.LevelGen.Pictures -p:LibraryDir=<folder> -- boxes <picture> --out before.txt

    Exit codes: 0 = written, 1 = invalid arguments or files.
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
          else if (arg == "--out") options = options with { Out = args[++position] };
          else options = options with { Before = args[++position] };
          break;
        default:
          if (hasPicture && options.Picture.Length == 0 && !arg.StartsWith('-')) options = options with { Picture = arg };
          else errors.Add($"Unexpected argument '{arg}'.");
          break;
      }
    }
    if (hasPicture && options.Picture.Length == 0) errors.Add("The name of a picture is missing.");
    else if (hasPicture && PictureCatalog.Find(options.Picture) is null) errors.Add($"Unknown picture '{options.Picture}'. Known: {string.Join(", ", PictureCatalog.All.Select(picture => picture.Name))}.");
    return new PictureParseResult(options, errors);
  }
}
