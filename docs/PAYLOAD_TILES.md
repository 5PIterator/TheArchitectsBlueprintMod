# Payload tiles and world tiles

The mod stores a copied structure as a **virtual payload**. Paste Identify, placement, and preview still need Terraria `Tile` handles. Those handles are indexes into tModLoader's world tile arrays. This page records how the three representations relate, why the old scratch path mutated the live world, and how `TilePool` keeps payload views off `Main.tile`.

## Three representations

| Representation | Type | Where the data lives | Lifetime |
|----------------|------|----------------------|----------|
| **Virtual payload** | `PayloadCell` | The mod's own boxed snapshot (`TileType`, wall, liquid, wire, paint, slope, and related slices) | Stable for the life of the projection or `.tab` file |
| **In-world scratch tile** | `Tile` handle | A live `Main.tile[x, y]` slot, historically world `(0, 0)` | Overwritten whenever that slot is written |
| **Detached scratch / cache tiles** | `Tile` handle | Extra `TileData` slots past `Main.tile.Width * Height` | Scratch lasts until the next `ToTile()`; cached Identify views last until the next lookup rebuild |

`PayloadCell` is the source of truth for copy, save, load, and paste intent. `Tile` is a view onto storage. A `Tile` value is only an index: tModLoader 1.4.4 defines `public readonly struct Tile` with a single `internal readonly uint TileId`. `Tile.Get<T>()` reads `TileData<T>` at that index. `Main.tile[x, y]` returns `new Tile((uint)(y + x * Height))`, so index `0` is world tile `(0, 0)`.

Mods cannot call the internal `Tile(uint)` constructor. `default(Tile)` and `new Tile()` both produce `TileId` 0, which is `Main.tile[0, 0]`.

## Virtual payload

Copy walks the selection and fills a `Payload` grid of `PayloadCell` values. Each cell holds a snapshot taken from a world tile at copy time, or from a loaded `.tab` / `.tab.json` document. Empty cells are air: no block, wall, or liquid.

Paste planning reads that snapshot directly for item demand, store/void decisions, and most placement writes. `PayloadCell.CopyToWorldTile(x, y)` writes the snapshot onto the live destination tile. That path never needs a temporary `Tile` view.

Identify, interaction resolution, and a few helpers still take a `Tile`. Those callers need a handle whose `Get<T>()` reads the payload snapshot.

## In-world scratch (old path)

The old `PayloadCell.ToTile()` path created `new Tile()` and copied the snapshot onto it. Because that handle was TileId 0, every `ToTile()` wrote payload data onto world `(0, 0)`. The old comment already said the returned tile was temporary and would be overwritten by the next `ToTile()` call.

That shared world cell behaved like a scratch buffer:

1. Caller A called `ToTile()`, which wrote cell A onto `(0, 0)` and returned a handle to `(0, 0)`.
2. Caller B called `ToTile()`, which wrote cell B onto the same slot.
3. Any later read of A's handle saw cell B, or whatever else currently occupied `(0, 0)`.

Empty `ToTile()` returned `new Tile()` without clearing the slot, so an empty cell reported whatever `(0, 0)` currently held.

Before the Identify cache, `PasteTile.PayloadTile` was a property: `PayloadTile => PayloadCell.ToTile()`. Immediate Identify reads after rematerializing could still look correct, because the caller rematerialized and then read before the next overwrite. Placement often read `PayloadCell` directly, so a paste could still place stone while a later Identify of the same cached handle saw a different cell.

Commit `0f6f195` cached the handle:

```csharp
EmptyPayloadTile = new();
PayloadTile = payloadCell.IsEmpty ? EmptyPayloadTile : payloadCell.ToTile();
```

After lookup build, every cached handle was TileId 0, and `(0, 0)` held only the last materialized cell. Empty cached views also aliased `(0, 0)`. That is why `layer_P07` saw empty `PayloadTile` cells reporting the chest at `(0, 0)`, and why `paste_P04` Fluid Identify saw water on every cached payload tile while placement still read stone from `PayloadCell`.

The same `new Tile()` alias also mutated the live world: materializing a payload overwrote `(0, 0)` even when no paste targeted that cell. Preview map color and entity draw later used the same `new Tile()` backup pattern, which copied the live preview cell onto `(0, 0)` for the duration of the draw.

## Current resolution

`TilePool` grows every registered `TileData<T>` array past the live world and builds `Tile` handles for those extra indexes. World handles stay valid because the grow copies existing arrays forward, pins the new arrays, and retargets the `data` / `handle` / `ptr` storage. `TileData.SetLength` is unused here: it reallocates and clears the arrays.

The pool reserves three stable slots, then bump-allocates persistent cache slots:

| Slot | TileId | Role |
|------|--------|------|
| Live world | `0 .. Width*Height-1` | `Main.tile[x, y]` |
| Scratch | `Width*Height` | `TilePool.MaterializeScratch` / `PayloadCell.ToTile()` write here. The next scratch write overwrites it. World `(0, 0)` stays untouched. |
| Empty air | `Width*Height + 1` | Shared vacant view for empty cached cells. Cleared on each get. |
| Backup | `Width*Height + 2` | Preview backup slot. Map color and entity draw `CopyFrom` the live preview cell here, then restore it after the draw. |
| Persistent cache | `Width*Height + 3` onward | One slot per occupied `PasteTile.PayloadTile`. `PastePlanningLookup.Build` calls `ResetPersistent()` so the next lookup reuses the same slots. |

`TilePool` APIs:

- `MaterializeScratch(cell)` clears the scratch slot, writes the payload snapshot, and returns the scratch handle. `PayloadCell.ToTile()` forwards here.
- `MaterializeCached(cell)` returns `EmptyAir` for empty cells, otherwise rents a persistent slot and writes the snapshot. `PayloadCell.MaterializeCachedTile()` forwards here.
- `Backup` is the detached preview backup handle.
- `ResetPersistent()` rewinds the persistent bump pointer at lookup build.

Call sites now choose a representation by lifetime:

- **Snapshot only.** Read `PayloadCell` fields, or write with `CopyToWorldTile`. Placement and store/void stay on this path.
- **Immediate `Tile` view.** Call `ToTile()` and finish the read before the next `ToTile()`. The handle is the detached scratch slot.
- **Cached Identify view.** Use `MaterializeCachedTile()` at lookup build. Empty cells share `EmptyAir`. Occupied cells keep their own persistent slot for the life of that lookup. Framing and FrameLayer logs that already have a `PasteTile` read `PayloadTile`.
- **Preview backup.** Copy the live preview cell onto `TilePool.Backup`, then restore it after the draw.
- **Live world.** `PasteTile.Source` and `PasteTile.Target` remain `Main.tile` handles. They are the copy-area and destination cells, not payload views.

`layer_P07` checks that empty cached views stay air and that a stone `PayloadTile` still reads as stone after later materializations. `payload_P22` through `payload_B25` check scratch isolation, cache stability, preview backup, and reserved TileIds.

## Why the pool exists

tModLoader has no public detached `Tile` constructor. Payload Identify still needs `Tile` handles. `TilePool` supplies those handles with storage that sits past the world, so a payload view can be cached, reread, and compared without writing onto `Main.tile[0, 0]` and without sharing one scratch cell across the whole lookup.
