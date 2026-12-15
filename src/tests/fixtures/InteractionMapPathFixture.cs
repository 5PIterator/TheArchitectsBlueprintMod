#if DEBUG
#nullable enable

using System.Collections;
using TheArchitectsBlueprintMod.Core.TileMapping;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>
    /// Test Fixture that pins <see cref="ItrStorage.LoadPathOverride"/> for a Case body, then restores.
    /// </summary>
    internal static class InteractionMapPathFixture
    {
        /// <summary>
        /// Sets the compiled InteractionMap load path for the duration of <paramref name="body"/>, then restores.
        /// </summary>
        public static IEnumerator RunWith(string absoluteMapPath, IEnumerator body)
        {
            // --- Snapshot the internal override, pin the fixture absolute path, pump body, always restore.

            string? previous = ItrStorage.LoadPathOverride;
            ItrStorage.LoadPathOverride = absoluteMapPath;
            try
            {
                while (body.MoveNext())
                    yield return body.Current;
            }
            finally
            {
                ItrStorage.LoadPathOverride = previous;
            }
        }
    }
}
#endif
