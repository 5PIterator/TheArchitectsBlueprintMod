# Payload fixtures

`.tab` assets loaded by `PayloadFixturePaths` from this folder.

## Per-layer modules

Each module is a **7×7** `.tab` prepared for layer coverage. Cases resolve them by file name through `PayloadFixturePaths`.

| File | Layer coverage | Contents |
|------|----------------|----------|
| [`BlockModule.tab`](BlockModule.tab) | Block layer, including bases and mains | Grass, sand, moss, and other blocks |
| [`WallModule.tab`](WallModule.tab) | Wall layer | Assortment of walls |
| [`FrameModule.tab`](FrameModule.tab) | Frame layer stack order | Frames that sit on stacks below them |
| [`PlantModule.tab`](PlantModule.tab) | Block, Frame, and Plant layers | Plants, flowers, vines, grass, living leaf, and living wood |
| [`WireModule.tab`](WireModule.tab) | Wire layer, actuators, and related Frame operations | Logic and wire frames, actuators, and actuated blocks |
| [`FluidModule.tab`](FluidModule.tab) | Fluid layer and Paint layer | Four fluid types, each surrounded by walls |
| [`DetailModule.tab`](DetailModule.tab) | Detail layer | One solid block in various slope and half-block states |
| [`PaintModule.tab`](PaintModule.tab) | Paint layer | Cloud-block ring filled with cloud walls, mixed paints and coatings |
| [`TreeModule.tab`](TreeModule.tab) | Tree layer | Cactus, tree, gem tree, ash tree, and bamboo |
| [`EntityModule.tab`](EntityModule.tab) | Entity layer | Signs, chest, item frame, and mannequin with items and text |
| [`UnknownModule.tab`](UnknownModule.tab) | Unknown layer | Unloaded or otherwise unknown tiles |

Cases `layer_P10`, `layer_B11`, and `layer_P14` load or paste each module. `paste_F05` times Build, Identify, and Manifest on every module. `layer_N15` and `layer_O16` use `BlockModule.tab`. Browser cases copy `BlockModule.tab`. `paste_O13` still times `SS_MassiveModded.tab`.

## Layer sample (paste inventory)

`paste_P04` builds a compact in-memory layer sample via `PayloadCellFixture.TryCreateLayerSamplePayload` (5×1: block, wall, paint, wire, one liquid cell). Materials fit in a few main inventory slots. Inventory give/restore lives in `InventoryHelpers`.
