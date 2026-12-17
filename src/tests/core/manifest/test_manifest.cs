#if DEBUG
#nullable enable

using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.ManifestTests
{
    /// <summary>Material manifest built from a projection payload.</summary>
    [TestSubject]
    internal sealed class TestManifestBuild
    {
        /// <summary>A stone payload lists a stone demand.</summary>
        [Positive]
        [CaseTag("manifest_P01")]
        [Scenario("A stone projection manifest lists stone")]
        public IEnumerator test_stone_is_listed(Player player, ITestCaseReporter reporter)
        {
            // --- One stone cell is enough to demand a placeable item.

            return RunWithStone(player, reporter, "manifest_P01", (manifest, fail) =>
            {
                if (fail is not null)
                    return fail;
                for (int i = 0; i < manifest.Entries.Count; i++)
                {
                    if (manifest.Entries[i].ItemId == ItemID.StoneBlock && manifest.Entries[i].TotalCount >= 1)
                        return null;
                }

                return "Manifest did not list stone.";
            }, "Stone manifest listed stone.");
        }

        /// <summary>A one-cell stone payload is the smallest manifest that still has demand.</summary>
        [Boundary]
        [CaseTag("manifest_B02")]
        [Scenario("A one-cell stone manifest has a single demand line")]
        public IEnumerator test_one_cell_manifest(Player player, ITestCaseReporter reporter)
        {
            // --- Width and height are both 1.

            return RunWithStone(player, reporter, "manifest_B02", (manifest, fail) =>
            {
                if (fail is not null)
                    return fail;
                return manifest.Entries.Count == 1 ? null : $"Expected 1 manifest line, got {manifest.Entries.Count}.";
            }, "One-cell manifest had one line.");
        }

        /// <summary>An empty payload builds an empty manifest.</summary>
        [Negative]
        [CaseTag("manifest_N03")]
        [Scenario("An empty projection manifest is empty")]
        public IEnumerator test_empty_payload_is_empty(Player player, ITestCaseReporter reporter)
        {
            // --- Empty is a defined refusal to list materials, not a throw.

            if (!TryProjection(player, out Core.Projection? projection, out string? error) || projection is null)
            {
                reporter.Fail("manifest_N03", error ?? "Projection setup failed.", TestPhase.Setup);
                yield break;
            }

            projection.SetPayload(Payload.Empty);
            Manifest manifest = ManifestBuilder.Build(projection);
            ModContent.GetInstance<ProjectionSystem>().RemoveProjection(projection);
            ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
            if (!manifest.IsEmpty)
            {
                reporter.Fail("manifest_N03", "Empty payload produced manifest entries.");
                yield break;
            }

            reporter.Pass("manifest_N03", "Empty payload produced an empty manifest.");
            yield break;
        }

        /// <summary>Building the stone manifest twice returns the same counts.</summary>
        [Other]
        [CaseTag("manifest_O04")]
        [Scenario("Building a manifest twice matches")]
        public IEnumerator test_build_twice_matches(Player player, ITestCaseReporter reporter)
        {
            // --- The second build must not accumulate demand.

            if (!TryProjection(player, out Core.Projection? projection, out string? error) || projection is null)
            {
                reporter.Fail("manifest_O04", error ?? "Projection setup failed.", TestPhase.Setup);
                yield break;
            }

            if (!PayloadCellFixture.TryCreateStonePayload(out Payload stone, out _, out string? cellError))
            {
                reporter.Fail("manifest_O04", cellError ?? "Stone cell build failed.", TestPhase.Setup);
                ModContent.GetInstance<ProjectionSystem>().RemoveProjection(projection);
                ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
                yield break;
            }

            projection.SetPayload(stone);
            Manifest first = ManifestBuilder.Build(projection);
            Manifest second = ManifestBuilder.Build(projection);
            string? problem = null;
            if (first.Entries.Count != second.Entries.Count)
                problem = "Second manifest changed the entry count.";
            else
            {
                for (int i = 0; i < first.Entries.Count; i++)
                {
                    if (first.Entries[i].ItemId != second.Entries[i].ItemId
                        || first.Entries[i].TotalCount != second.Entries[i].TotalCount)
                    {
                        problem = "Second manifest changed a demand line.";
                        break;
                    }
                }
            }

            ModContent.GetInstance<ProjectionSystem>().RemoveProjection(projection);
            ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
            if (problem is not null)
            {
                reporter.Fail("manifest_O04", problem);
                yield break;
            }

            reporter.Pass("manifest_O04", "Manifest built twice.");
            yield break;
        }

        /// <summary>Creates a stone projection, builds a manifest, and checks it.</summary>
        private static IEnumerator RunWithStone(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            System.Func<Manifest, string?, string?> check,
            string passMessage)
        {
            // --- The projection is torn down even when the check fails.

            if (!TryProjection(player, out Core.Projection? projection, out string? error) || projection is null)
            {
                reporter.Fail(caseTag, error ?? "Projection setup failed.", TestPhase.Setup);
                yield break;
            }

            if (!PayloadCellFixture.TryCreateStonePayload(out Payload stone, out _, out string? cellError))
            {
                reporter.Fail(caseTag, cellError ?? "Stone cell build failed.", TestPhase.Setup);
                ModContent.GetInstance<ProjectionSystem>().RemoveProjection(projection);
                ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
                yield break;
            }

            projection.SetPayload(stone);
            Manifest first = ManifestBuilder.Build(projection);
            string? problem = check(first, null);

            ModContent.GetInstance<ProjectionSystem>().RemoveProjection(projection);
            ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
            if (problem is not null)
            {
                reporter.Fail(caseTag, problem);
                yield break;
            }

            reporter.Pass(caseTag, passMessage);
            yield break;
        }

        /// <summary>Creates an empty 1×1 projection at the chamber projection origin.</summary>
        private static bool TryProjection(Player player, out Core.Projection? projection, out string? error)
        {
            // --- copyWorldPayload is off so the cell comes from SetPayload.

            projection = null;
            error = null;
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, origin, origin);
            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is not { IsDefined: true })
            {
                error = "Selection was not defined.";
                return false;
            }

            projection = ModContent.GetInstance<ProjectionSystem>().NewProjection(player, selection, copyWorldPayload: false);
            if (projection is null)
            {
                error = "NewProjection failed.";
                selectionSystem.ClearSelection(player);
                return false;
            }

            return true;
        }
    }
}
#endif
