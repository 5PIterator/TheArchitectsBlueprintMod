using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.Graphics.Capture;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.UI.Chat;
using TheArchitectsBlueprintMod.Config;
using TheArchitectsBlueprintMod.Content.Items;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.UI;
using TheArchitectsBlueprintMod.UI.TmodGUI;
using TheArchitectsBlueprintMod.UI.TmodGUI.Elements;
using TheArchitectsBlueprintMod.UI.TmodGUI.Widgets;
using TheArchitectsBlueprintMod.Utils;
using static TheArchitectsBlueprintMod.Core.ToolActionManager;
using TheArchitectsBlueprintMod.UI.Style;

namespace TheArchitectsBlueprintMod.Core.Architect
{
    /// <summary>Client owner of Architect Mode, TmodGUI, overlays, toolbox, action wheel, and fullscreen-map interaction.</summary>
    [Autoload(Side = ModSide.Client)]
    public sealed class ArchitectSystem : ModSystem
    {
        private const int ToolbarButtonCount = 10;
        private const int ToolbarPaste = 0;
        private const int ToolbarReset = 1;
        private const int ToolbarPinSet = 2;
        private const int ToolbarIncludeExclude = 3;
        private const int ToolbarCopyCut = 4;
        private const int ToolbarManifest = 5;
        private const int ToolbarPayload = 6;
        private const int ToolbarMap = 7;
        private const int ToolbarSettings = 8;
        private const int ToolbarExit = 9;
        private const int ToolbarButtonSize = 42;
        private const int ToolbarButtonSpacing = 46;
        private const int ToolbarOriginX = 24;
        private const int ToolbarOriginY = 24;
        private const string IconsRoot = "Content/Icons";
        private const string EntryIconAssetPath = "Content/Icons/ArchitectMode";
        internal const string SearchIconPath = "Content/Icons/Button_Search";
        internal const string ManifestIconPath = "Content/Icons/Manifest";
        internal const string CutIconPath = "Content/Icons/Cut";

        private static readonly string[] ToolbarIconPaths =
        [
            "Content/Icons/Paste",
            "Content/Icons/Reset",
            "Content/Icons/PIN",
            "Content/Icons/Include",
            "Content/Icons/Copy",
            ManifestIconPath,
            SearchIconPath,
            "",
            "Content/Icons/settings",
            "Content/Icons/EXIT",
        ];

        private static readonly string[] PreloadIconPaths =
        [
            EntryIconAssetPath,
            SearchIconPath,
            ManifestIconPath,
            "Content/Icons/PIN",
            "Content/Icons/SET",
            "Content/Icons/Include",
            "Content/Icons/Exclude",
            "Content/Icons/Copy",
            "Content/Icons/Paste",
            "Content/Icons/Reset",
            "Content/Icons/settings",
            CutIconPath,
            "Content/Icons/EXIT",
        ];

        private bool _consumeMapDrag;

        private bool _entryHovered;
        private bool _uiPrevLeftDown;

        private int _toolbarHoveredIndex = -1;

        /// <summary>Remembered PIN/SET side. False is pin.</summary>
        private bool _pinSetIsSet;

        /// <summary>Remembered INC/EXC side. False is include.</summary>
        private bool _inclusionIsExclude;

        /// <summary>Remembered CPY/CUT side. False is copy. Both sides select copy.</summary>
        private bool _copyIsCut;

        private readonly Dictionary<string, Asset<Texture2D>> _iconAssets = new(StringComparer.OrdinalIgnoreCase);

        private UserInterface? _ui;
        private GameTime? _lastUpdateUiGameTime;
        private bool _closeAllPending;

        /// <summary>World toolbox attached to the frontmost defined selection or projection.</summary>
        internal ProjectionToolboxControl Toolbox { get; } = new();

        internal bool PrevLeftDown;
        internal bool LeftDragSeenDown;
        internal bool PrevRightDown;
        internal bool RightDragSeenDown;

        /// <summary>True while the Architect Mode session is open.</summary>
        public bool Active { get; private set; }

        /// <summary>Toolbar-selected tool action for world/map gestures.</summary>
        public ToolAction SelectedAction { get; set; } = ToolAction.PIN;

        /// <summary>Suppresses the first click after opening, matching Camera Mode.</summary>
        public bool JustActivated { get; private set; }

        /// <summary>True when fullscreen map is open during an active Architect Mode session.</summary>
        public bool UsingMap => Active && Main.mapFullscreen;

        /// <summary>Opens or closes Architect Mode. Defaults to F5.</summary>
        public static ModKeybind ToggleKeybind { get; private set; }

        /// <summary>Vanilla hover-text draw. It is private, and Camera Mode calls it after stopping the interface walk.</summary>
        private static MethodInfo? _drawPendingMouseText;

        /// <summary>True when the pointer is over the top toolbar.</summary>
        public bool IsToolbarHovered => _toolbarHoveredIndex >= 0;

        /// <summary>True when the pointer is over the equip-page entry tab.</summary>
        public bool IsEntryHovered => _entryHovered;

        public override void Load()
        {
            // --- Preload toolbar icons, register chat tags, and create the TmodGUI UserInterface host.

            foreach (string path in PreloadIconPaths)
                TryLoadIconAsset(path);

            if (Main.dedServ)
                return;

            ChatManager.Register<ManifestPageTagHandler>(ManifestPrinter.ChatTagName);
            _ui = new UserInterface();
            ToggleKeybind = KeybindLoader.RegisterKeybind(Mod, "ToggleArchitectMode", Keys.F5);

            // Camera Mode's map button and drag gate live on CaptureManager.UsingMap.
            MonoModHooks.Add(
                typeof(CaptureManager).GetProperty(nameof(CaptureManager.UsingMap))!.GetGetMethod()!,
                new Func<Func<CaptureManager, bool>, CaptureManager, bool>(HookCaptureUsingMap));

            // DoDraw draws the tooltip in this method after the fullscreen map. That batch stays on top of the map.
            _drawPendingMouseText = typeof(Main).GetMethod(
                "DrawPendingMouseText",
                BindingFlags.NonPublic | BindingFlags.Static)
                ?? throw new MissingMethodException(typeof(Main).FullName, "DrawPendingMouseText");
            MonoModHooks.Add(_drawPendingMouseText, new Action<Action>(HookDrawPendingMouseText));
        }

        /// <summary>Stops fullscreen-map panning while Architect Mode owns the left button, using Camera Mode's drag gate.</summary>
        private static bool HookCaptureUsingMap(Func<CaptureManager, bool> orig, CaptureManager self)
        {
            // --- DrawMap pans on left-drag only when UsingMap is false. Claim that gate for this session.

            if (ModContent.GetInstance<ArchitectSystem>()._consumeMapDrag)
                return true;

            return orig(self);
        }

        /// <summary>Draws session chrome just before the tooltip, in the batch DoDraw leaves above the fullscreen map.</summary>
        private static void HookDrawPendingMouseText(Action orig)
        {
            // --- DrawMenu calls this during mod load, before this system exists. Only the open map session draws here.

            if (Main.mapFullscreen
                && !Main.inFancyUI
                && ModContent.GetInstance<ArchitectSystem>() is { Active: true } architect)
                architect.DrawOverFullscreenMap();

            orig();
        }

        public override void Unload()
        {
            // --- Tear down widgets and release the UI host on mod unload.

            _closeAllPending = false;
            TmodGUI.CloseAll();
            _ui = null;
            _lastUpdateUiGameTime = null;
            ToggleKeybind = null;
        }

        /// <summary>Sets the active TmodGUI widget state on the hosted UserInterface.</summary>
        internal void SetActiveWidget(TmodWidgetBase? widget)
        {
            // --- Forward widget state to the Terraria UserInterface.

            _ui?.SetState(widget);
        }

        /// <summary>Defer GUI teardown to <see cref="UpdateUI"/> so texture disposal stays on the main thread.</summary>
        private void RequestCloseAllOnMainThread() => _closeAllPending = true;

        /// <summary>
        /// Switches mouse zoom so <see cref="Main.mouseX"/> / <see cref="Main.MouseWorld"/> match
        /// screen hit-tests and tile picks for the current view (world vs map).
        /// </summary>
        public static void ApplyCursorZoom()
        {
            // --- Map overlays share UI mouse space; world tools need game zoom.

            if (ArchitectMapTransform.IsMapViewActive)
                PlayerInput.SetZoom_UI();
            else
                PlayerInput.SetZoom_World();
        }

        /// <summary>
        /// Resolves the tile under the cursor for tool routing.
        /// On the map, returns a tile only while Architect Mode is active and the cursor is inside the map frame.
        /// </summary>
        public bool TryGetCursorTile(Player player, out Point tile)
        {
            // --- Align mouse zoom, then map MouseWorld / map screen coords to a tile.

            ApplyCursorZoom();

            if (!ArchitectMapTransform.IsMapViewActive)
            {
                tile = Terraria.Utils.ToTileCoordinates(Main.MouseWorld);
                return true;
            }

            // Map gestures are owned by Architect Mode; held items cannot interact on the map.
            if (!Active)
            {
                tile = default;
                return false;
            }

            return TryFullscreenMapMouseToTile(out tile);
        }

        /// <summary>
        /// Converts screen mouse position to a tile on the pannable fullscreen map.
        /// </summary>
        public static bool TryFullscreenMapMouseToTile(out Point tile)
        {
            // --- Reject when not in a map view, then convert mouse pixels to tile coords.

            if (!ArchitectMapTransform.IsMapViewActive)
            {
                tile = default;
                return false;
            }

            ApplyCursorZoom();
            return ArchitectMapTransform.TryScreenToTile(new Vector2(Main.mouseX, Main.mouseY), out tile);
        }

        /// <summary>Opens or closes Architect Mode when the player is allowed. Opening closes Camera Mode.</summary>
        public void Toggle(bool on = true)
        {
            // --- Activate a Camera-like session, or tear it down and restore normal input.

            if (on)
            {
                if (Active || !CanOpen(Main.LocalPlayer))
                    return;

                // Inventory stays open in state. The session layer hides it.
                if (CaptureManager.Instance.Active)
                    CaptureManager.Instance.Active = false;

                Active = true;
                JustActivated = true;
                _uiPrevLeftDown = true;
                SoundEngine.PlaySound(SoundID.MenuOpen);
                return;
            }

            if (!Active)
                return;

            Active = false;
            JustActivated = false;
            ResetSessionState();
            SoundEngine.PlaySound(SoundID.MenuClose);
        }

        /// <summary>Returns true when the local player may enter Architect Mode.</summary>
        public bool CanOpen(Player player)
        {
            // --- Require a living local player with GUI access. F5 may take over from Camera Mode.

            if (player is not { active: true } || player.dead || Main.gameMenu)
                return false;

            return player.GetModPlayer<ArchitectModePlayer>().CanAccessArchitectGui;
        }

        public override void UpdateUI(GameTime gameTime)
        {
            // --- Drive action wheel, Architect Mode, toolbox, then the active TmodGUI widget.

            _lastUpdateUiGameTime = gameTime;

            if (_closeAllPending)
            {
                _closeAllPending = false;
                TmodGUI.CloseAll();
            }

            ActionWheelRuntime.UpdateUI(gameTime);

            if (Main.dedServ || Main.gameMenu)
            {
                _consumeMapDrag = false;
                _uiPrevLeftDown = Main.mouseLeft;
                if (Main.gameMenu)
                    TmodGUI.CloseAll();
                return;
            }

            PlayerInput.SetZoom_UI();
            bool uiClicked = Main.mouseLeft && !_uiPrevLeftDown;

            UpdateEntryTab(uiClicked);

            if (Active)
            {
                Player player = Main.LocalPlayer;
                if (player is not { active: true } || player.dead)
                {
                    _uiPrevLeftDown = Main.mouseLeft;
                    Toggle(false);
                }
                else if (!Main.inFancyUI)
                {
                    Main.blockMouse = true;

                    if (JustActivated && Main.mouseLeftRelease && !Main.mouseLeft)
                        JustActivated = false;

                    UpdateSession(uiClicked);
                }
            }

            Toolbox.UpdateUI(gameTime);

            if (_ui?.CurrentState != null)
                _ui.Update(gameTime);

            UpdateMapDragCapture(Main.LocalPlayer);
            _uiPrevLeftDown = Main.mouseLeft;
        }

        /// <summary>Claims Camera Mode's fullscreen-map drag gate while a gesture or Architect control is under the cursor.</summary>
        private void UpdateMapDragCapture(Player player)
        {
            // --- DrawMap reads UsingMap before it pans. Set the claim after this frame's hover and gesture updates.

            _consumeMapDrag = Active
                && Main.mapFullscreen
                && (IsToolbarHovered
                    || IsMapGestureActive(player)
                    || TmodWindowPanel.BlocksFullscreenMapDrag);
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            // --- Early world overlay stays before the stop. The session layer stops the walk; closed chrome stays at Mouse Text.

            int earlyIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Interface Logic 1"));
            if (earlyIndex == -1)
                earlyIndex = 0;

            layers.Insert(earlyIndex, new LegacyGameInterfaceLayer(
                "TheArchitectsBlueprint: Overlay",
                () => { OverlaySystem.DrawOverlayEarly(); return true; },
                InterfaceScaleType.Game));

            int captureIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Capture Manager Check"));
            if (captureIndex == -1)
                captureIndex = layers.Count;

            layers.Insert(captureIndex, new LegacyGameInterfaceLayer(
                "TheArchitectsBlueprint: Session",
                DrawSessionLayer,
                InterfaceScaleType.UI));

            int mouseTextIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text"));
            if (mouseTextIndex == -1)
                mouseTextIndex = layers.Count;

            layers.Insert(mouseTextIndex, new LegacyGameInterfaceLayer(
                "TheArchitectsBlueprint: Hud",
                DrawClosedHud,
                InterfaceScaleType.UI));
        }

        /// <summary>Draws entry-tab chrome while the session is closed, then lets the rest of the HUD run.</summary>
        private bool DrawClosedHud()
        {
            // --- One Mouse Text layer hosts both scales. Skip entirely while the session layer owns the screen.

            if (Active)
                return true;

            // Late fills are world zoom. This layer's batch is UI.
            Main.spriteBatch.End();
            BeginWorldBatch();
            OverlaySystem.DrawOverlayLate();

            Main.spriteBatch.End();
            BeginUiBatch();
            DrawEntryTab();
            DrawTmodGui();
            ActionWheelRuntime.DrawInterface();
            return true;
        }

        /// <summary>Stops the interface walk while the session is open, the way Camera Mode's capture check does.</summary>
        private bool DrawSessionLayer()
        {
            // --- Returning false ends DrawInterface. Active false continues the list without drawing.

            // The config screen is fancy UI, which this stop would otherwise hide.
            if (!Active || Main.inFancyUI)
                return true;

            DrawSessionChrome();
            return false;
        }

        /// <summary>Draws overlays and session chrome on top of the fullscreen map, then leaves the UI cursor batch open.</summary>
        private void DrawOverFullscreenMap()
        {
            // --- Map pixels are unscaled. The cursor batch that called this is UI scale, so put it back after the overlays.

            Main.spriteBatch.End();
            PlayerInput.SetZoom_Unscaled();
            Main.spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.PointClamp,
                DepthStencilState.None,
                RasterizerState.CullCounterClockwise);
            OverlaySystem.DrawMapOverlays();

            Main.spriteBatch.End();
            BeginUiBatch();
            DrawSessionWidgets();
        }

        /// <summary>Draws session chrome in UI scale and leaves that sprite batch open.</summary>
        private void DrawSessionChrome()
        {
            // --- World-scale late fills, then the UI chrome. The fullscreen map uses DrawOverFullscreenMap instead.

            // The caller has some batch open.
            Main.spriteBatch.End();
            BeginWorldBatch();
            OverlaySystem.DrawOverlayLate();

            // Toolbar, windows, and the cursor are UI scale.
            Main.spriteBatch.End();
            BeginUiBatch();
            DrawSessionWidgets();
            Main.instance.DrawMouseOver();
            Terraria.Utils.DrawCursorSingle(
                Main.spriteBatch,
                Main.cursorColor,
                float.NaN,
                Main.cursorScale,
                Vector2.Zero,
                0,
                0);

            // The Mouse Text layer will not run after this walk stops. Invoke goes through the map hook, which skips while the map is closed.
            _drawPendingMouseText!.Invoke(null, null);
        }

        /// <summary>Opens a world-zoom sprite batch for overlay fills.</summary>
        private static void BeginWorldBatch()
        {
            // --- Match the early overlay layer: game zoom, default blend.

            PlayerInput.SetZoom_World();
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, null, null, null, null, null, Main.GameViewMatrix.ZoomMatrix);
        }

        /// <summary>Opens a UI-scale sprite batch for the toolbar and windows.</summary>
        private static void BeginUiBatch()
        {
            // --- Match LegacyGameInterfaceLayer's UI scale batch.

            PlayerInput.SetZoom_UI();
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, null, null, null, null, null, Main.UIScaleMatrix);
        }

        /// <summary>Draws the toolbar, title, and open windows. The caller has a UI-scale batch open.</summary>
        private void DrawSessionWidgets()
        {
            // --- Hearts and mana first, then the toolbar and any open window.

            Main.mouseText = false;
            Main.instance.GUIBarsDraw();
            DrawToolbar();

            string title = Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Header");
            Terraria.Utils.DrawBorderStringBig(
                Main.spriteBatch,
                title,
                new Vector2(Main.screenWidth / 2f, 100f),
                Color.White,
                1f,
                0.5f,
                0.5f);

            DrawTmodGui();
            ActionWheelRuntime.DrawInterface();
        }

        private void DrawTmodGui()
        {
            // --- Draw the active TmodGUI widget when one is open.

            if (_ui?.CurrentState == null || _lastUpdateUiGameTime == null)
                return;

            _ui.Draw(Main.spriteBatch, _lastUpdateUiGameTime);
        }

        public override void OnWorldUnload()
        {
            // --- Close the session, widgets, overlays, and toolbox when leaving the world.

            Active = false;
            JustActivated = false;
            SelectedAction = ToolAction.PIN;
            _pinSetIsSet = false;
            _inclusionIsExclude = false;
            _copyIsCut = false;
            ResetSessionState();
            RequestCloseAllOnMainThread();
            OverlaySystem.ClearCatalog();
            Toolbox.OnWorldUnload();
        }

        /// <summary>Opens the payload browser for the frontmost blueprint, or closes it when that window is already open.</summary>
        public static void OpenPayloadBrowser()
        {
            // --- An open window closes and stays closed. A missing projection warns instead of opening.

            if (TmodGUI.GetActiveWidget() is TmodPayloadBrowserWidget)
            {
                TmodGUI.Close();
                return;
            }

            Projection? projection = EnsureProjectionForToolbarAction();
            if (projection is null)
            {
                // A selection that failed to copy already reported its own block reason.
                if (ModContent.GetInstance<BlueprintSystem>().GetTopmostDefinedSelectionOrProjection() is not Selection)
                {
                    Main.NewText(
                        Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.NoProjectionSelected"),
                        Color.Orange);
                }

                return;
            }

            SoundEngine.PlaySound(SoundID.MenuTick);
            TmodPayloadBrowserWidget.Open(projection);
        }

        /// <summary>Prints the paste manifest for the frontmost blueprint into chat.</summary>
        public static void PrintManifest()
        {
            // --- Resolve a projection, then print its material demand list.

            Projection? projection = EnsureProjectionForToolbarAction();
            if (projection is null)
                return;

            SoundEngine.PlaySound(SoundID.MenuTick);
            ManifestPrinter.Print(projection);
        }

        /// <summary>Toggles cut-from-source on the frontmost projection, capturing from a selection when needed.</summary>
        public static void ToggleCut()
        {
            // --- Resolve a projection, then flip CutSource when the payload allows it.

            // Copy a defined selection into a projection when the overlay is sitting on a selection.
            Projection? projection = EnsureProjectionForToolbarAction();
            if (projection is null)
                return;

            if (!projection.ToggleCut())
                return;

            SoundEngine.PlaySound(SoundID.MenuTick);
        }

        /// <summary>True when the copy toolbar slot is remembering the cut side.</summary>
        internal bool ToolbarCopyCuts => _copyIsCut;

        /// <summary>True when the frontmost defined projection currently clears its source on paste.</summary>
        internal static bool IsFrontmostCutEnabled()
        {
            Blueprint? target = ModContent.GetInstance<BlueprintSystem>().GetTopmostDefinedSelectionOrProjection();
            return target is Projection { IsDefined: true, CutSource: true };
        }

        private void UpdateSession(bool uiClicked)
        {
            // --- Skip the opening click, then prefer toolbar hits over world/map gestures.

            if (JustActivated)
                return;

            // Toolbar hit-tests stay in UI zoom (set at the start of UpdateUI).
            if (UpdateToolbar(uiClicked))
                return;

            // World/map tools and SelectionControl screen hit-tests need matching mouse zoom.
            ApplyCursorZoom();
            UpdateWorldInput();
        }

        /// <summary>True when the inventory page slot should be drawn.</summary>
        private bool CanShowEntryTab()
        {
            // --- Require an open inventory, Architect Mode off, a living player, and GUI access.

            if (Active || !Main.playerInventory)
                return false;

            Player player = Main.LocalPlayer;
            if (Main.gameMenu || player.dead)
                return false;

            return player.GetModPlayer<ArchitectModePlayer>().CanAccessArchitectGui;
        }

        private void UpdateEntryTab(bool uiClicked)
        {
            // --- Hit-test the page slot and open Architect Mode on a fresh click.

            _entryHovered = false;

            if (!CanShowEntryTab())
                return;

            // Capture ignores its page icon while the cursor holds an item.
            if (Main.mouseItem.stack > 0)
                return;

            Rectangle rect = ArchitectModeHud.GetEntryTabRect();
            Point mouse = new(Main.mouseX, Main.mouseY);
            if (!rect.Contains(mouse))
                return;

            _entryHovered = true;
            Main.LocalPlayer.mouseInterface = true;
            Main.instance.MouseText(Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.EntryOpen"));

            if (CaptureManager.Instance.Active || !uiClicked)
                return;

            Toggle(true);
            Main.mouseLeftRelease = false;
        }

        private void DrawEntryTab()
        {
            // --- Draw a Camera-row page icon in UI space (layer already applies Main.UIScaleMatrix).

            if (!CanShowEntryTab())
                return;

            Texture2D? icon = TryGetEntryIconTexture();
            if (icon is null)
                return;

            Rectangle rect = ArchitectModeHud.GetEntryTabRect();
            bool captureActive = CaptureManager.Instance.Active;
            bool hovered = _entryHovered && !captureActive;

            // Draw from the slot top-left at Capture's 0.9 scale. Fit a wider fallback into the 32px cell first.
            float cellFit = (float)rect.Width / Math.Max(1, icon.Width);
            float scale = 0.9f * cellFit;
            Color tint = captureActive ? Color.Gray : hovered ? Color.White : Color.White * 0.92f;

            Main.spriteBatch.Draw(
                icon,
                new Vector2(rect.X, rect.Y),
                null,
                tint,
                0f,
                Vector2.Zero,
                scale,
                SpriteEffects.None,
                0f);
        }

        private Texture2D? TryGetEntryIconTexture()
        {
            // --- Prefer the dedicated Architect Mode icon; fall back to the Blueprint item texture.

            Texture2D? icon = TryGetIconTexture(EntryIconAssetPath);
            if (icon is not null)
                return icon;

            int iconType = ModContent.ItemType<ArchitectsBlueprint>();
            if (TextureAssets.Item[iconType].IsLoaded)
                return TextureAssets.Item[iconType].Value;

            return null;
        }

        private Texture2D? TryGetToolbarIconTexture(int index)
        {
            // --- Resolve the slot icon, swapping each combined slot to its remembered side.

            if (index < 0 || index >= ToolbarIconPaths.Length)
                return null;

            if (ToolbarIconPaths[index].Length == 0)
                return null;

            string? swapped = index switch
            {
                ToolbarPinSet when _pinSetIsSet => $"{IconsRoot}/SET",
                ToolbarIncludeExclude when _inclusionIsExclude => $"{IconsRoot}/Exclude",
                ToolbarCopyCut when _copyIsCut => CutIconPath,
                _ => null
            };
            if (swapped is not null)
                return TryGetIconTexture(swapped);

            return TryGetIconTexture(ToolbarIconPaths[index]);
        }

        private void TryLoadIconAsset(string assetPath)
        {
            // --- Request each toolbar/entry icon once during mod load when the asset exists.

            if (_iconAssets.ContainsKey(assetPath))
                return;

            if (!Mod.RequestAssetIfExists<Texture2D>(assetPath, out Asset<Texture2D> asset))
                return;

            _iconAssets[assetPath] = Mod.Assets.Request<Texture2D>(assetPath, AssetRequestMode.ImmediateLoad);
        }

        internal Texture2D? TryGetIconTexture(string assetPath)
        {
            // --- Lazy-load missing icons and return the texture only when fully loaded.

            if (!_iconAssets.TryGetValue(assetPath, out Asset<Texture2D>? asset))
            {
                if (!Mod.RequestAssetIfExists<Texture2D>(assetPath, out asset))
                    return null;

                asset = Mod.Assets.Request<Texture2D>(assetPath, AssetRequestMode.ImmediateLoad);
                _iconAssets[assetPath] = asset;
            }

            return asset.IsLoaded ? asset.Value : null;
        }

        private bool UpdateToolbar(bool uiClicked)
        {
            // --- Hit-test toolbar slots; activate the hovered button on a fresh click.

            _toolbarHoveredIndex = -1;

            Point mouse = new(Main.mouseX, Main.mouseY);
            for (int i = 0; i < ToolbarButtonCount; i++)
            {
                if (!GetToolbarButtonRect(i).Contains(mouse))
                    continue;

                _toolbarHoveredIndex = i;
                Main.LocalPlayer.mouseInterface = true;
                Main.instance.MouseText(GetToolbarTooltip(i));

                if (uiClicked && IsToolbarButtonEnabled(i))
                {
                    ActivateToolbarButton(i);
                    Main.mouseLeftRelease = false;
                }

                return true;
            }

            return false;
        }

        private void DrawToolbar()
        {
            // --- Draw each toolbar slot with selection chrome and a disabled overlay when needed.

            for (int i = 0; i < ToolbarButtonCount; i++)
            {
                Rectangle rect = GetToolbarButtonRect(i);
                bool hovered = i == _toolbarHoveredIndex;
                bool enabled = IsToolbarButtonEnabled(i);
                bool selected = IsToolbarButtonSelected(i);

                Texture2D back = selected
                    ? TextureAssets.InventoryBack14.Value
                    : TextureAssets.InventoryBack2.Value;

                Color tint = enabled ? Color.White : Color.Gray;
                if (!enabled)
                    tint *= 0.55f;

                Main.spriteBatch.Draw(back, rect, tint);
                DrawToolbarButtonIcon(i, rect, hovered && enabled);

                if (!enabled)
                    Main.spriteBatch.Draw(TextureAssets.Cd.Value, rect, Color.White * 0.65f);
            }
        }

        private void ActivateToolbarButton(int index)
        {
            // --- Map toolbar slots to utilities, remembered tool pairs, or session exit.

            SoundEngine.PlaySound(SoundID.MenuTick);

            switch (index)
            {
                case ToolbarPaste:
                    SelectedAction = ToolAction.PASTE;
                    break;
                case ToolbarReset:
                    SelectedAction = ToolAction.RESET;
                    break;
                case ToolbarPinSet:
                    SelectRememberedPair(ref _pinSetIsSet, ToolAction.PIN, ToolAction.SET);
                    break;
                case ToolbarIncludeExclude:
                    SelectRememberedPair(ref _inclusionIsExclude, ToolAction.INCLUDE, ToolAction.EXCLUDE);
                    break;
                case ToolbarCopyCut:
                    SelectCopyOrCut();
                    break;
                case ToolbarManifest:
                    PrintManifest();
                    break;
                case ToolbarPayload:
                    OpenPayloadBrowser();
                    break;
                case ToolbarMap:
                    Main.mapFullscreen = !Main.mapFullscreen;
                    break;
                case ToolbarSettings:
                    // The session stop hides fancy UI, and the map path never draws it.
                    Main.mapFullscreen = false;
                    ModContent.GetInstance<ClientPasteConfig>().Open(playSound: false);
                    break;
                case ToolbarExit:
                    Toggle(false);
                    Main.blockMouse = true;
                    Main.mouseLeftRelease = false;
                    break;
            }
        }

        /// <summary>Selects a remembered tool, or flips that memory when the pair is already the active tool.</summary>
        private void SelectRememberedPair(ref bool alternate, ToolAction primary, ToolAction secondary)
        {
            // --- A click on the active pair flips the stored side. Any other click restores the stored side.

            bool pairActive = SelectedAction == primary || SelectedAction == secondary;
            if (pairActive)
                alternate = !alternate;

            SelectedAction = alternate ? secondary : primary;
        }

        /// <summary>Selects copy, flipping the remembered cut side when copy is already the active tool.</summary>
        private void SelectCopyOrCut()
        {
            // --- Copy stays the world tool. Cut is applied later, when a copy gesture grabs a blueprint.

            if (SelectedAction == ToolAction.COPY)
                _copyIsCut = !_copyIsCut;

            SelectedAction = ToolAction.COPY;
        }

        private bool IsToolbarButtonEnabled(int index)
        {
            // --- Camera Mode owns the screen. The map button also follows vanilla's map-disabled rule.

            if (CaptureManager.Instance.Active)
                return false;

            if (index == ToolbarMap)
                return Main.mapEnabled;

            return true;
        }

        private bool IsToolbarButtonSelected(int index) => index switch
        {
            ToolbarPaste => SelectedAction == ToolAction.PASTE,
            ToolbarReset => SelectedAction == ToolAction.RESET,
            ToolbarPinSet => SelectedAction is ToolAction.PIN or ToolAction.SET,
            ToolbarIncludeExclude => SelectedAction is ToolAction.INCLUDE or ToolAction.EXCLUDE,
            ToolbarCopyCut => SelectedAction == ToolAction.COPY,
            _ => false
        };

        private string GetToolbarTooltip(int index)
        {
            // --- Map button uses Camera Mode's vanilla lines, including the disabled reason.

            if (index == ToolbarMap)
            {
                string text = Main.mapFullscreen ? Lang.inter[109].Value : Lang.inter[108].Value;
                if (!Main.mapEnabled)
                    text += "\n" + Lang.inter[114].Value;

                return text;
            }

            return index switch
            {
                ToolbarPaste => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Toolbar.Paste"),
                ToolbarReset => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Toolbar.Reset"),
                ToolbarPinSet => Language.GetTextValue(_pinSetIsSet
                    ? "Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Toolbar.Set"
                    : "Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Toolbar.Pin"),
                ToolbarIncludeExclude => Language.GetTextValue(_inclusionIsExclude
                    ? "Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Toolbar.Exclude"
                    : "Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Toolbar.Include"),
                ToolbarCopyCut => Language.GetTextValue(_copyIsCut
                    ? "Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Toolbar.Cut"
                    : "Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Toolbar.Copy"),
                ToolbarManifest => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.PrintManifest"),
                ToolbarPayload => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.OpenPayloadBrowser"),
                ToolbarSettings => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Toolbar.Settings"),
                ToolbarExit => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.ArchitectMode.Toolbar.Exit"),
                _ => string.Empty
            };
        }

        private void DrawToolbarButtonIcon(int index, Rectangle rect, bool hovered)
        {
            // --- Inset the icon inside the slot and brighten it while hovered.

            const int inset = 8;
            Rectangle iconRect = new(rect.X + inset, rect.Y + inset, rect.Width - inset * 2, rect.Height - inset * 2);
            float alpha = hovered ? 1f : 0.85f;

            if (index == ToolbarMap)
            {
                // Camera Mode shows MapIcon 0 while the fullscreen map is open, and MapIcon 4 while it is closed.
                int iconIndex = Main.mapFullscreen ? 0 : 4;
                Texture2D mapIcon = TextureAssets.MapIcon[iconIndex].Value;
                Vector2 center = new(rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f);
                Main.spriteBatch.Draw(
                    mapIcon,
                    center,
                    null,
                    Color.White * alpha,
                    0f,
                    mapIcon.Size() / 2f,
                    1f,
                    SpriteEffects.None,
                    0f);
                return;
            }

            Texture2D? icon = TryGetToolbarIconTexture(index);
            if (icon is null)
                return;

            Color tint = index == ToolbarCopyCut && _copyIsCut
                ? Palette.ProjectionCutColor
                : Color.White;
            Main.spriteBatch.Draw(icon, iconRect, tint * alpha);
        }

        private void UpdateWorldInput()
        {
            // --- Edge-detect mouse buttons and dispatch SelectedAction through ToolActionManager.

            if (!CanInteractWithWorld())
            {
                PrevLeftDown = Main.mouseLeft;
                PrevRightDown = Main.mouseRight;
                return;
            }

            // Ensure MouseWorld / mouseX match world or map hit-test space before ToolActionManager.
            ApplyCursorZoom();

            Player player = Main.LocalPlayer;
            if (!TryGetCursorTile(player, out Point cursorTile))
            {
                PrevLeftDown = Main.mouseLeft;
                PrevRightDown = Main.mouseRight;
                return;
            }

            var actionManager = ModContent.GetInstance<ToolActionManager>();
            ToolAction action = SelectedAction;

            if (Main.mouseLeft && Main.mouseRight)
            {
                actionManager.Handle(action, ToolActionKey.RightClick, player, cursorTile);
                LeftDragSeenDown = false;
                RightDragSeenDown = false;
            }
            else
            {
                bool leftDown = Main.mouseLeft;
                bool leftClicked = leftDown && !PrevLeftDown;
                PrevLeftDown = leftDown;

                if (leftClicked)
                    actionManager.Handle(action, ToolActionKey.LeftClick, player, cursorTile);
                else if (leftDown && !Main.mouseLeftRelease)
                    actionManager.Handle(action, ToolActionKey.LeftHold, player, cursorTile);
                else if (LeftDragSeenDown && !leftDown)
                {
                    actionManager.Handle(action, ToolActionKey.LeftRelease, player, cursorTile);
                    LeftDragSeenDown = false;
                }

                if (leftDown)
                    LeftDragSeenDown = true;

                bool rightDown = Main.mouseRight;
                bool rightClicked = rightDown && !PrevRightDown;
                PrevRightDown = rightDown;

                if (rightClicked)
                    actionManager.Handle(action, ToolActionKey.RightClick, player, cursorTile);
                else if (rightDown && !Main.mouseRightRelease)
                    actionManager.Handle(action, ToolActionKey.RightHold, player, cursorTile);
                else if (RightDragSeenDown && !rightDown)
                    actionManager.Handle(action, ToolActionKey.RightRelease, player, cursorTile);

                if (rightDown)
                    RightDragSeenDown = true;
            }
        }

        private bool CanInteractWithWorld()
        {
            // --- Require an active session with no conflicting UI, Camera Mode, or hover chrome.

            if (Main.dedServ || Main.gameMenu || !Active)
                return false;

            Player player = Main.LocalPlayer;
            if (player is not { active: true } || player.dead)
                return false;

            if (CaptureManager.Instance.Active)
                return false;

            if (ActionWheel.IsActive || ActionWheel.IsPendingOpen)
                return false;

            if (IsToolbarHovered || IsEntryHovered)
                return false;

            if (TmodGUI.GetActiveWidget() is not null && player.mouseInterface)
                return false;

            return true;
        }

        private void ResetSessionState()
        {
            // --- Clear edge-detect and hover state when the session ends.

            PrevLeftDown = false;
            LeftDragSeenDown = false;
            PrevRightDown = false;
            RightDragSeenDown = false;
            _uiPrevLeftDown = false;
            _consumeMapDrag = false;
            _entryHovered = false;
            _toolbarHoveredIndex = -1;
        }

        private static bool IsMapGestureActive(Player player) =>
            ModContent.GetInstance<SelectionControl>().IsActivelyGesturing(player)
            || ModContent.GetInstance<InclusionControl>().IsActivelyGesturing(player)
            || ModContent.GetInstance<ProjectionControl>().IsActivelyDragging(player);

        private static Projection? EnsureProjectionForToolbarAction()
        {
            // --- Reuse the frontmost projection, or copy a defined selection into a new one.

            Blueprint? target = ModContent.GetInstance<BlueprintSystem>().GetTopmostDefinedSelectionOrProjection();
            if (target is Projection projection && projection.IsDefined)
                return projection;

            if (target is not Selection selection || !selection.IsDefined)
                return null;

            Player player = Main.LocalPlayer;
            if (player is not { active: true } || player.dead)
                return null;

            BlueprintGuard.RefreshClientGuardMasks(player, skipWhenPasteActive: false);

            if (!BlueprintGuard.TryValidateIncludedTiles(player, selection, out var failure))
            {
                BlueprintGuard.NotifyCopyBlocked(failure);
                return null;
            }

            return ModContent.GetInstance<ProjectionSystem>().NewProjection(player, selection);
        }

        private static Rectangle GetToolbarButtonRect(int index) =>
            new(ToolbarOriginX + ToolbarButtonSpacing * index, ToolbarOriginY, ToolbarButtonSize, ToolbarButtonSize);
    }

    /// <summary>Shared guards so held architect tools defer to Architect Mode / map-render-only rules.</summary>
    public static class ArchitectModeGuards
    {
        /// <summary>
        /// True when item UseItem/HoldItem should no-op: Architect Mode owns input, or the fullscreen map is
        /// render-only while mode is inactive.
        /// </summary>
        public static bool SuppressHeldToolInput(Player player) =>
            player.whoAmI == Main.myPlayer
            && (ModContent.GetInstance<ArchitectSystem>().Active
                || ArchitectMapTransform.IsMapViewActive);
    }
}
