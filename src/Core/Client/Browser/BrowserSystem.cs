using Terraria.ModLoader;

namespace TheArchitectsBlueprintMod.Core
{
    /// <summary>Owns the client browser session and clears it when the world unloads.</summary>
    public sealed class BrowserSystem : ModSystem
    {
        /// <summary>Closes an open browser and drops paste and manifest caches.</summary>
        public override void OnWorldUnload()
        {
            // --- End the session first, then drop caches that outlive the window.

            // Discard an unapplied preview and release the selected projection.
            PayloadBrowser.Close(commitActivePreview: false);

            // Drop Manifest rows and remembered paste outcomes for the next world.
            BrowserManifestSession.Clear();
            BrowserPasteStatusQuery.Clear();
        }
    }
}
