#if DEBUG
#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Command-driven Test Case execution entrypoint.</summary>
    internal static class TestCaseRunner
    {
        public const string Usage = "/tab.test list [feature] | /tab.test all | /tab.test run <CaseTag|feature|feature/Behavior|manifest>";

        /// <summary>Dispatches list / all / run subcommands from the chat args after the command name.</summary>
        public static void HandleCommand(CommandCaller caller, Player player, string[] args)
        {
            // --- Parse the first token, then list or start an auto stepper session.
            var reporter = new ChatTestCaseReporter((message, color) => caller.Reply(message, color));
            if (args.Length < 1)
            {
                caller.Reply(Usage, Color.Orange);
                return;
            }

            switch (args[0])
            {
                case "list":
                    ListCases(reporter, args.Length >= 2 ? args[1] : null);
                    break;
                case "all":
                    RunAll(reporter, player);
                    break;
                case "run" when args.Length >= 2:
                    if (string.Equals(args[1], "manifest", StringComparison.OrdinalIgnoreCase))
                        RunManifest(reporter, player);
                    else
                        RunSelection(reporter, player, args[1]);
                    break;
                default:
                    caller.Reply(Usage, Color.Orange);
                    break;
            }
        }

        /// <summary>Prints the registered cases as a feature and behavior tree.</summary>
        public static void ListCases(ITestCaseReporter reporter, string? feature = null)
        {
            // --- Group by feature slug, then behavior class. An optional feature token keeps one branch.

            IReadOnlyList<ITestCase> cases = TestCaseRegistry.Cases;
            if (!string.IsNullOrWhiteSpace(feature))
            {
                cases = [.. cases.Where(c => string.Equals(c.FeatureSlug, feature, StringComparison.OrdinalIgnoreCase))];
                if (cases.Count == 0)
                {
                    reporter.Fail(feature, "Unknown feature.");
                    return;
                }
            }

            reporter.Info($"Test Cases ({cases.Count}):");
            ITestCase[] ordered =
            [
                .. cases
                    .OrderBy(c => c.FeatureSlug, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(c => c.BehaviorName, StringComparer.Ordinal)
                    .ThenBy(c => c.Id, StringComparer.OrdinalIgnoreCase)
            ];
            string? currentFeature = null;
            string? currentBehavior = null;
            for (int i = 0; i < ordered.Length; i++)
            {
                ITestCase testCase = ordered[i];
                if (!string.Equals(currentFeature, testCase.FeatureSlug, StringComparison.OrdinalIgnoreCase))
                {
                    currentFeature = testCase.FeatureSlug;
                    currentBehavior = null;
                    reporter.Info(currentFeature);
                }

                if (!string.Equals(currentBehavior, testCase.BehaviorName, StringComparison.Ordinal))
                {
                    currentBehavior = testCase.BehaviorName;
                    reporter.Info($"  {currentBehavior}");
                }

                reporter.Info($"    - {testCase.Id} [{testCase.Type}]: {testCase.Description}");
            }
        }

        /// <summary>Starts an auto stepper session that runs every registered Test Case in order.</summary>
        public static void RunAll(
            ITestCaseReporter reporter,
            Player player,
            Action<TestCaseRunSummary>? onComplete = null)
        {
            // --- Run the full registry at one enumerator step per frame.
            ArgumentNullException.ThrowIfNull(reporter);
            ArgumentNullException.ThrowIfNull(player);

            ITestCase[] suite = [.. TestCaseRegistry.Cases];
            var dump = new FileDumpTestCaseReporter(reporter, "all");
            var tally = new TallyingTestCaseReporter(dump);
            var session = new SessionReport(tally);
            session.Info($"Running {suite.Length} Test Case(s)...");
            StartCaseSession(dump, player, suite, session, tally, "all", onComplete);
        }

        /// <summary>Starts an auto stepper session for a Case Tag, feature, or feature/behavior token.</summary>
        public static void RunSelection(
            ITestCaseReporter reporter,
            Player player,
            string token,
            Action<TestCaseRunSummary>? onComplete = null)
        {
            // --- Exact Case Tag first, then feature/behavior, then feature slug.

            ArgumentNullException.ThrowIfNull(reporter);
            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(token);

            if (!TryResolveSelection(token, out IReadOnlyList<ITestCase> suite, out string? error))
            {
                reporter.Fail(token, error ?? "Unknown Case Tag.");
                onComplete?.Invoke(TestCaseRunSummary.LaunchFailed(token, error ?? "Unknown Case Tag."));
                return;
            }

            RunResolved(reporter, player, suite, token, onComplete);
        }

        /// <summary>Starts one session for every token listed in the test manifest.</summary>
        public static void RunManifest(
            ITestCaseReporter reporter,
            Player player,
            Action<TestCaseRunSummary>? onComplete = null)
        {
            // --- Resolve the whole list first so an unknown token fails before any case runs.

            ArgumentNullException.ThrowIfNull(reporter);
            ArgumentNullException.ThrowIfNull(player);

            if (!TryResolveManifest(out IReadOnlyList<ITestCase> suite, out string? error))
            {
                reporter.Fail("manifest", error ?? "Test manifest could not be resolved.");
                onComplete?.Invoke(TestCaseRunSummary.LaunchFailed("manifest", error ?? "Test manifest could not be resolved."));
                return;
            }

            RunResolved(reporter, player, suite, "manifest", onComplete);
        }

        /// <summary>True when <paramref name="token"/> is <c>all</c>, <c>manifest</c>, or a known selection.</summary>
        public static bool TryResolveLaunchToken(string token, out string? error)
        {
            // --- Launch uses the same selection rules as /tab.test run, plus all and manifest.

            error = null;
            if (string.Equals(token, "all", StringComparison.OrdinalIgnoreCase))
                return true;

            if (string.Equals(token, "manifest", StringComparison.OrdinalIgnoreCase))
                return TryResolveManifest(out _, out error);

            return TryResolveSelection(token, out _, out error);
        }

        /// <summary>Loads the manifest and resolves every listed token to a de-duplicated case list.</summary>
        internal static bool TryResolveManifest(out IReadOnlyList<ITestCase> suite, out string? error)
        {
            // --- Expand each token, keep first-seen order, and reject the list when any token is unknown.

            suite = [];
            error = null;
            if (!TestCaseManifest.TryLoad(out IReadOnlyList<string> tokens, out error))
                return false;

            var resolved = new List<ITestCase>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < tokens.Count; i++)
            {
                string token = tokens[i];
                IReadOnlyList<ITestCase> matched;
                if (string.Equals(token, "all", StringComparison.OrdinalIgnoreCase))
                {
                    matched = TestCaseRegistry.Cases;
                }
                else if (!TryResolveSelection(token, out matched, out string? tokenError))
                {
                    error = $"Manifest token '{token}': {tokenError ?? "Unknown Case Tag."}";
                    return false;
                }

                for (int c = 0; c < matched.Count; c++)
                {
                    ITestCase testCase = matched[c];
                    if (!seen.Add(testCase.Id))
                        continue;

                    resolved.Add(testCase);
                }
            }

            if (resolved.Count == 0)
            {
                error = "Test manifest resolved to no Test Cases.";
                return false;
            }

            suite = resolved;
            return true;
        }

        /// <summary>Opens one dump session and runs the already resolved cases.</summary>
        private static void RunResolved(
            ITestCaseReporter reporter,
            Player player,
            IReadOnlyList<ITestCase> suite,
            string token,
            Action<TestCaseRunSummary>? onComplete)
        {
            // --- One label, one tree log, and one completion callback for the whole selection.

            string label = suite.Count == 1 ? suite[0].Id : token.Replace('/', '-');
            var dump = new FileDumpTestCaseReporter(reporter, label);
            var tally = new TallyingTestCaseReporter(dump);
            var session = new SessionReport(tally);
            session.Info(suite.Count == 1
                ? $"Running {suite[0].Id}..."
                : $"Running {suite.Count} Test Case(s) for {token}...");
            StartCaseSession(dump, player, suite, session, tally, token, onComplete);
        }

        /// <summary>Resolves a run token to one case, one feature, or one behavior.</summary>
        internal static bool TryResolveSelection(string token, out IReadOnlyList<ITestCase> suite, out string? error)
        {
            // --- Exact ids win so paste_P01 never collides with feature paste.

            suite = [];
            error = null;
            IReadOnlyList<ITestCase> cases = TestCaseRegistry.Cases;

            ITestCase? exact = cases.FirstOrDefault(c =>
                string.Equals(c.Id, token, StringComparison.OrdinalIgnoreCase));
            if (exact is not null)
            {
                suite = [exact];
                return true;
            }

            int slash = token.IndexOf('/');
            if (slash > 0 && slash < token.Length - 1)
            {
                string feature = token[..slash];
                string behavior = token[(slash + 1)..];
                ITestCase[] matched =
                [
                    .. cases.Where(c =>
                        string.Equals(c.FeatureSlug, feature, StringComparison.OrdinalIgnoreCase)
                        && BehaviorMatches(c.BehaviorName, behavior))
                ];
                if (matched.Length == 0)
                {
                    error = "Unknown feature or behavior.";
                    return false;
                }

                suite = matched;
                return true;
            }

            ITestCase[] featureMatches =
            [
                .. cases.Where(c => string.Equals(c.FeatureSlug, token, StringComparison.OrdinalIgnoreCase))
            ];
            if (featureMatches.Length == 0)
            {
                error = "Unknown Case Tag.";
                return false;
            }

            suite = featureMatches;
            return true;
        }

        /// <summary>True when the token names the behavior class, with or without the Test prefix.</summary>
        private static bool BehaviorMatches(string behaviorName, string token)
        {
            // --- Accept TestMoveOrigin and MoveOrigin.
            if (string.Equals(behaviorName, token, StringComparison.OrdinalIgnoreCase))
                return true;

            return behaviorName.StartsWith("Test", StringComparison.OrdinalIgnoreCase)
                && string.Equals(behaviorName[4..], token, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Case Tag currently pumping; cleared when the Case enumerator finishes.</summary>
        private static string? _activeCaseId;

        /// <summary>Starts a one-step-per-frame auto session for the given Test Cases.</summary>
        private static void StartCaseSession(
            FileDumpTestCaseReporter dump,
            Player player,
            IReadOnlyList<ITestCase> cases,
            SessionReport session,
            TallyingTestCaseReporter tally,
            string token,
            Action<TestCaseRunSummary>? onComplete)
        {
            // --- Discovery uses 500 steps/frame; Cases must not — paste ticks + INFO logging would freeze the client.
            DebugStepper.StartAutoSession(
                EnumerateCases(cases, player, session, tally),
                onComplete: () =>
                {
                    _activeCaseId = null;
                    PrintSummary(session, tally);
                    TestCaseRunSummary summary = TestCaseRunSummary.FromTally(token, tally);
                    session.Dispose();
                    dump.Dispose();
                    onComplete?.Invoke(summary);
                },
                onCancel: () =>
                {
                    // Invoked before enumerator Dispose: stop pastes and Fail while Case id is still set.
                    // Chamber restore runs in Dispose after this returns; summary is printed then.
                    string? interruptedId = _activeCaseId;
                    ModContent.GetInstance<PastingSystem>().StopAllPastes();

                    if (!string.IsNullOrEmpty(interruptedId))
                        session.Fail(interruptedId, PasteHelpers.InterruptedMessage);

                    session.Info("Test Case run cancelled.");
                    _activeCaseId = null;
                },
                stepsPerFrame: 1);
        }

        /// <summary>Applies shared guards once, then yields each Case enumerator in order.</summary>
        private static IEnumerator EnumerateCases(
            IReadOnlyList<ITestCase> cases,
            Player player,
            SessionReport reporter,
            TallyingTestCaseReporter tally)
        {
            // --- Guard once for the whole batch, then run each Case to completion.

            if (!TestCaseGuards.RequireInWorld(reporter))
                yield break;
            if (!TestCaseGuards.RequireLocalPlayer(player, reporter))
                yield break;
            if (!TestCaseGuards.RequireChamberConfigured(reporter))
                yield break;

            for (int i = 0; i < cases.Count; i++)
            {
                ITestCase testCase = cases[i];
                _activeCaseId = testCase.Id;
                reporter.BeginCase(testCase);
                tally.BeginCase();
                IEnumerator steps;
                try
                {
                    steps = testCase.Run(player, reporter);
                }
                catch (Exception ex)
                {
                    reporter.Error(testCase.Id, FormatException(ex), TestPhase.Call);
                    _activeCaseId = null;
                    continue;
                }

                try
                {
                    while (true)
                    {
                        bool moved;
                        try
                        {
                            moved = steps.MoveNext();
                        }
                        catch (Exception ex)
                        {
                            reporter.Error(testCase.Id, FormatException(ex), TestPhase.Call);
                            break;
                        }

                        if (!moved)
                            break;

                        yield return steps.Current;
                    }
                }
                finally
                {
                    // Cascade Dispose into PasteConfig / chamber-stack finally blocks on cancel or completion.
                    (steps as IDisposable)?.Dispose();
                    _activeCaseId = null;
                }

                // Leave the restored world idle before the next case builds on it.
                for (int frame = 0; frame < Workflow.FramesBetweenPhases; frame++)
                    yield return null;
            }
        }

        /// <summary>Keeps exception text to this mod's frames plus the message.</summary>
        private static string FormatException(Exception ex)
        {
            // --- Drop framework frames so the report stays inside the project.

            var sb = new StringBuilder();
            sb.Append(ex.GetType().Name);
            sb.Append(": ");
            sb.AppendLine(ex.Message);
            string trace = ex.StackTrace ?? string.Empty;
            string[] lines = trace.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Contains("TheArchitectsBlueprintMod", StringComparison.Ordinal))
                    sb.AppendLine(line.Trim());
            }

            return sb.ToString().TrimEnd();
        }

        private static void PrintSummary(SessionReport session, TallyingTestCaseReporter tally)
        {
            session.Info(
                $"Summary: {tally.PassCount} passed, {tally.FailCount} failed, {tally.AbandonCount} abandoned, {tally.ErrorCount} errors.");
        }
    }

    /// <summary>Counts from one finished Test Case run, plus the token that started it.</summary>
    internal readonly record struct TestCaseRunSummary(
        string Token,
        int Passed,
        int Failed,
        int Abandoned,
        int Errors,
        string? Error)
    {
        /// <summary>True when the run finished with no Fail or Error outcomes.</summary>
        public bool Succeeded => Failed == 0 && Errors == 0 && string.IsNullOrEmpty(Error);

        /// <summary>Builds a summary from the session tally after PrintSummary.</summary>
        public static TestCaseRunSummary FromTally(string token, TallyingTestCaseReporter tally)
        {
            // --- Copy the four outcome counts; a completed run has no launch error text.
            return new TestCaseRunSummary(
                token,
                tally.PassCount,
                tally.FailCount,
                tally.AbandonCount,
                tally.ErrorCount,
                Error: null);
        }

        /// <summary>Builds a failed launch summary when the run never started.</summary>
        public static TestCaseRunSummary LaunchFailed(string token, string error)
        {
            // --- Launch timeouts and unknown tokens report one error and no case counts.
            return new TestCaseRunSummary(token, 0, 0, 0, 1, error);
        }
    }

    /// <summary>Forwards reports to a colored text sink (chat command or Main.NewText).</summary>
    internal sealed class ChatTestCaseReporter(Action<string, Color> output) : ITestCaseReporter
    {
        public void Info(string message) => output(message, Color.LightGray);
        public void Pass(string caseTag, string message) => output($"[PASS] {caseTag} | {message}", Color.LightGreen);
        public void Fail(string caseTag, string message) => Fail(caseTag, message, TestPhase.Call);
        public void Fail(string caseTag, string message, TestPhase phase) =>
            output($"[FAIL] {caseTag} [{phase}] | {message}", Color.OrangeRed);
        public void Abandon(string caseTag, string message) => output($"[ABANDON] {caseTag} | {message}", Color.Yellow);
        public void Error(string caseTag, string message) => Error(caseTag, message, TestPhase.Call);
        public void Error(string caseTag, string message, TestPhase phase) =>
            output($"[ERROR] {caseTag} [{phase}] | {message}", Color.Red);
    }

    /// <summary>Counts each outcome once while forwarding to an inner reporter.</summary>
    internal sealed class TallyingTestCaseReporter(ITestCaseReporter inner) : ITestCaseReporter
    {
        private enum OutcomeStatus
        {
            None,
            Pass,
            Fail,
            Abandon,
            Error,
        }

        private OutcomeStatus _status;

        public ITestCaseReporter Inner => inner;
        public int PassCount { get; private set; }
        public int FailCount { get; private set; }
        public int AbandonCount { get; private set; }
        public int ErrorCount { get; private set; }

        /// <summary>Resets the per-outcome status before a new case begins.</summary>
        public void BeginCase() => _status = OutcomeStatus.None;

        public void Info(string message) => inner.Info(message);

        public void Pass(string caseTag, string message)
        {
            CountOnce(OutcomeStatus.Pass);
            inner.Pass(caseTag, message);
        }

        public void Fail(string caseTag, string message) => Fail(caseTag, message, TestPhase.Call);

        public void Fail(string caseTag, string message, TestPhase phase)
        {
            CountOnce(OutcomeStatus.Fail);
            inner.Fail(caseTag, message, phase);
        }

        public void Abandon(string caseTag, string message)
        {
            CountOnce(OutcomeStatus.Abandon);
            inner.Abandon(caseTag, message);
        }

        public void Error(string caseTag, string message) => Error(caseTag, message, TestPhase.Call);

        public void Error(string caseTag, string message, TestPhase phase)
        {
            CountOnce(OutcomeStatus.Error);
            inner.Error(caseTag, message, phase);
        }

        private void CountOnce(OutcomeStatus status)
        {
            // --- First terminal status wins. Later Pass/Fail/Abandon/Error still forward.

            if (_status != OutcomeStatus.None)
                return;

            _status = status;
            switch (status)
            {
                case OutcomeStatus.Pass:
                    PassCount++;
                    break;
                case OutcomeStatus.Fail:
                    FailCount++;
                    break;
                case OutcomeStatus.Abandon:
                    AbandonCount++;
                    break;
                case OutcomeStatus.Error:
                    ErrorCount++;
                    break;
            }
        }
    }
}
#endif
