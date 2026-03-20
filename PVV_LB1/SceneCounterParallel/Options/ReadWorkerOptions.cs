using FFMediaToolkit.Graphics;
using System.Drawing;

namespace PVV_LB1.SceneCounterParallel.Options
{
    internal record class ReadWorkerOptions : ScanStepOptionsBase
    {

        protected int readThreadNum;

        public ReadWorkerOptions(SceneCounterOptions scOpt, int frameCount, Size frameSize, int fps) : base(frameSize)
        {
            readThreadNum = scOpt.ReadThreadNum;

            InputPath = scOpt.InputPath;
            StartOffset = scOpt.StartOffset;
            TimeRangeInSeconds = scOpt.TimeRangeInSeconds;
            FrameCount = frameCount;
            FrameSize = frameSize;
            Fps = fps;
            FramesToRead = Math.Min(scOpt.TimeRangeInSeconds * fps, frameCount);
            StartFrameOffset = Math.Min(Math.Max((int)Math.Round(scOpt.StartOffset.TotalSeconds * fps), 0), frameCount - FramesToRead);
        }
        public string InputPath { get; }
        public TimeSpan StartOffset { get; }
        public int TimeRangeInSeconds { get; }
        public int FrameCount { get; }
        public Size FrameSize { get; }
        public int Fps { get; }
        public int FramesToRead { get; }
        public int StartFrameOffset { get; }
        public ImagePixelFormat PixelFormat { get; } = ImagePixelFormat.Bgr24;
    }
}
