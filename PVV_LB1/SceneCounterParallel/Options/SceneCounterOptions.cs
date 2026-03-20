namespace PVV_LB1.SceneCounterParallel.Options
{
    internal record class SceneCounterOptions(
        string InputPath,
        string OutputPath,
        TimeSpan StartOffset,
        int TimeRangeInSeconds,
        int N,
        int TNum)
    {
        private static int SetThreadDistribution(int tNum, int type)
        {
            return type switch
            {
                0 => (int)Math.Ceiling(tNum / 2.0),
                1 => tNum - (int)Math.Ceiling(tNum / 2.0),
                _ => throw new NotImplementedException(),
            };
        }

        public int ReadThreadNum { get; } = SetThreadDistribution(TNum, 0);
        public int ProcThreadNum { get; } = SetThreadDistribution(TNum, 1);
    }
}
