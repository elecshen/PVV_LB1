using System.Drawing;

namespace PVV_LB1.SceneCounterParallel.Options
{
    internal record ScanStepOptionsBase
    {
        private const int bitPerPixel = 3;
        public ScanStepOptionsBase(Size frameSize)
        {
            BufferSize = frameSize.Width * frameSize.Height * bitPerPixel;
        }
        public int BufferSize { get; }
    }
}