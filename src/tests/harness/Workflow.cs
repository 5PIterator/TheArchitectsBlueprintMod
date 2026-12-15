#if DEBUG
#nullable enable

using System;
using System.Collections;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Runs a fixture node through precondition, forward, postcondition, body, and restoration.</summary>
    internal static class Workflow
    {
        /// <summary>Frames left idle between setup, the body, teardown, and the next case.</summary>
        public const int FramesBetweenPhases = 3;

        /// <summary>Reports a phase failure when <paramref name="error"/> is set, and tells the caller to stop.</summary>
        public static bool FailIf(ITestCaseReporter reporter, string caseTag, TestPhase phase, string? error)
        {
            // --- Null means the phase held. A message fails that phase.

            if (error is null)
                return false;

            reporter.Fail(caseTag, error, phase);
            return true;
        }

        /// <summary>
        /// Pumps a fixture node. Teardown runs after a frame gap, and again from dispose when the run is cancelled.
        /// </summary>
        public static IEnumerator Run(
            ITestCaseReporter reporter,
            string caseTag,
            IEnumerator? body,
            Func<string?>? precondition = null,
            Action? forward = null,
            IEnumerator? forwardSteps = null,
            Func<string?>? setupPostcondition = null,
            Action? teardown = null,
            Func<string?>? restorationPostcondition = null)
        {
            // --- Fail setup before the body. Leave a few frames around the body, then restore.

            ArgumentNullException.ThrowIfNull(reporter);
            bool forwarded = false;
            bool cleaned = false;

            // Tear the node down once. The happy path calls this after the gap; dispose calls it if that never ran.
            void Clean()
            {
                try
                {
                    if (forwarded)
                        teardown?.Invoke();
                }
                finally
                {
                    (body as IDisposable)?.Dispose();
                    (forwardSteps as IDisposable)?.Dispose();
                }

                if (!forwarded)
                    return;

                string? restoreError = restorationPostcondition?.Invoke();
                if (restoreError is not null)
                    reporter.Fail(caseTag, restoreError, TestPhase.Teardown);
            }

            try
            {
                if (FailIf(reporter, caseTag, TestPhase.Setup, precondition?.Invoke()))
                    yield break;

                forward?.Invoke();
                if (forwardSteps is not null)
                {
                    while (forwardSteps.MoveNext())
                        yield return forwardSteps.Current;
                }

                forwarded = true;

                if (FailIf(reporter, caseTag, TestPhase.Setup, setupPostcondition?.Invoke()))
                    yield break;

                // Let teleport and newly placed tiles settle before the body reads them.
                for (int frame = 0; frame < FramesBetweenPhases; frame++)
                    yield return null;

                if (body is not null)
                {
                    while (body.MoveNext())
                        yield return body.Current;
                }

                // Let the body finish before walls and the player are restored.
                for (int frame = 0; frame < FramesBetweenPhases; frame++)
                    yield return null;

                Clean();
                cleaned = true;
            }
            finally
            {
                if (!cleaned)
                    Clean();
            }
        }
    }
}
#endif
