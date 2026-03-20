using System.Drawing;

namespace PVV_LB1.SceneCounterParallel.Options
{
    internal record class ProcWorkerOptions : ScanStepOptionsBase
    {
        public ProcWorkerOptions(SceneCounterOptions scOpt, Size frameSize) : base(frameSize)
        {
            PixelTotal = frameSize.Width * frameSize.Height;
            BinMap = new(scOpt.N);
        }
        public int PixelTotal { get; }
        public PixelToBinMap BinMap { get; }
    }
}
