using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace TheArchitectsBlueprintMod.Core
{
    /// <summary>
    /// Owns Tile handles whose storage sits past the live world so payload views do not alias <c>Main.tile[0,0]</c>.
    /// See <c>docs/PAYLOAD_TILES.md</c> for the relationship among virtual payload cells, the old in-world scratch, and this pool.
    /// </summary>
    internal static class TilePool
    {
        private const int ScratchCount = 1;
        private const int EmptyCount = 1;
        private const int BackupCount = 1;
        private const int ReservedCount = ScratchCount + EmptyCount + BackupCount;
        private const int InitialPersistentCapacity = 64;
        private const BindingFlags StaticFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

        private static readonly List<Type> SliceTypes = [];
        private static readonly List<SliceAccessors> SliceAccessorCache = [];
        private static int _worldLength;
        private static int _persistentCapacity;
        private static int _persistentUsed;
        private static bool _ready;

        /// <summary>Scratch tile overwritten by the next <see cref="MaterializeScratch"/> call.</summary>
        public static Tile Scratch
        {
            get
            {
                // --- Keep one detached slot for immediate ToTile readers.
                EnsureReady();
                return TileFromId((uint)_worldLength);
            }
        }

        /// <summary>Stable air tile shared by empty payload cells.</summary>
        public static Tile EmptyAir
        {
            get
            {
                // --- Keep one detached air slot so empty cached views stay vacant.
                EnsureReady();
                Tile empty = TileFromId((uint)(_worldLength + ScratchCount));
                empty.Clear(TileDataType.All);
                return empty;
            }
        }

        /// <summary>Detached backup tile used while preview code temporarily writes a live world cell.</summary>
        public static Tile Backup
        {
            get
            {
                // --- Keep one detached slot so preview backups do not alias world (0,0).
                EnsureReady();
                return TileFromId((uint)(_worldLength + ScratchCount + EmptyCount));
            }
        }

        /// <summary>Writes a payload cell onto the scratch slot and returns that detached view.</summary>
        public static Tile MaterializeScratch(in PayloadCell cell)
        {
            // --- Clear leftover slice data, then copy the payload snapshot onto scratch.

            Tile scratch = Scratch;
            scratch.Clear(TileDataType.All);
            cell.CopyTileDataOnto(scratch);
            return scratch;
        }

        /// <summary>Materializes a stable detached tile for Identify caches.</summary>
        public static Tile MaterializeCached(in PayloadCell cell)
        {
            // --- Empty cells share one air tile; occupied cells keep their own storage.

            if (cell.IsEmpty)
                return EmptyAir;

            Tile cached = RentPersistent();
            cell.CopyTileDataOnto(cached);
            return cached;
        }

        /// <summary>Rents a stable detached tile for one cached payload view.</summary>
        public static Tile RentPersistent()
        {
            // --- Bump-allocate past the reserved slots; grow TileData when the pool is full.

            EnsureReady();
            if (_persistentUsed >= _persistentCapacity)
            {
                _persistentCapacity = Math.Max(_persistentCapacity * 2, _persistentCapacity + 1);
                int grownLength = _worldLength + ReservedCount + _persistentCapacity;
                GrowAllSlices(grownLength);
                EnsureAllSlicesAtLeast(grownLength);
            }

            uint tileId = (uint)(_worldLength + ReservedCount + _persistentUsed);
            _persistentUsed++;
            Tile tile = TileFromId(tileId);
            tile.Clear(TileDataType.All);
            return tile;
        }

        /// <summary>Releases cached payload tiles so the next lookup can reuse the same detached slots.</summary>
        public static void ResetPersistent()
        {
            // --- Lookups are sequential; rewinding the bump pointer keeps TileData growth bounded.
            _persistentUsed = 0;
        }

        /// <summary>Allocates detached TileData slots once the world tile arrays exist.</summary>
        private static void EnsureReady()
        {
            // --- Reuse the current pool only when every slice still covers the reserved and persistent range.

            int worldLength = Main.tile.Width * Main.tile.Height;
            if (worldLength <= 0)
                throw new InvalidOperationException("TilePool requires a loaded world.");

            int requiredLength = worldLength + ReservedCount + _persistentCapacity;
            if (_ready && _worldLength == worldLength && AllSlicesAtLeast(requiredLength))
                return;

            // A previous failed grow can leave arrays long while pointers still target freed storage.
            _ready = false;

            SliceTypes.Clear();
            SliceAccessorCache.Clear();
            AddSliceTypes(typeof(Tile).Assembly);
            Mod[] mods = ModLoader.Mods;
            for (int i = 0; i < mods.Length; i++)
            {
                Assembly assembly = mods[i].GetType().Assembly;
                if (assembly != typeof(Tile).Assembly)
                    AddSliceTypes(assembly);
            }

            CacheSliceAccessors();

            _worldLength = worldLength;
            _persistentCapacity = InitialPersistentCapacity;
            _persistentUsed = 0;
            int preparedLength = worldLength + ReservedCount + _persistentCapacity;
            GrowAllSlices(preparedLength);
            EnsureAllSlicesAtLeast(preparedLength);
            _ready = true;
        }

        /// <summary>Returns true when every cached slice array is at least <paramref name="requiredLength"/>.</summary>
        private static bool AllSlicesAtLeast(int requiredLength)
        {
            // --- A shortened sibling slice means tModLoader rebuilt world storage and the pool must grow again.

            if (SliceAccessorCache.Count == 0)
                return false;

            for (int i = 0; i < SliceAccessorCache.Count; i++)
            {
                Array? data = SliceAccessorCache[i].Data.GetValue(null) as Array;
                if (data is null || data.Length < requiredLength)
                    return false;
            }

            return true;
        }

        /// <summary>Throws when any registered slice is shorter than <paramref name="requiredLength"/>.</summary>
        private static void EnsureAllSlicesAtLeast(int requiredLength)
        {
            // --- Detached writes use unchecked Tile.Get indexes, so every slice must cover the pool range.

            for (int i = 0; i < SliceAccessorCache.Count; i++)
            {
                SliceAccessors accessors = SliceAccessorCache[i];
                Array? data = accessors.Data.GetValue(null) as Array;
                if (data is null || data.Length < requiredLength)
                {
                    _ready = false;
                    throw new InvalidOperationException(
                        $"TilePool slice {accessors.SliceType.FullName} length {data?.Length ?? 0} is below required {requiredLength}.");
                }
            }
        }

        /// <summary>Extends every registered tile-data array to <paramref name="newLength"/>.</summary>
        private static void GrowAllSlices(int newLength)
        {
            // --- Copy live world data forward so Main.tile handles stay valid.
            for (int i = 0; i < SliceAccessorCache.Count; i++)
                GrowSlice(SliceAccessorCache[i], newLength);
        }

        /// <summary>Grows one TileData&lt;T&gt; array, then repins it for Tile.Get.</summary>
        private static unsafe void GrowSlice(SliceAccessors accessors, int newLength)
        {
            // --- TileData lives in tModLoader internals; reflection copies, pins, and retargets the pointer.

            Array? oldData = accessors.Data.GetValue(null) as Array;
            if (oldData is null)
                throw new InvalidOperationException($"TilePool slice {accessors.SliceType.FullName} has no TileData array.");
            if (oldData.Length >= newLength)
                return;

            Array newData = Array.CreateInstance(accessors.SliceType, newLength);
            Array.Copy(oldData, newData, oldData.Length);

            GCHandle oldHandle = (GCHandle)accessors.Handle.GetValue(null)!;
            GCHandle newHandle = GCHandle.Alloc(newData, GCHandleType.Pinned);
            accessors.Data.SetValue(null, newData);
            accessors.Handle.SetValue(null, newHandle);
            accessors.Ptr.SetValue(null, Pointer.Box(newHandle.AddrOfPinnedObject().ToPointer(), accessors.Ptr.PropertyType));
            if (oldHandle.IsAllocated)
                oldHandle.Free();
        }

        /// <summary>Adds concrete ITileData structs from one assembly.</summary>
        private static void AddSliceTypes(Assembly assembly)
        {
            // --- Skip interfaces and open generics; TileData only stores closed unmanaged slices.

            Type[] types = assembly.GetTypes();
            for (int i = 0; i < types.Length; i++)
            {
                Type type = types[i];
                if (!type.IsValueType || type.IsGenericType || type.ContainsGenericParameters)
                    continue;
                if (!typeof(ITileData).IsAssignableFrom(type))
                    continue;
                if (!SliceTypes.Contains(type))
                    SliceTypes.Add(type);
            }
        }

        /// <summary>Resolves and stores TileData accessors for every registered slice type.</summary>
        private static void CacheSliceAccessors()
        {
            // --- Look up data, handle, and ptr once so later grows do not repeat reflection.

            SliceAccessorCache.Clear();
            for (int i = 0; i < SliceTypes.Count; i++)
                SliceAccessorCache.Add(ResolveAccessors(SliceTypes[i]));
        }

        /// <summary>Resolves TileData accessors for one slice type.</summary>
        private static SliceAccessors ResolveAccessors(Type sliceType)
        {
            // --- Missing TileData members cannot grow or verify this slice.

            Type tileDataType = typeof(Tile).Assembly.GetType("Terraria.TileData`1")!.MakeGenericType(sliceType);
            PropertyInfo? dataProperty = tileDataType.GetProperty("data", StaticFlags);
            FieldInfo? handleField = tileDataType.GetField("handle", StaticFlags);
            PropertyInfo? ptrProperty = tileDataType.GetProperty("ptr", StaticFlags);
            if (dataProperty is null || handleField is null || ptrProperty is null)
            {
                throw new InvalidOperationException(
                    $"TilePool could not resolve TileData accessors for {sliceType.FullName}.");
            }

            return new SliceAccessors(sliceType, dataProperty, handleField, ptrProperty);
        }

        /// <summary>Builds a Tile handle for a detached TileData index.</summary>
        private static Tile TileFromId(uint tileId)
        {
            // --- Tile is a readonly index; the public constructor is unavailable to mods.
            return Unsafe.As<uint, Tile>(ref tileId);
        }

        /// <summary>Cached reflection members for one TileData&lt;T&gt; slice.</summary>
        private readonly struct SliceAccessors(Type sliceType, PropertyInfo data, FieldInfo handle, PropertyInfo ptr)
        {
            public readonly Type SliceType = sliceType;
            public readonly PropertyInfo Data = data;
            public readonly FieldInfo Handle = handle;
            public readonly PropertyInfo Ptr = ptr;
        }
    }
}
