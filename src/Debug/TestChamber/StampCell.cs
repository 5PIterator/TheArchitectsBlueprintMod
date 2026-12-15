#if DEBUG
#nullable enable

namespace TheArchitectsBlueprintMod.Debug
{
    /// <summary>One authority tile write for a chamber subject or support cell.</summary>
    internal readonly struct StampCell(int x, int y, ushort tileType, short frameX, short frameY)
    {
        public int X { get; } = x;

        public int Y { get; } = y;

        public ushort TileType { get; } = tileType;

        public short FrameX { get; } = frameX;

        public short FrameY { get; } = frameY;
    }
}
#endif
