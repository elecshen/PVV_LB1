using PVV_LB1.Drawer;

namespace PVV_LB1.SceneCounterParallel.Options
{
    internal record class SceneCounterOptions(
        string InputPath,
        string OutputPath,
        TimeSpan StartOffset,
        int TimeRangeInSeconds,
        int N,
        int TNum,
        double Threshold)
    {
        private int readThreadNum = 0;
        private int procThreadNum = 0;

        private static int SetThreadDistribution(int tNum, int type)
        {
            return type switch
            {
                0 => (int)Math.Ceiling(tNum / 2.0),
                1 => tNum - (int)Math.Ceiling(tNum / 2.0),
                _ => throw new NotImplementedException(),
            };
        }

        public int ReadThreadNum { get
            {
                if (readThreadNum == 0)
                    readThreadNum = SetThreadDistribution(TNum, 0);
                return readThreadNum;
            } 
        }
        public int ProcThreadNum
        {
            get
            {
                if (procThreadNum == 0)
                    procThreadNum = SetThreadDistribution(TNum, 1);
                return procThreadNum;
            }
        }
        public required DrawerOptions TextDrawerOpt { get; init; }
        public DrawerOptions? HistDrawerOpt { get; init; } = null;
        public DrawerOptions? LinearDrawerOpt { get; init; } = null;
    }
}
