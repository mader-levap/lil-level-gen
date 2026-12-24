using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelGen.SeedSweep.Data;

/// <summary>Outcome of one generation through <see cref="LevelGenSession"/>.</summary>
/// <param name="Status">
/// Final session status: <see cref="EnGenResult.Finished"/> on success, or <see cref="EnGenResult.Paused"/> on success
/// with an end phase. After a timeout usually <see cref="EnGenResult.Cancelled"/>, but still
/// <see cref="EnGenResult.Running"/> when the run did not stop.
/// </param>
/// <param name="World">
/// World of the session when the run ended; null when there is none (error, timeout, refused resume). A run that failed
/// validation has one too, so check <paramref name="Status"/> for success.
/// </param>
/// <param name="TimedOut">True when the run was canceled for exceeding the timeout.</param>
/// <param name="AllocatedBytes">
/// Process-wide bytes allocated from just before the session started until its final status was seen (or the
/// timeout canceled it). Includes the library's publish copies, the harness' status polling and, for step-by-step
/// runs, the <see cref="LevelGenSession.World"/> copies made at intermediate pauses; not the copy of the final world.
/// Exact only when nothing else runs (<c>--parallel 1</c>).
/// </param>
/// <param name="Executions">Generator executions: the <c>Start</c> plus every <c>Resume</c>; 1 for an <see cref="EnRunKind.All"/> run.</param>
internal sealed record GenerationOutcome(GenerationStatus Status, LilWorld? World, bool TimedOut, long AllocatedBytes, int Executions = 1);
