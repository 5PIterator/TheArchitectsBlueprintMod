using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using TheArchitectsBlueprintMod.Core;
using TheArchitectsBlueprintMod.Core.Architect;
using TheArchitectsBlueprintMod.Core.Preview;
using TheArchitectsBlueprintMod.Debug;
using TheArchitectsBlueprintMod.UI.TmodGUI.Elements;
using TheArchitectsBlueprintMod.UI.Style;

namespace TheArchitectsBlueprintMod.UI.TmodGUI.Widgets
{
    /// <summary>Browser tab identity for the unified ABCFKNQXAD window.</summary>
    public enum BrowserTab
    {
        Active,
        Local,
        Remote,
        Manifest
    }

    /// <summary>Unified non-modal browser window for Active, Local, Remote, and Manifest.</summary>
    public sealed class TmodPayloadBrowserWidget : TmodWidgetBase
    {
        private readonly PayloadBrowser _browser;
        private readonly List<Texture2D> _rowThumbnails = [];

        private TmodWindowPanel _window = null!;
        private UIElement _payloadHost = null!;
        private UIList _entryList = null!;
        private UIScrollbar _entryScrollbar = null!;
        private TmodUILabel _emptyEntriesLabel = null!;
        private UIList _previewList = null!;
        private UIPanel _projectionPanel = null!;
        private TmodUIBestiarySearchField _searchField = null!;
        private TmodUICycleButton _sortButton = null!;
        private TmodUICycleButton _exportFormatButton = null!;
        private TmodUIImageButton _refreshButton = null!;
        private UIElement _payloadPanel = null!;
        private TmodUITextOptionsPopup? _sortOptionsPopup;
        private TmodUITextActionButton _clearButton = null!;
        private TmodUITextActionButton _applyButton = null!;
        private TmodUITextActionButton _exportButton = null!;
        private TmodUITextActionButton _removeButton = null!;
        private TmodUITextActionButton _printButton = null!;
        private TmodUITextActionButton _copyButton = null!;
        private TmodUITextActionButton _prevPageButton = null!;
        private TmodUITextActionButton _nextPageButton = null!;
        private TmodUILabel _pageLabel = null!;
        private TmodUILabel _statusLabel = null!;
        private TmodUILabel _tabLabel = null!;
        private UIElement _footerHost = null!;
        private readonly TmodUITextActionButton[] _tabButtons = new TmodUITextActionButton[4];

        private Texture2D? _payloadThumbnail;
        private TmodUIPayloadPreview? _payloadPreview;
        private Projection? _activeProjection;
        private int _lastPanelRevision = -1;
        private int _lastManifestRevision = -1;
        private bool _projectNameEditing;
        private string _committedProjectName = string.Empty;
        private PayloadProjectNameRow? _projectNameRow;
        private LocalizedText _searchPlaceholder = null!;
        private BrowserTab _tab;
        private string _searchText = string.Empty;
        private string _activeSignature = string.Empty;

        private TmodPayloadBrowserWidget(PayloadBrowser browser, BrowserTab tab)
        {
            _browser = browser;
            _tab = tab;
        }

        /// <summary>Tab currently shown by this open browser.</summary>
        public BrowserTab CurrentTab => _tab;

        public static void Open(Projection? projection = null, BrowserTab tab = BrowserTab.Local)
        {
            if (Main.dedServ)
                return;

            if (TmodGUI.GetActiveWidget() is TmodPayloadBrowserWidget)
                TmodGUI.Close();

            if (PayloadBrowser.Open(projection) is not PayloadBrowser browser)
                return;

            var widget = new TmodPayloadBrowserWidget(browser, tab)
            {
                OnClosed = () =>
                {
                    PayloadBrowser.Close(commitActivePreview: false);
                    BrowserManifestSession.Clear();
                }
            };
            TmodGUI.Show(widget);
        }

        public override void OnDeactivate()
        {
            _projectNameEditing = false;
            _projectNameRow?.EndTextEntry();
            CloseOptionsPopups();
            if (_searchField != null && _searchField.IsWritingText)
                _searchField.ToggleTakingText();
            ReleaseThumbnailTextures();
            base.OnDeactivate();
        }

        private void ReleaseThumbnailTextures()
        {
            DisposeRowThumbnails();

            if (_payloadThumbnail != null)
            {
                DisposeGpuTexture(_payloadThumbnail);
                _payloadThumbnail = null;
            }
        }

        /// <summary>Disposes textures owned by catalog rows.</summary>
        private void DisposeRowThumbnails()
        {
            // --- Release every tracked row thumbnail, then clear the list.
            for (int i = 0; i < _rowThumbnails.Count; i++)
                DisposeGpuTexture(_rowThumbnails[i]);
            _rowThumbnails.Clear();
        }

        private static void DisposeGpuTexture(Texture2D texture)
        {
            try
            {
                texture.Dispose();
            }
            catch (System.Threading.ThreadStateException)
            {
            }
        }

        protected override void Build()
        {
            _window = new TmodWindowPanel();
            TmodLayout.CenterInParent(_window, Theme.BrowserWidth, Theme.BrowserHeight);
            Append(_window);

            var tabRow = TmodLayout.CreateHorizontalStack();
            TmodLayout.FillWidth(tabRow, Theme.BrowserTabHeight, 0f);
            _window.Append(tabRow);
            AppendTabButton(tabRow, 0, BrowserTab.Active, "Mods.TheArchitectsBlueprintMod.UI.Browser.TabActive");
            AppendTabButton(tabRow, 1, BrowserTab.Local, "Mods.TheArchitectsBlueprintMod.UI.Browser.TabLocal");
            AppendTabButton(tabRow, 2, BrowserTab.Remote, "Mods.TheArchitectsBlueprintMod.UI.Browser.TabRemote");
            AppendTabButton(tabRow, 3, BrowserTab.Manifest, "Mods.TheArchitectsBlueprintMod.UI.Browser.TabManifest");

            float contentTop = Theme.BrowserTabHeight + Theme.Spacing;
            float payloadWidth = Theme.BrowserEntryPanelWidth;
            float contentHeight = Theme.BrowserHeight - Theme.Padding * 2f - contentTop;

            _payloadPanel = new UIElement { OverflowHidden = true };
            TmodLayout.AnchorTopLeft(_payloadPanel, 0f, contentTop, payloadWidth, contentHeight);
            _window.Append(_payloadPanel);

            _tabLabel = new TmodUILabel(GetTabLabel(), textScale: 0.85f);
            TmodLayout.AnchorTopLeft(_tabLabel, 0f, 0f, payloadWidth, 20f);
            _payloadPanel.Append(_tabLabel);

            var headerRow = TmodLayout.CreateHorizontalStack();
            TmodLayout.AnchorTopLeft(headerRow, 0f, 22f, payloadWidth, Theme.BrowserToolbarHeight);
            _payloadPanel.Append(headerRow);

            _sortButton = new TmodUICycleButton(
                GetSortValue(),
                GetSortHover(),
                ToggleSortOptions,
                TmodUIAssets.Bestiary.ButtonSortingPath,
                Theme.BrowserToolbarDropdownWidth,
                Theme.BrowserToolbarHeight);
            headerRow.Append(_sortButton);

            _exportFormatButton = new TmodUICycleButton(
                GetExportFormatValue(),
                GetExportFormatHover(),
                ToggleExportFormat,
                Theme.BrowserFooterFormatWidth,
                Theme.BrowserToolbarHeight);
            headerRow.Append(_exportFormatButton);

            _searchPlaceholder = Language.GetText("Mods.TheArchitectsBlueprintMod.UI.SearchEntries");
            float searchWidth = Math.Max(
                120f,
                payloadWidth
                    - _sortButton.Width.Pixels
                    - Theme.BrowserFooterFormatWidth
                    - Theme.BrowserToolbarHeight
                    - Theme.Spacing * 3f);
            _searchField = new TmodUIBestiarySearchField(
                _searchPlaceholder,
                searchWidth,
                Theme.BrowserToolbarHeight);
            _searchField.ContentsChanged += text =>
            {
                _searchText = text ?? string.Empty;
                ApplySearchToCurrentTab();
                RebuildCurrentTab();
            };
            _searchField.StartTakingInput += () =>
            {
                if (_projectNameEditing)
                {
                    _projectNameEditing = false;
                    _projectNameRow?.CommitEditing();
                    _committedProjectName = _projectNameRow?.GetCommittedName() ?? _committedProjectName;
                }
            };
            headerRow.Append(_searchField);

            _refreshButton = new TmodUIImageButton(
                Theme.BrowserToolbarHeight,
                Theme.BrowserToolbarHeight,
                TmodFrameStyle.Icon(
                    TmodUIAssets.Bestiary.ButtonBorderPath,
                    TmodUIAssets.Bestiary.ButtonBorderPath,
                    inactiveAlpha: 1f),
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.RefreshEntries"),
                ReloadCurrentTab);
            Texture2D? refreshIcon = ModContent.GetInstance<ArchitectSystem>()
                .TryGetIconTexture(ArchitectSystem.RefreshIconPath);
            if (refreshIcon != null)
            {
                var refreshImage = new UIImage(refreshIcon)
                {
                    IgnoresMouseInteraction = true,
                    ScaleToFit = true,
                    HAlign = 0.5f,
                    VAlign = 0.5f
                };
                refreshImage.Width.Set(16f, 0f);
                refreshImage.Height.Set(16f, 0f);
                _refreshButton.ContentHost.Append(refreshImage);
            }

            headerRow.Append(_refreshButton);

            float bodyTop = 22f + Theme.BrowserToolbarHeight + Theme.Spacing;
            float footerHeight = Theme.BrowserFooterHeight + Theme.BrowserStatusHeight;
            float bodyHeight = contentHeight - bodyTop - footerHeight;

            _payloadHost = new UIElement { OverflowHidden = true };
            TmodLayout.AnchorTopLeft(_payloadHost, 0f, bodyTop, payloadWidth, bodyHeight);
            _payloadPanel.Append(_payloadHost);

            _entryScrollbar = new UIScrollbar();
            _entryScrollbar.Width.Set(Theme.BrowserScrollbarWidth, 0f);
            _entryScrollbar.Height.Set(0f, 1f);
            _entryScrollbar.HAlign = 0f;
            _payloadHost.Append(_entryScrollbar);

            _entryList = new UIList
            {
                OverflowHidden = true,
                ListPadding = 4f
            };
            _entryList.Left.Set(Theme.BrowserScrollbarWidth, 0f);
            _entryList.Width.Set(-Theme.BrowserScrollbarWidth, 1f);
            _entryList.Height.Set(0f, 1f);
            _payloadHost.Append(_entryList);
            _entryList.SetScrollbar(_entryScrollbar);

            _emptyEntriesLabel = new TmodUILabel(string.Empty, textScale: 0.85f, secondary: true);
            TmodLayout.AnchorTopLeft(
                _emptyEntriesLabel,
                Theme.BrowserScrollbarWidth,
                24f,
                payloadWidth - Theme.BrowserScrollbarWidth,
                20f);
            _emptyEntriesLabel.IgnoresMouseInteraction = true;
            _payloadHost.Append(_emptyEntriesLabel);

            _footerHost = new UIElement();
            TmodLayout.AnchorTopLeft(_footerHost, 0f, bodyTop + bodyHeight, payloadWidth, Theme.BrowserFooterHeight);
            _payloadPanel.Append(_footerHost);

            _removeButton = new TmodUITextActionButton(
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.Remove"),
                OnRemoveActive,
                Theme.BrowserFooterButtonWidth,
                Theme.BrowserFooterButtonHeight);
            _printButton = new TmodUITextActionButton(
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.PrintToChat"),
                OnPrintManifest,
                110f,
                Theme.BrowserFooterButtonHeight);
            _copyButton = new TmodUITextActionButton(
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.CopyToClipboard"),
                OnCopyManifest,
                130f,
                Theme.BrowserFooterButtonHeight);
            _prevPageButton = new TmodUITextActionButton("<", OnPrevManifestPage, 28f, Theme.BrowserFooterButtonHeight);
            _nextPageButton = new TmodUITextActionButton(">", OnNextManifestPage, 28f, Theme.BrowserFooterButtonHeight);
            _pageLabel = new TmodUILabel("1/1", textScale: 0.8f);

            _statusLabel = new TmodUILabel(string.Empty, textScale: 0.75f, secondary: true);
            TmodLayout.AnchorTopLeft(
                _statusLabel,
                0f,
                bodyTop + bodyHeight + Theme.BrowserFooterHeight,
                payloadWidth,
                Theme.BrowserStatusHeight);
            _payloadPanel.Append(_statusLabel);

            float payloadLeft = payloadWidth + Theme.Spacing;
            _projectionPanel = new UIPanel
            {
                BackgroundColor = Theme.InfoPageBackground,
                BorderColor = Theme.InfoPageBorder,
                OverflowHidden = true
            };
            _projectionPanel.SetPadding(0f);
            TmodLayout.AnchorTopLeft(
                _projectionPanel,
                payloadLeft,
                contentTop,
                Theme.BrowserPayloadPanelWidth,
                contentHeight);
            _window.Append(_projectionPanel);

            _committedProjectName = PayloadBrowser.BuildDefaultProjectName();
            _projectNameRow = new PayloadProjectNameRow(CreatePreviewContext());
            TmodLayout.AnchorTopLeft(
                _projectNameRow,
                Theme.BrowserPayloadInset,
                Theme.BrowserPayloadInset,
                Theme.BrowserPayloadPanelWidth - Theme.BrowserPayloadInset * 2f,
                Theme.BrowserNameplateHeight);
            _projectionPanel.Append(_projectNameRow);

            _payloadPreview = new TmodUIPayloadPreview();

            float previewBodyTop = Theme.BrowserPayloadHeaderHeight;
            float previewFooter = Theme.BrowserFooterHeight + Theme.BrowserPayloadInset;
            _previewList = new UIList
            {
                ListPadding = 4f,
                PaddingBottom = 4f,
                PaddingTop = 4f
            };
            _previewList.Left.Set(Theme.BrowserPayloadInset, 0f);
            _previewList.Top.Set(previewBodyTop, 0f);
            _previewList.Width.Set(-(Theme.BrowserScrollbarWidth + Theme.BrowserPayloadInset * 2f), 1f);
            _previewList.Height.Set(-(previewBodyTop + previewFooter), 1f);
            _projectionPanel.Append(_previewList);

            var infoScrollbar = new UIScrollbar();
            infoScrollbar.SetView(100f, 1000f);
            infoScrollbar.Width.Set(Theme.BrowserScrollbarWidth, 0f);
            infoScrollbar.Height.Set(-(previewBodyTop + previewFooter), 1f);
            infoScrollbar.Top.Set(previewBodyTop, 0f);
            infoScrollbar.HAlign = 1f;
            infoScrollbar.Left.Set(-Theme.BrowserPayloadInset, 0f);
            _projectionPanel.Append(infoScrollbar);
            _previewList.SetScrollbar(infoScrollbar);

            var projectionFooter = TmodLayout.CreateHorizontalStack(spacing: 4f, crossAxisCenter: true);
            projectionFooter.Width.Set(-Theme.BrowserPayloadInset * 2f, 1f);
            projectionFooter.Height.Set(Theme.BrowserFooterHeight, 0f);
            projectionFooter.HAlign = 0.5f;
            projectionFooter.VAlign = 1f;
            projectionFooter.Top.Set(-Theme.BrowserPayloadInset, 0f);
            _projectionPanel.Append(projectionFooter);

            float actionWidth = (Theme.BrowserPayloadPanelWidth - Theme.BrowserPayloadInset * 2f - 8f) / 3f;
            _clearButton = new TmodUITextActionButton(
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.BrowserClear"),
                OnCancelPreview,
                actionWidth,
                Theme.BrowserFooterButtonHeight,
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.BrowserClearHover"));
            projectionFooter.Append(_clearButton);

            _applyButton = new TmodUITextActionButton(
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.BrowserApply"),
                OnImportCommit,
                actionWidth,
                Theme.BrowserFooterButtonHeight,
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.BrowserApplyHover"));
            projectionFooter.Append(_applyButton);

            _exportButton = new TmodUITextActionButton(
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.BrowserExport"),
                OnExport,
                actionWidth,
                Theme.BrowserFooterButtonHeight,
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.BrowserExportHover"));
            projectionFooter.Append(_exportButton);

            _window.IsTextInputActive = () =>
                _searchField.IsWritingText || (_projectNameRow?.IsCapturingTextInput ?? false);

            SelectTab(_tab);
            RefreshPayloadSection(force: true);
            RefreshActionAvailability();
        }

        /// <summary>Switches an already open browser to the requested tab.</summary>
        public void ShowTab(BrowserTab tab)
        {
            // --- Reuse the open window instead of closing it.
            SelectTab(tab);
        }

        /// <summary>Adds one tab button to the top tab row.</summary>
        private void AppendTabButton(UIElement host, int index, BrowserTab tab, string key)
        {
            // --- Create a labeled tab button that switches the payload frame.
            var button = new TmodUITextActionButton(
                Language.GetTextValue(key),
                () => SelectTab(tab),
                88f,
                Theme.BrowserTabHeight);
            _tabButtons[index] = button;
            host.Append(button);
        }

        /// <summary>Switches the payload frame to the requested tab.</summary>
        private void SelectTab(BrowserTab tab)
        {
            // --- Store the tab, refresh header chrome, then rebuild the body and footer.
            _tab = tab;
            _tabLabel.SetText(GetTabLabel(), 0.85f, false);
            CloseOptionsPopups();
            ApplySearchToCurrentTab();
            RefreshTabButtons();
            if (_tab == BrowserTab.Manifest)
                RequestManifest();
            RebuildCurrentTab();
            RebuildFooter();
            RefreshActionAvailability();
        }

        /// <summary>Applies the current search text to the tab that owns a filtered list.</summary>
        private void ApplySearchToCurrentTab()
        {
            // --- Local uses the catalog query; Manifest uses the session filter.
            if (_tab == BrowserTab.Local)
                _browser.SetSearch(_searchText);
            if (_tab == BrowserTab.Manifest)
                BrowserManifestSession.SetSearch(_searchText);
        }

        /// <summary>Highlights the active tab button and dims the others.</summary>
        private void RefreshTabButtons()
        {
            // --- Keep the selected tab fully visible.
            for (int i = 0; i < _tabButtons.Length; i++)
            {
                bool selected = (BrowserTab)i == _tab;
                _tabButtons[i].SetVisibility(selected ? 1f : 0.55f, selected ? 0.72f : 0.4f);
            }
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            if (Main.keyState.IsKeyDown(Keys.Escape) && !Main.oldKeyState.IsKeyDown(Keys.Escape))
            {
                if (_projectNameEditing)
                {
                    _projectNameEditing = false;
                    _projectNameRow?.CancelEditing();
                    RefreshPayloadSection(force: true);
                    return;
                }

                RequestClose();
                return;
            }

            _browser.RefreshActiveProjection();
            RefreshPayloadSection(force: false);
            RefreshActionAvailability();
            if (_tab == BrowserTab.Active)
                RebuildActiveListIfChanged();
            if (_tab == BrowserTab.Manifest && _lastManifestRevision != BrowserManifestSession.Revision)
                RebuildManifestList();
        }

        /// <summary>Enables projection actions from the current tab and browser capabilities.</summary>
        private void RefreshActionAvailability()
        {
            // --- Manifest disables Clear, Apply, and Export; other tabs follow browser flags.
            bool projectionActions = _tab != BrowserTab.Manifest;
            _clearButton.Enabled = projectionActions && _browser.CanCancelPreview;
            _applyButton.Enabled = projectionActions && _browser.CanCommitImport;
            _exportButton.Enabled = projectionActions && _browser.CanExport;
            Blueprint? focused = GetInternallyFocusedBlueprint();
            _removeButton.Enabled = focused is Projection { IsLocked: false } or Selection;
            _prevPageButton.Enabled = BrowserManifestSession.Page > 0;
            _nextPageButton.Enabled = BrowserManifestSession.Page < BrowserManifestSession.PageCount - 1;

            bool localCatalog = _tab == BrowserTab.Local;
            _sortButton.SetVisibility(localCatalog ? 1f : 0.45f, localCatalog ? 0.72f : 0.35f);
            _exportFormatButton.SetVisibility(localCatalog ? 1f : 0.45f, localCatalog ? 0.72f : 0.35f);
        }

        private void ToggleSortOptions()
        {
            if (_tab != BrowserTab.Local)
                return;

            if (_sortOptionsPopup?.Parent != null)
            {
                CloseOptionsPopups();
                return;
            }

            CloseOptionsPopups();
            _sortOptionsPopup = new TmodUITextOptionsPopup(
                BuildSortOptions(),
                (int)_browser.SortMode,
                index =>
                {
                    _browser.SetSort((PayloadSortMode)index);
                    _sortButton.SetValue(GetSortValue());
                    RebuildCurrentTab();
                },
                anchorLeftPixels: Theme.BrowserOptionsPopupAnchorLeft);
            _sortOptionsPopup.OnRequestClose += CloseOptionsPopups;
            _payloadPanel.Append(_sortOptionsPopup);
        }

        /// <summary>Cycles export format between compact .tab and readable .json.</summary>
        private void ToggleExportFormat()
        {
            // --- Flip the browser flag and refresh the cycle button label/hover.
            if (_tab != BrowserTab.Local)
                return;

            _browser.ExportAsReadableJson = !_browser.ExportAsReadableJson;
            _exportFormatButton.SetValue(GetExportFormatValue());
            _exportFormatButton.HoverText = GetExportFormatHover();
        }

        private void CloseOptionsPopups()
        {
            if (_sortOptionsPopup != null)
            {
                _payloadPanel.RemoveChild(_sortOptionsPopup);
                _sortOptionsPopup = null;
            }
        }

        private static List<(int optionIndex, LocalizedText label)> BuildSortOptions()
        {
            var options = new List<(int, LocalizedText)>();
            foreach (PayloadSortMode mode in Enum.GetValues<PayloadSortMode>())
                options.Add(((int)mode, Language.GetText($"Mods.TheArchitectsBlueprintMod.UI.Sort.{mode}")));

            return options;
        }

        private string GetSortValue() =>
            Language.GetTextValue($"Mods.TheArchitectsBlueprintMod.UI.Sort.{_browser.SortMode}");

        private string GetSortHover() => $"Sort: {GetSortValue()}";

        private string GetExportFormatValue() =>
            Language.GetTextValue(
                _browser.ExportAsReadableJson
                    ? "Mods.TheArchitectsBlueprintMod.UI.ExportFormatReadableJson"
                    : "Mods.TheArchitectsBlueprintMod.UI.ExportFormatCompactTab");

        private string GetExportFormatHover() =>
            Language.GetTextValue(
                _browser.ExportAsReadableJson
                    ? "Mods.TheArchitectsBlueprintMod.UI.ExportReadableJsonHoverOn"
                    : "Mods.TheArchitectsBlueprintMod.UI.ExportReadableJsonHoverOff");

        private string GetTabLabel() =>
            Language.GetTextValue(_tab switch
            {
                BrowserTab.Active => "Mods.TheArchitectsBlueprintMod.UI.Browser.TabActive",
                BrowserTab.Remote => "Mods.TheArchitectsBlueprintMod.UI.Browser.TabRemote",
                BrowserTab.Manifest => "Mods.TheArchitectsBlueprintMod.UI.Browser.TabManifest",
                _ => "Mods.TheArchitectsBlueprintMod.UI.Browser.TabLocal"
            });

        /// <summary>Reloads the current tab from disk or live world state.</summary>
        private void ReloadCurrentTab()
        {
            // --- Local rediscovers files; Active and Manifest rebuild from live state.
            if (_tab == BrowserTab.Local)
                _browser.ReloadEntries();
            if (_tab == BrowserTab.Manifest)
                RequestManifest();

            RebuildCurrentTab();
            SetStatus(Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.BrowserStatusRefreshed"));
        }

        /// <summary>Rebuilds the payload body for the current tab.</summary>
        private void RebuildCurrentTab()
        {
            // --- Dispatch to the matching list builder.
            if (_tab == BrowserTab.Active)
                RebuildActiveList();
            else if (_tab == BrowserTab.Local)
                RebuildLocalList();
            else if (_tab == BrowserTab.Remote)
                RebuildRemoteList();
            else
                RebuildManifestList();
        }

        /// <summary>Rebuilds the Active list only when the row contents change.</summary>
        private void RebuildActiveListIfChanged()
        {
            // --- Compare a compact signature so the scrollbar stays put between paste ticks.
            string signature = BuildActiveSignature();
            if (signature == _activeSignature)
                return;

            _activeSignature = signature;
            RebuildActiveList(setStatus: false);
        }

        /// <summary>Rebuilds the Active blueprint list in stack order.</summary>
        private void RebuildActiveList(bool setStatus = true)
        {
            // --- Append the selection, then every projection, without sorting.
            DisposeRowThumbnails();
            _entryList.Clear();

            BlueprintSystem blueprints = ModContent.GetInstance<BlueprintSystem>();
            Selection? selection = blueprints.GetTopmostSelection();
            int shown = 0;
            if (selection is { IsDefined: true }
                && (MatchesSearch("Selection") || MatchesSearch("Open selection") || MatchesSearch("No payload")))
            {
                AppendActiveRow(selection, "Selection", "Open selection", "No payload");
                shown++;
            }

            int index = 1;
            foreach (Projection projection in blueprints.GetProjections())
            {
                string name = $"Projection {index}";
                index++;
                string payload = projection.HasPayload
                    ? $"{projection.PayloadSize.X}x{projection.PayloadSize.Y}"
                    : "No payload";
                if (!MatchesSearch(name) && !MatchesSearch("Projection") && !MatchesSearch(payload))
                    continue;

                AppendActiveRow(projection, name, "Projection", payload);
                shown++;
            }

            FinishListRebuild(shown, Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.NoActiveEntries"));
            if (setStatus)
                SetStatus(Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.ActiveStatus"));
        }

        /// <summary>Builds a change signature for the Active list.</summary>
        private string BuildActiveSignature()
        {
            // --- Include focus, search, and each blueprint paste percent.
            var builder = new System.Text.StringBuilder();
            builder.Append(_searchText);
            builder.Append('|');
            Blueprint? focusedBlueprint = GetInternallyFocusedBlueprint();
            builder.Append(focusedBlueprint is null ? 0 : focusedBlueprint.GetHashCode());
            builder.Append('|');
            BlueprintSystem blueprints = ModContent.GetInstance<BlueprintSystem>();
            if (blueprints.GetTopmostSelection() is { IsDefined: true })
                builder.Append("|sel");
            foreach (Projection projection in blueprints.GetProjections())
            {
                BrowserPasteStatus status = BrowserPasteStatusQuery.ForProjection(projection);
                builder.Append('|');
                builder.Append(projection.OverlayInstanceKey);
                builder.Append(':');
                builder.Append((int)status.State);
                builder.Append(':');
                builder.Append(status.Percent);
            }

            return builder.ToString();
        }

        /// <summary>Appends one Active row for a selection or projection.</summary>
        private void AppendActiveRow(Blueprint blueprint, string name, string kind, string payload)
        {
            // --- Resolve paste state for projections; selections stay idle.
            BrowserPasteStatus status = blueprint is Projection projection
                ? BrowserPasteStatusQuery.ForProjection(projection)
                : new BrowserPasteStatus(BrowserPasteState.Idle, 0, null);
            bool focused = ReferenceEquals(GetInternallyFocusedBlueprint(), blueprint);
            bool showBar = status.State is BrowserPasteState.Pasting or BrowserPasteState.Interrupted;
            string stateLabel = showBar
                ? (status.State == BrowserPasteState.Interrupted
                    ? Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.InterruptedLabel")
                    : Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.PastingLabel"))
                : focused
                    ? Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.Focused")
                    : FormatPasteState(status);
            if (status.State == BrowserPasteState.Error && !string.IsNullOrWhiteSpace(status.Error))
                stateLabel = status.Error;

            var row = new BrowserActiveRow(
                $"{name} · {kind}",
                payload,
                stateLabel,
                status,
                focused,
                () => OnActiveSelected(blueprint));
            _entryList.Add(row);
        }

        /// <summary>Formats the idle, pasting, or interrupted label for an Active row.</summary>
        private static string FormatPasteState(BrowserPasteStatus status)
        {
            // --- Map the paste enum onto localized Active-state labels.
            return status.State switch
            {
                BrowserPasteState.Pasting => Language.GetTextValue(
                    "Mods.TheArchitectsBlueprintMod.UI.Browser.Pasting",
                    status.Percent),
                BrowserPasteState.Interrupted => Language.GetTextValue(
                    "Mods.TheArchitectsBlueprintMod.UI.Browser.Interrupted",
                    status.Percent),
                BrowserPasteState.Error => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.Error"),
                _ => Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.Idle")
            };
        }

        /// <summary>Rebuilds the Local payload catalog as named rows.</summary>
        private void RebuildLocalList()
        {
            // --- Create one row per filtered catalog entry and load its thumbnail.
            DisposeRowThumbnails();
            _entryList.Clear();
            for (int i = 0; i < _browser.EntryCount; i++)
            {
                PayloadImportListEntry entry = _browser.Entries[i];
                string size = entry.Width > 0 && entry.Height > 0 ? $"{entry.Width}x{entry.Height}" : "—";
                string status = entry.IsValid
                    ? (entry.IsLegacy ? "Legacy" : "Ready")
                    : "Invalid";
                var row = new BrowserCatalogRow(
                    entry.DisplayName,
                    $"{size} · {entry.PlayerName} · {status}",
                    () => OnEntrySelected(entry));
                row.SetSelected(_browser.IsEntryPreviewed(entry.FullPath));
                byte[]? thumbnailPng = entry.ThumbnailPng is { Length: > 0 }
                    ? entry.ThumbnailPng
                    : PayloadImportListEntry.TryLoadThumbnail(entry.FullPath);
                if (thumbnailPng is { Length: > 0 })
                {
                    Texture2D? texture = PayloadTagIO.TryDecodeThumbnailPng(thumbnailPng);
                    if (texture != null)
                    {
                        row.SetThumbnail(texture);
                        _rowThumbnails.Add(texture);
                    }
                }

                _entryList.Add(row);
            }

            FinishListRebuild(
                _browser.EntryCount,
                Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.NoPayloadEntries"));
        }

        /// <summary>Shows the reserved Remote tab with an empty catalog.</summary>
        private void RebuildRemoteList()
        {
            // --- Remote import arrives later; keep the same empty-list chrome.
            DisposeRowThumbnails();
            _entryList.Clear();
            FinishListRebuild(0, Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.RemoteLater"));
            SetStatus(Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.RemoteLater"));
        }

        /// <summary>Rebuilds the Manifest checklist for the current page.</summary>
        private void RebuildManifestList()
        {
            // --- Draw the current 20-entry page from the cached manifest.
            DisposeRowThumbnails();
            _entryList.Clear();
            _lastManifestRevision = BrowserManifestSession.Revision;
            IReadOnlyList<ManifestEntry> page = BrowserManifestSession.CurrentPageEntries();
            int shown = 0;
            for (int i = 0; i < page.Count; i++)
            {
                _entryList.Add(new BrowserManifestRow(page[i], BrowserManifestSession.PlayerName));
                shown++;
            }

            FinishListRebuild(shown, Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Manifest.Empty"));
            _pageLabel.SetText($"{BrowserManifestSession.Page + 1}/{BrowserManifestSession.PageCount}", 0.8f, false);
        }

        /// <summary>Updates the empty label and scrollbar after a list rebuild.</summary>
        private void FinishListRebuild(int shown, string emptyText)
        {
            // --- Recalculate the list, then keep the scrollbar view in range.
            _entryList.Recalculate();
            float viewHeight = _payloadHost.GetInnerDimensions().Height;
            float listHeight = _entryList.GetTotalHeight();
            _entryScrollbar.SetView(viewHeight, Math.Max(viewHeight, listHeight));
            _emptyEntriesLabel.SetText(shown == 0 ? emptyText : string.Empty, 0.85f, false);
        }

        /// <summary>Rebuilds the payload footer actions for the current tab.</summary>
        private void RebuildFooter()
        {
            // --- Active shows Remove; Manifest shows paging and print/copy; Local and Remote stay empty.
            _footerHost.RemoveAllChildren();
            var row = TmodLayout.CreateHorizontalStack(spacing: 4f);
            TmodLayout.FillParent(row);
            _footerHost.Append(row);

            if (_tab == BrowserTab.Active)
            {
                row.Append(_removeButton);
                return;
            }

            if (_tab != BrowserTab.Manifest)
                return;

            row.Append(_prevPageButton);
            row.Append(_pageLabel);
            row.Append(_nextPageButton);
            row.Append(_printButton);
            row.Append(_copyButton);
        }

        private void RefreshPayloadSection(bool force)
        {
            _browser.RefreshActiveProjection();
            if (!force && _lastPanelRevision == _browser.PanelRevision)
            {
                RefreshProjectionFrameChrome();
                return;
            }

            _lastPanelRevision = _browser.PanelRevision;

            if (!_browser.TryBuildPanelState(out PayloadBrowserPanelState panel))
            {
                _activeProjection = null;
                ApplyPayloadPanel(PayloadBrowser.EmptyPanelState);
                RefreshProjectionFrameChrome();
                return;
            }

            _browser.TryGetActiveProjection(out Projection? projection);
            _activeProjection = projection;
            ApplyPayloadPanel(panel);
            RefreshProjectionFrameChrome();
        }

        private void ApplyPayloadPanel(PayloadBrowserPanelState panel)
        {
            if (!_projectNameEditing && _browser.HasPendingPreview)
                _committedProjectName = panel.ProjectName;

            if (_payloadThumbnail != null)
            {
                DisposeGpuTexture(_payloadThumbnail);
                _payloadThumbnail = null;
            }

            if (panel.EntryThumbnailPng is { Length: > 0 } previewThumb)
            {
                _payloadThumbnail = PayloadTagIO.TryDecodeThumbnailPng(previewThumb);
            }
            else if (panel.MakeThumbnailFromPayload && _activeProjection is { HasPayload: true } projection)
            {
                _payloadThumbnail = PayloadPreview.MakeThumbnail(
                    projection.Payload,
                    (int)(Theme.BrowserPayloadPanelWidth - Theme.BrowserPayloadInset * 2f - Theme.BrowserScrollbarWidth));
            }

            _payloadPreview?.SetThumbnail(_payloadThumbnail);
            _projectNameRow?.ApplyState(_committedProjectName, CreatePreviewContext());
            PayloadPreviewLayouts.RebuildGrouped(_previewList, panel, panel.HasProjection ? _payloadPreview : null);
            _previewList.Recalculate();
        }

        /// <summary>Tints the Projection frame cyan while an unapplied payload preview is active.</summary>
        private void RefreshProjectionFrameChrome()
        {
            // --- Match the world outline: cyan only for a pending preview.
            _projectionPanel.BorderColor = _browser.HasPendingPreview
                ? Theme.PrimaryAccent
                : Theme.InfoPageBorder;
        }

        private PayloadPreviewBuildContext CreatePreviewContext() =>
            new()
            {
                DisplayProjectName = _committedProjectName,
                ProjectNameEditing = _projectNameEditing,
                ToggleProjectNameEdit = ToggleProjectNameEdit
            };

        private void ToggleProjectNameEdit()
        {
            if (_projectNameEditing)
            {
                _projectNameRow?.CommitEditing();
                string committed = _projectNameRow?.GetCommittedName() ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(committed))
                    _committedProjectName = committed;
                _projectNameEditing = false;
                RefreshPayloadSection(force: true);
                return;
            }

            _projectNameEditing = true;
            _projectNameRow?.BeginEditing();
            RefreshPayloadSection(force: true);
        }

        private string GetExportProjectName()
        {
            if (_projectNameEditing)
                return _projectNameRow?.GetEditingName() ?? string.Empty;

            return _committedProjectName;
        }

        /// <summary>Resolves the current blueprint and requests the Manifest for that projection.</summary>
        private void RequestManifest()
        {
            // --- Convert a selection when needed, then load the manifest for the bound projection.
            _browser.TryResolveProjection(out Projection? projection, out _);
            BrowserManifestSession.Request(projection);
        }

        private void OnCancelPreview()
        {
            if (!_browser.CanCancelPreview)
                return;

            _browser.CancelPreview();
            RefreshPayloadSection(force: true);
            RebuildCurrentTab();
            SetStatus(Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.BrowserStatusReverted"));
        }

        private void OnEntrySelected(PayloadImportListEntry entry)
        {
            if (!_browser.TrySelectEntry(entry, out string? error))
            {
                string detail = string.IsNullOrWhiteSpace(error)
                    ? Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.BrowserStatusPreviewFailed")
                    : error;
                string name = string.IsNullOrWhiteSpace(entry.DisplayName) ? "payload" : entry.DisplayName;
                string line = $"Import preview failed for {name}: {detail}";
                Main.NewText(line, Color.OrangeRed);
                TABLog.Warn(line, "Payload");
                SetStatus(detail);
                return;
            }

            RefreshPayloadSection(force: true);
            RebuildLocalList();
            SetStatus(Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.BrowserStatusPreviewReady"));
        }

        /// <summary>Loads an Active blueprint payload onto the selected projection.</summary>
        private void OnActiveSelected(Blueprint blueprint)
        {
            // --- Preview that blueprint onto the selected projection without changing internal focus.
            if (!_browser.TryLoadBlueprint(blueprint, out string? error))
            {
                SetStatus(string.IsNullOrWhiteSpace(error)
                    ? Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.BrowserStatusPreviewFailed")
                    : error);
                RebuildActiveList();
                return;
            }

            RefreshPayloadSection(force: true);
            _activeSignature = string.Empty;
            RebuildActiveList();
            SetStatus(Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.BrowserStatusPreviewReady"));
        }

        /// <summary>Removes the internally focused Active blueprint when it is not paste-locked.</summary>
        private void OnRemoveActive()
        {
            // --- Clear the toolbox-focused selection, or remove the focused unlocked projection.
            Blueprint? focused = GetInternallyFocusedBlueprint();
            if (focused is Selection)
            {
                Player player = Main.LocalPlayer;
                if (player is { active: true })
                    ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
                RebuildActiveList();
                return;
            }

            if (focused is not Projection projection)
                return;

            if (!ModContent.GetInstance<ProjectionSystem>().RemoveProjection(projection))
            {
                SetStatus(Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.RemoveFailed"));
                return;
            }

            RebuildActiveList();
            RefreshPayloadSection(force: true);
        }

        /// <summary>Returns the blueprint that currently owns toolbox controls.</summary>
        private static Blueprint? GetInternallyFocusedBlueprint()
        {
            // --- Read the same frontmost defined selection or projection the toolbox uses.
            return ModContent.GetInstance<BlueprintSystem>().GetTopmostDefinedSelectionOrProjection();
        }

        private void OnImportCommit()
        {
            if (!_browser.CommitImport(out string? error))
            {
                string message = string.IsNullOrWhiteSpace(error)
                    ? Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.BrowserStatusApplyFailed")
                    : error;
                Main.NewText(message, Color.OrangeRed);
                SetStatus(message);
                return;
            }

            Main.NewText("Import applied to projection.", Color.LightGreen);
            RefreshPayloadSection(force: true);
            RebuildCurrentTab();
            SetStatus(Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.BrowserStatusApplied"));
        }

        private void OnExport()
        {
            string projectName = GetExportProjectName();
            if (!_browser.Export(projectName, out string? error))
            {
                string message = string.IsNullOrWhiteSpace(error)
                    ? Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.BrowserStatusExportFailed")
                    : error;
                Main.NewText($"Export failed: {message}", Color.OrangeRed);
                SetStatus(message);
                return;
            }

            _projectNameEditing = false;
            _projectNameRow?.EndTextEntry();
            _committedProjectName = PayloadBrowser.BuildDefaultProjectName();
            if (_searchField.IsWritingText)
                _searchField.ToggleTakingText();
            RebuildCurrentTab();
            RefreshPayloadSection(force: true);
            SetStatus(Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.BrowserStatusExported"));
        }

        /// <summary>Prints the current Manifest page to chat.</summary>
        private void OnPrintManifest()
        {
            // --- Print only the visible page of up to 20 entries.
            BrowserManifestSession.PrintCurrentPage();
            SetStatus(Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.PrintedPage"));
        }

        /// <summary>Copies the whole manifest to the operating-system clipboard.</summary>
        private void OnCopyManifest()
        {
            // --- Write the plain-text dump through the platform clipboard.
            try
            {
                ReLogic.OS.Platform.Get<ReLogic.OS.IClipboard>().Value = BrowserManifestSession.FormatClipboardText();
                SetStatus(Language.GetTextValue("Mods.TheArchitectsBlueprintMod.UI.Browser.CopiedManifest"));
            }
            catch (Exception ex)
            {
                SetStatus(ex.Message);
            }
        }

        private void OnPrevManifestPage()
        {
            BrowserManifestSession.SetPage(BrowserManifestSession.Page - 1);
            RebuildManifestList();
            RebuildFooter();
        }

        private void OnNextManifestPage()
        {
            BrowserManifestSession.SetPage(BrowserManifestSession.Page + 1);
            RebuildManifestList();
            RebuildFooter();
        }

        /// <summary>True when the current search text matches the given label.</summary>
        private bool MatchesSearch(string? label)
        {
            // --- Empty search shows every row.
            if (string.IsNullOrWhiteSpace(_searchText))
                return true;

            return !string.IsNullOrWhiteSpace(label)
                && label.Contains(_searchText.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private void SetStatus(string message)
        {
            _statusLabel.SetText(message ?? string.Empty, 0.75f, false);
        }

    }
}
