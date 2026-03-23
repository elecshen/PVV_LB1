using FFMediaToolkit.Decoding;
using FFMediaToolkit.Encoding;
using PVV_LB1.Drawer;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;

namespace PVV_LB1.SceneCounterParallel.Options
{
    internal record class FileMultiThreadSceneCounterOptions : MultiTreadSceneCounterOptions
    {
        [SetsRequiredMembers]
        public FileMultiThreadSceneCounterOptions(MultiTreadSceneCounterOptions scOpt, VideoStreamInfo info) : base(scOpt)
        {
            FrameCount = info.NumberOfFrames ?? throw new InvalidOperationException("Количество кадров неизвестно"); ;
            FrameSize = info.FrameSize;
            Fps = (int)Math.Round(info.AvgFrameRate);
            FramesToRead = Math.Min(base.TimeRangeInSeconds * Fps, FrameCount);
            StartFrameOffset = Math.Min(Math.Max((int)Math.Round(base.StartOffset.TotalSeconds * Fps), 0), FrameCount - FramesToRead);

            PixelsTotal = FrameSize.Width * FrameSize.Height;
            BufferSize = FrameSize.Width * FrameSize.Height * bitsPerPixel;

            TextDrawer = new(FrameSize, base.TextDrawerOpt);
            if (base.HistDrawerOpt is not null)
                HistDrawer = new(FrameSize, base.N, base.HistDrawerOpt);
            if (base.LinearDrawerOpt is not null)
                LinearDrawer = new(FrameSize, FrameCount, (float)base.Threshold, base.LinearDrawerOpt);

            EncoderSettings = new(
                FrameSize.Width,
                FrameSize.Height,
                Fps,
                VideoCodec.H264)
            {
                CRF = 20,
                //EncoderPreset = EncoderPreset.VerySlow
            };
            EncoderSettings.CodecOptions["threads"] = "8";
        }

        public int FrameCount { get; }
        public Size FrameSize { get; }
        public int Fps { get; }
        public int FramesToRead { get; }
        public int StartFrameOffset { get; }
        public int PixelsTotal { get; }
        public int BufferSize { get; }
        public VideoEncoderSettings EncoderSettings { get; }
        public SceneTextDrawer TextDrawer { get; }
        public HistGraphDrawer? HistDrawer { get; }
        public MemoLinearGraphDrawer? LinearDrawer { get; }
    }
}
