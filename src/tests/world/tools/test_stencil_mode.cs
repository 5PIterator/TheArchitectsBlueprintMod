#if DEBUG
#nullable enable

using System.Collections;
using Terraria;
using Terraria.ModLoader.IO;
using TheArchitectsBlueprintMod.Content.Items;
using TheArchitectsBlueprintMod.Core;

namespace TheArchitectsBlueprintMod.Core.TestCases.ToolTests
{
    /// <summary>Architect's Stencil persists its wheel mode through item data.</summary>
    [TestSubject]
    internal sealed class TestStencilMode
    {
        /// <summary>SaveData and LoadData restore SET.</summary>
        [Other]
        [CaseTag("tool_O15")]
        [Scenario("Stencil SaveData and LoadData restore Mode")]
        public IEnumerator test_stencil_mode_roundtrip(Player player, ITestCaseReporter reporter)
        {
            // --- Load SET into one stencil, save it, and load that tag onto a fresh stencil.

            var source = new ArchitectsStencil();
            source.LoadData(new TagCompound { ["mode"] = (int)ToolActionManager.ToolAction.SET });
            var saved = new TagCompound();
            source.SaveData(saved);
            var restored = new ArchitectsStencil();
            restored.LoadData(saved);
            if (restored.Mode != ToolActionManager.ToolAction.SET)
            {
                reporter.Fail("tool_O15", $"Stencil Mode restored as {restored.Mode}; expected SET.");
                yield break;
            }

            reporter.Pass("tool_O15", "Stencil SaveData and LoadData restored SET.");
            yield break;
        }
    }
}
#endif
