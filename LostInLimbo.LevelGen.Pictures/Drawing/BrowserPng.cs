using System.Diagnostics;

namespace LostInLimbo.LevelGen.Pictures.Drawing;

/// <summary>Turns an SVG file into a PNG file with Chrome or Edge, run without a window.</summary>
internal static class BrowserPng
{
  /// <summary>Environment variable with the path of the browser to use instead of looking for one.</summary>
  public const string BrowserVariable = "LIL_PICTURES_BROWSER";

  /// <summary>Longest wait for the browser; after it the browser is ended.</summary>
  private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

  /// <summary>Where Chrome and Edge lie in a Windows program folder, in the order tried.</summary>
  private static readonly string[] KnownPaths = [@"Google\Chrome\Application\chrome.exe", @"Microsoft\Edge\Application\msedge.exe"];

  /// <summary>Make a PNG of an SVG. An older file at the PNG's path is deleted, also when no new one can be made.</summary>
  /// <param name="svgPath">The SVG file.</param>
  /// <param name="pngPath">The PNG file to write; its folder exists.</param>
  /// <param name="width">Width, pixels.</param>
  /// <param name="height">Height, pixels.</param>
  /// <returns>Null on success, else why there is no PNG, without a period at the end.</returns>
  /// <exception cref="IOException">The older PNG is in use.</exception>
  /// <exception cref="UnauthorizedAccessException">The older PNG may not be deleted.</exception>
  public static string? TryRender(string svgPath, string pngPath, int width, int height)
  {
    File.Delete(pngPath); // an old picture must not pass for the new one
    var chosen = Environment.GetEnvironmentVariable(BrowserVariable);
    if (FindBrowser(chosen) is not { } browser)
    {
      return string.IsNullOrEmpty(chosen)
        ? $"no Chrome or Edge found (set {BrowserVariable} to the path of one, or of another Chromium-based browser)"
        : $"{BrowserVariable} names a file that doesn't exist: {chosen}";
    }
    var profile = Directory.CreateTempSubdirectory("lil-pictures-");
    try
    {
      var start = new ProcessStartInfo(browser) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
      foreach (var argument in new[]
      {
        "--headless", "--disable-gpu", "--hide-scrollbars", "--no-first-run", $"--user-data-dir={profile.FullName}", $"--window-size={width},{height}",
        $"--screenshot={Path.GetFullPath(pngPath)}", new Uri(Path.GetFullPath(svgPath)).AbsoluteUri,
      }) start.ArgumentList.Add(argument);
      using var process = Process.Start(start);
      if (process is null) return "the browser didn't start";
      // Its output is of no interest, but must be read so that it can't block.
      process.OutputDataReceived += (_, _) => { };
      process.ErrorDataReceived += (_, _) => { };
      process.BeginOutputReadLine();
      process.BeginErrorReadLine();
      if (!process.WaitForExit(Timeout))
      {
        process.Kill(entireProcessTree: true);
        return $"the browser took longer than {Timeout.TotalSeconds} seconds";
      }
      return File.Exists(pngPath) ? null : $"the browser ended with code {process.ExitCode} and no picture";
    }
    catch (System.ComponentModel.Win32Exception exception)
    {
      return $"the browser didn't start: {exception.Message}";
    }
    finally
    {
      DeleteProfile(profile);
    }
  }

  /// <summary>The path of the browser to use; null when there is none.</summary>
  /// <param name="chosen">Path the user chose, the only one tried then; null or empty to look for Chrome and Edge.</param>
  private static string? FindBrowser(string? chosen)
  {
    if (!string.IsNullOrEmpty(chosen)) return File.Exists(chosen) ? chosen : null;
    var folders = new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData };
    return (from path in KnownPaths from folder in folders select Path.Combine(Environment.GetFolderPath(folder), path)).FirstOrDefault(File.Exists);
  }

  /// <summary>
  /// Delete the browser's temporary profile. Its helper processes may hold on to it for a moment after it ended, so this
  /// tries for a while; after that the folder is left to the system's cleanup.
  /// </summary>
  private static void DeleteProfile(DirectoryInfo profile)
  {
    const int attempts = 30, pauseMs = 100;
    for (var attempt = 1; attempt <= attempts; attempt++)
    {
      try
      {
        profile.Delete(recursive: true);
        return;
      }
      catch (DirectoryNotFoundException)
      {
        return;
      }
      catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
      {
        Thread.Sleep(pauseMs);
      }
    }
  }
}
