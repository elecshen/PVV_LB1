namespace PVV_LB1.SceneCounterParallel
{
    public class PixelToBinMap
    {
        public readonly int[] R = new int[256];
        public readonly int[] G = new int[256];
        public readonly int[] B = new int[256];
        public readonly int BinCount;

        public PixelToBinMap(int n)
        {
            BinCount = n;
            int binSize = 256 / n;
            for (int i = 0; i < 256; i++)
            {
                int bin = i / binSize;
                if (bin >= n) bin = n - 1;
                R[i] = bin;
                G[i] = n + bin;
                B[i] = 2 * n + bin;
            }
        }

        public static (int[], int[], int[]) CreateMapArrays(int n)
        {
            int[] R = new int[256], G = new int[256], B = new int[256];
            int binSize = 256 / n;
            for (int i = 0; i < 256; i++)
            {
                int bin = i / binSize;
                if (bin >= n) bin = n - 1;
                R[i] = bin;
                G[i] = n + bin;
                B[i] = 2 * n + bin;
            }
            return (R, G, B);
        }
    }
}
