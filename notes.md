I have prepared a number of payloads for the testing framework. Move them under the testing payload. Here is some additional information:

- BlockModule: an assortment of various blocks such as grass,sand,moss,etc. It tests correct flow of Block Layer and its bases and mains interactions.
- WallModule: A simple assortment of various walls. It tests the Wall layer.
- FrameModule: A complex combination of frame tiles, that rely on other stacks below them. It tests the correct order of stack-based operations within the Frame Layer.
- PlantModule: Various plants and flowers, plus living leaf and wood blocks. It tests correct placement of plant frames, vines, grass. A combination of Block, Frame and Plant layers.
- WireModule: Various logic and wire related frames. It tests the Wire layer and related Frame layer operations.
- FluidModule: Four fluid types, each surrounded by walls. It tests the Fluid layer and Paint Layer.
- DetailModule: A solid block with various Sloped states. It tests the Detail layer.
- PaintModule: A ring of cloud blocks, filled with cloud walls, all with different paint and coatings. It tests the Paint layer.
- TreeModule: A module with cactus, tree, gem tree, ash, tree, and a bamboo. It tests the Tree layer.
- EntityModule: A module with signs, chest, Item Frame, and a mannequin. All filled with various items and text. It tests the Entity layer.