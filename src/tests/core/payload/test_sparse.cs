#if DEBUG
#nullable enable

using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using TheArchitectsBlueprintMod.Core;

namespace TheArchitectsBlueprintMod.Core.TestCases.PayloadTests
{
    /// <summary>Validates FromSparse keeps in-bounds cells and drops out-of-bounds placements.</summary>
    [TestSubject("src/tests/core/payload/test_sparse.cs")]
    internal sealed class TestFromSparseBounds
    {
        private const string CaseId = "payload_B04";

        [Boundary]
        [CaseTag("payload_B04")]
        [Scenario("FromSparse keeps in-bounds cells and drops out-of-bounds placements")]
        public IEnumerator test_drops_out_of_bounds(Player player, ITestCaseReporter reporter)
        {
            // --- Feed one in-bounds, one out-of-bounds, and one empty cell into FromSparse.

            if (!PayloadCellFixture.TryCreateStone(out PayloadCell stone, out string? cellError))
            {
                reporter.Fail(CaseId, cellError ?? "Stone cell build failed.");
                yield break;
            }

            Payload payload = Payload.FromSparse(
                [
                    new Payload.Entry(new Point(0, 0), stone),
                    new Payload.Entry(new Point(4, 0), stone),
                    new Payload.Entry(new Point(1, 1), default),
                ],
                width: 2,
                height: 2);

            Payload expected = Payload.FromSparse([new Payload.Entry(new Point(0, 0), stone)], 2, 2);
            PayloadAssert.PayloadsMatch(
                CaseId,
                reporter,
                expected,
                payload,
                new Rectangle(0, 0, 2, 2),
                "FromSparse filtering kept only the in-bounds stone cell.");
            yield break;
        }

        /// <summary>Keeps a single in-bounds stone in a 2×2 grid.</summary>
        [Positive]
        [CaseTag("payload_P13")]
        [Scenario("FromSparse keeps one in-bounds stone")]
        public IEnumerator test_keeps_in_bounds_cell(Player player, ITestCaseReporter reporter)
        {
            // --- The only entry sits at the origin of a larger grid.

            if (!PayloadCellFixture.TryCreateStone(out PayloadCell stone, out string? cellError))
            {
                reporter.Fail("payload_P13", cellError ?? "Stone cell build failed.");
                yield break;
            }

            Payload payload = Payload.FromSparse([new Payload.Entry(new Point(0, 0), stone)], 2, 2);
            if (payload.Width != 2 || payload.Height != 2 || payload.Entries.Count != 1)
            {
                reporter.Fail("payload_P13", $"Expected 2x2 with 1 entry, got {payload.Width}x{payload.Height} entries={payload.Entries.Count}.");
                yield break;
            }

            reporter.Pass("payload_P13", "FromSparse kept the in-bounds stone.");
            yield break;
        }

        /// <summary>Drops every entry when none lie inside the grid.</summary>
        [Negative]
        [CaseTag("payload_N14")]
        [Scenario("FromSparse drops entries that are all out of range")]
        public IEnumerator test_all_out_of_range_drops_cells(Player player, ITestCaseReporter reporter)
        {
            // --- A stone past the far edge must not survive the filter.

            if (!PayloadCellFixture.TryCreateStone(out PayloadCell stone, out string? cellError))
            {
                reporter.Fail("payload_N14", cellError ?? "Stone cell build failed.");
                yield break;
            }

            Payload payload = Payload.FromSparse([new Payload.Entry(new Point(5, 5), stone)], 2, 2);
            if (payload.Entries.Count != 0)
            {
                reporter.Fail("payload_N14", $"Expected no entries, got {payload.Entries.Count}.");
                yield break;
            }

            reporter.Pass("payload_N14", "Out-of-range sparse entries were dropped.");
            yield break;
        }
    }
}
#endif
