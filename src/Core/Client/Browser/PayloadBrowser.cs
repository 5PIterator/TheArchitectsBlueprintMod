using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace TheArchitectsBlueprintMod.Core
{
    public enum PayloadSortMode
    {
        ModifiedDesc,
        ModifiedAsc,
        NameAsc,
        NameDesc,
        SizeDesc
    }

    public enum PayloadFilterMode
    {
        All,
        ValidOnly,
        InvalidOnly,
        MissingMods,
        LegacyOnly
    }

    public enum PayloadExportFormat
    {
        CompactTab,
        ReadableJson,
    }

    /// <summary>Payload detail panel fields for the browser UI.</summary>
    public readonly record struct PayloadBrowserPanelState(
        bool HasProjection,
        string ProjectName,
        string AuthorName,
        byte[]? EntryThumbnailPng,
        bool MakeThumbnailFromPayload,
        IReadOnlyDictionary<string, string> Metadata);

    /// <summary>Client-side payload browser session: projection preview, file catalog, and I/O actions.</summary>
    public sealed class PayloadBrowser
    {
        private static PayloadBrowser? _active;
        private static readonly Projection?[] _payloadIoHighlight = new Projection[Main.maxPlayers];

        private readonly List<PayloadImportListEntry> _allEntries = [];
        private readonly List<PayloadImportListEntry> _filteredEntries = [];
        private readonly Dictionary<int, ProjectionSnapshot> _snapshots = [];

        private Projection? _activeProjection;
        private string _searchText = string.Empty;
        private PayloadSortMode _sortMode = PayloadSortMode.ModifiedDesc;
        private PayloadFilterMode _filterMode = PayloadFilterMode.All;
        private bool _exportAsReadableJson;
        private string? _previewedEntryPath;
        private int _panelRevision;

        private sealed class ProjectionSnapshot
        {
            public ProjectionSnapshot(Projection projection, Payload payload)
            {
                Projection = projection;
                Payload = payload;
            }

            public Projection Projection { get; }
            public Payload Payload { get; set; }
            public bool PreviewDirty { get; set; }
        }

        public static bool HasActive => _active is not null;

        public static bool TryGetActive(out PayloadBrowser? browser)
        {
            browser = _active;
            return browser is not null;
        }

        public IReadOnlyList<PayloadImportListEntry> Entries => _filteredEntries;

        public int EntryCount => _filteredEntries.Count;

        public PayloadSortMode SortMode => _sortMode;

        public PayloadFilterMode FilterMode => _filterMode;

        public bool ExportAsReadableJson
        {
            get => _exportAsReadableJson;
            set => _exportAsReadableJson = value;
        }

        public int PanelRevision => _panelRevision;

        public string? PreviewedEntryPath => _previewedEntryPath;

        public bool HasPendingPreview =>
            !string.IsNullOrWhiteSpace(_previewedEntryPath) || IsActivePreviewDirty();

        public bool CanCancelPreview => HasPendingPreview;

        public bool CanCommitImport => HasPendingPreview && _activeProjection is not null;

        public bool CanExport =>
            _activeProjection is Projection projection
            && projection.IsDefined
            && !projection.IsLocked
            && projection.HasPayload
            && !Main.dedServ
            && !Main.gameMenu;

        /// <summary>Returns true when the given path is the active import preview.</summary>
        public bool IsEntryPreviewed(string? fullPath)
        {
            // --- Compare against the stored preview path with ordinal ignore-case.
            if (string.IsNullOrWhiteSpace(fullPath) || string.IsNullOrWhiteSpace(_previewedEntryPath))
                return false;

            return string.Equals(_previewedEntryPath, fullPath, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool TryGetPayloadIoHighlight(Player player, out Projection? projection)
        {
            ArgumentNullException.ThrowIfNull(player);
            int who = player.whoAmI;
            if ((uint)who >= _payloadIoHighlight.Length)
            {
                projection = null;
                return false;
            }

            projection = _payloadIoHighlight[who];
            return projection is not null;
        }

        public static PayloadBrowser? Open(Projection? projection = null)
        {
            Close(commitActivePreview: false);
            var browser = new PayloadBrowser();
            _active = browser;

            if (projection is not null && CanUseProjection(projection, requirePayload: false))
                browser.SetActiveProjection(projection);
            else if (!browser.TryResolveProjection(out _, out _))
                browser.ClearActiveProjection();

            browser.ReloadEntries();
            return browser;
        }

        /// <summary>Resolves the current blueprint into a projection for a browser action.</summary>
        public bool TryResolveProjection(out Projection? projection, out string? error)
        {
            // --- Read the frontmost blueprint, convert a selection when needed, then bind the frame.

            error = null;
            projection = null;
            if (!BlueprintCommands.TryEnsureProjection(out projection) || projection is null)
            {
                error = "No projection selected.";
                ClearActiveProjection();
                return false;
            }

            SetActiveProjection(projection);
            return true;
        }

        public static void Close(bool commitActivePreview = false)
        {
            if (_active is null)
                return;

            _active.CloseSession(commitActivePreview);
            _active = null;
        }

        public void SetSearch(string text)
        {
            _searchText = text ?? string.Empty;
            ApplyEntryQuery();
        }

        public void SetSort(PayloadSortMode mode)
        {
            _sortMode = mode;
            ApplyEntryQuery();
        }

        public void SetFilter(PayloadFilterMode mode)
        {
            _filterMode = mode;
            ApplyEntryQuery();
        }

        public void ReloadEntries()
        {
            _allEntries.Clear();
            _allEntries.AddRange(PayloadImportListEntry.DiscoverInDirectory(PayloadSerialization.GetPayloadDirectory()));
            ApplyEntryQuery();
        }

        public bool TryGetActiveProjection(out Projection? projection)
        {
            if (_activeProjection is not Projection active)
            {
                projection = null;
                return false;
            }

            projection = active;
            return true;
        }

        /// <summary>Updates the Projection frame from the current blueprint without converting a selection.</summary>
        public void RefreshActiveProjection()
        {
            // --- Show the frontmost projection, or idle when the current blueprint is a selection.

            Blueprint? current = ModContent.GetInstance<BlueprintSystem>().GetTopmostDefinedSelectionOrProjection();
            if (current is Projection projection && CanUseProjection(projection, requirePayload: false))
            {
                if (!ReferenceEquals(_activeProjection, projection))
                    SetActiveProjection(projection);
                return;
            }

            if (_activeProjection is not null)
                ClearActiveProjection();
        }

        public bool TryBuildPanelState(out PayloadBrowserPanelState state)
        {
            if (_activeProjection is not Projection projection)
            {
                state = default;
                return false;
            }

            PayloadImportListEntry? previewEntry = FindPreviewedEntry();
            byte[]? previewThumb = previewEntry?.ThumbnailPng;
            if (previewThumb is not { Length: > 0 } && previewEntry is PayloadImportListEntry preview)
                previewThumb = PayloadImportListEntry.TryLoadThumbnail(preview.FullPath);

            state = new PayloadBrowserPanelState(
                HasProjection: true,
                ProjectName: previewEntry?.DisplayName ?? BuildDefaultProjectName(),
                AuthorName: previewEntry?.PlayerName
                    ?? (projection.HasPayload ? Main.LocalPlayer.name : PayloadMetadata.UnknownPlayer),
                EntryThumbnailPng: previewThumb,
                MakeThumbnailFromPayload: previewThumb is not { Length: > 0 } && projection.HasPayload,
                Metadata: BuildMetadata(projection, previewEntry));
            return true;
        }

        public static PayloadBrowserPanelState EmptyPanelState => new(
            HasProjection: false,
            ProjectName: string.Empty,
            AuthorName: PayloadMetadata.UnknownPlayer,
            EntryThumbnailPng: null,
            MakeThumbnailFromPayload: false,
            Metadata: new Dictionary<string, string>());

        /// <summary>Previews a catalog entry onto the active projection without committing.</summary>
        public bool TrySelectEntry(PayloadImportListEntry entry, out string? error)
        {
            // --- Reject invalids, no-op if already previewed, else load payload onto the projection.

            error = null;
            if (!entry.IsValid)
            {
                error = string.IsNullOrWhiteSpace(entry.ErrorSummary)
                    ? "Payload entry is invalid."
                    : entry.ErrorSummary;
                return false;
            }

            // Keep the same preview active when the user re-clicks the selected entry.
            if (IsEntryPreviewed(entry.FullPath))
                return true;

            if (!TryResolveProjection(out Projection? projection, out error) || projection is null)
                return false;

            if (projection.IsLocked)
            {
                error = "Projection is locked while a paste is running.";
                return false;
            }

            if (!PayloadSerialization.TryReadPayloadFromFile(entry.FullPath, out Payload payload, out PayloadDocumentInfo docInfo, out error))
                return false;

            ApplyPreviewPayload(projection, payload, docInfo.ModsLoaded);
            _previewedEntryPath = entry.FullPath;
            SyncPayloadIoHighlight();
            BumpPanel();
            return true;
        }

        /// <summary>Previews a live selection or projection payload onto the selected projection.</summary>
        public bool TryLoadBlueprint(Blueprint blueprint, out string? error)
        {
            // --- Reject missing targets, then preview either a cloned projection payload or a world copy of the selection.

            error = null;
            ArgumentNullException.ThrowIfNull(blueprint);

            if (!TryResolveProjection(out Projection? projection, out error) || projection is null)
                return false;

            if (projection.IsLocked)
            {
                error = "Projection is locked while a paste is running.";
                return false;
            }

            if (blueprint is Projection source)
            {
                if (!source.HasPayload)
                {
                    error = "Projection has no payload.";
                    return false;
                }

                ApplyPreviewPayload(projection, Payload.FromClone(source.Payload), metadataModsLoaded: null);
                _previewedEntryPath = null;
                SyncPayloadIoHighlight();
                BumpPanel();
                return true;
            }

            if (blueprint is Selection selection && selection.IsDefined)
            {
                Payload payload = Payload.FromWorld(selection.SourceArea);
                if (!payload.IsDefined)
                {
                    error = "Selection has no payload.";
                    return false;
                }

                ApplyPreviewPayload(projection, payload, metadataModsLoaded: null);
                _previewedEntryPath = null;
                SyncPayloadIoHighlight();
                BumpPanel();
                return true;
            }

            error = "Blueprint cannot be loaded onto the selected projection.";
            return false;
        }

        public void CancelPreview()
        {
            RevertActiveImportPreview();
            _previewedEntryPath = null;
            SyncPayloadIoHighlight();
            BumpPanel();
        }

        /// <summary>Commits the pending import preview into the projection snapshot.</summary>
        public bool CommitImport(out string? error)
        {
            // --- Require a pending preview, then promote the live projection state into the snapshot.

            error = null;
            if (!HasPendingPreview)
            {
                error = "No import preview to apply.";
                return false;
            }

            if (!TryResolveProjection(out Projection? projection, out error) || projection is null)
                return false;

            EnsureSnapshot(projection);
            ProjectionSnapshot snapshot = _snapshots[projection.OverlayInstanceKey];
            snapshot.Payload = projection.HasPayload ? Payload.FromClone(projection.Payload) : Payload.Empty;
            snapshot.PreviewDirty = false;
            _previewedEntryPath = null;
            SyncPayloadIoHighlight();
            BumpPanel();
            return true;
        }

        public bool Export(string projectName, out string? error)
        {
            error = null;
            if (!TryResolveProjection(out Projection? projection, out error) || projection is null)
                return false;

            if (projection.IsLocked || !CanUseProjection(projection, requirePayload: true))
            {
                error = "Projection cannot be exported in current state.";
                return false;
            }

            string displayName = string.IsNullOrWhiteSpace(projectName)
                ? BuildDefaultProjectName()
                : projectName.Trim();
            string extension = _exportAsReadableJson
                ? PayloadSerialization.ReadablePayloadFileExtension
                : PayloadSerialization.PayloadFileExtension;
            string path = GetAvailablePayloadPath(displayName, extension);
            PayloadExportFormat format = _exportAsReadableJson
                ? PayloadExportFormat.ReadableJson
                : PayloadExportFormat.CompactTab;
            if (!PayloadSerialization.TryWriteExportedWrapper(projection, displayName, path, format, out error))
                return false;

            Main.NewText($"Exported payload: {Path.GetFileName(path)}", Color.LightGreen);
            ReloadEntries();
            return true;
        }

        public static string BuildDefaultProjectName() => $"TABPayload{DateTime.Now:yyyyMMdd_HHmmss}";

        /// <summary>Builds a short hover summary for a payload catalog entry.</summary>
        public static string BuildEntryHoverText(PayloadImportListEntry entry)
        {
            // --- Assemble name/author/size/compat/filename; keep detail metadata out of the tooltip.

            var sb = new StringBuilder();
            sb.AppendLine(entry.DisplayName);
            sb.AppendLine($"Author: {entry.PlayerName}");

            if (entry.Width > 0 && entry.Height > 0)
                sb.AppendLine($"Size: {entry.Width}x{entry.Height}");

            if (entry.IsLegacy)
                sb.AppendLine("Legacy format");

            if (entry.ModsLoaded is { Count: > 0 })
            {
                IReadOnlyList<string> missing = PayloadCompatibility.ComputeMissingMods(entry.ModsLoaded);
                if (missing.Count > 0)
                    sb.AppendLine($"Missing mods: {string.Join(", ", missing)}");
                else
                    sb.AppendLine("Dependencies: available");
            }

            sb.AppendLine(Path.GetFileName(entry.FullPath));
            if (!entry.IsValid && !string.IsNullOrWhiteSpace(entry.ErrorSummary))
                sb.Append(entry.ErrorSummary);

            return sb.ToString();
        }

        private void CloseSession(bool commitActivePreview)
        {
            if (commitActivePreview)
                CommitImport(out _);

            var touchedOwners = new HashSet<int>();
            foreach (ProjectionSnapshot snapshot in _snapshots.Values)
            {
                touchedOwners.Add(snapshot.Projection.Owner);
                if (snapshot.PreviewDirty)
                    RestoreSnapshot(snapshot);
            }

            foreach (int owner in touchedOwners)
                EndPayloadIoHighlightForOwner(owner);

            _snapshots.Clear();
            _activeProjection = null;
            _previewedEntryPath = null;
        }

        private void ApplyEntryQuery()
        {
            _filteredEntries.Clear();
            _filteredEntries.AddRange(ApplyQuery(_allEntries, _searchText, _sortMode, _filterMode));
        }

        private static List<PayloadImportListEntry> ApplyQuery(
            IReadOnlyList<PayloadImportListEntry> source,
            string searchText,
            PayloadSortMode sort,
            PayloadFilterMode filter)
        {
            IEnumerable<PayloadImportListEntry> query = source;

            if (!string.IsNullOrWhiteSpace(searchText))
            {
                string needle = searchText.Trim();
                query = query.Where(entry => MatchesSearch(entry, needle));
            }

            query = filter switch
            {
                PayloadFilterMode.ValidOnly => query.Where(e => e.IsValid),
                PayloadFilterMode.InvalidOnly => query.Where(e => !e.IsValid),
                PayloadFilterMode.LegacyOnly => query.Where(e => e.IsLegacy),
                PayloadFilterMode.MissingMods => query.Where(HasMissingMods),
                _ => query
            };

            return Sort(query, sort).ToList();
        }

        private static bool MatchesSearch(PayloadImportListEntry entry, string needle) =>
            Contains(entry.DisplayName, needle)
            || Contains(entry.PlayerName, needle)
            || Contains(Path.GetFileName(entry.FullPath), needle)
            || MatchesMods(entry.ModsLoaded, needle);

        private static bool MatchesMods(IReadOnlyList<string>? mods, string needle)
        {
            if (mods is not { Count: > 0 })
                return false;

            for (int i = 0; i < mods.Count; i++)
            {
                if (Contains(mods[i], needle))
                    return true;
            }

            return false;
        }

        private static bool Contains(string? haystack, string needle) =>
            haystack != null && haystack.Contains(needle, StringComparison.OrdinalIgnoreCase);

        private static bool HasMissingMods(PayloadImportListEntry entry)
        {
            if (entry.ModsLoaded is not { Count: > 0 })
                return false;

            return PayloadCompatibility.ComputeMissingMods(entry.ModsLoaded).Count > 0;
        }

        private static IEnumerable<PayloadImportListEntry> Sort(
            IEnumerable<PayloadImportListEntry> query,
            PayloadSortMode sort) =>
            sort switch
            {
                PayloadSortMode.ModifiedAsc => query.OrderBy(GetModifiedUtc),
                PayloadSortMode.NameAsc => query.OrderBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase),
                PayloadSortMode.NameDesc => query.OrderByDescending(e => e.DisplayName, StringComparer.OrdinalIgnoreCase),
                PayloadSortMode.SizeDesc => query.OrderByDescending(e => e.Width * e.Height),
                _ => query.OrderByDescending(GetModifiedUtc)
            };

        private static DateTime GetModifiedUtc(PayloadImportListEntry entry)
        {
            try
            {
                return File.GetLastWriteTimeUtc(entry.FullPath);
            }
            catch
            {
                return DateTime.MinValue;
            }
        }

        /// <summary>Resolves the previewed catalog entry from the full catalog, ignoring filters.</summary>
        private PayloadImportListEntry? FindPreviewedEntry()
        {
            // --- Scan all discovered entries so search/filter cannot drop preview metadata.

            if (string.IsNullOrWhiteSpace(_previewedEntryPath))
                return null;

            for (int i = 0; i < _allEntries.Count; i++)
            {
                if (string.Equals(_allEntries[i].FullPath, _previewedEntryPath, StringComparison.OrdinalIgnoreCase))
                    return _allEntries[i];
            }

            return null;
        }

        private static IReadOnlyDictionary<string, string> BuildMetadata(
            Projection projection,
            PayloadImportListEntry? previewEntry)
        {
            var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (previewEntry is PayloadImportListEntry entry)
            {
                TryAdd(metadata, PayloadMetadataKeys.PlayerName, entry.PlayerName);
                TryAdd(metadata, PayloadMetadataKeys.CreatedUtc, PayloadMetadata.FormatUtcDisplay(entry.CreatedUtc));
                TryAdd(metadata, PayloadMetadataKeys.Modified, PayloadMetadata.FormatUtcDisplay(entry.ModifiedUtc));
                TryAdd(metadata, PayloadMetadataKeys.ModVersion, entry.ModVersion);
                TryAdd(metadata, PayloadMetadataKeys.TerrariaVersion, entry.TerrariaVersion);
                if (entry.Width > 0 && entry.Height > 0)
                    TryAdd(metadata, PayloadMetadataKeys.Dimensions, $"{entry.Width}x{entry.Height}");
                if (entry.ModsLoaded is { Count: > 0 })
                {
                    TryAdd(metadata, PayloadMetadataKeys.ModsLoaded, string.Join(", ", entry.ModsLoaded));
                    IReadOnlyList<string> missing = PayloadCompatibility.ComputeMissingMods(entry.ModsLoaded);
                    if (missing.Count > 0)
                        TryAdd(metadata, PayloadMetadataKeys.MissingMods, string.Join(", ", missing));
                }

                return metadata;
            }

            if (projection.HasPayload)
            {
                TryAdd(
                    metadata,
                    PayloadMetadataKeys.Dimensions,
                    $"{projection.Payload.Width}x{projection.Payload.Height}");
            }

            TryAdd(metadata, PayloadMetadataKeys.PlayerName, Main.LocalPlayer?.name);
            TryAdd(
                metadata,
                PayloadMetadataKeys.ModVersion,
                ModContent.GetInstance<global::TheArchitectsBlueprintMod.TheArchitectsBlueprintMod>().Version.ToString());
            TryAdd(metadata, PayloadMetadataKeys.TerrariaVersion, Main.versionNumber);
            return metadata;
        }

        private static void TryAdd(Dictionary<string, string> metadata, string key, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return;

            metadata[key] = value.Trim();
        }

        /// <summary>Writes a preview payload onto the selected projection and marks the snapshot dirty.</summary>
        private void ApplyPreviewPayload(
            Projection projection,
            Payload payload,
            IReadOnlyList<string>? metadataModsLoaded)
        {
            // --- Snapshot the live projection once, then apply the preview payload.

            EnsureSnapshot(projection);
            projection.SetPayload(payload, metadataModsLoaded);
            projection.RefreshInventories();
            _snapshots[projection.OverlayInstanceKey].PreviewDirty = true;
        }

        /// <summary>True when the selected projection currently holds an unapplied preview.</summary>
        private bool IsActivePreviewDirty()
        {
            // --- Read the selected projection snapshot flag when one exists.

            if (_activeProjection is not Projection projection)
                return false;

            return _snapshots.TryGetValue(projection.OverlayInstanceKey, out ProjectionSnapshot snapshot)
                && snapshot.PreviewDirty;
        }

        private void RevertActiveImportPreview()
        {
            if (_activeProjection is not Projection projection)
                return;

            if (!_snapshots.TryGetValue(projection.OverlayInstanceKey, out ProjectionSnapshot snapshot) || !snapshot.PreviewDirty)
                return;

            RestoreSnapshot(snapshot);
            snapshot.PreviewDirty = false;
        }

        private void SetActiveProjection(Projection projection)
        {
            ArgumentNullException.ThrowIfNull(projection);
            if (!CanUseProjection(projection, requirePayload: false))
                return;

            if (_activeProjection is Projection previous && !ReferenceEquals(previous, projection))
            {
                RevertProjectionPreviewIfDirty(previous);
                EndPayloadIoHighlightForOwner(previous.Owner);
                _previewedEntryPath = null;
            }

            _activeProjection = projection;
            EnsureSnapshot(projection);
            SyncPayloadIoHighlight();
            BumpPanel();
        }

        private void ClearActiveProjection()
        {
            if (_activeProjection is not Projection active)
                return;

            RevertProjectionPreviewIfDirty(active);
            EndPayloadIoHighlightForOwner(active.Owner);
            _activeProjection = null;
            _previewedEntryPath = null;
            BumpPanel();
        }

        private void RevertProjectionPreviewIfDirty(Projection projection)
        {
            if (!_snapshots.TryGetValue(projection.OverlayInstanceKey, out ProjectionSnapshot snapshot) || !snapshot.PreviewDirty)
                return;

            RestoreSnapshot(snapshot);
            snapshot.PreviewDirty = false;
        }

        private void EnsureSnapshot(Projection projection)
        {
            if (_snapshots.ContainsKey(projection.OverlayInstanceKey))
                return;

            Payload payload = projection.HasPayload ? Payload.FromClone(projection.Payload) : Payload.Empty;
            _snapshots[projection.OverlayInstanceKey] = new ProjectionSnapshot(projection, payload);
        }

        /// <summary>Restores the snapshot payload without moving the projection or changing cut.</summary>
        private static void RestoreSnapshot(ProjectionSnapshot snapshot)
        {
            // --- Reapply only the stored payload at the projection's current origin.

            Projection projection = snapshot.Projection;
            if (Main.dedServ || Main.gameMenu || !projection.IsDefined)
                return;

            // Keep the live cut flag; SetPayload may clear it when the restored payload is empty.
            bool cutSource = projection.CutSource;
            projection.SetPayload(snapshot.Payload);
            if (projection.HasPayload)
                projection.SetCut(cutSource);
            projection.RefreshInventories();
            snapshot.PreviewDirty = false;
        }

        /// <summary>Shows the cyan outline only while the selected projection has an unapplied preview.</summary>
        private void SyncPayloadIoHighlight()
        {
            // --- Begin the outline for a dirty preview; otherwise drop it for the active owner.

            if (_activeProjection is Projection projection && HasPendingPreview)
            {
                BeginPayloadIoHighlight(projection);
                return;
            }

            if (_activeProjection is Projection active)
                EndPayloadIoHighlightForOwner(active.Owner);
        }

        private static void BeginPayloadIoHighlight(Projection projection)
        {
            ArgumentNullException.ThrowIfNull(projection);
            int who = projection.Owner;
            if ((uint)who >= _payloadIoHighlight.Length)
                return;

            _payloadIoHighlight[who] = projection;
            projection.UpdateOverlay();
        }

        private static void EndPayloadIoHighlightForOwner(int ownerWhoAmI)
        {
            if ((uint)ownerWhoAmI >= _payloadIoHighlight.Length || _payloadIoHighlight[ownerWhoAmI] is null)
                return;

            _payloadIoHighlight[ownerWhoAmI] = null;
            Player player = Main.player[ownerWhoAmI];
            if (player.active)
                ModContent.GetInstance<ProjectionSystem>().UpdateProjectionOverlay(player);
        }

        private static string GetAvailablePayloadPath(string projectName, string extension)
        {
            string safeName = SanitizeFileName(projectName);
            string dir = PayloadSerialization.GetPayloadDirectory();
            string path = Path.Combine(dir, safeName + extension);
            int suffix = 2;
            while (File.Exists(path))
            {
                path = Path.Combine(dir, $"{safeName}_{suffix}{extension}");
                suffix++;
            }

            return path;
        }

        private static string SanitizeFileName(string projectName)
        {
            string sanitized = PayloadSerialization.SanitizeFileName(projectName);
            return string.IsNullOrWhiteSpace(sanitized)
                ? BuildDefaultProjectName()
                : sanitized;
        }

        private static bool CanUseProjection(Projection projection, bool requirePayload)
        {
            if (Main.dedServ || Main.gameMenu)
                return false;

            if (!projection.IsDefined)
                return false;

            if (requirePayload && !projection.HasPayload)
            {
                Main.NewText("Export failed: projection has no payload.", Color.OrangeRed);
                return false;
            }

            return true;
        }

        private void BumpPanel() => _panelRevision++;
    }
}
