#if DEBUG
#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Core.Preview;
using TheArchitectsBlueprintMod.Debug;
using TheArchitectsBlueprintMod.UI.Style;

namespace TheArchitectsBlueprintMod.Core.TestCases.BrowserTests
{
    /// <summary>Times payload browser catalog, read, preview, and thumbnail work for two saved files.</summary>
    internal static class PayloadBrowserBenchmark
    {
        private const int WarmupPasses = 1;
        private const int MeasuredPasses = 3;

        private static readonly string[] SubjectFileNames =
        [
            "TABPayload20261121_161347.tab.json",
            "TABPayload20261121_161357.tab",
        ];

        private readonly record struct Sample(string Stage, int Pass, double Milliseconds, long Bytes);

        private readonly record struct SubjectFile(string FullPath, long Length);

        /// <summary>Runs the browser benchmark and returns a one-line headline for chat.</summary>
        public static string Run(Player player)
        {
            // --- Time cold warmup and warm repeats, then log min, median, and max.

            ArgumentNullException.ThrowIfNull(player);

            // Unknown categories share the Other tag. Fall back so a disabled tag cannot hide the report.
            string category = TABLog.IsCategoryEnabled("Benchmark")
                ? "Benchmark"
                : TABLog.GenericCategory;

            var samples = new List<Sample>();

            // Queue one report line without echoing it to chat.
            void Report(string message) =>
                TABLog.Info(message, category, chatColor: null, ownerPlayer: null, echoToChat: false);

            // Render a byte count as B, KB, or MB.
            string FormatBytes(long bytes)
            {
                // --- Pick the largest unit that keeps the value readable.
                double abs = Math.Abs((double)bytes);
                if (abs >= 1024d * 1024d)
                    return (bytes / (1024d * 1024d)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
                if (abs >= 1024d)
                    return (bytes / 1024d).ToString("0.0", CultureInfo.InvariantCulture) + " KB";
                return bytes.ToString(CultureInfo.InvariantCulture) + " B";
            }

            // Render a duration in milliseconds, or seconds once it reaches one second.
            string FormatMs(double milliseconds)
            {
                // --- Use seconds only for the long stages so short stages stay precise.
                if (milliseconds >= 1000d)
                    return (milliseconds / 1000d).ToString("0.00", CultureInfo.InvariantCulture) + " s";
                return milliseconds.ToString("0.0", CultureInfo.InvariantCulture) + " ms";
            }

            // Time one stage, record the sample, and write its log line.
            void Time(int pass, string stage, Func<string> action)
            {
                // --- Measure allocations and elapsed time around the stage, then log the detail it returns.

                long before = GC.GetTotalAllocatedBytes(false);
                var watch = Stopwatch.StartNew();
                string detail = action();
                watch.Stop();
                long allocated = GC.GetTotalAllocatedBytes(false) - before;
                double milliseconds = watch.Elapsed.TotalMilliseconds;

                samples.Add(new Sample(stage, pass, milliseconds, allocated));

                string passLabel = pass < WarmupPasses ? "warmup" : "pass " + pass.ToString(CultureInfo.InvariantCulture);
                Report(
                    "  " + passLabel
                    + " | " + stage
                    + " | " + FormatMs(milliseconds)
                    + " | alloc " + FormatBytes(allocated)
                    + " | " + detail);
            }

            Report("payload browser benchmark");
            Report(
                "warmup is the cold run and is excluded from the summary. measured passes are warm. "
                + "io stages run after the browser sequence. the UI widget is not opened. "
                + "a GC collection runs before each pass.");
            if (TABLog.IsDebugEnabled)
                Report("debug logging is on, so SetPayload traces are inside browser.select.");

            if (PayloadBrowser.HasActive)
            {
                Report("closed an already open browser session before the run.");
                PayloadBrowser.Close();
            }

            string directory = PayloadSerialization.GetPayloadDirectory();
            Report("directory " + directory);

            // Resolve the two named files in the payload directory the browser scans.
            var subjects = new List<SubjectFile>();
            for (int i = 0; i < SubjectFileNames.Length; i++)
            {
                string path = Path.Combine(directory, SubjectFileNames[i]);
                if (!File.Exists(path))
                {
                    Report("missing subject " + path);
                    continue;
                }

                long length = new FileInfo(path).Length;
                subjects.Add(new SubjectFile(path, length));
                Report("subject " + SubjectFileNames[i] + " " + FormatBytes(length));
            }

            if (subjects.Count == 0)
            {
                TABLog.Flush();
                return "Payload browser benchmark found none of the subject files.";
            }

            Point origin = TestChamberSystem.Instance.HasOrigin
                ? TestChamberSystem.Instance.Origin
                : new Point((int)(player.Center.X / 16f), (int)(player.Center.Y / 16f));
            Report(
                TestChamberSystem.Instance.HasOrigin
                    ? "anchor chamber origin (" + origin.X + "," + origin.Y + ")"
                    : "anchor player tile (" + origin.X + "," + origin.Y + ")");
            TABLog.Flush();

            int totalPasses = WarmupPasses + MeasuredPasses;
            for (int pass = 0; pass < totalPasses; pass++)
            {
                // Collect leftover payload graphs. Do not wait on finalizers; that can deadlock the game thread.
                GC.Collect();

                string passLabel = pass < WarmupPasses ? "warmup (cold)" : "pass " + pass.ToString(CultureInfo.InvariantCulture);
                Report(passLabel);
                TABLog.Flush();

                Projection? projection = null;
                bool touchedSelection = false;
                try
                {
                    SelectionSystem selectionSystem = ModContent.GetInstance<SelectionSystem>();
                    selectionSystem.NewSelection(player);
                    touchedSelection = true;
                    selectionSystem.SetPoints(player, origin, origin);
                    Core.Selection selection = selectionSystem.GetSelection();
                    if (selection is not { IsDefined: true })
                    {
                        Report("  selection was not defined. browser stages skipped.");
                    }
                    else
                    {
                        projection = ModContent.GetInstance<ProjectionSystem>().NewProjection(
                            player,
                            selection,
                            copyWorldPayload: false);
                        if (projection is null)
                        {
                            Report("  NewProjection failed. browser stages skipped.");
                        }
                        else
                        {
                            PayloadBrowser? browser = null;
                            Time(pass, "browser.open", () =>
                            {
                                browser = PayloadBrowser.Open(projection);
                                return "entries=" + (browser?.EntryCount ?? 0).ToString(CultureInfo.InvariantCulture);
                            });

                            if (browser is null)
                            {
                                Report("  browser did not open.");
                            }
                            else
                            {
                                PayloadBrowser session = browser;
                                Time(pass, "browser.query", () =>
                                {
                                    // Narrow to one subject, then restore the full catalog.
                                    session.SetSearch("161347");
                                    session.SetSort(PayloadSortMode.SizeDesc);
                                    session.SetFilter(PayloadFilterMode.ValidOnly);
                                    int shown = session.EntryCount;
                                    session.SetSearch(string.Empty);
                                    session.SetFilter(PayloadFilterMode.All);
                                    session.SetSort(PayloadSortMode.ModifiedDesc);
                                    return "needle=161347 shown="
                                        + shown.ToString(CultureInfo.InvariantCulture)
                                        + " restored="
                                        + session.EntryCount.ToString(CultureInfo.InvariantCulture);
                                });

                                for (int s = 0; s < subjects.Count; s++)
                                {
                                    string path = subjects[s].FullPath;
                                    string name = Path.GetFileName(path);
                                    PayloadImportListEntry? found = null;
                                    for (int i = 0; i < session.EntryCount; i++)
                                    {
                                        PayloadImportListEntry candidate = session.Entries[i];
                                        if (string.Equals(candidate.FullPath, path, StringComparison.OrdinalIgnoreCase)
                                            || string.Equals(
                                                Path.GetFileName(candidate.FullPath),
                                                name,
                                                StringComparison.OrdinalIgnoreCase))
                                        {
                                            found = candidate;
                                            break;
                                        }
                                    }

                                    if (found is null)
                                    {
                                        Report("  " + name + " was not in the catalog.");
                                        continue;
                                    }

                                    PayloadImportListEntry entry = found.Value;
                                    string entrySize = entry.Width.ToString(CultureInfo.InvariantCulture)
                                        + "x"
                                        + entry.Height.ToString(CultureInfo.InvariantCulture);
                                    int pngBytes = entry.ThumbnailPng?.Length ?? 0;

                                    Time(pass, "browser.select " + name, () =>
                                    {
                                        bool selected = session.TrySelectEntry(entry, out string? error);
                                        return selected
                                            ? "ok " + entrySize + " png=" + pngBytes.ToString(CultureInfo.InvariantCulture)
                                            : "failed: " + (error ?? "unknown");
                                    });

                                    Time(pass, "browser.panel " + name, () =>
                                    {
                                        if (!session.TryBuildPanelState(out PayloadBrowserPanelState state))
                                            return "no panel";

                                        return "meta="
                                            + state.Metadata.Count.ToString(CultureInfo.InvariantCulture)
                                            + " bake="
                                            + state.MakeThumbnailFromPayload.ToString();
                                    });

                                    Time(pass, "browser.thumbnail " + name, () =>
                                    {
                                        // Follow the widget: decode a stored png, otherwise bake from the payload.
                                        Texture2D? texture = null;
                                        try
                                        {
                                            if (entry.ThumbnailPng is { Length: > 0 } png)
                                            {
                                                texture = PayloadTagIO.TryDecodeThumbnailPng(png);
                                                return texture is null
                                                    ? "decode failed bytes=" + png.Length.ToString(CultureInfo.InvariantCulture)
                                                    : "decode "
                                                        + texture.Width.ToString(CultureInfo.InvariantCulture)
                                                        + "x"
                                                        + texture.Height.ToString(CultureInfo.InvariantCulture);
                                            }

                                            if (!session.TryGetActiveProjection(out Projection? active)
                                                || active is not { HasPayload: true })
                                                return "bake skipped (no payload)";

                                            texture = PayloadPreview.MakeThumbnail(
                                                active.Payload,
                                                (int)Theme.BrowserPayloadThumbnailSize);
                                            return texture is null
                                                ? "bake returned null"
                                                : "bake "
                                                    + texture.Width.ToString(CultureInfo.InvariantCulture)
                                                    + "x"
                                                    + texture.Height.ToString(CultureInfo.InvariantCulture);
                                        }
                                        catch (Exception ex)
                                        {
                                            return "failed: " + ex.GetType().Name + ": " + ex.Message;
                                        }
                                        finally
                                        {
                                            texture?.Dispose();
                                        }
                                    });

                                    Time(pass, "browser.cancel " + name, () =>
                                    {
                                        session.CancelPreview();
                                        return session.HasPendingPreview ? "still pending" : "reverted";
                                    });
                                }

                                Time(pass, "browser.close", () =>
                                {
                                    PayloadBrowser.Close();
                                    return PayloadBrowser.HasActive ? "still active" : "closed";
                                });
                            }
                        }
                    }

                    // Attribute catalog peek and full parse after the browser has already touched the files.
                    for (int s = 0; s < subjects.Count; s++)
                    {
                        string path = subjects[s].FullPath;
                        string name = Path.GetFileName(path);
                        long length = subjects[s].Length;

                        Time(pass, "io.catalog " + name, () =>
                        {
                            bool ok = PayloadImportListEntry.TryRead(path, out PayloadImportListEntry entry, out string? error);
                            if (!ok)
                                return "failed: " + (error ?? "unknown");

                            return entry.Width.ToString(CultureInfo.InvariantCulture)
                                + "x"
                                + entry.Height.ToString(CultureInfo.InvariantCulture)
                                + " valid="
                                + entry.IsValid
                                + " legacy="
                                + entry.IsLegacy
                                + " file="
                                + FormatBytes(length)
                                + " png="
                                + (entry.ThumbnailPng?.Length ?? 0).ToString(CultureInfo.InvariantCulture);
                        });

                        Time(pass, "io.read " + name, () =>
                        {
                            if (!PayloadSerialization.TryReadPayloadFromFile(path, out Payload payload, out _, out string? error))
                                return "failed: " + (error ?? "unknown");

                            return payload.Width.ToString(CultureInfo.InvariantCulture)
                                + "x"
                                + payload.Height.ToString(CultureInfo.InvariantCulture)
                                + " cells="
                                + payload.Entries.Count.ToString(CultureInfo.InvariantCulture);
                        });
                    }
                }
                catch (Exception ex)
                {
                    Report("  pass failed: " + ex.GetType().Name + ": " + ex.Message);
                    TABLog.Error("Payload browser benchmark pass failed.", ex, category);
                }
                finally
                {
                    PayloadBrowser.Close();
                    if (projection is not null)
                        ModContent.GetInstance<ProjectionSystem>().RemoveProjection(projection);
                    if (touchedSelection)
                        ModContent.GetInstance<SelectionSystem>().ClearSelection(player);
                }

                TABLog.Flush();
            }

            Report("summary (warm measured passes)");
            var order = new List<string>();
            var grouped = new Dictionary<string, List<Sample>>(StringComparer.Ordinal);
            for (int i = 0; i < samples.Count; i++)
            {
                Sample sample = samples[i];
                if (sample.Pass < WarmupPasses)
                    continue;

                if (!grouped.TryGetValue(sample.Stage, out List<Sample>? list))
                {
                    list = [];
                    grouped[sample.Stage] = list;
                    order.Add(sample.Stage);
                }

                list.Add(sample);
            }

            var headline = new StringBuilder();
            headline.Append(
                category == "Benchmark"
                    ? "Logged under [Benchmark]."
                    : "Logged under [Generic].");

            for (int i = 0; i < order.Count; i++)
            {
                string stage = order[i];
                List<Sample> list = grouped[stage];
                list.Sort((a, b) => a.Milliseconds.CompareTo(b.Milliseconds));
                var byBytes = new List<Sample>(list);
                byBytes.Sort((a, b) => a.Bytes.CompareTo(b.Bytes));
                int mid = list.Count / 2;
                Report(
                    "  " + stage
                    + " | n=" + list.Count.ToString(CultureInfo.InvariantCulture)
                    + " | min " + FormatMs(list[0].Milliseconds)
                    + " med " + FormatMs(list[mid].Milliseconds)
                    + " max " + FormatMs(list[^1].Milliseconds)
                    + " | alloc med " + FormatBytes(byBytes[mid].Bytes));

                if (stage == "browser.open" || stage.StartsWith("browser.select ", StringComparison.Ordinal))
                {
                    double? coldMs = null;
                    for (int s = 0; s < samples.Count; s++)
                    {
                        if (samples[s].Pass == 0 && samples[s].Stage == stage)
                        {
                            coldMs = samples[s].Milliseconds;
                            break;
                        }
                    }

                    string label = stage == "browser.open"
                        ? "open"
                        : stage["browser.select ".Length..];
                    headline.Append(' ');
                    headline.Append(label);
                    if (coldMs is double cold)
                    {
                        headline.Append(" cold ");
                        headline.Append(FormatMs(cold));
                        headline.Append(',');
                    }

                    headline.Append(" warm med ");
                    headline.Append(FormatMs(list[mid].Milliseconds));
                    headline.Append('.');
                }
            }

            TABLog.Flush();
            return headline.ToString();
        }
    }
}
#endif
