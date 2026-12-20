using System.Globalization;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Drawing;

/// <summary>Colours of a finish by the direction of the side, so that shapes read without light.</summary>
/// <param name="Top">Upward sides.</param>
/// <param name="Left">Sides toward +X, on the left of the isometric view.</param>
/// <param name="Right">Sides toward +Y, on its right.</param>
internal sealed record Shades(string Top, string Left, string Right)
{
  /// <summary>The colour of the side toward plus on an axis (0 X, 1 Y, 2 Z).</summary>
  public string Of(int axis) => axis switch
  {
    0 => Left,
    1 => Right,
    2 => Top,
    _ => throw new ArgumentOutOfRangeException(nameof(axis), axis, "Not an axis index."),
  };
}

/// <summary>The colours of every picture.</summary>
internal static class Palette
{
  /// <summary>Lines and normal text.</summary>
  public const string Ink = "#2b2f36";

  /// <summary>Secondary text and frames.</summary>
  public const string Grey = "#555b64";

  /// <summary>What is wrong or missing.</summary>
  public const string Red = "#d62728";

  /// <summary>What was added.</summary>
  public const string Purple = "#6a4c93";

  /// <summary>Background of row titles.</summary>
  public const string Band = "#f1f3f5";

  /// <summary>Finish for boxes a picture points out (<see cref="SceneBox.WithFinish"/>).</summary>
  public const string MarkFinish = "mark";

  /// <summary>Brightness of sides toward +X against the top, for custom colours without picked shades.</summary>
  public const float LeftBrightness = 0.73f;

  /// <summary>Brightness of sides toward +Y against the top, for custom colours without picked shades.</summary>
  public const float RightBrightness = 0.87f;

  /// <summary>Shades by finish, picked by hand; the top shade of a scene's finish is its own colour.</summary>
  private static readonly Dictionary<string, Shades> ByFinish = new()
  {
    [SceneFinish.Wall] = new(SceneFinish.WallColour, "#8f99a6", "#aab3bf"),
    [SceneFinish.Floor] = new(SceneFinish.FloorColour, "#b98a3c", "#d9ad5f"),
    [SceneFinish.Ceiling] = new(SceneFinish.CeilingColour, "#b8b09d", "#d8d0bd"),
    [SceneFinish.Roof] = new(SceneFinish.RoofColour, "#6e2419", "#8a3022"),
    [SceneFinish.Fundament] = new(SceneFinish.FundamentColour, "#2b6358", "#367a6c"),
    ["door"] = new("#b98a68", "#7d5a3a", "#9c7350"),
    ["window"] = new("#cfe4f5", "#8fbbdc", "#afd0e9"),
    [MarkFinish] = new("#cdb7ea", "#8a63bb", "#a985d4"),
  };

  /// <summary>Legend entries of the finishes scenes give faces (<see cref="SceneFinish.All"/>), in the shade sides show.</summary>
  public static IReadOnlyList<LegendEntry> SceneLegend() =>
  [
    new("walls", Of(SceneFinish.Wall).Left), new("floors", Of(SceneFinish.Floor).Right), new("ceilings", Of(SceneFinish.Ceiling).Right),
    new("roofs", Of(SceneFinish.Roof).Right), new("fundament", Of(SceneFinish.Fundament).Right),
  ];

  /// <summary>
  /// The shades of a finish: picked ones, or for another custom finish (<see cref="SceneFinish"/>) its colour on top and
  /// darker sides.
  /// </summary>
  /// <exception cref="ArgumentException">No colour is defined for it.</exception>
  public static Shades Of(string finish)
  {
    if (ByFinish.TryGetValue(finish, out var shades)) return shades;
    if (SceneFinish.TryParse(finish, out var colour)) return new Shades(colour.ToLowerInvariant(), Darker(colour, LeftBrightness), Darker(colour, RightBrightness));
    throw new ArgumentException($"The palette has no colour for the finish '{finish}'.", nameof(finish));
  }

  /// <summary>A <c>#rrggbb</c> colour with each channel scaled by a brightness, rounded.</summary>
  private static string Darker(string colour, float brightness)
  {
    string Channel(int start) => ((int)MathF.Round(int.Parse(colour.AsSpan(start, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture) * brightness)).ToString("x2", CultureInfo.InvariantCulture);
    return $"#{Channel(1)}{Channel(3)}{Channel(5)}";
  }
}
