using System;
using System.Collections.Generic;
using System.Threading;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Validation;
using static LostInLimbo.LevelGen.Internal.Generator.Map.MapText;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

/// <summary>Helpers shared by the map validator's check classes. Deterministic.</summary>
internal static class MapChecks
{
  /// <summary>Runs the checks in the given order, checking the token before each one.</summary>
  /// <param name="map">Map to check.</param>
  /// <param name="issues">Collector receiving the issues.</param>
  /// <param name="cancellationToken">Token checked before every check and passed on to it.</param>
  /// <param name="checks">Checks to run, in order.</param>
  /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
  public static void RunChecks(
    LilMap map,
    IssueCollector issues,
    CancellationToken cancellationToken,
    params Action<LilMap, IssueCollector, CancellationToken>[] checks)
  {
    foreach (var check in checks)
    {
      cancellationToken.ThrowIfCancellationRequested();
      check(map, issues, cancellationToken);
    }
  }

  /// <summary>
  /// Reports that an owner's stored <c>Bounds</c> differs from the tight box of its cells. Subjects are the
  /// owner, then the stored box and the tight box as cell subjects, each only when not <see langword="null"/>.
  /// </summary>
  /// <param name="issues">Collector receiving the error.</param>
  /// <param name="code">Issue code of the owner kind.</param>
  /// <param name="owner">Subject naming the owner (a space or an area).</param>
  /// <param name="ownerName">Owner as the message names it, e.g. "Space 2".</param>
  /// <param name="spannedCells">Which cells the tight box spans, as the message names them.</param>
  /// <param name="spaceId">Space the boxes are in.</param>
  /// <param name="stored">Stored bounds; <see langword="null"/> when none are stored.</param>
  /// <param name="expected">Tight bounds; <see langword="null"/> when there are no such cells.</param>
  public static void ReportBoundsNotTight(
    IssueCollector issues,
    EnIssueCode code,
    LilIssueSubject owner,
    string ownerName,
    string spannedCells,
    int spaceId,
    LilBox? stored,
    LilBox? expected)
  {
    var subjects = new List<LilIssueSubject> { owner };
    if (stored is { } storedBox) subjects.Add(LilIssueSubject.Cells(spaceId, storedBox));
    if (expected is { } tightBox) subjects.Add(LilIssueSubject.Cells(spaceId, tightBox));
    issues.Error(code, $"{ownerName} has Bounds {Describe(stored)}; {spannedCells} span {Describe(expected)}.", subjects.ToArray());
  }
}
