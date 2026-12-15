#if DEBUG
#nullable enable

using System.Collections;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader.IO;
using TheArchitectsBlueprintMod.Core;

namespace TheArchitectsBlueprintMod.Core.TestCases.PayloadTests
{
    /// <summary>Writes and reads a one-cell TagIO payload document.</summary>
    [TestSubject("src/tests/core/payload/test_document.cs")]
    internal sealed class TestTagRoundTrip
    {
        private const string CaseId = "payload_P01";

        [Other]
        [CaseTag("payload_P01")]
        [Scenario("TagIO BuildDocument / TryReadDocument roundtrip of a stone cell")]
        public IEnumerator test_tag_round_trip(Player player, ITestCaseReporter reporter)
        {
            // --- Build a stone payload, serialize to TagCompound, read back, and diff the cell.

            if (!PayloadCellFixture.TryCreateStonePayload(out Payload source, out _, out string? cellError))
            {
                reporter.Fail(CaseId, cellError ?? "Stone cell build failed.");
                yield break;
            }

            var meta = new PayloadExportMetadata("TagProject", "Tester", "2026-01-01T00:00:00.0000000Z", "0.0.0-test", "0.0.0.0", null);
            var root = PayloadTagIO.BuildDocument(source, meta);
            if (!PayloadTagIO.TryReadDocument(root, out Payload actual, out PayloadDocumentInfo info, out string? error))
            {
                reporter.Fail(CaseId, error ?? "TryReadDocument failed.");
                yield break;
            }

            if (info.Width != 1 || info.Height != 1 || info.ProjectName != "TagProject")
            {
                reporter.Fail(CaseId, $"Unexpected metadata {info.ProjectName} {info.Width}x{info.Height}.");
                yield break;
            }

            PayloadAssert.PayloadsMatch(
                CaseId,
                reporter,
                source,
                actual,
                new Rectangle(0, 0, 1, 1),
                "TagIO document roundtrip matched the stone cell.");
            yield break;
        }

        /// <summary>Rejects a tag compound that has no payload document root.</summary>
        [Negative]
        [CaseTag("payload_N10")]
        [Scenario("A tag document without a payload root is rejected")]
        public IEnumerator test_malformed_tag_rejected(Player player, ITestCaseReporter reporter)
        {
            // --- An empty compound is not a schema document.

            if (PayloadTagIO.TryReadDocument(new TagCompound(), out _, out _, out string? error))
            {
                reporter.Fail("payload_N10", "Empty tag document was accepted.");
                yield break;
            }

            reporter.Pass("payload_N10", error ?? "Empty tag document was rejected.");
            yield break;
        }
    }

    /// <summary>Writes and reads a compressed TagIO stream including metadata and the cell.</summary>
    [TestSubject("src/tests/core/payload/test_document.cs")]
    internal sealed class TestStreamRoundTrip
    {
        private const string CaseId = "payload_P02";

        [Other]
        [CaseTag("payload_P02")]
        [Scenario("WriteDocument / TryReadDocument memory-stream roundtrip")]
        public IEnumerator test_stream_round_trip(Player player, ITestCaseReporter reporter)
        {
            // --- WriteDocument to a MemoryStream, rewind, read, then diff the payload.

            if (!PayloadCellFixture.TryCreateStonePayload(out Payload source, out _, out string? cellError))
            {
                reporter.Fail(CaseId, cellError ?? "Stone cell build failed.");
                yield break;
            }

            var meta = new PayloadExportMetadata("StreamProject", "Tester", "2026-01-01T00:00:00.0000000Z", "0.0.0-test", "0.0.0.0", null);
            using var stream = new MemoryStream();
            PayloadTagIO.WriteDocument(stream, source, meta);
            stream.Position = 0;

            if (!PayloadTagIO.TryReadDocument(stream, out Payload actual, out PayloadDocumentInfo info, out string? error))
            {
                reporter.Fail(CaseId, error ?? "TryReadDocument failed.");
                yield break;
            }

            if (info.ProjectName != "StreamProject" || info.PlayerName != "Tester")
            {
                reporter.Fail(CaseId, "Stream roundtrip metadata mismatch.");
                yield break;
            }

            PayloadAssert.PayloadsMatch(
                CaseId,
                reporter,
                source,
                actual,
                new Rectangle(0, 0, 1, 1),
                "TagIO stream roundtrip matched metadata and cell.");
            yield break;
        }

        /// <summary>Rejects a stream that contains no document bytes.</summary>
        [Negative]
        [CaseTag("payload_N11")]
        [Scenario("An empty payload stream is rejected")]
        public IEnumerator test_empty_stream_rejected(Player player, ITestCaseReporter reporter)
        {
            // --- TryReadDocument must fail closed on a zero-length stream.

            using var stream = new MemoryStream();
            if (PayloadTagIO.TryReadDocument(stream, out _, out _, out string? error))
            {
                reporter.Fail("payload_N11", "Empty stream was accepted.");
                yield break;
            }

            reporter.Pass("payload_N11", error ?? "Empty stream was rejected.");
            yield break;
        }
    }

    /// <summary>Rejects tile cells that were saved without a place-style key.</summary>
    [TestSubject("src/tests/core/payload/test_document.cs")]
    internal sealed class TestMissingTileStyle
    {
        /// <summary>Names the cell, tile, and outdated-export cause when style is omitted.</summary>
        [Negative]
        [CaseTag("payload_N15")]
        [Scenario("A tile cell without style names the cell and the outdated-export cause")]
        public IEnumerator test_missing_style_names_cause(Player player, ITestCaseReporter reporter)
        {
            // --- Export a stone cell, drop its style key, and require the diagnostic text.

            const string CaseId = "payload_N15";
            if (!TryStoneDocument(x: 0, y: 0, dropTileName: false, out TagCompound root, out string tileName, out string? setupError))
            {
                reporter.Fail(CaseId, setupError ?? "Could not build a style-less stone document.");
                yield break;
            }

            if (PayloadTagIO.TryReadDocument(root, out _, out _, out string? error))
            {
                reporter.Fail(CaseId, "Tile cell without style was accepted.");
                yield break;
            }

            if (error is null
                || !error.Contains($"Payload cell (0,0) '{tileName}'")
                || !error.Contains("tile cells require style")
                || !error.Contains("exported before place style was stored")
                || !error.Contains("Saved by mod 0.1.0.")
                || !error.Contains("Re-export the structure with the current mod."))
            {
                reporter.Fail(CaseId, error ?? "Missing-style read returned no error.");
                yield break;
            }

            reporter.Pass(CaseId, error);
            yield break;
        }

        /// <summary>Still names coordinates when the body has only the HasTile flag.</summary>
        [Negative]
        [CaseTag("payload_N16")]
        [Scenario("A HasTile cell without a tile name or style still names its coordinates")]
        public IEnumerator test_flag_only_cell_names_coordinates(Player player, ITestCaseReporter reporter)
        {
            // --- Strip the tile name as well as style so the message cannot lean on a FullName.

            const string CaseId = "payload_N16";
            if (!TryStoneDocument(x: 2, y: 5, dropTileName: true, out TagCompound root, out _, out string? setupError))
            {
                reporter.Fail(CaseId, setupError ?? "Could not build a flag-only document.");
                yield break;
            }

            if (PayloadTagIO.TryReadDocument(root, out _, out _, out string? error))
            {
                reporter.Fail(CaseId, "HasTile cell without style was accepted.");
                yield break;
            }

            if (error is null
                || !error.Contains("Payload cell (2,5):")
                || error.Contains("Payload cell (2,5) '")
                || !error.Contains("exported before place style was stored"))
            {
                reporter.Fail(CaseId, error ?? "Flag-only read returned no error.");
                yield break;
            }

            reporter.Pass(CaseId, error);
            yield break;
        }

        /// <summary>Accepts a wall cell that has no style key.</summary>
        [Positive]
        [CaseTag("payload_P14")]
        [Scenario("A wall-only cell without style still loads")]
        public IEnumerator test_wall_without_style_loads(Player player, ITestCaseReporter reporter)
        {
            // --- Style is required only for tile cells; a wall body must still parse.

            const string CaseId = "payload_P14";
            var root = new TagCompound
            {
                ["format"] = PayloadTagIO.FormatId,
                ["schemaVersion"] = PayloadTagIO.SchemaVersion,
                ["metadata"] = new TagCompound
                {
                    ["width"] = 1,
                    ["height"] = 1,
                    ["modVersion"] = "0.1.0",
                },
                ["payload"] = new List<TagCompound>
                {
                    new()
                    {
                        ["x"] = 0,
                        ["y"] = 0,
                        ["c"] = new TagCompound { ["wall"] = "Wall_1" },
                    },
                },
            };

            if (!PayloadTagIO.TryReadDocument(root, out Payload payload, out _, out string? error) || !payload.IsDefined)
            {
                reporter.Fail(CaseId, error ?? "Wall cell without style was rejected.");
                yield break;
            }

            if (payload.Entries.Count != 1)
            {
                reporter.Fail(CaseId, $"Expected one wall cell, got {payload.Entries.Count}.");
                yield break;
            }

            reporter.Pass(CaseId, "Wall cell without style loaded.");
            yield break;
        }

        /// <summary>Builds a stone document and removes the style key from its only cell.</summary>
        private static bool TryStoneDocument(
            int x,
            int y,
            bool dropTileName,
            out TagCompound root,
            out string tileName,
            out string? error)
        {
            // --- Round-trip a stone cell through BuildDocument, then delete style (and the tile name when asked).

            root = new TagCompound();
            tileName = string.Empty;
            error = null;
            if (!PayloadCellFixture.TryCreateStonePayload(out Payload source, out _, out string? cellError))
            {
                error = cellError ?? "Stone cell build failed.";
                return false;
            }

            var meta = new PayloadExportMetadata("StyleGap", "Tester", "2026-01-01T00:00:00.0000000Z", "0.1.0", "0.0.0.0", null);
            root = PayloadTagIO.BuildDocument(source, meta);
            IList<TagCompound> cells = root.GetList<TagCompound>("payload");
            if (cells.Count != 1 || cells[0]["c"] is not TagCompound body)
            {
                error = "Stone document did not contain one cell body.";
                return false;
            }

            if (body.ContainsKey("tile") && body["tile"] is string name)
                tileName = name;

            body.Remove("style");
            if (dropTileName)
            {
                body.Remove("tile");
                if (!body.ContainsKey("flags"))
                {
                    error = "Stone body had no HasTile flags after the tile name was removed.";
                    return false;
                }
            }
            else if (tileName.Length == 0)
            {
                error = "Stone body had no tile name.";
                return false;
            }

            cells[0]["x"] = x;
            cells[0]["y"] = y;
            return true;
        }
    }
}
#endif
