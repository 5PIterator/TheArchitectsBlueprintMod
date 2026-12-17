#if DEBUG
#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Writes the session tree log and one bug report per distinct failure.</summary>
    internal sealed class SessionReport : ITestCaseReporter, IDisposable
    {
        private readonly ITestCaseReporter _inner;
        private readonly string _logPath;
        private readonly string _bugsDirectory;
        private readonly Dictionary<string, BugOwner> _owners = new(StringComparer.Ordinal);
        private readonly StringBuilder _tree = new();
        private ITestCase? _current;
        private string? _currentFile;
        private string? _currentBehavior;
        private bool _outcomeFailed;
        private bool _disposed;

        public SessionReport(ITestCaseReporter inner)
        {
            // --- Wipe prior bug files, then start an empty tree log for this run.

            ArgumentNullException.ThrowIfNull(inner);
            _inner = inner;
            _logPath = TestCasePaths.GetResultLogPath();
            _bugsDirectory = TestCasePaths.GetBugsDirectory();
            if (Directory.Exists(_bugsDirectory))
                Directory.Delete(_bugsDirectory, recursive: true);
            Directory.CreateDirectory(_bugsDirectory);
            _tree.AppendLine($"# Test session {DateTime.Now:O}");
            _tree.AppendLine($"# Environment: {Environment.OSVersion}; layer markers core/world/client/multiplayer");
            FlushTree();
        }

        /// <summary>Records which outcome is about to run so later failures can name it.</summary>
        public void BeginCase(ITestCase testCase)
        {
            // --- Group the tree by subject file, then behavior class.

            _current = testCase;
            if (!string.Equals(_currentFile, testCase.SubjectPath, StringComparison.Ordinal))
            {
                _currentFile = testCase.SubjectPath;
                _currentBehavior = null;
                _tree.AppendLine(testCase.SubjectPath);
            }

            if (!string.Equals(_currentBehavior, testCase.BehaviorName, StringComparison.Ordinal))
            {
                _currentBehavior = testCase.BehaviorName;
                _tree.AppendLine($"  {testCase.BehaviorName}");
            }

            _outcomeFailed = false;
            _tree.AppendLine($"    RUN {testCase.OutcomeName} [{testCase.Type}] {testCase.Id}");
            FlushTree();
        }

        public void Info(string message)
        {
            // --- Session chatter also lands in the tree so cancel/summary survive without the case dump.

            _tree.AppendLine($"# {message}");
            FlushTree();
            _inner.Info(message);
        }

        public void Pass(string caseTag, string message)
        {
            // --- A failed outcome stays failed. A later Pass must not rewrite it.

            if (_outcomeFailed)
                return;

            NoteOutcome("PASS", caseTag, message);
            _inner.Pass(caseTag, message);
        }

        public void Fail(string caseTag, string message) => Fail(caseTag, message, TestPhase.Call);

        public void Fail(string caseTag, string message, TestPhase phase)
        {
            // --- Write or dedupe the bug report, then forward the fail line.

            _outcomeFailed = true;
            WriteFailure(caseTag, message, phase, trace: null);
            _inner.Fail(caseTag, message, phase);
        }

        public void Abandon(string caseTag, string message)
        {
            NoteOutcome("ABANDON", caseTag, message);
            _inner.Abandon(caseTag, message);
        }

        public void Error(string caseTag, string message) => Error(caseTag, message, TestPhase.Call);

        public void Error(string caseTag, string message, TestPhase phase)
        {
            // --- Errors are failures for the bug report. The trace is the message body when the runner included one.

            _outcomeFailed = true;
            WriteFailure(caseTag, message, phase, trace: message);
            _inner.Error(caseTag, message, phase);
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _tree.AppendLine($"# Session ended {DateTime.Now:O}");
            FlushTree();
        }

        /// <summary>Appends a finished outcome under the current behavior.</summary>
        private void NoteOutcome(string status, string caseTag, string message)
        {
            // --- Keep the trigger id on the line so the tree can be matched to /tab.test run.

            _tree.AppendLine($"    {status} {OutcomeLabel()} {caseTag} | {message}");
            FlushTree();
        }

        /// <summary>Writes a new bug report or appends this node to the owner of the same fingerprint.</summary>
        private void WriteFailure(string caseTag, string message, TestPhase phase, string? trace)
        {
            // --- Fingerprint is phase, first project frame, and message. The first owner keeps the files.

            ITestCase? current = _current;
            string nodeId = current?.NodeId ?? caseTag;
            string fingerprint = phase + "|" + FirstProjectFrame(trace ?? message) + "|" + message;
            NoteOutcome(trace is null ? "FAIL" : "ERROR", caseTag, message);

            if (_owners.TryGetValue(fingerprint, out BugOwner? owner))
            {
                owner.AlsoFailed.Add(nodeId);
                RewriteOwner(owner);
                _tree.AppendLine($"      duplicate of {owner.TextPath}");
                FlushTree();
                return;
            }

            string stem = Stem(nodeId, phase);
            string jsonPath = Path.Combine(_bugsDirectory, stem + ".json");
            string textPath = Path.Combine(_bugsDirectory, stem + ".txt");
            CaseCatalogueEntry? authored = SafeLookup(nodeId);
            var bug = new BugRecord
            {
                Title = authored?.Title ?? string.Empty,
                Summary = authored?.Summary ?? string.Empty,
                Expected = authored?.Expected ?? string.Empty,
                Preconditions = authored?.Preconditions ?? [],
                Steps = authored?.Steps ?? [],
                Fixtures = authored?.Fixtures ?? [],
                Severity = string.IsNullOrWhiteSpace(authored?.Severity) ? "(unassigned)" : authored!.Severity!,
                Priority = string.IsNullOrWhiteSpace(authored?.Priority) ? "(unassigned)" : authored!.Priority!,
                NodeId = nodeId,
                Phase = phase.ToString().ToLowerInvariant(),
                Environment = DescribeEnvironment(current),
                Actual = $"{phase.ToString().ToLowerInvariant()}: {message}",
                Log = trace ?? message,
                Evidence = jsonPath,
                AlsoFailed = [],
            };

            var created = new BugOwner(fingerprint, jsonPath, textPath, bug);
            _owners.Add(fingerprint, created);
            WriteBugFiles(created);
            _tree.AppendLine(RenderReport(bug, textPath));
            FlushTree();
        }

        /// <summary>Rewrites the owner files after another node hits the same fingerprint.</summary>
        private static void RewriteOwner(BugOwner owner)
        {
            // --- also_failed grows. The report text is regenerated from the same record.

            owner.Record.AlsoFailed = owner.AlsoFailed;
            WriteBugFiles(owner);
        }

        /// <summary>Writes the JSON record and the plain-text report for one owner.</summary>
        private static void WriteBugFiles(BugOwner owner)
        {
            // --- Both artifacts describe the same failure. The text file is what the log inlines.

            File.WriteAllText(owner.JsonPath, JsonSerializer.Serialize(owner.Record, new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            }));
            File.WriteAllText(owner.TextPath, RenderReport(owner.Record, owner.TextPath));
        }

        /// <summary>Looks up authored text without taking down the run when the catalogue cannot be read.</summary>
        private CaseCatalogueEntry? SafeLookup(string nodeId)
        {
            // --- A missing or broken catalogue leaves authored fields empty.

            try
            {
                return CaseCatalogue.Lookup(nodeId);
            }
            catch (Exception ex)
            {
                Info("Catalogue lookup failed: " + ex.Message);
                return null;
            }
        }

        /// <summary>Returns the first stack frame that names this mod, or empty when none.</summary>
        private static string FirstProjectFrame(string text)
        {
            // --- Prefer a project path/line so coordinate-only messages do not split the same failure.

            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r').Trim();
                if (line.Contains("TheArchitectsBlueprintMod", StringComparison.Ordinal))
                    return line;
            }

            return string.Empty;
        }

        /// <summary>Builds the engineer-facing report body.</summary>
        private static string RenderReport(BugRecord bug, string textPath)
        {
            // --- Field order matches the suite reporting contract.

            var sb = new StringBuilder();
            sb.AppendLine("Title: " + bug.Title);
            sb.AppendLine("Summary: " + bug.Summary);
            sb.AppendLine("Environment: " + bug.Environment);
            sb.AppendLine("Preconditions:");
            AppendList(sb, bug.Preconditions);
            sb.AppendLine("Steps:");
            AppendList(sb, bug.Steps);
            sb.AppendLine("Expected result: " + bug.Expected);
            sb.AppendLine("Actual result: " + bug.Actual);
            sb.AppendLine("Log:");
            sb.AppendLine(bug.Log);
            sb.AppendLine("Severity: " + bug.Severity);
            sb.AppendLine("Priority: " + bug.Priority);
            sb.AppendLine("Test case: " + bug.NodeId);
            sb.AppendLine("Fixtures: " + string.Join(", ", bug.Fixtures));
            sb.AppendLine("Attachments: " + textPath);
            if (bug.AlsoFailed.Count > 0)
                sb.AppendLine("Also failed: " + string.Join(", ", bug.AlsoFailed));
            return sb.ToString();
        }

        /// <summary>Writes each list item as a numbered line, or (none) when the catalogue omitted it.</summary>
        private static void AppendList(StringBuilder sb, IReadOnlyList<string> items)
        {
            // --- Empty authored lists stay visible so the report does not look truncated.

            if (items.Count == 0)
            {
                sb.AppendLine("  (none)");
                return;
            }

            for (int i = 0; i < items.Count; i++)
                sb.AppendLine($"  {i + 1}. {items[i]}");
        }

        /// <summary>Describes the machine and the outcome's layer and category.</summary>
        private static string DescribeEnvironment(ITestCase? testCase)
        {
            // --- One line. Category and layer come from the discovered outcome.

            string layer = testCase?.Layer ?? "(unknown)";
            string category = testCase?.Type.ToString() ?? "(unknown)";
            return $"{Environment.OSVersion}; layer={layer}; category={category}";
        }

        /// <summary>Turns a node id and phase into a file stem.</summary>
        private static string Stem(string nodeId, TestPhase phase)
        {
            // --- Keep the stem inside a normal file name.

            var chars = (nodeId + "_" + phase).ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                if (c is '/' or '\\' or ':' or '[' or ']' or ' ')
                    chars[i] = '_';
            }

            string stem = new string(chars);
            return stem.Length <= 120 ? stem : stem[..120];
        }

        /// <summary>Labels the outcome method, falling back to the trigger id before BeginCase.</summary>
        private string OutcomeLabel() => _current is null ? "?" : _current.OutcomeName;

        /// <summary>Replaces the session log with the tree built so far.</summary>
        private void FlushTree()
        {
            // --- Rewrite so a cancelled run still leaves the outcomes that finished.

            try
            {
                File.WriteAllText(_logPath, _tree.ToString());
            }
            catch
            {
                // Chat and the case dump still report the outcome if the session log cannot be written.
            }
        }

        private sealed class BugOwner
        {
            public BugOwner(string fingerprint, string jsonPath, string textPath, BugRecord record)
            {
                Fingerprint = fingerprint;
                JsonPath = jsonPath;
                TextPath = textPath;
                Record = record;
            }

            public string Fingerprint { get; }
            public string JsonPath { get; }
            public string TextPath { get; }
            public BugRecord Record { get; }
            public List<string> AlsoFailed { get; } = [];
        }

        private sealed class BugRecord
        {
            public string Title { get; set; } = string.Empty;
            public string Summary { get; set; } = string.Empty;
            public string Expected { get; set; } = string.Empty;
            public List<string> Preconditions { get; set; } = [];
            public List<string> Steps { get; set; } = [];
            public List<string> Fixtures { get; set; } = [];
            public string Severity { get; set; } = "(unassigned)";
            public string Priority { get; set; } = "(unassigned)";
            public string NodeId { get; set; } = string.Empty;
            public string Phase { get; set; } = string.Empty;
            public string Environment { get; set; } = string.Empty;
            public string Actual { get; set; } = string.Empty;
            public string Log { get; set; } = string.Empty;
            public string Evidence { get; set; } = string.Empty;
            public List<string> AlsoFailed { get; set; } = [];
        }
    }
}
#endif
