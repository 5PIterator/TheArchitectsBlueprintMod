#if DEBUG
#nullable enable

using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace TheArchitectsBlueprintMod.Debug
{
    /// <summary>
    /// One stacked test block: a subject rectangle plus the support cells the test asked for.
    /// </summary>
    internal sealed class Chamber
    {
        /// <summary>Creates a chamber the stack has not placed yet.</summary>
        internal Chamber(
            int width,
            int height,
            SupportSide support,
            ushort? subjectTile,
            short subjectFrameX,
            short subjectFrameY,
            ushort supportTile,
            bool chest,
            string? name)
        {
            // --- Hold the test's configuration until the stack assigns a world rectangle.

            Width = width;
            Height = height;
            Support = support;
            SubjectTile = subjectTile;
            SubjectFrameX = subjectFrameX;
            SubjectFrameY = subjectFrameY;
            SupportTile = supportTile;
            IsChest = chest;
            Name = name;
        }

        public int Width { get; }

        public int Height { get; }

        public SupportSide Support { get; }

        public ushort? SubjectTile { get; }

        public short SubjectFrameX { get; }

        public short SubjectFrameY { get; }

        public ushort SupportTile { get; }

        public bool IsChest { get; }

        public string? Name { get; }

        public Rectangle Subject { get; internal set; }

        public Point Origin => new(Subject.X, Subject.Y);

        public List<Point> SupportCells { get; } = [];
    }
}
#endif
