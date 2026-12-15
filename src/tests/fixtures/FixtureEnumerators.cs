#if DEBUG
#nullable enable

using System;
using System.Collections;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Helpers that keep nested Test Fixture enumerators disposed on cancel or completion.</summary>
    internal static class FixtureEnumerators
    {
        /// <summary>Pumps <paramref name="inner"/> and disposes it when the pump completes or is disposed.</summary>
        public static IEnumerator Pump(IEnumerator inner)
        {
            // --- Forward every step, then Dispose so chamber/config finally blocks always run.

            ArgumentNullException.ThrowIfNull(inner);

            try
            {
                while (inner.MoveNext())
                    yield return inner.Current;
            }
            finally
            {
                (inner as IDisposable)?.Dispose();
            }
        }
    }
}
#endif
