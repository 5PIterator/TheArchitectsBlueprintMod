#if DEBUG
#nullable enable

using System;
using System.Collections;
using System.IO;
using Terraria.ModLoader.IO;
using Terraria;
using TheArchitectsBlueprintMod.Core;

namespace TheArchitectsBlueprintMod.Core.TestCases.PayloadTests
{
    /// <summary>Opens the massive modded fixture and asserts document metadata (and cells when schema-valid).</summary>
    [TestSubject]
    internal sealed class TestMassiveModdedLoad
    {
        private const string FixtureFileName = "SS_MassiveModded.tab";

        private const string CaseId = "payload_O07";

        [Other]
        [CaseTag("payload_O07")]
        [Scenario("Loads SS_MassiveModded.tab metadata and cells when style-valid")]
        public IEnumerator test_modded_document_loads(Player player, ITestCaseReporter reporter)
        {
            // --- Resolve path, require DocumentInfo, then prefer a full cell payload when the fixture has style.

            if (!PayloadFixturePaths.TryResolve(FixtureFileName, out string fixturePath, out string? pathError))
            {
                reporter.Fail(CaseId, pathError ?? "Fixture path resolve failed.");
                yield break;
            }

            PayloadDocumentInfo info;
            using (FileStream stream = File.OpenRead(fixturePath))
            {
                if (!PayloadTagIO.TryReadDocumentInfo(stream, out info, out string? infoError))
                {
                    reporter.Fail(CaseId, infoError ?? "Fixture document info read failed.");
                    yield break;
                }
            }

            if (info.Width <= 0 || info.Height <= 0)
            {
                reporter.Fail(CaseId, $"Modded fixture DocumentInfo has invalid size {info.Width}x{info.Height}.");
                yield break;
            }

            if (PayloadSerialization.TryReadPayloadFromFile(
                    fixturePath,
                    out Payload payload,
                    out PayloadDocumentInfo fullInfo,
                    out string? readError)
                && payload.IsDefined)
            {
                reporter.Pass(
                    CaseId,
                    $"Loaded {FixtureFileName} ({payload.Width}x{payload.Height}, sparse={payload.Entries.Count}, project={fullInfo.ProjectName}).");
                yield break;
            }

            // Pre-style fixtures still validate as documents; cell bodies need a re-export with style.
            bool styleGap = readError is not null
                && readError.Contains("tile cells require style", StringComparison.Ordinal);
            if (styleGap)
            {
                reporter.Info(
                    $"{CaseId}: full cell load blocked ({readError}); DocumentInfo OK ({info.Width}x{info.Height}, project={info.ProjectName}).");
                reporter.Pass(
                    CaseId,
                    $"Document metadata loaded for {FixtureFileName} ({info.Width}x{info.Height}); re-export with style for full cell parse.");
                yield break;
            }

            reporter.Fail(CaseId, readError ?? "Fixture payload read failed.");
            yield break;
        }
    }

    /// <summary>Loads, clones, and exports the massive fixture around the 548×339 scale band.</summary>
    [TestSubject]
    internal sealed class TestMassivePayloadExport
    {
        private const string FixtureFileName = "SS_MassiveModded.tab";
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

            PayloadExportMetadata meta = PayloadTagIO.CreateExportMetadata("CaseMassiveExport", player.name);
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
