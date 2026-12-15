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
        public const string Usage = "/tab.test list | /tab.test all | /tab.test run <CaseTag>";

        /// <summary>Dispatches list / all / run subcommands from the chat args after the command name.</summary>
        public static void HandleCommand(CommandCaller caller, Player player, string[] args)
        {
            // --- Parse the first token, then list or start an auto stepper session.
            var reporter = new CommandTestCaseReporter(caller);
            if (args.Length < 1)
            {
                caller.Reply(Usage, Color.Orange);
                return;
            }

            switch (args[0])
            {
                case "list":
                    ListCases(reporter);
                    break;
                case "all":
                    RunAll(reporter, player);
                    break;
                case "run" when args.Length >= 2:
                    RunCase(reporter, player, args[1]);
                    break;
                default:
                    caller.Reply(Usage, Color.Orange);
                    break;
            }
        }

        /// <summary>Prints every registered Test Case id, type, and Test Scenario title.</summary>
        public static void ListCases(ITestCaseReporter reporter)
        {
            // --- Walk the registry in registration order.
            IReadOnlyList<ITestCase> cases = TestCaseRegistry.Cases;
            reporter.Info($"Test Cases ({cases.Count}):");
            for (int i = 0; i < cases.Count; i++)
            {
                ITestCase testCase = cases[i];
                reporter.Info($"- {testCase.Id} [{testCase.Type}]: {testCase.Description}");
            }
        }

        /// <summary>Starts an auto stepper session that runs every registered Test Case in order.</summary>
        public static void RunAll(ITestCaseReporter reporter, Player player)
        {
            // --- Run the full registry at one enumerator step per frame.
            ArgumentNullException.ThrowIfNull(reporter);
            ArgumentNullException.ThrowIfNull(player);

            ITestCase[] suite = [.. TestCaseRegistry.Cases];
            var dump = new FileDumpTestCaseReporter(reporter, "all");
            var tally = new TallyingTestCaseReporter(dump);
            var session = new SessionReport(tally);
            dump.Info($"Running {suite.Length} Test Case(s)...");
            StartCaseSession(dump, player, suite, session, tally);
        }

        /// <summary>Starts an auto stepper session for a single Case Tag.</summary>
        public static void RunCase(ITestCaseReporter reporter, Player player, string caseTag)
        {
            // --- Resolve the Case Tag, then pump that one Case across frames.
            ArgumentNullException.ThrowIfNull(reporter);
            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(caseTag);

            ITestCase? testCase = TestCaseRegistry.Cases.FirstOrDefault(c =>
                string.Equals(c.Id, caseTag, StringComparison.OrdinalIgnoreCase));
            if (testCase is null)
            {
                reporter.Fail(caseTag, "Unknown Case Tag.");
                return;
            }

            var dump = new FileDumpTestCaseReporter(reporter, testCase.Id);
            var tally = new TallyingTestCaseReporter(dump);
            var session = new SessionReport(tally);
            dump.Info($"Running {testCase.Id}...");
            StartCaseSession(dump, player, [testCase], session, tally);
        }

        /// <summary>Case Tag currently pumping; cleared when the Case enumerator finishes.</summary>
        private static string? _activeCaseId;

        /// <summary>Starts a one-step-per-frame auto session for the given Test Cases.</summary>
        private static void StartCaseSession(
            FileDumpTestCaseReporter dump,
            Player player,
            IReadOnlyList<ITestCase> cases,
            SessionReport session,
            TallyingTestCaseReporter tally)
        {
            // --- Discovery uses 500 steps/frame; Cases must not — paste ticks + INFO logging would freeze the client.
            DebugStepper.StartAutoSession(
                EnumerateCases(cases, player, session),
                onComplete: () =>
                {
                    _activeCaseId = null;
                    PrintSummary(tally);
                    session.Dispose();
                    dump.Dispose();
                },
                onCancel: () =>
                {
                    // Invoked before enumerator Dispose: stop pastes and Fail while Case id is still set.
                    // Chamber restore runs in Dispose after this returns; summary is printed then.
                    string? interruptedId = _activeCaseId;
                    ModContent.GetInstance<PastingSystem>().StopAllPastes();

                    if (!string.IsNullOrEmpty(interruptedId))
                        session.Fail(interruptedId, PasteHelpers.InterruptedMessage);

                    dump.Info("Test Case run cancelled.");
                    _activeCaseId = null;
                },
                stepsPerFrame: 1);
        }

        /// <summary>Applies shared guards once, then yields each Case enumerator in order.</summary>
        private static IEnumerator EnumerateCases(
            IReadOnlyList<ITestCase> cases,
            Player player,
            SessionReport reporter)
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

        private static void PrintSummary(TallyingTestCaseReporter tally)
        {
            tally.Inner.Info(
                $"Summary: {tally.PassCount} passed, {tally.FailCount} failed, {tally.AbandonCount} abandoned, {tally.ErrorCount} errors.");
        }
    }

    /// <summary>Forwards reports to a command caller with colored chat lines.</summary>
    internal sealed class CommandTestCaseReporter(CommandCaller caller) : ITestCaseReporter
    {
        public void Info(string message) => caller.Reply(message, Color.LightGray);
        public void Pass(string caseTag, string message) => caller.Reply($"[PASS] {caseTag} | {message}", Color.LightGreen);
        public void Fail(string caseTag, string message) => Fail(caseTag, message, TestPhase.Call);
        public void Fail(string caseTag, string message, TestPhase phase) => caller.Reply($"[FAIL] {caseTag} | {message}", Color.OrangeRed);
        public void Abandon(string caseTag, string message) => caller.Reply($"[ABANDON] {caseTag} | {message}", Color.Yellow);
        public void Error(string caseTag, string message) => Error(caseTag, message, TestPhase.Call);
        public void Error(string caseTag, string message, TestPhase phase) => caller.Reply($"[ERROR] {caseTag} | {message}", Color.Red);
    }

    /// <summary>Forwards reports to an arbitrary colored text sink.</summary>
    internal sealed class DelegateTestCaseReporter(Action<string, Color> output) : ITestCaseReporter
    {
        public void Info(string message) => output(message, Color.LightGray);
        public void Pass(string caseTag, string message) => output($"[PASS] {caseTag} | {message}", Color.LightGreen);
        public void Fail(string caseTag, string message) => Fail(caseTag, message, TestPhase.Call);
        public void Fail(string caseTag, string message, TestPhase phase) => output($"[FAIL] {caseTag} | {message}", Color.OrangeRed);
        public void Abandon(string caseTag, string message) => output($"[ABANDON] {caseTag} | {message}", Color.Yellow);
        public void Error(string caseTag, string message) => Error(caseTag, message, TestPhase.Call);
        public void Error(string caseTag, string message, TestPhase phase) => output($"[ERROR] {caseTag} | {message}", Color.Red);
    }

    /// <summary>Counts pass / fail / abandon / error while forwarding to an inner reporter.</summary>
    internal sealed class TallyingTestCaseReporter(ITestCaseReporter inner) : ITestCaseReporter
    {
        public ITestCaseReporter Inner => inner;
        public int PassCount { get; private set; }
        public int FailCount { get; private set; }
        public int AbandonCount { get; private set; }
        public int ErrorCount { get; private set; }

        public void Info(string message) => inner.Info(message);

        public void Pass(string caseTag, string message)
        {
            PassCount++;
            inner.Pass(caseTag, message);
        }

        public void Fail(string caseTag, string message) => Fail(caseTag, message, TestPhase.Call);

        public void Fail(string caseTag, string message, TestPhase phase)
        {
            FailCount++;
            inner.Fail(caseTag, message, phase);
        }

        public void Abandon(string caseTag, string message)
        {
            AbandonCount++;
            inner.Abandon(caseTag, message);
        }

        public void Error(string caseTag, string message) => Error(caseTag, message, TestPhase.Call);

        public void Error(string caseTag, string message, TestPhase phase)
        {
            ErrorCount++;
            inner.Error(caseTag, message, phase);
        }
    }
}
#endif
