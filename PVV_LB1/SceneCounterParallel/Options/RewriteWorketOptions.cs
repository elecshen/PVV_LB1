using FFMediaToolkit.Encoding;
using PVV_LB1.Drawer;

namespace PVV_LB1.SceneCounterParallel.Options
{
    internal record class RewriteWorketOptions : OneChunkReadWorkerOptions
    {
        public RewriteWorketOptions(ReadWorkerOptions opt, string folderPath, int i) : base(i, opt)
        {
            OutputPath = folderPath + $"\\chunk{i:D2}.mp4";
            EncoderSettings = new(
                FrameSize.Width,
                FrameSize.Height,
                Fps,
                VideoCodec.H264)
            {
                CRF = 20,
                //EncoderPreset = EncoderPreset.VerySlow
            };

            TextDrawer = new(FrameSize, baseOpt.TextDrawerOpt);
            if (baseOpt.HistDrawerOpt is not null)
                HistDrawer = new(FrameSize, baseOpt.N, baseOpt.HistDrawerOpt);
            if (baseOpt.LinearDrawerOpt is not null)
                LinearDrawer = new(FrameSize, FrameCount, (float)baseOpt.Threshold, baseOpt.LinearDrawerOpt);
        }

        public string OutputPath { get; }
        public VideoEncoderSettings EncoderSettings { get; }
        public SceneTextDrawer TextDrawer { get; }
        public HistGraphDrawer? HistDrawer { get; }
        public LinearGraphDrawer? LinearDrawer { get; }
    }
}
