#if DEBUG
#nullable enable

using System;
using System.Collections.Generic;
using Terraria.ModLoader.IO;
using TheArchitectsBlueprintMod.Core;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>Shared payload equality asserts for Test Cases.</summary>
    internal static class PayloadAssert
    {
        private const int MaxDiffLines = 20;

        /// <summary>Diffs payloads and reports Fail on mismatch without emitting Pass.</summary>
        public static bool TryMatch(
            string caseTag,
            ITestCaseReporter reporter,
            Payload expected,
            Payload actual,
            Microsoft.Xna.Framework.Rectangle targetArea,
            bool compareFrames = true)
        {
            // --- Diff every facet and print a capped mismatch list; leave Pass to the caller.

            PayloadDiffResult diff = PayloadDiff.Compare(expected, actual, targetArea, compareFrames);
            reporter.Info(
                $"{caseTag}: compared={diff.ComparedCells}, missing={diff.MissingCells}, unexpected={diff.UnexpectedCells}, fieldMismatch={diff.Mismatches.Count}.");

            if (diff.MismatchCount == 0)
                return true;

            int toShow = diff.Mismatches.Count < MaxDiffLines ? diff.Mismatches.Count : MaxDiffLines;
            for (int i = 0; i < toShow; i++)
            {
                PayloadDiffItem mismatch = diff.Mismatches[i];
                reporter.Info(
                    $"{caseTag}: rel=({mismatch.Relative.X},{mismatch.Relative.Y}) world=({mismatch.World.X},{mismatch.World.Y}) " +
                    $"{mismatch.Facet} expected={mismatch.Expected} actual={mismatch.Actual}");
            }

            if (diff.Mismatches.Count > MaxDiffLines)
                reporter.Info($"{caseTag}: ... {diff.Mismatches.Count - MaxDiffLines} additional field mismatches not shown.");

            reporter.Fail(
                caseTag,
                $"Payload diff failed (missing={diff.MissingCells}, unexpected={diff.UnexpectedCells}, fieldMismatch={diff.Mismatches.Count}).");
            return false;
        }

        /// <summary>Diffs entity sidecars and reports Fail on mismatch without emitting Pass.</summary>
        public static bool TryMatchEntities(
            string caseTag,
            ITestCaseReporter reporter,
            Payload expected,
            Payload actual)
        {
            // --- Compare origins and FullNames, then chest/sign text and collected item slots.

            IReadOnlyList<PayloadEntity> expectedEntities = expected.Entities;
            IReadOnlyList<PayloadEntity> actualEntities = actual.Entities;
            reporter.Info($"{caseTag}: entities expected={expectedEntities.Count} actual={actualEntities.Count}.");

            if (expectedEntities.Count != actualEntities.Count)
            {
                reporter.Fail(
                    caseTag,
                    $"Entity count {actualEntities.Count} did not match expected {expectedEntities.Count}.");
                return false;
            }

            for (int i = 0; i < expectedEntities.Count; i++)
            {
                PayloadEntity want = expectedEntities[i];
                if (!actual.TryGetEntity(want.Relative, out PayloadEntity got))
                {
                    reporter.Fail(
                        caseTag,
                        $"Missing entity {want.FullName} at rel=({want.Relative.X},{want.Relative.Y}).");
                    return false;
                }

                if (!string.Equals(want.FullName, got.FullName, StringComparison.Ordinal))
                {
                    reporter.Fail(
                        caseTag,
                        $"Entity at rel=({want.Relative.X},{want.Relative.Y}) was {got.FullName}; expected {want.FullName}.");
                    return false;
                }

                if (!TagsMatch(want.Data, got.Data, "name") || !TagsMatch(want.Data, got.Data, "text"))
                {
                    reporter.Fail(
                        caseTag,
                        $"Entity {want.FullName} at rel=({want.Relative.X},{want.Relative.Y}) name/text did not match.");
                    return false;
                }

                var wantItems = new List<PayloadEntityHandlers.EntityItemSlot>();
                var gotItems = new List<PayloadEntityHandlers.EntityItemSlot>();
                PayloadEntityHandlers.CollectPayloadItems(in want, wantItems);
                PayloadEntityHandlers.CollectPayloadItems(in got, gotItems);
                if (!ItemSlotsMatch(wantItems, gotItems))
                {
                    reporter.Fail(
                        caseTag,
                        $"Entity {want.FullName} at rel=({want.Relative.X},{want.Relative.Y}) items did not match.");
                    return false;
                }
            }

            return true;
        }

        /// <summary>True when both tags omit the key or store the same string.</summary>
        private static bool TagsMatch(TagCompound? expected, TagCompound? actual, string key)
        {
            // --- Missing tags count as empty strings so a blank chest name still matches.

            string want = expected is not null && expected.ContainsKey(key) ? expected.GetString(key) : string.Empty;
            string got = actual is not null && actual.ContainsKey(key) ? actual.GetString(key) : string.Empty;
            return string.Equals(want, got, StringComparison.Ordinal);
        }

        /// <summary>True when both item lists hold the same slot, type, stack, and prefix.</summary>
        private static bool ItemSlotsMatch(
            List<PayloadEntityHandlers.EntityItemSlot> expected,
            List<PayloadEntityHandlers.EntityItemSlot> actual)
        {
            // --- Slot identity matters: a moved stack is a different paste result.

            if (expected.Count != actual.Count)
                return false;

            for (int i = 0; i < expected.Count; i++)
            {
                PayloadEntityHandlers.EntityItemSlot want = expected[i];
                PayloadEntityHandlers.EntityItemSlot got = actual[i];
                if (want.Slot != got.Slot
                    || want.Item.type != got.Item.type
                    || want.Item.stack != got.Item.stack
                    || want.Item.prefix != got.Item.prefix)
                    return false;
            }

            return true;
        }

        /// <summary>Fails the Case when payloads differ; Passes when they match.</summary>
        public static bool PayloadsMatch(
            string caseTag,
            ITestCaseReporter reporter,
            Payload expected,
            Payload actual,
            Microsoft.Xna.Framework.Rectangle targetArea,
            string passMessage)
        {
            // --- Delegate to TryMatch, then Pass on success.
            if (!TryMatch(caseTag, reporter, expected, actual, targetArea))
                return false;

            reporter.Pass(caseTag, passMessage);
            return true;
        }
    }
}
#endif
