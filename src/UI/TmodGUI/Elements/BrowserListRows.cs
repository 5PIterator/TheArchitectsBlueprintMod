using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.UI;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.UI.Style;

namespace TheArchitectsBlueprintMod.UI.TmodGUI.Elements
{
    /// <summary>Shared fill and border drawing for browser list rows.</summary>
    internal static class BrowserRowChrome
    {
        /// <summary>Draws the row fill and one-pixel border.</summary>
        public static void Draw(SpriteBatch spriteBatch, Rectangle rect, bool selected)
        {
            // --- Use the selected fill and accent border when the row is active.
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Color fill = selected ? Theme.BlueprintFillSelected * 0.55f : Theme.PanelBackgroundDim;
            Color border = selected ? Theme.PrimaryAccent : Theme.WindowPanelBorder;
            spriteBatch.Draw(pixel, rect, fill);
            spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, 1), border);
            spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Bottom - 1, rect.Width, 1), border);
            spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Y, 1, rect.Height), border);
            spriteBatch.Draw(pixel, new Rectangle(rect.Right - 1, rect.Y, 1, rect.Height), border);
        }
    }

    /// <summary>Named catalog row with thumbnail, title, and detail line.</summary>
    internal sealed class BrowserCatalogRow : UIElement
    {
        private readonly UIImage _thumbnail;
        private readonly UIText _title;
        private readonly UIText _detail;
        private readonly Action _onClick;
        private bool _selected;

        public BrowserCatalogRow(string title, string detail, Action onClick)
        {
            // --- Build a full-width clickable row with a left thumbnail slot.
            _onClick = onClick;
            Width.Set(0f, 1f);
            Height.Set(Theme.BrowserListRowHeight, 0f);
            OnLeftClick += (_, _) => _onClick();

            _thumbnail = new UIImage(TextureAssets.MagicPixel)
            {
                IgnoresMouseInteraction = true,
                ScaleToFit = true,
                Color = new Color(30, 35, 50, 220)
            };
            _thumbnail.Width.Set(Theme.BrowserListThumbSize, 0f);
            _thumbnail.Height.Set(Theme.BrowserListThumbSize, 0f);
            _thumbnail.Left.Set(4f, 0f);
            _thumbnail.Top.Set(6f, 0f);
            Append(_thumbnail);

            _title = new UIText(title ?? string.Empty, 0.85f)
            {
                TextColor = Theme.PrimaryText,
                IgnoresMouseInteraction = true
            };
            _title.Left.Set(Theme.BrowserListThumbSize + 12f, 0f);
            _title.Top.Set(4f, 0f);
            Append(_title);

            _detail = new UIText(detail ?? string.Empty, 0.75f)
            {
                TextColor = Theme.SecondaryText,
                IgnoresMouseInteraction = true
            };
            _detail.Left.Set(Theme.BrowserListThumbSize + 12f, 0f);
            _detail.Top.Set(22f, 0f);
            Append(_detail);
        }

        /// <summary>Sets the row thumbnail texture.</summary>
        public void SetThumbnail(Texture2D? texture)
        {
            // --- Keep the placeholder tint when no texture is available.
            if (texture == null)
                return;

            _thumbnail.SetImage(texture);
            _thumbnail.Width.Set(Theme.BrowserListThumbSize, 0f);
            _thumbnail.Height.Set(Theme.BrowserListThumbSize, 0f);
            _thumbnail.ScaleToFit = true;
            _thumbnail.Color = Color.White;
        }

        /// <summary>Marks the row as the current preview or focused item.</summary>
        public void SetSelected(bool selected)
        {
            // --- Store the selection flag for the row border draw.
            _selected = selected;
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            CalculatedStyle dims = GetDimensions();
            BrowserRowChrome.Draw(spriteBatch, dims.ToRectangle(), _selected);
        }
    }

    /// <summary>Active blueprint row with paste state, progress, and focused chrome.</summary>
    internal sealed class BrowserActiveRow : UIElement
    {
        private readonly UIText _title;
        private readonly UIText _detail;
        private readonly UIText _state;
        private readonly Action _onClick;
        private readonly BrowserPasteStatus _status;
        private bool _focused;

        public BrowserActiveRow(
            string title,
            string detail,
            string stateLabel,
            BrowserPasteStatus status,
            bool focused,
            Action onClick)
        {
            // --- Build a two-line Active row; the progress bar is drawn in DrawSelf.
            _onClick = onClick;
            _status = status;
            _focused = focused;
            Width.Set(0f, 1f);
            Height.Set(
                status.State is BrowserPasteState.Pasting or BrowserPasteState.Interrupted
                    ? Theme.BrowserListRowHeight + 20f
                    : Theme.BrowserListRowHeight,
                0f);
            OnLeftClick += (_, _) => _onClick();

            _title = new UIText(title ?? string.Empty, 0.85f)
            {
                TextColor = Theme.PrimaryText,
                IgnoresMouseInteraction = true
            };
            _title.Left.Set(8f, 0f);
            _title.Top.Set(4f, 0f);
            Append(_title);

            _detail = new UIText(detail ?? string.Empty, 0.75f)
            {
                TextColor = Theme.SecondaryText,
                IgnoresMouseInteraction = true
            };
            _detail.Left.Set(8f, 0f);
            _detail.Top.Set(22f, 0f);
            Append(_detail);

            bool showBar = status.State is BrowserPasteState.Pasting or BrowserPasteState.Interrupted;
            _state = new UIText(
                showBar ? $"{Math.Clamp(status.Percent, 0, 100)}%" : (stateLabel ?? string.Empty),
                0.75f)
            {
                TextColor = Theme.SecondaryText,
                HAlign = 1f,
                IgnoresMouseInteraction = true
            };
            _state.Left.Set(-8f, 0f);
            _state.Top.Set(showBar ? 40f : 4f, 0f);
            Append(_state);

            if (showBar)
            {
                var pasteLabel = new UIText(stateLabel ?? string.Empty, 0.75f)
                {
                    TextColor = Theme.SecondaryText,
                    IgnoresMouseInteraction = true
                };
                pasteLabel.Left.Set(8f, 0f);
                pasteLabel.Top.Set(40f, 0f);
                Append(pasteLabel);
            }
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            CalculatedStyle dims = GetDimensions();
            BrowserRowChrome.Draw(spriteBatch, dims.ToRectangle(), _focused);

            if (_status.State is not (BrowserPasteState.Pasting or BrowserPasteState.Interrupted))
                return;

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            int barX = (int)dims.X + 96;
            int barY = (int)dims.Y + (int)dims.Height - 16;
            int barW = Math.Max(8, (int)dims.Width - 148);
            spriteBatch.Draw(pixel, new Rectangle(barX, barY, barW, 6), Theme.PanelBackgroundDim);
            int fillW = Math.Max(0, barW * Math.Clamp(_status.Percent, 0, 100) / 100);
            Color barColor = _status.State == BrowserPasteState.Interrupted
                ? new Color(255, 215, 0)
                : Theme.PrimaryAccent;
            spriteBatch.Draw(pixel, new Rectangle(barX, barY, fillW, 6), barColor);
        }
    }

    /// <summary>Manifest checklist row with item icon, storage, counts, and done mark.</summary>
    internal sealed class BrowserManifestRow : UIElement
    {
        private readonly int _itemId;
        private readonly int _storageIconId;
        private readonly UIText _name;
        private readonly UIText _storage;
        private readonly UIText _qty;
        private readonly UIText _done;

        public BrowserManifestRow(ManifestEntry entry, string playerName)
        {
            // --- Lay out icon, name, storage, current/total, and a done mark.
            _itemId = entry.ItemId;
            Width.Set(0f, 1f);
            Height.Set(Theme.BrowserManifestRowHeight, 0f);

            bool done = entry.AvailableCount >= entry.TotalCount && entry.ToolMissingCount <= 0;
            string storage = BrowserManifestSession.FormatStorage(entry, playerName);
            _storageIconId = 0;
            if (entry.Sources.Count > 0 && !entry.Sources[0].IsPlayer)
                _storageIconId = entry.Sources[0].IconItemId;

            _name = new UIText(entry.MainName ?? string.Empty, 0.75f)
            {
                TextColor = Theme.PrimaryText,
                IgnoresMouseInteraction = true
            };
            _name.Left.Set(22f, 0f);
            _name.VAlign = 0.5f;
            Append(_name);

            _storage = new UIText(storage, 0.7f)
            {
                TextColor = Theme.SecondaryText,
                IgnoresMouseInteraction = true
            };
            _storage.Left.Set(0f, 0.42f);
            _storage.VAlign = 0.5f;
            Append(_storage);

            _qty = new UIText($"{entry.AvailableCount}/{entry.TotalCount}", 0.75f)
            {
                TextColor = done ? Theme.SecondaryText : Theme.PrimaryText,
                HAlign = 1f,
                IgnoresMouseInteraction = true
            };
            _qty.Left.Set(-28f, 0f);
            _qty.VAlign = 0.5f;
            Append(_qty);

            _done = new UIText(done ? "✓" : string.Empty, 0.75f)
            {
                TextColor = Theme.PrimaryAccent,
                HAlign = 1f,
                IgnoresMouseInteraction = true
            };
            _done.Left.Set(-8f, 0f);
            _done.VAlign = 0.5f;
            Append(_done);
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            CalculatedStyle dims = GetDimensions();
            DrawItemIcon(spriteBatch, _itemId, (int)dims.X + 2, (int)dims.Y + 4);
            if (_storageIconId > 0)
                DrawItemIcon(spriteBatch, _storageIconId, (int)(dims.X + dims.Width * 0.42f) - 18, (int)dims.Y + 4);
        }

        /// <summary>Draws a 16px item icon for a manifest cell.</summary>
        private static void DrawItemIcon(SpriteBatch spriteBatch, int itemId, int x, int y)
        {
            // --- Load the item texture, then scale it into a 16px square.
            if (itemId <= 0)
                return;

            Main.instance.LoadItem(itemId);
            Texture2D texture = TextureAssets.Item[itemId].Value;
            Rectangle dest = new(x, y, 16, 16);
            spriteBatch.Draw(texture, dest, Color.White);
        }
    }
}
