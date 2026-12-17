#if DEBUG
#nullable enable

using System;
using System.Runtime.CompilerServices;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Marks a behavior class; the subject path comes from the declaring file.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    internal sealed class TestSubjectAttribute : Attribute
    {
        public TestSubjectAttribute([CallerFilePath] string path = "")
            => Path = TestSourcePaths.NormalizeSubjectPath(path);

        /// <summary>Repo-relative path, e.g. src/tests/world/paste/test_stone_paste.cs.</summary>
        public string Path { get; }
    }

    /// <summary>Trigger id passed to /tab.test run.</summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    internal sealed class CaseTagAttribute : Attribute
    {
        public CaseTagAttribute(string tag) => Tag = tag;

        public string Tag { get; }
    }

    /// <summary>Test Scenario title shown by /tab.test list.</summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    internal sealed class ScenarioAttribute : Attribute
    {
        public ScenarioAttribute(string title) => Title = title;

        public string Title { get; }
    }

    /// <summary>Nominal happy-path partition.</summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    internal sealed class PositiveAttribute : Attribute
    {
    }

    /// <summary>Valid edge of the domain.</summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    internal sealed class BoundaryAttribute : Attribute
    {
    }

    /// <summary>Invalid input or refusal.</summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    internal sealed class NegativeAttribute : Attribute
    {
    }

    /// <summary>Round-trip, idempotence, or other cross-cutting invariant.</summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    internal sealed class OtherAttribute : Attribute
    {
    }

    /// <summary>One equivalence partition of an outcome method. The registered id is the case tag plus [id].</summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
    internal sealed class TestPartitionAttribute : Attribute
    {
        public TestPartitionAttribute(string id) => Id = id;

        public string Id { get; }
    }
}
#endif
