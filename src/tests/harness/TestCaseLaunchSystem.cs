#if DEBUG
#nullable enable

using System;
using System.IO;
using System.Text.Json;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>
    /// DEBUG launch trigger: <c>-tabtest &lt;token&gt;</c> waits for a world, runs the selected cases or the manifest, writes a summary, and exits.
    /// </summary>
    internal sealed class TestCaseLaunchSystem : ModSystem
    {
        private const string FlagName = "tabtest";
        private const double WorldReadyTimeoutSeconds = 120d;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
        };

        private string? _token;
        private string? _pendingError;
        private DateTime _armedAtUtc;
        private bool _started;
        private bool _finished;

        /// <summary>Reads <c>-tabtest</c> once so later frames can wait for a loaded world.</summary>
        public override void Load()
        {
            // --- Dedicated servers ignore the flag. A missing token fails closed on the first world tick.

            if (Main.dedServ)
                return;

            if (!TryReadToken(out string? token, out string? error))
                return;

            _token = token;
            _armedAtUtc = DateTime.UtcNow;
            _pendingError = error;
            TryDeleteStaleSummary();
        }

        /// <summary>Starts the selected run once the world, local player, and CHM origin are ready.</summary>
        public override void PostUpdateEverything()
        {
            // --- Wait through the menu, then fail closed on timeout, missing origin, or unknown token.

            if (_finished || _started || string.IsNullOrEmpty(_token) || Main.dedServ)
                return;

            if (!string.IsNullOrEmpty(_pendingError))
            {
                FinishAndExit(TestCaseRunSummary.LaunchFailed(_token, _pendingError));
                return;
            }

            if (Main.gameMenu)
            {
                if (TimedOut())
                    FinishAndExit(TestCaseRunSummary.LaunchFailed(_token, "World did not become ready before the launch timeout."));
                return;
            }

            Player player = Main.LocalPlayer;
            if (player is null || !player.active)
            {
                if (TimedOut())
                    FinishAndExit(TestCaseRunSummary.LaunchFailed(_token, "Local player did not become ready before the launch timeout."));
                return;
            }

            if (!TestChamberSystem.Instance.HasOrigin)
            {
                FinishAndExit(TestCaseRunSummary.LaunchFailed(
                    _token,
                    "Test chamber origin is not set. Use Debug Stick CHM on a flat area first."));
                return;
            }

            if (!TestCaseRunner.TryResolveLaunchToken(_token, out string? resolveError))
            {
                FinishAndExit(TestCaseRunSummary.LaunchFailed(_token, resolveError ?? "Unknown Case Tag."));
                return;
            }

            _started = true;
            var reporter = new ChatTestCaseReporter((message, color) => Main.NewText(message, color));
            if (string.Equals(_token, "all", StringComparison.OrdinalIgnoreCase))
                TestCaseRunner.RunAll(reporter, player, FinishAndExit);
            else if (string.Equals(_token, "manifest", StringComparison.OrdinalIgnoreCase))
                TestCaseRunner.RunManifest(reporter, player, FinishAndExit);
            else
                TestCaseRunner.RunSelection(reporter, player, _token, FinishAndExit);
        }

        /// <summary>Reads <c>-tabtest</c> from the process command line or tModLoader launch parameters.</summary>
        private static bool TryReadToken(out string? token, out string? error)
        {
            // --- Prefer an explicit command-line pair, then LaunchParameters.

            token = null;
            error = null;

            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (arg.StartsWith("-tabtest=", StringComparison.OrdinalIgnoreCase)
                    || arg.StartsWith("/tabtest=", StringComparison.OrdinalIgnoreCase))
                {
                    token = arg[(arg.IndexOf('=') + 1)..].Trim();
                    if (string.IsNullOrWhiteSpace(token))
                        error = "-tabtest requires a Case Tag, feature, behavior, manifest, or all.";
                    return true;
                }

                if (!string.Equals(arg, "-tabtest", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(arg, "/tabtest", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (i + 1 >= args.Length || args[i + 1].StartsWith('-') || args[i + 1].StartsWith('/'))
                {
                    token = FlagName;
                    error = "-tabtest requires a Case Tag, feature, behavior, manifest, or all.";
                    return true;
                }

                token = args[i + 1].Trim();
                return true;
            }

            if (Program.LaunchParameters.TryGetValue(FlagName, out string? parameter)
                || Program.LaunchParameters.TryGetValue("-" + FlagName, out parameter))
            {
                token = string.IsNullOrWhiteSpace(parameter) ? FlagName : parameter.Trim();
                if (string.IsNullOrWhiteSpace(parameter))
                    error = "-tabtest requires a Case Tag, feature, behavior, manifest, or all.";
                return true;
            }

            return false;
        }

        /// <summary>True when the world-ready wait has exceeded the launch timeout.</summary>
        private bool TimedOut()
        {
            // --- Measure from Load so a stuck menu cannot hang an unattended launch.
            return (DateTime.UtcNow - _armedAtUtc).TotalSeconds >= WorldReadyTimeoutSeconds;
        }

        /// <summary>Writes the summary JSON, then exits the client.</summary>
        private void FinishAndExit(TestCaseRunSummary summary)
        {
            // --- Persist the poll target first so a waiter can read it after the process ends.

            if (_finished)
                return;

            _finished = true;
            WriteSummary(summary);

            if (Main.instance is not null)
                Main.instance.Exit();
            else
                Environment.Exit(summary.Succeeded ? 0 : 1);
        }

        /// <summary>Writes <c>testResult.summary.json</c> for the finished or failed launch.</summary>
        private static void WriteSummary(in TestCaseRunSummary summary)
        {
            // --- One JSON object: token, counts, success, error, and the tree log path.

            var payload = new LaunchSummaryDocument
            {
                Token = summary.Token,
                Passed = summary.Passed,
                Failed = summary.Failed,
                Abandoned = summary.Abandoned,
                Errors = summary.Errors,
                Succeeded = summary.Succeeded,
                Error = summary.Error,
                ResultLog = TestCasePaths.GetResultLogPath(),
            };

            string path = TestCasePaths.GetSummaryPath();
            try
            {
                File.WriteAllText(path, JsonSerializer.Serialize(payload, JsonOptions));
            }
            catch (IOException)
            {
                // The dump directory is on disk; a failed write still proceeds to exit.
            }
        }

        /// <summary>Removes a previous summary so a waiter cannot read a stale success.</summary>
        private static void TryDeleteStaleSummary()
        {
            // --- Missing file is fine; a leftover file from the last launch is not.

            string path = TestCasePaths.GetSummaryPath();
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (IOException)
            {
                // A locked leftover summary is overwritten when this launch finishes.
            }
        }

        /// <summary>JSON shape written to <c>testResult.summary.json</c>.</summary>
        private sealed class LaunchSummaryDocument
        {
            public string Token { get; set; } = string.Empty;
            public int Passed { get; set; }
            public int Failed { get; set; }
            public int Abandoned { get; set; }
            public int Errors { get; set; }
            public bool Succeeded { get; set; }
            public string? Error { get; set; }
            public string ResultLog { get; set; } = string.Empty;
        }
    }
}
#endif
