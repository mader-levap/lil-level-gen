namespace LostInLimbo.LevelGen.Pictures.Cli;

/// <summary>What the tool is asked to do.</summary>
internal enum EnPictureCommand
{
  /// <summary>Print the usage. Also the default, kept when the command isn't valid.</summary>
  Help,

  /// <summary>List the pictures.</summary>
  List,

  /// <summary>Draw a picture.</summary>
  Draw,

  /// <summary>Save the boxes of a picture's scenes.</summary>
  Boxes,

  /// <summary>Save a picture's scenes as one map file for the editor.</summary>
  Map,
}

/// <summary>Parsed command line.</summary>
internal sealed record PictureOptions
{
  /// <summary>What to do.</summary>
  public EnPictureCommand Command { get; init; }

  /// <summary>Name of the picture; empty for commands without one.</summary>
  public string Picture { get; init; } = "";

  /// <summary>Path of the file to write, without extension; null for the default.</summary>
  public string? Out { get; init; }

  /// <summary>Path of the file with boxes of an older library version, with extension; null for none.</summary>
  public string? Before { get; init; }

  /// <summary>Whether to make a PNG beside the SVG. If not, one from an earlier run is deleted, as it may show something else.</summary>
  public bool WithPng { get; init; } = true;
}

/// <summary>Options and what was wrong with the arguments.</summary>
/// <param name="Options">The options; incomplete when there are errors.</param>
/// <param name="Errors">The problems; empty when the arguments are fine. After a bad command the rest isn't checked.</param>
internal sealed record PictureParseResult(PictureOptions Options, IReadOnlyList<string> Errors);
