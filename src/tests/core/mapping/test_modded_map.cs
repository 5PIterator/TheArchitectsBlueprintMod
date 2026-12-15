#if DEBUG
#nullable enable

using System.Collections;
using Terraria;
using TheArchitectsBlueprintMod.Core.TileMapping;

using TheArchitectsBlueprintMod.Core.TestCases.Layers;

namespace TheArchitectsBlueprintMod.Core.TestCases.Mapping
{
    /// <summary>
    /// Pins ModdedMap.itr and asserts Calamity AstralDirt zero-count plus AstralNormalSmallPiles Echo ammo.
    /// Abandons when CalamityMod is not loaded.
    /// </summary>
    [TestSubject("src/tests/core/mapping/test_modded_map.cs")]
    internal sealed class TestCalamityAstralRows
    {
        private const string MapFileName = "ModdedMap.itr";
        private const string RequiredMod = "CalamityMod";
        private const string AstralDirtTileName = "CalamityMod/AstralDirt";
        private const string AstralDirtItemName = "CalamityMod/AstralDirt";
        private const string AstralPilesTileName = "CalamityMod/AstralNormalSmallPiles";
        private const string AstralPilesEchoTileName = "CalamityMod/AstralNormalSmallPilesEcho";
        private const string CaseId = "layer_R03";

        [Positive]
        [CaseTag("layer_R03")]
        [Scenario("ModdedMap.itr: Calamity AstralDirt zero-count + AstralNormalSmallPiles Echo ammo (abandons without CalamityMod)")]
        public IEnumerator test_calamity_rows(Player player, ITestCaseReporter reporter)
        {
            // --- Guard loadability and Calamity, pin ModdedMap, assert AstralDirt + Echo ammo rows.

            if (!TestCaseGuards.RequireInteractionMapLoadable(CaseId, reporter))
                yield break;

            if (!TestCaseGuards.RequireModsLoaded(CaseId, reporter, RequiredMod))
                yield break;

            if (!MapFixturePaths.TryResolve(MapFileName, out string mapPath, out string? pathError))
            {
                reporter.Fail(CaseId, pathError ?? $"Missing map fixture {MapFileName}.");
                yield break;
            }

            IEnumerator body = RunWithPinnedMap(reporter, mapPath);
            IEnumerator pinned = InteractionMapPathFixture.RunWith(mapPath, body);
            while (pinned.MoveNext())
                yield return pinned.Current;
        }

        private IEnumerator RunWithPinnedMap(ITestCaseReporter reporter, string mapPath)
        {
            // --- Resolve Calamity tile/item ids, then assert zero-count and Echo ammo against ModdedMap.

            int? astralDirtTile = ContentNameResolver.ResolveMain("Tile", AstralDirtTileName);
            if (astralDirtTile is not > 0)
            {
                reporter.Fail(CaseId, $"Could not resolve tile {AstralDirtTileName} while {RequiredMod} is loaded.");
                yield break;
            }

            int? astralDirtItem = ContentNameResolver.ResolveItem(AstralDirtItemName);
            if (astralDirtItem is not > 0)
            {
                reporter.Fail(CaseId, $"Could not resolve item {AstralDirtItemName} while {RequiredMod} is loaded.");
                yield break;
            }

            if (!LayerIdentifyFixture.TryObserveZeroCountTileChannel(
                    astralDirtTile.Value,
                    style: 0,
                    expectedVisualItemId: astralDirtItem.Value,
                    out string? dirtFail))
            {
                reporter.Fail(CaseId, dirtFail ?? "ModdedMap AstralDirt zero-count channel assert failed.");
                yield break;
            }

            int? pilesTile = ContentNameResolver.ResolveMain("Tile", AstralPilesTileName);
            int? pilesEchoTile = ContentNameResolver.ResolveMain("Tile", AstralPilesEchoTileName);
            if (pilesTile is not > 0)
            {
                reporter.Fail(CaseId, $"Could not resolve tile {AstralPilesTileName} while {RequiredMod} is loaded.");
                yield break;
            }

            if (pilesEchoTile is not > 0)
            {
                reporter.Fail(CaseId, $"Could not resolve tile {AstralPilesEchoTileName} while {RequiredMod} is loaded.");
                yield break;
            }

            if (!LayerIdentifyFixture.TryObserveEchoAmmoRow(
                    pilesTile.Value,
                    style: 0,
                    expectedFakeTileType: pilesEchoTile.Value,
                    expectedAmmoItemId: astralDirtItem.Value,
                    out string? echoFail))
            {
                reporter.Fail(CaseId, echoFail ?? "ModdedMap AstralNormalSmallPiles Echo ammo assert failed.");
                yield break;
            }

            reporter.Pass(
                CaseId,
                $"Pinned {mapPath}: {AstralDirtTileName} zero-count → item; "
                + $"{AstralPilesTileName} Fake Echo + ammo {AstralDirtItemName}.");
            yield break;
        }
    }
}
#endif
