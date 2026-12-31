#if DEBUG
#nullable enable

using System.Collections;
using System.IO;
using Terraria;
using TheArchitectsBlueprintMod.Core;

namespace TheArchitectsBlueprintMod.Core.TestCases.PayloadTests
{
    /// <summary>Opens the massive modded fixture and asserts document metadata (and cells when schema-valid).</summary>
    [TestSubject]
    internal sealed class TestMassiveModdedLoad
    {
        private const string FixtureFileName = "SS_MassiveModded.tab.json";

        private const string CaseId = "payload_O07";

        [Other]
        [CaseTag("payload_O07")]
        [Scenario("Loads SS_MassiveModded.tab.json metadata and cells")]
        public IEnumerator test_modded_document_loads(Player player, ITestCaseReporter reporter)
        {
            // --- Resolve the style-complete JSON fixture and require a full cell parse.

            if (!PayloadFixturePaths.TryResolve(FixtureFileName, out string fixturePath, out string? pathError))
            {
                reporter.Fail(CaseId, pathError ?? "Fixture path resolve failed.");
                yield break;
            }

            if (!PayloadSerialization.TryReadPayloadFromFile(
                    fixturePath,
                    out Payload payload,
                    out PayloadDocumentInfo info,
                    out string? readError)
                || !payload.IsDefined)
            {
                reporter.Fail(CaseId, readError ?? "Fixture payload read failed.");
                yield break;
            }

            if (payload.Width <= 0 || payload.Height <= 0)
            {
                reporter.Fail(CaseId, $"Modded fixture has invalid size {payload.Width}x{payload.Height}.");
                yield break;
            }

            reporter.Pass(
                CaseId,
                $"Loaded {FixtureFileName} ({payload.Width}x{payload.Height}, sparse={payload.Entries.Count}, project={info.ProjectName}).");
            yield break;
        }
    }

    /// <summary>Loads, clones, and exports the massive fixture around the 548×339 scale band.</summary>
    [TestSubject]
    internal sealed class TestMassivePayloadExport
    {
        private const string FixtureFileName = "SS_MassiveModded.tab.json";
        private const string CaseId = "payload_B21";

        [Boundary]
        [CaseTag("payload_B21")]
        [Scenario("Massive payload clone and export keep the source size")]
        public IEnumerator test_massive_clone_and_export(Player player, ITestCaseReporter reporter)
        {
            // --- Load the massive fixture, clone it, write a TagIO document, and read the size back.

            if (!PayloadFixturePaths.TryResolve(FixtureFileName, out string fixturePath, out string? pathError))
            {
                reporter.Fail(CaseId, pathError ?? "Fixture path resolve failed.");
                yield break;
            }

            if (!PayloadSerialization.TryReadPayloadFromFile(
                    fixturePath,
                    out Payload source,
                    out _,
                    out string? readError)
                || !source.IsDefined)
            {
                reporter.Fail(CaseId, readError ?? "Massive fixture payload read failed.");
                yield break;
            }

            if (source.Width < 500 || source.Height < 300)
            {
                reporter.Fail(CaseId, $"Massive fixture is {source.Width}x{source.Height}; expected at least 500x300.");
                yield break;
            }

            Payload clone = Payload.FromClone(source);
            if (clone.Width != source.Width || clone.Height != source.Height)
            {
                reporter.Fail(CaseId, $"Clone size {clone.Width}x{clone.Height} drifted from {source.Width}x{source.Height}.");
                yield break;
            }

            PayloadExportMetadata meta = PayloadTagIO.CreateExportMetadata("CaseMassiveExport", player.name, clone);
            using var stream = new MemoryStream();
            PayloadTagIO.WriteDocument(stream, clone, meta);
            stream.Position = 0;
            if (!PayloadTagIO.TryReadDocument(stream, out Payload exported, out PayloadDocumentInfo info, out string? exportError)
                || !exported.IsDefined)
            {
                reporter.Fail(CaseId, exportError ?? "Massive export roundtrip failed.");
                yield break;
            }

            if (exported.Width != source.Width || exported.Height != source.Height || info.Width != source.Width)
            {
                reporter.Fail(
                    CaseId,
                    $"Export size {exported.Width}x{exported.Height} drifted from {source.Width}x{source.Height}.");
                yield break;
            }

            reporter.Pass(CaseId, $"Massive payload {source.Width}x{source.Height} cloned and exported.");
            yield break;
        }
    }
}
#endif
