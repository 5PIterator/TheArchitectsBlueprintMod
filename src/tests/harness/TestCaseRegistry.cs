#if DEBUG
#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Terraria;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Discovers outcome methods and rejects a hierarchy that breaks the suite contract.</summary>
    internal static class TestCaseRegistry
    {
        private static readonly Regex SubjectPathPattern = new(
            @"^src/tests/(core|world|client|multiplayer)/[a-z0-9_]+/test_[a-z0-9_]+\.cs$",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex BehaviorNamePattern = new(
            @"^Test[A-Z][A-Za-z0-9]*$",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex OutcomeNamePattern = new(
            @"^test_[a-z0-9_]+$",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex TagLetterPattern = new(
            @"_(?<letter>[PNBO])\d+$",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly IReadOnlyList<ITestCase> _cases = Discover();

        public static IReadOnlyList<ITestCase> Cases => _cases;

        /// <summary>Reflects outcome methods, validates the tree, and returns cases ordered by trigger id.</summary>
        private static IReadOnlyList<ITestCase> Discover()
        {
            // --- Scan behavior classes, reject contract breaks, then sort the surviving outcomes.

            var errors = new List<string>();
            var discovered = new List<ITestCase>();
            var triggerIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var nodeIds = new HashSet<string>(StringComparer.Ordinal);

            Type contract = typeof(ITestCase);
            Type[] types = contract.Assembly.GetTypes();
            for (int i = 0; i < types.Length; i++)
            {
                Type type = types[i];
                if (type == typeof(ReflectedTestCase))
                    continue;

                // A hand-written ITestCase is the old one-class-one-case shape.
                if (type.IsClass && !type.IsAbstract && contract.IsAssignableFrom(type))
                {
                    errors.Add($"{type.FullName} implements ITestCase. Move the body onto a test_* method.");
                    continue;
                }

                TestSubjectAttribute? subject = type.GetCustomAttribute<TestSubjectAttribute>(inherit: false);
                if (subject is null)
                    continue;

                CollectOutcomes(type, subject, errors, discovered, triggerIds, nodeIds);
            }

            if (errors.Count > 0)
            {
                throw new InvalidOperationException(
                    "Test hierarchy is invalid:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
            }

            discovered.Sort((a, b) => string.Compare(a.Id, b.Id, StringComparison.OrdinalIgnoreCase));
            return discovered;
        }

        /// <summary>Validates one behavior class and appends one case per outcome or partition.</summary>
        private static void CollectOutcomes(
            Type type,
            TestSubjectAttribute subject,
            List<string> errors,
            List<ITestCase> discovered,
            HashSet<string> triggerIds,
            HashSet<string> nodeIds)
        {
            // --- Check the file and class name, then each declared test_* method.

            string typeLabel = type.FullName ?? type.Name;
            if (!type.IsClass || type.IsAbstract)
            {
                errors.Add($"{typeLabel} has [TestSubject] but is not a concrete class.");
                return;
            }

            if (!BehaviorNamePattern.IsMatch(type.Name))
                errors.Add($"{typeLabel} must be named Test<Behavior> in PascalCase with no underscores.");

            if (string.IsNullOrWhiteSpace(subject.Path) || !SubjectPathPattern.IsMatch(subject.Path.Replace('\\', '/')))
                errors.Add($"{typeLabel} subject path '{subject.Path}' is outside src/tests/<layer>/<group>/test_<subject>.cs.");

            string layer = LayerOf(subject.Path);
            string featureSlug = FeatureOf(subject.Path);
            ConstructorInfo? ctor = type.GetConstructor(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                binder: null,
                types: Type.EmptyTypes,
                modifiers: null);
            if (ctor is null)
                errors.Add($"{typeLabel} needs a parameterless constructor.");

            int outcomes = 0;
            MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo method = methods[i];
                bool category = TryGetCategory(method, out TestCaseType categoryType, out string? categoryError);
                bool looksLikeOutcome = method.Name.StartsWith("test_", StringComparison.Ordinal) || category || method.GetCustomAttribute<CaseTagAttribute>() is not null;
                if (!looksLikeOutcome)
                    continue;

                outcomes++;
                string label = $"{typeLabel}.{method.Name}";
                if (categoryError is not null)
                    errors.Add($"{label} {categoryError}");
                if (!OutcomeNamePattern.IsMatch(method.Name))
                    errors.Add($"{label} must be named test_<outcome>.");
                if (method.ReturnType != typeof(IEnumerator))
                    errors.Add($"{label} must return IEnumerator.");

                CaseTagAttribute? tag = method.GetCustomAttribute<CaseTagAttribute>();
                if (tag is null || string.IsNullOrWhiteSpace(tag.Tag))
                    errors.Add($"{label} needs [CaseTag].");

                ScenarioAttribute? scenario = method.GetCustomAttribute<ScenarioAttribute>();
                if (scenario is null || string.IsNullOrWhiteSpace(scenario.Title))
                    errors.Add($"{label} needs [Scenario].");

                TestPartitionAttribute[] partitions = method.GetCustomAttributes<TestPartitionAttribute>().ToArray();
                string? signatureError = DescribeSignature(method, partitions.Length > 0);
                if (signatureError is not null)
                    errors.Add($"{label} {signatureError}");

                if (categoryError is not null || tag is null || scenario is null || signatureError is not null || ctor is null)
                    continue;

                string? letterError = DescribeTagLetterMismatch(tag.Tag, categoryType);
                if (letterError is not null)
                {
                    errors.Add($"{label} {letterError}");
                    continue;
                }

                string? featureError = DescribeFeatureMismatch(tag.Tag, featureSlug);
                if (featureError is not null)
                {
                    errors.Add($"{label} {featureError}");
                    continue;
                }

                string nodeId = $"{subject.Path.Replace('\\', '/')}::{type.Name}::{method.Name}";
                if (partitions.Length == 0)
                {
                    AddCase(discovered, triggerIds, nodeIds, errors, new ReflectedTestCase(
                        tag.Tag,
                        scenario.Title,
                        categoryType,
                        nodeId,
                        subject.Path.Replace('\\', '/'),
                        type.Name,
                        method.Name,
                        layer,
                        featureSlug,
                        type,
                        method,
                        partitionId: null));
                    continue;
                }

                for (int p = 0; p < partitions.Length; p++)
                {
                    string partitionId = partitions[p].Id;
                    if (string.IsNullOrWhiteSpace(partitionId))
                    {
                        errors.Add($"{label} has an empty [TestPartition] id.");
                        continue;
                    }

                    AddCase(discovered, triggerIds, nodeIds, errors, new ReflectedTestCase(
                        $"{tag.Tag}[{partitionId}]",
                        scenario.Title,
                        categoryType,
                        $"{nodeId}[{partitionId}]",
                        subject.Path.Replace('\\', '/'),
                        type.Name,
                        method.Name,
                        layer,
                        featureSlug,
                        type,
                        method,
                        partitionId));
                }
            }

            if (outcomes == 0)
                errors.Add($"{typeLabel} has no test_* outcomes.");
        }

        /// <summary>Rejects a duplicate trigger id or node id, otherwise keeps the case.</summary>
        private static void AddCase(
            List<ITestCase> discovered,
            HashSet<string> triggerIds,
            HashSet<string> nodeIds,
            List<string> errors,
            ReflectedTestCase testCase)
        {
            // --- Uniqueness is by trigger id and by the full node id, including a partition suffix.

            if (!triggerIds.Add(testCase.Id))
                errors.Add($"Duplicate Case Tag '{testCase.Id}'.");
            if (!nodeIds.Add(testCase.NodeId))
                errors.Add($"Duplicate node id '{testCase.NodeId}'.");
            discovered.Add(testCase);
        }

        /// <summary>Returns the layer folder from a subject path, or an empty string.</summary>
        private static string LayerOf(string? path)
        {
            // --- src/tests/<layer>/... — the second segment is the layer marker.

            if (string.IsNullOrWhiteSpace(path))
                return string.Empty;

            string[] parts = path.Replace('\\', '/').Split('/');
            return parts.Length >= 3 ? parts[2] : string.Empty;
        }

        /// <summary>Returns the feature slug for a subject path.</summary>
        private static string FeatureOf(string? path)
        {
            // --- Folder names map to Case Tag prefixes. Multiplayer paste, tools, and layer folders are aliases.

            if (string.IsNullOrWhiteSpace(path))
                return string.Empty;

            string[] parts = path.Replace('\\', '/').Split('/');
            if (parts.Length < 4)
                return string.Empty;

            string layer = parts[2];
            string group = parts[3];
            if (layer == "multiplayer" && group == "paste")
                return "paste-mp";
            if (group == "tools")
                return "tool";
            if (group is "layers" or "mapping")
                return "layer";
            return group;
        }

        /// <summary>Rejects a Case Tag whose feature prefix does not match the subject folder.</summary>
        private static string? DescribeFeatureMismatch(string tag, string featureSlug)
        {
            // --- The prefix is everything before the last underscore of the unpartitioned tag.

            string baseTag = tag;
            int bracket = baseTag.IndexOf('[');
            if (bracket >= 0)
                baseTag = baseTag[..bracket];

            int split = baseTag.LastIndexOf('_');
            if (split <= 0)
                return $"Case Tag '{tag}' has no feature prefix.";

            string prefix = baseTag[..split];
            if (string.Equals(prefix, featureSlug, StringComparison.OrdinalIgnoreCase))
                return null;

            return $"Case Tag feature '{prefix}' does not match subject feature '{featureSlug}'.";
        }

        /// <summary>Reads the single category attribute, or explains why the method is unmarked or double-marked.</summary>
        private static bool TryGetCategory(MethodInfo method, out TestCaseType category, out string? error)
        {
            // --- Count the four category attributes and accept exactly one.

            category = default;
            int count = 0;
            if (method.GetCustomAttribute<PositiveAttribute>() is not null)
            {
                category = TestCaseType.Positive;
                count++;
            }

            if (method.GetCustomAttribute<NegativeAttribute>() is not null)
            {
                category = TestCaseType.Negative;
                count++;
            }

            if (method.GetCustomAttribute<BoundaryAttribute>() is not null)
            {
                category = TestCaseType.Boundary;
                count++;
            }

            if (method.GetCustomAttribute<OtherAttribute>() is not null)
            {
                category = TestCaseType.Other;
                count++;
            }

            if (count == 1)
            {
                error = null;
                return true;
            }

            error = count == 0
                ? "needs exactly one of [Positive], [Boundary], [Negative], or [Other]."
                : "has more than one category attribute.";
            return false;
        }

        /// <summary>When the tag ends in _P/_N/_B/_O plus digits, requires the letter to match the category.</summary>
        private static string? DescribeTagLetterMismatch(string tag, TestCaseType category)
        {
            // --- Legacy F/R tags are left unchecked. New P/N/B/O letters must agree with the attribute.

            Match match = TagLetterPattern.Match(tag);
            if (!match.Success)
                return null;

            char letter = match.Groups["letter"].Value[0];
            char expected = category switch
            {
                TestCaseType.Positive => 'P',
                TestCaseType.Negative => 'N',
                TestCaseType.Boundary => 'B',
                TestCaseType.Other => 'O',
                _ => '\0',
            };

            if (letter == expected)
                return null;

            return $"Case Tag letter '{letter}' does not match category {category} (expected '{expected}').";
        }

        /// <summary>Checks that the method parameters match a plain outcome or a partitioned one.</summary>
        private static string? DescribeSignature(MethodInfo method, bool partitioned)
        {
            // --- Plain outcomes take player and reporter. Partitions add the partition id string.

            ParameterInfo[] parameters = method.GetParameters();
            if (!partitioned)
            {
                if (parameters.Length == 2
                    && parameters[0].ParameterType == typeof(Player)
                    && parameters[1].ParameterType == typeof(ITestCaseReporter))
                    return null;

                return "must take (Player, ITestCaseReporter).";
            }

            if (parameters.Length == 3
                && parameters[0].ParameterType == typeof(Player)
                && parameters[1].ParameterType == typeof(ITestCaseReporter)
                && parameters[2].ParameterType == typeof(string))
                return null;

            return "is partitioned and must take (Player, ITestCaseReporter, string).";
        }

        /// <summary>Invokes one reflected outcome method.</summary>
        private sealed class ReflectedTestCase : ITestCase
        {
            private readonly Type _type;
            private readonly MethodInfo _method;
            private readonly string? _partitionId;

            public ReflectedTestCase(
                string id,
                string description,
                TestCaseType type,
                string nodeId,
                string subjectPath,
                string behaviorName,
                string outcomeName,
                string layer,
                string featureSlug,
                Type owner,
                MethodInfo method,
                string? partitionId)
            {
                Id = id;
                Description = description;
                Type = type;
                NodeId = nodeId;
                SubjectPath = subjectPath;
                BehaviorName = behaviorName;
                OutcomeName = outcomeName;
                Layer = layer;
                FeatureSlug = featureSlug;
                _type = owner;
                _method = method;
                _partitionId = partitionId;
            }

            public string Id { get; }
            public string Description { get; }
            public TestCaseType Type { get; }
            public string NodeId { get; }
            public string SubjectPath { get; }
            public string BehaviorName { get; }
            public string OutcomeName { get; }
            public string Layer { get; }
            public string FeatureSlug { get; }

            /// <summary>Constructs the behavior class and runs the outcome enumerator.</summary>
            public IEnumerator Run(Player player, ITestCaseReporter reporter)
            {
                // --- Create a fresh instance so cases do not share fields, then invoke the method.

                object instance = Activator.CreateInstance(_type, nonPublic: true)
                    ?? throw new InvalidOperationException($"Could not construct {_type.FullName}.");

                object? result = _partitionId is null
                    ? _method.Invoke(instance, [player, reporter])
                    : _method.Invoke(instance, [player, reporter, _partitionId]);

                if (result is not IEnumerator steps)
                    throw new InvalidOperationException($"{_type.Name}.{_method.Name} did not return an enumerator.");

                return steps;
            }
        }
    }
}
#endif
