#if DEBUG
#nullable enable

using System;
using System.Collections;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TheArchitectsBlueprintMod.Core.TestCases;
using TheArchitectsBlueprintMod.Debug;

namespace TheArchitectsBlueprintMod.Core.TestCases.Layers
{
    /// <summary>Subject cells for the four ownership columns.</summary>
    internal readonly struct OwnershipColumns(Point mushroom, Point candle, Point pebble, Point stone)
    {
        public Point Mushroom { get; } = mushroom;

        public Point Candle { get; } = candle;

        public Point Pebble { get; } = pebble;

        public Point Stone { get; } = stone;
    }

    /// <summary>
    /// Packs layer columns as chambers: the subject tile, and a Bottom support when the subject is anchored.
    /// </summary>
    internal static class LayerColumnFixture
    {
        /// <summary>Packs the four ownership columns, applies them, and runs <paramref name="body"/>.</summary>
        public static IEnumerator RunColumns(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            Func<OwnershipColumns, IEnumerator> body)
        {
            // --- Grass under the mushroom, stone under the candle and pebble, and a bare stone control.

            if (!TestChamberSystem.Instance.HasOrigin)
            {
                reporter.Fail(caseTag, "Test chamber origin is not set.", TestPhase.Setup);
                yield break;
            }

            ChamberStack stack = TestChamberSystem.Instance.BeginStack();
            IEnumerator? run = null;
            try
            {
                Chamber mushroom = stack.Push(
                    1,
                    1,
                    SupportSide.Bottom,
                    TileID.Plants,
                    subjectFrameX: 8 * 18,
                    supportTile: TileID.Grass);
                Chamber candle = stack.Push(
                    1,
                    1,
                    SupportSide.Bottom,
                    TileID.WaterCandle,
                    supportTile: TileID.Stone);
                Chamber pebble = stack.Push(
                    1,
                    1,
                    SupportSide.Bottom,
                    TileID.SmallPiles,
                    subjectFrameX: 3 * 18,
                    supportTile: TileID.Stone);
                Chamber stone = stack.Push(1, 1, subjectTile: TileID.Stone);
                var columns = new OwnershipColumns(mushroom.Origin, candle.Origin, pebble.Origin, stone.Origin);
                run = stack.Run(player, reporter, caseTag, body(columns), seatInRange: true, reach: mushroom.Subject);
                while (run.MoveNext())
                    yield return run.Current;
            }
            finally
            {
                if (run is null)
                    stack.Dispose();
                (run as IDisposable)?.Dispose();
            }
        }

        /// <summary>Packs one mushroom column and runs <paramref name="body"/> on its subject cell.</summary>
        public static IEnumerator RunMushroom(
            Player player,
            ITestCaseReporter reporter,
            string caseTag,
            Func<Point, IEnumerator> body)
        {
            // --- The same grass-and-plant chamber layer_R01 uses for the mushroom column.

            if (!TestChamberSystem.Instance.HasOrigin)
            {
                reporter.Fail(caseTag, "Test chamber origin is not set.", TestPhase.Setup);
                yield break;
            }

            ChamberStack stack = TestChamberSystem.Instance.BeginStack();
            IEnumerator? run = null;
            try
            {
                Chamber mushroom = stack.Push(
                    1,
                    1,
                    SupportSide.Bottom,
                    TileID.Plants,
                    subjectFrameX: 8 * 18,
                    supportTile: TileID.Grass);
                run = stack.Run(player, reporter, caseTag, body(mushroom.Origin), seatInRange: true, reach: mushroom.Subject);
                while (run.MoveNext())
                    yield return run.Current;
            }
            finally
            {
                if (run is null)
                    stack.Dispose();
                (run as IDisposable)?.Dispose();
            }
        }
    }
}
#endif
