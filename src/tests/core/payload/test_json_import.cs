#if DEBUG
#nullable enable

using System;
using System.Collections;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria;
using TheArchitectsBlueprintMod.Core;

namespace TheArchitectsBlueprintMod.Core.TestCases.PayloadTests
{
    /// <summary>Imports mirror and legacy JSON payloads and diffs the resulting cells.</summary>
    [TestSubject("src/tests/core/payload/test_json_import.cs")]
    internal sealed class TestMirrorAndLegacyImport
    {
        private const string CaseId = "payload_P03";

        [Positive]
        [CaseTag("payload_P03")]
        [Scenario("Mirror and legacy sparse JSON import with cell equality")]
        public IEnumerator test_mirror_and_legacy_match(Player player, ITestCaseReporter reporter)
        {
            // --- Import mirror then legacy fixtures; require isLegacy flags and matching stone cells.

            if (!PayloadCellFixture.TryCreateStone(out PayloadCell stone, out string? cellError))
            {
                reporter.Fail(CaseId, cellError ?? "Stone cell build failed.");
                yield break;
            }

            if (!TryImport(
                    PayloadJsonFixture.MirrorDocumentJson,
                    expectLegacy: false,
                    expectWidth: 1,
                    expectHeight: 1,
                    out Payload mirror,
                    out string? mirrorError))
            {
                reporter.Fail(CaseId, $"Mirror import failed: {mirrorError}");
                yield break;
            }

            Payload mirrorExpected = Payload.FromSparse([new Payload.Entry(new Point(0, 0), stone)], 1, 1);
            if (!PayloadAssert.TryMatch(CaseId, reporter, mirrorExpected, mirror, new Rectangle(0, 0, 1, 1)))
                yield break;

            if (!TryImport(
                    PayloadJsonFixture.LegacySparseJson,
                    expectLegacy: true,
                    expectWidth: 2,
                    expectHeight: 1,
                    out Payload legacy,
                    out string? legacyError))
            {
                reporter.Fail(CaseId, $"Legacy import failed: {legacyError}");
                yield break;
            }

            Payload legacyExpected = Payload.FromSparse(
                [
                    new Payload.Entry(new Point(0, 0), stone),
                    new Payload.Entry(new Point(1, 0), stone),
                ],
                2,
                1);

            if (!PayloadAssert.TryMatch(CaseId, reporter, legacyExpected, legacy, new Rectangle(0, 0, 2, 1)))
                yield break;

            reporter.Pass(CaseId, "Mirror and legacy JSON imports matched their stone cells.");
            yield break;
        }

        /// <summary>Rejects JSON that is not a document.</summary>
        [Negative]
        [CaseTag("payload_N12")]
        [Scenario("Malformed JSON is rejected")]
        public IEnumerator test_malformed_json_rejected(Player player, ITestCaseReporter reporter)
        {
            // --- A truncated object cannot import.

            if (PayloadJsonImport.TryImport("{", out _, out _, out _, out string? error))
            {
                reporter.Fail("payload_N12", "Malformed JSON was accepted.");
                yield break;
            }

            reporter.Pass("payload_N12", error ?? "Malformed JSON was rejected.");
            yield break;
        }

        private static bool TryImport(
            string json,
            bool expectLegacy,
            int expectWidth,
            int expectHeight,
            out Payload payload,
            out string? error)
        {
            // --- Parse, then check legacy flag, defined state, and declared dimensions.
            payload = Payload.Empty;
            error = null;
            bool ok = PayloadJsonImport.TryImport(json, out payload, out PayloadDocumentInfo info, out bool isLegacy, out error);
            if (!ok)
                return false;
            if (isLegacy != expectLegacy)
            {
                error = $"Expected isLegacy={expectLegacy}, got {isLegacy}.";
                return false;
            }
            if (!payload.IsDefined)
            {
                error = "Payload was not defined after import.";
                return false;
            }
            if (info.Width != expectWidth || info.Height != expectHeight)
            {
                error = $"Expected {expectWidth}x{expectHeight}, got {info.Width}x{info.Height}.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(info.ProjectName))
            {
                error = "Project name missing from document info.";
                return false;
            }

            return true;
        }
    }

    /// <summary>Reads mirror list metadata, including a thumbnail, without the payload cells.</summary>
    [TestSubject("src/tests/core/payload/test_json_import.cs")]
    internal sealed class TestJsonHeaderThumbnail
    {
        private const string CaseId = "payload_P17";

        /// <summary>Peek returns dimensions and thumbnail bytes while import still matches the cell.</summary>
        [Other]
        [CaseTag("payload_P17")]
        [Scenario("Mirror JSON peek reads the metadata thumbnail without the payload cells")]
        public IEnumerator test_header_thumbnail_round_trip(Player player, ITestCaseReporter reporter)
        {
            // --- Export a stone document with a known PNG, then peek a second document whose payload is not JSON.
            if (!PayloadCellFixture.TryCreateStonePayload(out Payload source, out PayloadCell stone, out string? cellError))
            {
                reporter.Fail(CaseId, cellError ?? "Stone payload build failed.");
                yield break;
            }

            byte[] png = [137, 80, 78, 71, 1, 2, 3, 4];
            var meta = new PayloadExportMetadata(
                "ThumbProject",
                "Tester",
                "2026-01-01T00:00:00.0000000Z",
                "0.0.0-test",
                "0.0.0.0",
                null,
                png);
            using var stream = new MemoryStream();
            PayloadTagIO.WriteJsonDocument(stream, source, meta);
            string exported = Encoding.UTF8.GetString(stream.ToArray());
            if (!PayloadJsonImport.TryPeekDocumentInfo(exported, out PayloadDocumentInfo peeked, out bool peekLegacy, out string? peekError))
            {
                reporter.Fail(CaseId, peekError ?? "Exported document peek failed.");
                yield break;
            }

            if (peekLegacy || peeked.Width != 1 || peeked.Height != 1 || !BytesEqual(peeked.ThumbnailPng, png))
            {
                reporter.Fail(CaseId, $"Peek metadata was {peeked.Width}x{peeked.Height}, legacy={peekLegacy}.");
                yield break;
            }

            if (!PayloadJsonImport.TryImport(exported, out Payload imported, out PayloadDocumentInfo importedInfo, out bool importedLegacy, out string? importError)
                || importedLegacy
                || !BytesEqual(importedInfo.ThumbnailPng, png))
            {
                reporter.Fail(CaseId, importError ?? "Exported document import did not keep the thumbnail.");
                yield break;
            }

            Payload expected = Payload.FromSparse([new Payload.Entry(new Point(0, 0), stone)], 1, 1);
            if (!PayloadAssert.TryMatch(CaseId, reporter, expected, imported, new Rectangle(0, 0, 1, 1)))
                yield break;

            string encoded = NbtTagValues.ToJson(png).ToString(Newtonsoft.Json.Formatting.None);
            string brokenPayload = $$"""
                {
                  "format": "{{PayloadTagIO.FormatId}}",
                  "schemaVersion": {{PayloadTagIO.SchemaVersion}},
                  "metadata": {
                    "projectName": "PeekOnly",
                    "width": 4,
                    "height": 5,
                    "thumbnailPng": {{encoded}}
                  },
                  "payload": NOT_JSON
                }
                """;
            if (!PayloadJsonImport.TryPeekDocumentInfo(brokenPayload, out PayloadDocumentInfo header, out bool headerLegacy, out string? headerError)
                || headerLegacy
                || header.Width != 4
                || header.Height != 5
                || header.ProjectName != "PeekOnly"
                || !BytesEqual(header.ThumbnailPng, png))
            {
                reporter.Fail(CaseId, headerError ?? "Header peek read past metadata or dropped the thumbnail.");
                yield break;
            }

            reporter.Pass(CaseId, "Mirror peek returned the metadata thumbnail without reading payload cells.");
            yield break;
        }

        /// <summary>True when both buffers contain the same bytes.</summary>
        private static bool BytesEqual(byte[]? actual, byte[] expected)
        {
            // --- Treat a missing buffer as different, then compare each byte.
            if (actual is null || actual.Length != expected.Length)
                return false;

            for (int i = 0; i < expected.Length; i++)
            {
                if (actual[i] != expected[i])
                    return false;
            }

            return true;
        }
    }
}
#endif
