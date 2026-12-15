#if DEBUG
#nullable enable

using System.Collections;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core;

namespace TheArchitectsBlueprintMod.Core.TestCases.PayloadTests
{
    /// <summary>Validate-only prepare keeps a stone payload and reports unresolvable tiles as incompatible.</summary>
    [TestSubject("src/tests/core/payload/test_compatibility.cs")]
    internal sealed class TestValidateOnly
    {
        private const string CaseId = "payload_P05";

        [Positive]
        [CaseTag("payload_P05")]
        [Scenario("Validate-only reports clean stone and flags an unresolvable tile")]
        public IEnumerator test_validate_only(Player player, ITestCaseReporter reporter)
        {
            // --- Check identity + clean report for stone, then a positive incompatible count for a bad cell.

            if (!PayloadCellFixture.TryCreateStonePayload(out Payload stonePayload, out _, out string? cellError))
            {
                reporter.Fail(CaseId, cellError ?? "Stone cell build failed.");
                yield break;
            }

            Payload stoneResult = PayloadCompatibility.Prepare(
                stonePayload,
                PayloadPrepareMode.ValidateOnly,
                metadataModsLoaded: null,
                out PayloadCompatibilityReport stoneReport);

            if (!ReferenceEquals(stonePayload, stoneResult))
            {
                reporter.Fail(CaseId, "Validate-only prepare should return the same payload instance.");
                yield break;
            }

            if (stoneReport.TotalNonEmptyCells != 1 || stoneReport.IncompatibleCells != 0)
            {
                reporter.Fail(
                    CaseId,
                    $"Unexpected stone report: total={stoneReport.TotalNonEmptyCells}, incompatible={stoneReport.IncompatibleCells}.");
                yield break;
            }

            PayloadCell bad = PayloadCellFixture.CreateUnresolvableTileCell();
            Payload badPayload = Payload.FromSparse([new Payload.Entry(new Point(0, 0), bad)], 1, 1);
            PayloadCompatibility.Prepare(
                badPayload,
                PayloadPrepareMode.ValidateOnly,
                metadataModsLoaded: null,
                out PayloadCompatibilityReport badReport);

            if (badReport.TotalNonEmptyCells != 1 || badReport.IncompatibleCells != 1)
            {
                reporter.Fail(
                    CaseId,
                    $"Unexpected bad-cell report: total={badReport.TotalNonEmptyCells}, incompatible={badReport.IncompatibleCells}.");
                yield break;
            }

            reporter.Pass(CaseId, "Validate-only reports clean stone and one incompatible unresolvable tile.");
            yield break;
        }
    }

    /// <summary>SkipIncompatible remaps an unresolvable tile and keeps the stone cell.</summary>
    [TestSubject("src/tests/core/payload/test_compatibility.cs")]
    internal sealed class TestSkipIncompatible
    {
        private const string CaseId = "payload_P06";

        [Positive]
        [CaseTag("payload_P06")]
        [Scenario("SkipIncompatible keeps stone and remaps an unresolvable tile")]
        public IEnumerator test_skip_incompatible(Player player, ITestCaseReporter reporter)
        {
            // --- Mix stone + bad cell, prepare with SkipIncompatible, assert report and sanitization.

            if (!PayloadCellFixture.TryCreateStone(out PayloadCell stone, out string? cellError))
            {
                reporter.Fail(CaseId, cellError ?? "Stone cell build failed.");
                yield break;
            }

            PayloadCell bad = PayloadCellFixture.CreateUnresolvableTileCell();
            Payload source = Payload.FromSparse(
                [
                    new Payload.Entry(new Point(0, 0), stone),
                    new Payload.Entry(new Point(1, 0), bad),
                ],
                width: 2,
                height: 1);

            Payload result = PayloadCompatibility.Prepare(
                source,
                PayloadPrepareMode.SkipIncompatible,
                metadataModsLoaded: null,
                out PayloadCompatibilityReport report);

            if (report.TotalNonEmptyCells != 2 || report.IncompatibleCells != 1)
            {
                reporter.Fail(
                    CaseId,
                    $"Unexpected report: total={report.TotalNonEmptyCells}, incompatible={report.IncompatibleCells}.");
                yield break;
            }

            if (!result.TryGetCell(new Point(0, 0), out PayloadCell kept) || kept.Block.Type != stone.Block.Type)
            {
                reporter.Fail(CaseId, "Stone cell was not preserved.");
                yield break;
            }

            if (!result.TryGetCell(new Point(1, 0), out PayloadCell remapped) || !PayloadCompatibility.IsCellCompatible(remapped))
            {
                reporter.Fail(CaseId, "Unresolvable cell was not remapped to a compatible placeholder.");
                yield break;
            }

            if (remapped.Block.Type == bad.Block.Type)
            {
                reporter.Fail(CaseId, "Unresolvable tile type was not changed.");
                yield break;
            }

            reporter.Pass(CaseId, "SkipIncompatible kept stone and remapped the unresolvable tile.");
            yield break;
        }
    }

    /// <summary>ComputeMissingMods and ValidateOnly report missing-mod metadata correctly.</summary>
    [TestSubject("src/tests/core/payload/test_compatibility.cs")]
    internal sealed class TestMissingMods
    {
        private const string CaseId = "payload_N08";

        [Negative]
        [CaseTag("payload_N08")]
        [Scenario("ComputeMissingMods flags unknown mods; ValidateOnly surfaces MissingModsFromMetadata")]
        public IEnumerator test_missing_mods(Player player, ITestCaseReporter reporter)
        {
            // --- Fake missing mod must appear; this mod's name must not; Prepare mirrors the list.

            const string fakeModName = "TAB_CaseFakeMissingMod_DoNotLoad";

            string? thisModName = null;
            try
            {
                thisModName = ModContent.GetInstance<global::TheArchitectsBlueprintMod.TheArchitectsBlueprintMod>().Name;
            }
            catch
            {
                // Fall through; still validate the fake-mod path.
            }

            IReadOnlyList<string> probeList = string.IsNullOrEmpty(thisModName)
                ? [fakeModName]
                : [fakeModName, thisModName];

            IReadOnlyList<string> missing = PayloadCompatibility.ComputeMissingMods(probeList);
            if (!ContainsOrdinalIgnoreCase(missing, fakeModName))
            {
                reporter.Fail(CaseId, $"Expected ComputeMissingMods to flag '{fakeModName}'.");
                yield break;
            }

            if (!string.IsNullOrEmpty(thisModName) && ContainsOrdinalIgnoreCase(missing, thisModName))
            {
                reporter.Fail(CaseId, $"ComputeMissingMods incorrectly flagged loaded mod '{thisModName}'.");
                yield break;
            }

            if (!PayloadCellFixture.TryCreateStonePayload(out Payload stonePayload, out _, out string? cellError))
            {
                reporter.Fail(CaseId, cellError ?? "Stone cell build failed.");
                yield break;
            }

            PayloadCompatibility.Prepare(
                stonePayload,
                PayloadPrepareMode.ValidateOnly,
                metadataModsLoaded: probeList,
                out PayloadCompatibilityReport report);

            if (!ContainsOrdinalIgnoreCase(report.MissingModsFromMetadata, fakeModName))
            {
                reporter.Fail(
                    CaseId,
                    $"ValidateOnly report missing mods did not include '{fakeModName}'.");
                yield break;
            }

            if (!string.IsNullOrEmpty(thisModName)
                && ContainsOrdinalIgnoreCase(report.MissingModsFromMetadata, thisModName))
            {
                reporter.Fail(
                    CaseId,
                    $"ValidateOnly report incorrectly listed loaded mod '{thisModName}' as missing.");
                yield break;
            }

            if (report.IncompatibleCells != 0)
            {
                reporter.Fail(
                    CaseId,
                    $"Stone ValidateOnly should have 0 incompatible cells, got {report.IncompatibleCells}.");
                yield break;
            }

            reporter.Pass(
                CaseId,
                "ComputeMissingMods and ValidateOnly report flag unknown mods only.");
            yield break;
        }

        private static bool ContainsOrdinalIgnoreCase(IReadOnlyList<string> values, string needle)
        {
            // --- Linear scan with case-insensitive ordinal compare.
            for (int i = 0; i < values.Count; i++)
            {
                if (string.Equals(values[i], needle, System.StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }
    }
}
#endif
