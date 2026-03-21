namespace PVV_LB1.SceneCounterParallel.Options
{
    internal record class OneChunkReadWorkerOptions : ReadWorkerOptions
    {
        public OneChunkReadWorkerOptions(ReadWorkerOptions opt, int readerNum)
            : base(opt)
        {
            ChunkSize = (FramesToRead + baseOpt.ReadThreadNum - 1) / baseOpt.ReadThreadNum;
            ChunkStartFrame = readerNum * ChunkSize;
            ChunkEndFrame = Math.Min(ChunkStartFrame + ChunkSize, FramesToRead);
            ChunkStartTS = TimeSpan.FromSeconds((double)(StartFrameOffset + ChunkStartFrame) / Fps);
        }

        protected OneChunkReadWorkerOptions(int workerNum, ReadWorkerOptions opt)
            : base(opt)
        {
            ChunkSize = (FramesToRead + baseOpt.TNum - 1) / baseOpt.TNum;
            ChunkStartFrame = workerNum * ChunkSize;
            ChunkEndFrame = Math.Min(ChunkStartFrame + ChunkSize, FramesToRead);
            ChunkStartTS = TimeSpan.FromSeconds((double)(StartFrameOffset + ChunkStartFrame) / Fps);
        }

        public int ChunkSize { get; }
        public TimeSpan ChunkStartTS { get; }
        public int ChunkStartFrame { get; }
        public int ChunkEndFrame { get; }
    }
}
