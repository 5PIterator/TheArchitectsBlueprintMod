using System;
using Terraria.GameContent.UI.Elements;
using Terraria.Localization;
using Terraria.UI;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.UI.Style;

namespace TheArchitectsBlueprintMod.UI.TmodGUI.Elements
{
    /// <summary>Builds grouped payload metadata rows for the projection body.</summary>
    internal static class PayloadPreviewLayouts
    {
        /// <summary>Rebuilds the grouped metadata list for the active payload panel state.</summary>
        public static void RebuildGrouped(
            UIList host,
            PayloadBrowserPanelState panel,
            UIElement? thumbnail = null)
        {
            // --- Clear the list, then append the thumbnail and separated metadata groups.

            host.Clear();

            if (!panel.HasProjection)
            {
                AppendEmptyState(host);
                return;
            }

            if (thumbnail != null)
            {
                host.Add(thumbnail);
                host.Add(new TmodUISeparator());
            }

            AppendGroupHeader(host, Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.GroupPayload"));
            AppendDefaultRow(host, Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.FieldName"), panel.ProjectName);
            AppendMeta(host, panel, PayloadMetadataKeys.Dimensions, Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.FieldSize"));
            AppendDefaultRow(host, Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.FieldAuthor"), panel.AuthorName);

            host.Add(new TmodUISeparator());
            AppendGroupHeader(host, Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.GroupFile"));
            AppendMeta(host, panel, PayloadMetadataKeys.PlayerName, Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.FieldPlayer"));
            AppendMeta(host, panel, PayloadMetadataKeys.Modified, Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.FieldModified"));

            host.Add(new TmodUISeparator());
            AppendGroupHeader(host, Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.GroupCompatibility"));
            AppendMeta(host, panel, PayloadMetadataKeys.ModVersion, Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.FieldMod"));
            AppendMeta(host, panel, PayloadMetadataKeys.TerrariaVersion, Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.FieldTerraria"));
            AppendMeta(host, panel, PayloadMetadataKeys.ModsLoaded, Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.FieldMods"), wrap: true);
            if (panel.Metadata.TryGetValue(PayloadMetadataKeys.MissingMods, out string? missing)
                && !string.IsNullOrWhiteSpace(missing))
            {
                AppendDefaultRow(
                    host,
                    Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Metadata.missingMods"),
                    missing,
                    wrapValue: true);
            }
        }

        /// <summary>Appends a centered empty-state label when no projection is selected.</summary>
        private static void AppendEmptyState(UIList host)
        {
            // --- Fill a short holder with the missing-projection label.
            var holder = new UIElement();
            holder.Width.Set(0f, 1f);
            holder.Height.Set(Theme.BrowserPayloadSectionHeight * 0.5f, 0f);

            var label = new UIText(
                Language.GetText("Mods.TheArchitectsBlueprintMod.UI.NoProjectionSelected"),
                0.85f)
            {
                TextColor = Theme.SecondaryText,
                HAlign = 0.5f,
                VAlign = 0.5f,
                TextOriginX = 0.5f,
                TextOriginY = 0.5f,
                IgnoresMouseInteraction = true
            };
            holder.Append(label);
            host.Add(holder);
        }

        /// <summary>Appends a group heading row.</summary>
        private static void AppendGroupHeader(UIList host, string title)
        {
            // --- Use a compact label as the group title.
            var label = new UIText(title, 0.8f)
            {
                TextColor = Theme.PrimaryText,
                IgnoresMouseInteraction = true
            };
            var holder = new UIElement();
            holder.Width.Set(0f, 1f);
            holder.Height.Set(20f, 0f);
            holder.Append(label);
            host.Add(holder);
        }

        /// <summary>Appends a metadata value when the panel dictionary contains the key.</summary>
        private static void AppendMeta(
            UIList host,
            PayloadBrowserPanelState panel,
            string key,
            string label,
            bool wrap = false)
        {
            // --- Skip missing keys so empty groups stay compact.
            if (!panel.Metadata.TryGetValue(key, out string? value) || string.IsNullOrWhiteSpace(value))
                return;

            AppendDefaultRow(host, label, value, wrap);
        }

        /// <summary>Appends one labeled metadata row.</summary>
        private static void AppendDefaultRow(UIList host, string label, string value, bool wrapValue = false)
        {
            // --- Reuse the existing Stat_Panel metadata card.
            var row = new TmodUIMetadataDefaultRow(label, value ?? string.Empty, wrapValue);
            host.Add(row);
        }
    }

    internal sealed class PayloadPreviewBuildContext
    {
        public required string DisplayProjectName { get; init; }
        public required bool ProjectNameEditing { get; init; }
        public required Action ToggleProjectNameEdit { get; init; }
    }
}
