using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using TheArchitectsBlueprintMod.Config;
using TheArchitectsBlueprintMod.Core.Layers;

namespace TheArchitectsBlueprintMod.Core.Preview
{
    /// <summary>
    /// Lazy 64×64 tile RenderTarget cache for in-world projection previews.
    /// </summary>
    internal static class ProjectionPreviewCache
    {
        public const int ChunkTiles = 64;
        private const int MaxBakesPerFrame = 4;
        private const int TilePixelSize = 16;

        private readonly struct PendingBake(Projection projection, int chunkX, int chunkY)
        {
            public Projection Projection { get; } = projection;
            public int ChunkX { get; } = chunkX;
            public int ChunkY { get; } = chunkY;
        }

        private sealed class ChunkTarget
        {
            public RenderTarget2D Target = null!;
            public int ChunkX;
            public int ChunkY;
            public int TileWidth;
            public int TileHeight;
        }

        private sealed class ProjectionCache
        {
            public int InclusionVersion;
            public int EntryCount;
            public int Width;
            public int Height;
            public readonly Dictionary<long, ChunkTarget> Chunks = new();
        }

        private static readonly Dictionary<int, ProjectionCache> Caches = new();
        private static readonly Queue<PendingBake> Pending = new();
        private static readonly HashSet<(int OverlayKey, long ChunkKey)> PendingSet = new();
        private static int _bakesThisFrame;
        private static uint _bakeFrame;

        /// <summary>Disposes every cached chunk render target.</summary>
        public static void Clear()
        {
            // --- Detach GPU resources and queue main-thread dispose (OnWorldUnload may be off-thread).

            foreach (ProjectionCache cache in Caches.Values)
                DisposeChunks(cache);
            Caches.Clear();
            Pending.Clear();
            PendingSet.Clear();
            _bakesThisFrame = 0;
        }

        /// <summary>Removes one projection's chunk cache when that ghost is discarded.</summary>
        public static void Invalidate(int overlayInstanceKey)
        {
            // --- Dispose that projection's chunks and drop any bakes still waiting for it.

            DropPending(overlayInstanceKey);

            if (!Caches.Remove(overlayInstanceKey, out ProjectionCache? cache))
                return;

            DisposeChunks(cache);
        }

        /// <summary>Queues visible chunks that are not baked yet so the next update can bake them.</summary>
        public static void RequestVisibleBakes(Projection proj, int minX, int maxX, int minY, int maxY)
        {
            // --- Ignore an empty window, then queue each visible chunk the cache does not already hold.

            if (minX >= maxX || minY >= maxY || !proj.HasPayload)
                return;

            EnqueueMissingChunks(proj, proj.Payload, minX, maxX, minY, maxY);
        }

        /// <summary>Draws into a render target during update, then restores the previous device state.</summary>
        internal static void DrawInto(RenderTarget2D target, Action draw)
        {
            // --- Bind the target, draw, then put the backbuffer and viewport back.

            GraphicsDevice device = target.GraphicsDevice;
            RenderTargetBinding[] previousTargets = device.GetRenderTargets();
            Viewport previousViewport = device.Viewport;
            bool began = false;
            try
            {
                device.SetRenderTarget(target);
                device.Clear(Color.Transparent);
                Main.spriteBatch.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    SamplerState.PointClamp,
                    DepthStencilState.None,
                    RasterizerState.CullNone);
                began = true;
                draw();
            }
            finally
            {
                // Close only the batch this draw opened.
                if (began)
                    Main.spriteBatch.End();

                if (previousTargets.Length > 0 && previousTargets[0].RenderTarget is not null)
                    device.SetRenderTargets(previousTargets);
                else
                    device.SetRenderTarget(null);

                device.Viewport = previousViewport;
            }
        }

        /// <summary>Bakes queued chunks up to the per-frame cap. Call from update, before the world is drawn.</summary>
        public static void ProcessPendingBakes()
        {
            // --- Resolve each queued chunk against the live projection and bake it off the backbuffer.

            if (Main.dedServ || Pending.Count == 0)
                return;

            MainThreadGpuDispose.Flush();
            ResetBakeBudgetIfNewFrame();

            while (_bakesThisFrame < MaxBakesPerFrame && Pending.Count > 0)
            {
                PendingBake job = Pending.Dequeue();
                Projection proj = job.Projection;
                long chunkKey = PackChunkKey(job.ChunkX, job.ChunkY);
                PendingSet.Remove((proj.OverlayInstanceKey, chunkKey));

                if (proj.IsLocked || !proj.HasPayload || !proj.IsDefined)
                    continue;

                Payload payload = proj.Payload;
                ProjectionCache cache = GetOrCreateCache(proj, payload);
                if (TryGetReadyChunk(cache, chunkKey, out _))
                    continue;

                if (!TryBakeChunk(
                    proj,
                    payload,
                    job.ChunkX,
                    job.ChunkY,
                    relative => PayloadPreview.TryGetIncludedCell(proj, payload, relative, out _),
                    out ChunkTarget chunk))
                    continue;

                cache.Chunks[chunkKey] = chunk;
                _bakesThisFrame++;
            }
        }

        /// <summary>
        /// Blits cached chunks for the visible relative window. Missing chunks are queued, not baked.
        /// </summary>
        public static void DrawCached(
            SpriteBatch sb,
            Projection proj,
            Payload payload,
            int minX,
            int maxX,
            int minY,
            int maxY,
            Color tint)
        {
            // --- Queue misses for the next update, then blit each chunk that is already ready.

            MainThreadGpuDispose.Flush();
            ProjectionCache cache = EnqueueMissingChunks(proj, payload, minX, maxX, minY, maxY);
            int chunkMinX = minX / ChunkTiles;
            int chunkMaxX = (maxX - 1) / ChunkTiles;
            int chunkMinY = minY / ChunkTiles;
            int chunkMaxY = (maxY - 1) / ChunkTiles;

            for (int cy = chunkMinY; cy <= chunkMaxY; cy++)
            {
                for (int cx = chunkMinX; cx <= chunkMaxX; cx++)
                {
                    if (!TryGetReadyChunk(cache, PackChunkKey(cx, cy), out ChunkTarget chunk))
                        continue;

                    BlitChunk(sb, proj, chunk, minX, maxX, minY, maxY, tint);
                }
            }
        }

        /// <summary>Returns whether the local client prefers cached projection blits.</summary>
        public static bool IsCachedBlitEnabled()
        {
            // --- Read PreferencesConfig.Debug.Preview without allocating.

            return ModContent.GetInstance<PreferencesConfig>().Debug.Preview.UseCachedBlit;
        }

        /// <summary>Queues every visible chunk that is missing or disposed and returns that projection's cache.</summary>
        private static ProjectionCache EnqueueMissingChunks(
            Projection proj,
            Payload payload,
            int minX,
            int maxX,
            int minY,
            int maxY)
        {
            // --- Refresh cache identity, then record each missing chunk once.

            ProjectionCache cache = GetOrCreateCache(proj, payload);
            int overlayKey = proj.OverlayInstanceKey;
            int chunkMinX = minX / ChunkTiles;
            int chunkMaxX = (maxX - 1) / ChunkTiles;
            int chunkMinY = minY / ChunkTiles;
            int chunkMaxY = (maxY - 1) / ChunkTiles;

            for (int cy = chunkMinY; cy <= chunkMaxY; cy++)
            {
                for (int cx = chunkMinX; cx <= chunkMaxX; cx++)
                {
                    long chunkKey = PackChunkKey(cx, cy);
                    if (TryGetReadyChunk(cache, chunkKey, out _))
                        continue;

                    if (!PendingSet.Add((overlayKey, chunkKey)))
                        continue;

                    Pending.Enqueue(new PendingBake(proj, cx, cy));
                }
            }

            return cache;
        }

        /// <summary>Ensures the projection cache matches payload size and inclusion version.</summary>
        private static ProjectionCache GetOrCreateCache(Projection proj, Payload payload)
        {
            // --- Invalidate when inclusion, size, or sparse entry count changes.

            int key = proj.OverlayInstanceKey;
            if (Caches.TryGetValue(key, out ProjectionCache? cache)
                && cache.InclusionVersion == proj.InclusionVersion
                && cache.EntryCount == payload.Entries.Count
                && cache.Width == payload.Width
                && cache.Height == payload.Height)
            {
                return cache;
            }

            if (cache is not null)
                DisposeChunks(cache);

            cache = new ProjectionCache
            {
                InclusionVersion = proj.InclusionVersion,
                EntryCount = payload.Entries.Count,
                Width = payload.Width,
                Height = payload.Height,
            };
            Caches[key] = cache;
            return cache;
        }

        /// <summary>Bakes one chunk into a RenderTarget2D using LayerSystem.DrawRegion at scale 1.</summary>
        private static bool TryBakeChunk(
            Projection proj,
            Payload payload,
            int chunkX,
            int chunkY,
            Func<Point, bool> includeCell,
            out ChunkTarget chunk)
        {
            // --- Draw into a chunk target during update, when no sprite batch is open, then restore the device.

            chunk = null!;
            int originX = chunkX * ChunkTiles;
            int originY = chunkY * ChunkTiles;
            int tileW = Math.Min(ChunkTiles, payload.Width - originX);
            int tileH = Math.Min(ChunkTiles, payload.Height - originY);
            if (tileW <= 0 || tileH <= 0)
                return false;

            GraphicsDevice device = Main.graphics.GraphicsDevice;
            var target = new RenderTarget2D(
                device,
                tileW * TilePixelSize,
                tileH * TilePixelSize,
                false,
                SurfaceFormat.Color,
                DepthFormat.None);

            bool drew = false;
            try
            {
                DrawInto(target, () =>
                {
                    // Translation-invariant bake: local origin at (0,0), no live world-host markers.
                    Vector2 localOrigin = new(-originX * TilePixelSize, -originY * TilePixelSize);
                    LayerSystem.DrawRegion(
                        Main.spriteBatch,
                        payload.Entries,
                        originX,
                        originX + tileW,
                        originY,
                        originY + tileH,
                        localOrigin,
                        1f,
                        Color.White,
                        includeCell,
                        worldOriginX: null,
                        worldOriginY: null,
                        entities: payload.Entities,
                        cellLookup: payload.CellIndex);
                    drew = true;
                });
            }
            finally
            {
                if (!drew)
                    target.Dispose();
            }

            chunk = new ChunkTarget
            {
                Target = target,
                ChunkX = chunkX,
                ChunkY = chunkY,
                TileWidth = tileW,
                TileHeight = tileH,
            };
            return true;
        }

        /// <summary>Draws one chunk texture clipped to the visible relative window.</summary>
        private static void BlitChunk(
            SpriteBatch sb,
            Projection proj,
            ChunkTarget chunk,
            int minX,
            int maxX,
            int minY,
            int maxY,
            Color tint)
        {
            // --- Crop source pixels to the intersection of the chunk and the visible relative clip.

            int chunkMinX = chunk.ChunkX * ChunkTiles;
            int chunkMinY = chunk.ChunkY * ChunkTiles;
            int chunkMaxX = chunkMinX + chunk.TileWidth;
            int chunkMaxY = chunkMinY + chunk.TileHeight;

            int visMinX = Math.Max(minX, chunkMinX);
            int visMaxX = Math.Min(maxX, chunkMaxX);
            int visMinY = Math.Max(minY, chunkMinY);
            int visMaxY = Math.Min(maxY, chunkMaxY);
            if (visMinX >= visMaxX || visMinY >= visMaxY)
                return;

            var source = new Rectangle(
                (visMinX - chunkMinX) * TilePixelSize,
                (visMinY - chunkMinY) * TilePixelSize,
                (visMaxX - visMinX) * TilePixelSize,
                (visMaxY - visMinY) * TilePixelSize);

            Vector2 worldTopLeft = new(
                (proj.Area.X + visMinX) * TilePixelSize,
                (proj.Area.Y + visMinY) * TilePixelSize);
            Vector2 screenPos = worldTopLeft - Main.screenPosition;
            sb.Draw(chunk.Target, screenPos, source, tint);
        }

        /// <summary>Removes queued bakes for one projection.</summary>
        private static void DropPending(int overlayInstanceKey)
        {
            // --- Keep every other projection's queue order.

            if (Pending.Count == 0)
                return;

            int count = Pending.Count;
            for (int i = 0; i < count; i++)
            {
                PendingBake job = Pending.Dequeue();
                if (job.Projection.OverlayInstanceKey == overlayInstanceKey)
                {
                    PendingSet.Remove((overlayInstanceKey, PackChunkKey(job.ChunkX, job.ChunkY)));
                    continue;
                }

                Pending.Enqueue(job);
            }
        }

        private static void ResetBakeBudgetIfNewFrame()
        {
            if (_bakeFrame == Main.GameUpdateCount)
                return;

            _bakeFrame = Main.GameUpdateCount;
            _bakesThisFrame = 0;
        }

        /// <summary>Returns a baked chunk that still has a live render target.</summary>
        private static bool TryGetReadyChunk(ProjectionCache cache, long key, out ChunkTarget chunk)
        {
            // --- Treat a missing or disposed target as not ready.

            if (cache.Chunks.TryGetValue(key, out chunk!)
                && chunk.Target is { IsDisposed: false })
                return true;

            chunk = null!;
            return false;
        }

        private static long PackChunkKey(int chunkX, int chunkY) =>
            ((long)chunkX << 32) | (uint)chunkY;

        private static void DisposeChunks(ProjectionCache cache)
        {
            foreach (ChunkTarget chunk in cache.Chunks.Values)
                MainThreadGpuDispose.Dispose(chunk.Target);
            cache.Chunks.Clear();
        }
    }
}
