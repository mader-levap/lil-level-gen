namespace LostInLimbo.LevelGen.Data.Status;

/// <summary>
/// Kind of run.
/// </summary>
public enum EnRunKind : byte
{
  /// <summary>Generate the entire level. Can be stopped early by an explicit pause request and resumed later.</summary>
  All,
  /// <summary>
  /// Advance generation by a single area: run map steps until the area worked on is finished (or split into child
  /// areas), then pause. Building the root is a run of its own. An area left partially built by a pause or by
  /// <see cref="Step"/> runs is finished first. Pending prepass and graph phases complete as for <see cref="Step"/>.
  /// </summary>
  Area,
  /// <summary>
  /// Advance generation by a single step (the smallest unit of work that gives consistent data
  /// after completion). Useful for debugging in the editor. NOTE: pending prepass and graph
  /// phases complete within the same execution; only the map phase is stepped.
  /// </summary>
  Step,
}