using FFMediaToolkit.Graphics;
using PVV_LB1.Drawer;

namespace PVV_LB1.SceneCounterParallel.Options
{
    internal record class SingleSceneCounterOptions(
        string InputPath,
        string OutputPath,
        TimeSpan StartOffset,
        int TimeRangeInSeconds,
        int N,
        int TNum,
        double Threshold)
    {
        public readonly int bitsPerPixel = 4;

        public ImagePixelFormat PixelFormat { get; } = ImagePixelFormat.Bgra32;
        public required DrawerOptions TextDrawerOpt { get; init; }
        public DrawerOptions? HistDrawerOpt { get; init; } = null;
        public DrawerOptions? LinearDrawerOpt { get; init; } = null;
    }
}
