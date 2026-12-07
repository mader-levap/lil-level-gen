using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelGen.SeedSweep.Data;

/// <summary>Outcome of one generation through <see cref="LevelGenSession"/>.</summary>
/// <param name="Status">Final session status; <see cref="EnGenResult.Finished"/> on success, or <see cref="EnGenResult.Paused"/> on success with an end phase.</param>
/// <param name="World">Generated world; null when generation did not succeed.</param>
/// <param name="TimedOut">True when the run was cancelled for exceeding the timeout.</param>
/// <param name="AllocatedBytes">
/// Process-wide bytes allocated from just before the session started until its final status was seen (or the
/// timeout cancelled it). Includes the library's publish copy and the harness' status polling, not the copy made by
/// <see cref="LevelGenSession.World"/>. Exact only when nothing else runs (<c>--parallel 1</c>).
/// </param>
internal sealed record GenerationOutcome(GenerationStatus Status, LilWorld? World, bool TimedOut, long AllocatedBytes);
