#if DEBUG
#nullable enable

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Case category. Every outcome carries exactly one.</summary>
    internal enum TestCaseType
    {
        Positive,
        Negative,
        Boundary,
        Other,
    }
}
#endif
