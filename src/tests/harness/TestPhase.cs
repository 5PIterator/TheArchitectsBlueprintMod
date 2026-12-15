#if DEBUG
#nullable enable

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Which part of a case run produced a failure.</summary>
    internal enum TestPhase
    {
        Setup,
        Call,
        Teardown,
    }
}
#endif
