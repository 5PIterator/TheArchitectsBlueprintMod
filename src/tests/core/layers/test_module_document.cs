#if DEBUG
#nullable enable

using System.Collections;
using Terraria;
using TheArchitectsBlueprintMod.Core;

namespace TheArchitectsBlueprintMod.Core.TestCases.Layers
{
    /// <summary>Loads each 7×7 layer-module fixture and checks size plus occupied cells.</summary>
    [TestSubject]
    internal sealed class TestLayerModuleLoad
    {
        private const string CaseId = "layer_P10";

        /// <summary>Each module file opens as a defined 7×7 payload with at least one cell.</summary>
        [Positive]
        [CaseTag("layer_P10")]
        [TestPartition("block")]
        [TestPartition("wall")]
        [TestPartition("frame")]
        [TestPartition("plant")]
        [TestPartition("wire")]
        [TestPartition("fluid")]
        [TestPartition("detail")]
        [TestPartition("paint")]
        [TestPartition("tree")]
        [TestPartition("entity")]
        [TestPartition("unknown")]
        [Scenario("Each layer module loads as a defined 7x7 payload")]
        public IEnumerator test_module_document_loads(Player player, ITestCaseReporter reporter, string partitionId)
        {
            // --- Resolve the partition fixture, parse it, and require a 7×7 grid with cells.

            string caseTag = $"{CaseId}[{partitionId}]";
            if (!PayloadFixturePaths.TryGetLayerModuleFile(partitionId, out string fileName))
            {
                reporter.Fail(caseTag, $"Unknown layer-module partition '{partitionId}'.");
                yield break;
            }

            if (!TryReadModule(fileName, reporter, caseTag, out Payload payload, out _))
                yield break;

            if (payload.Width != 7 || payload.Height != 7)
            {
                reporter.Fail(caseTag, $"{fileName} is {payload.Width}x{payload.Height}; expected 7x7.");
                yield break;
            }

            if (payload.Entries.Count == 0)
            {
                reporter.Fail(caseTag, $"{fileName} loaded with no occupied cells.");
                yield break;
            }

            reporter.Pass(caseTag, $"{fileName} loaded as {payload.Width}x{payload.Height} with {payload.Entries.Count} cells.");
            yield break;
        }

        /// <summary>Reads one module fixture or fails the case.</summary>
        internal static bool TryReadModule(
            string fileName,
            ITestCaseReporter reporter,
            string caseTag,
            out Payload payload,
            out PayloadDocumentInfo info)
        {
            // --- Path resolve, then a full document parse.

            payload = Payload.Empty;
            info = default;

            if (!PayloadFixturePaths.TryResolve(fileName, out string fixturePath, out string? pathError))
            {
                reporter.Fail(caseTag, pathError ?? "Fixture path resolve failed.");
                return false;
            }

            if (!PayloadSerialization.TryReadPayloadFromFile(
                    fixturePath,
                    out payload,
                    out info,
                    out string? readError)
                || !payload.IsDefined)
            {
                reporter.Fail(caseTag, readError ?? "Fixture payload read failed.");
                return false;
            }

            return true;
        }
    }

    /// <summary>Each layer module stays inside the 7×7 fixture size.</summary>
    [TestSubject]
    internal sealed class TestLayerModuleSize
    {
        private const string CaseId = "layer_B11";

        /// <summary>Width and height are exactly the module edge, not a combined modular sheet.</summary>
        [Boundary]
        [CaseTag("layer_B11")]
        [TestPartition("block")]
        [TestPartition("wall")]
        [TestPartition("frame")]
        [TestPartition("plant")]
        [TestPartition("wire")]
        [TestPartition("fluid")]
        [TestPartition("detail")]
        [TestPartition("paint")]
        [TestPartition("tree")]
        [TestPartition("entity")]
        [TestPartition("unknown")]
        [Scenario("Each layer module is exactly 7x7")]
        public IEnumerator test_module_is_seven_by_seven(Player player, ITestCaseReporter reporter, string partitionId)
        {
            // --- The fixture contract is one 7×7 module, not the old 21×28 sheet.

            string caseTag = $"{CaseId}[{partitionId}]";
            if (!PayloadFixturePaths.TryGetLayerModuleFile(partitionId, out string fileName))
            {
                reporter.Fail(caseTag, $"Unknown layer-module partition '{partitionId}'.");
                yield break;
            }

            if (!TestLayerModuleLoad.TryReadModule(fileName, reporter, caseTag, out Payload payload, out _))
                yield break;

            if (payload.Width != 7 || payload.Height != 7)
            {
                reporter.Fail(caseTag, $"{fileName} is {payload.Width}x{payload.Height}; expected 7x7.");
                yield break;
            }

            reporter.Pass(caseTag, $"{fileName} is 7x7.");
            yield break;
        }
    }

    /// <summary>A missing layer-module file name does not resolve.</summary>
    [TestSubject]
    internal sealed class TestMissingLayerModule
    {
        private const string CaseId = "layer_N12";

        /// <summary>An unknown module file name fails path resolve.</summary>
        [Negative]
        [CaseTag("layer_N12")]
        [Scenario("A missing layer-module file is not resolved")]
        public IEnumerator test_missing_module_file_fails_resolve(Player player, ITestCaseReporter reporter)
        {
            // --- The payloads folder has no such fixture, so resolve must fail closed.

            if (PayloadFixturePaths.TryResolve("NoSuchModule.tab", out string fullPath, out string? error))
            {
                reporter.Fail(CaseId, $"Missing module resolved to {fullPath}.");
                yield break;
            }

            if (string.IsNullOrWhiteSpace(error))
            {
                reporter.Fail(CaseId, "Missing module resolve failed without an error.");
                yield break;
            }

            reporter.Pass(CaseId, "Missing layer-module file was not resolved.");
            yield break;
        }
    }

    /// <summary>EntityModule keeps chest, sign, item-frame, and mannequin sidecars.</summary>
    [TestSubject]
    internal sealed class TestEntityModuleSidecars
    {
        private const string CaseId = "layer_O13";

        /// <summary>The loaded entity module carries at least one entity sidecar.</summary>
        [Other]
        [CaseTag("layer_O13")]
        [Scenario("EntityModule loads with entity sidecars")]
        public IEnumerator test_entity_module_keeps_sidecars(Player player, ITestCaseReporter reporter)
        {
            // --- Entity paste needs the sidecar list, not only the host tiles.

            if (!TestLayerModuleLoad.TryReadModule("EntityModule.tab", reporter, CaseId, out Payload payload, out _))
                yield break;

            if (payload.Entities.Count == 0)
            {
                reporter.Fail(CaseId, "EntityModule loaded with no entity sidecars.");
                yield break;
            }

            reporter.Pass(CaseId, $"EntityModule loaded with {payload.Entities.Count} entity sidecars.");
            yield break;
        }
    }
}
#endif
