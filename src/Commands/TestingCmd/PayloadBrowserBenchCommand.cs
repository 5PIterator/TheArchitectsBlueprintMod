#if DEBUG
#nullable enable

using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core.TestCases.BrowserTests;

namespace TheArchitectsBlueprintMod.Core
{
    /// <summary>Debug chat trigger for the payload browser benchmark.</summary>
    public sealed class PayloadBrowserBenchCommand : ModCommand
    {
        public override string Command => "tab.benchBrowser";

        public override CommandType Type => CommandType.Chat;

        public override string Usage => "/tab.benchBrowser";

        public override string Description =>
            "[Debug] Times payload browser catalog, preview, and thumbnail work. The client hitches until it finishes.";

        /// <summary>Runs the benchmark for the local player and replies with the headline.</summary>
        public override void Action(CommandCaller caller, string input, string[] args)
        {
            // --- Reject a server, the menu, or a remote caller, then log the benchmark.

            if (Main.dedServ)
            {
                caller.Reply("The payload browser benchmark runs on the client, not on a dedicated server.");
                return;
            }

            if (Main.gameMenu)
            {
                caller.Reply("Join a world first.");
                return;
            }

            if (caller.Player is not Player player || player.whoAmI != Main.myPlayer)
            {
                if (caller.Player is null)
                    caller.Reply("No player context.");
                return;
            }

            string headline = PayloadBrowserBenchmark.Run(player);
            caller.Reply(headline, Color.LightYellow);
        }
    }
}
#endif
