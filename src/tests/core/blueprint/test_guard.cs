#if DEBUG
#nullable enable

using System;
using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.BlueprintTests
{
    /// <summary>Reach and world-edge classification for included blueprint cells.</summary>
    [TestSubject("src/tests/core/blueprint/test_guard.cs")]
    internal sealed class TestGuardReach
    {
        /// <summary>A tile under the player is not protected when reach is enabled.</summary>
        [Positive]
        [CaseTag("blueprint_P01")]
        [Scenario("An in-reach tile is not protected")]
        public IEnumerator test_in_reach_unprotected(Player player, ITestCaseReporter reporter)
        {
            // --- The pinned CHM tile is distance 0 once the player stands on it.

            Point tile = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            return StandOnOrigin(player, RunAt(player, reporter, "blueprint_P01", tile, 16, expectFailure: null, expectProtected: false,
                "In-reach tile was not protected."));
        }

        /// <summary>A tile at exactly the policy distance is still inside reach.</summary>
        [Boundary]
        [CaseTag("blueprint_B02")]
        [Scenario("A tile at the exact reach cap is not protected")]
        public IEnumerator test_exact_reach_unprotected(Player player, ITestCaseReporter reporter)
        {
            // --- Chebyshev distance from the CHM tile equal to the cap is the last allowed tile.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            if (!TryOffset(origin, 16, out Point tile))
                return MissingTile(reporter, "blueprint_B02", "No in-world tile at reach 16.");

            return StandOnOrigin(player, RunAt(player, reporter, "blueprint_B02", tile, 16, expectFailure: null, expectProtected: false,
                "Exact-reach tile was not protected."));
        }

        /// <summary>Coordinates outside the world are refused before reach is considered.</summary>
        [Negative]
        [CaseTag("blueprint_N03")]
        [Scenario("A tile outside the world is refused")]
        public IEnumerator test_out_of_world(Player player, ITestCaseReporter reporter)
        {
            // --- Negative coordinates are never in the world.

            BlueprintGuardFailure failure = BlueprintGuard.ClassifyWorldTile(player, -1, -1);
            if (failure != BlueprintGuardFailure.OutOfWorld)
            {
                reporter.Fail("blueprint_N03", $"Expected OutOfWorld, got {failure}.");
                yield break;
            }

            reporter.Pass("blueprint_N03", "Out-of-world tile was refused.");
            yield break;
        }

        /// <summary>A tile one past the cap is protected and reported as out of range.</summary>
        [Negative]
        [CaseTag("blueprint_N04")]
        [Scenario("A tile one past reach is refused")]
        public IEnumerator test_out_of_reach(Player player, ITestCaseReporter reporter)
        {
            // --- 17 from the CHM tile against a cap of 16 is the first refused distance.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            if (!TryOffset(origin, 17, out Point tile))
                return MissingTile(reporter, "blueprint_N04", "No in-world tile at reach 17.");

            return StandOnOrigin(player, RunAt(player, reporter, "blueprint_N04", tile, 16, BlueprintGuardFailure.OutOfRange, expectProtected: true,
                "Out-of-reach tile was refused."));
        }

        /// <summary>Reports a missing stand tile.</summary>
        private static IEnumerator MissingTile(ITestCaseReporter reporter, string caseTag, string message)
        {
            // --- Setup cannot place a selection off the map.
            reporter.Fail(caseTag, message, TestPhase.Setup);
            yield break;
        }

        /// <summary>Refreshing the same in-reach cell twice does not change the flags again.</summary>
        [Other]
        [CaseTag("blueprint_O05")]
        [Scenario("Refreshing protection twice leaves the same flags")]
        public IEnumerator test_refresh_twice_matches(Player player, ITestCaseReporter reporter)
        {
            // --- The second walk is the idempotent one, measured from the CHM tile.

            Point tile = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            return StandOnOrigin(player, RefreshTwice(player, reporter, tile));
        }

        /// <summary>Refreshes protection on the CHM tile twice.</summary>
        private static IEnumerator RefreshTwice(Player player, ITestCaseReporter reporter, Point tile)
        {
            // --- Both walks must leave the cell unprotected and unchanged.
            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            selectionSystem.NewSelection(player);
            selectionSystem.SetPoints(player, tile, tile);
            Core.Selection selection = selectionSystem.GetSelection();
            if (selection is not { IsDefined: true })
            {
                reporter.Fail("blueprint_O05", "Selection was not defined.");
                yield break;
            }

            var policy = ReachPolicy(16);
            BlueprintGuardFailure first = BlueprintGuard.RefreshProtection(player, selection, in policy, out _);
            BlueprintGuardFailure second = BlueprintGuard.RefreshProtection(player, selection, in policy, out bool changed);
            selectionSystem.ClearSelection(player);
            if (first != BlueprintGuardFailure.None || second != BlueprintGuardFailure.None || changed)
            {
                reporter.Fail("blueprint_O05", $"Refresh twice changed state ({first}, {second}, changed={changed}).");
                yield break;
            }

            reporter.Pass("blueprint_O05", "Second refresh left the flags unchanged.");
            yield break;
        }

        /// <summary>Stands the player on the pinned CHM tile for the body, then restores the previous position.</summary>
        private static IEnumerator StandOnOrigin(Player player, IEnumerator body)
        {
            // --- Reach is measured from the player, so the player has to be on the chamber origin.

            Point origin = TestChamberSystem.Instance.SubjectOrigin(1, 1);
            Vector2 savedPosition = player.position;
            Vector2 savedVelocity = player.velocity;
            Vector2 dest = new Vector2(origin.X * 16f + 8f, origin.Y * 16f + 8f) - player.Size / 2f;
            try
            {
                player.Teleport(dest, Style: 0);
                player.velocity = Vector2.Zero;
                while (body.MoveNext())
                    yield return body.Current;
            }
            finally
            {
                (body as IDisposable)?.Dispose();
                if (player is { active: true })
                {
                    player.Teleport(savedPosition, Style: 0);
                    player.velocity = savedVelocity;
                }
            }
        }

        /// <summary>Defines a one-cell selection, refreshes protection, and clears it.</summary>
        private static IEnumerator RunAt(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            Point tile,
            int reach,
            BlueprintGuardFailure? expectFailure,
            bool expectProtected,
            string passMessage)
        {
            // --- The selection is the fixture. Teardown always clears it.

            SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
            string? setupError = null;
            Core.Selection? selection = null;
            return Workflow.Run(
                reporter,
                caseTag,
                Observe(player, reporter, caseTag, () => selection, reach, expectFailure, expectProtected, passMessage),
                precondition: () => WorldGen.InWorld(tile.X, tile.Y) ? null : "Guard tile is outside the world.",
                forward: () =>
                {
                    selectionSystem.NewSelection(player);
                    selectionSystem.SetPoints(player, tile, tile);
                    selection = selectionSystem.GetSelection();
                    if (selection is not { IsDefined: true })
                        setupError = "Selection was not defined.";
                },
                setupPostcondition: () => setupError,
                teardown: () => selectionSystem.ClearSelection(player),
                restorationPostcondition: () =>
                    selectionSystem.GetSelection() is { IsDefined: true }
                        ? "Selection remained defined after guard teardown."
                        : null);
        }

        /// <summary>Applies the reach policy and checks the failure plus the protected flag.</summary>
        private static IEnumerator Observe(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            System.Func<Core.Selection?> selection,
            int reach,
            BlueprintGuardFailure? expectFailure,
            bool expectProtected,
            string passMessage)
        {
            // --- RefreshProtection is the same walk paste uses for an explicit policy.

            Core.Selection? current = selection();
            if (current is null)
            {
                reporter.Fail(caseTag, "Selection was missing.", TestPhase.Setup);
                yield break;
            }

            var policy = ReachPolicy(reach);
            BlueprintGuardFailure failure = BlueprintGuard.RefreshProtection(player, current, in policy, out _);
            BlueprintGuardFailure expected = expectFailure ?? BlueprintGuardFailure.None;
            if (failure != expected)
            {
                reporter.Fail(caseTag, $"Expected {expected}, got {failure}.");
                yield break;
            }

            Point origin = new(current.Area.X, current.Area.Y);
            if (!current.TryGetTile(origin, out Blueprint.BlueprintCell cell) || cell.Protected != expectProtected)
            {
                reporter.Fail(caseTag, $"Protected flag expected {expectProtected}.");
                yield break;
            }

            reporter.Pass(caseTag, passMessage);
            yield break;
        }

        /// <summary>Builds a reach-only policy at <paramref name="reach"/>.</summary>
        private static EffectiveSafeguardPolicy ReachPolicy(int reach)
        {
            // --- Reveal stays off so the assertion is the distance check.
            return new EffectiveSafeguardPolicy
            {
                RestrictToRevealedTiles = false,
                LimitToPlayerReach = true,
                MaxReachDistanceTiles = reach,
            };
        }

        /// <summary>Finds an in-world tile at Chebyshev distance <paramref name="distance"/> from <paramref name="origin"/>.</summary>
        private static bool TryOffset(Point origin, int distance, out Point tile)
        {
            // --- Four directions cover a player standing near a world edge.

            Point[] candidates =
            [
                new(origin.X + distance, origin.Y),
                new(origin.X - distance, origin.Y),
                new(origin.X, origin.Y + distance),
                new(origin.X, origin.Y - distance),
            ];
            for (int i = 0; i < candidates.Length; i++)
            {
                if (WorldGen.InWorld(candidates[i].X, candidates[i].Y))
                {
                    tile = candidates[i];
                    return true;
                }
            }

            tile = default;
            return false;
        }
    }
}
#endif
