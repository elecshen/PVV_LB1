namespace PVV_LB1.SceneCounterParallel
{
    internal record class FrameMetaData(double[] Vector)
    {
        private double distance;

        public int SceneIndex { get; set; }
        public double Distance
        {
            get => distance; set
            {
                distance = Math.Min(1, value);
            }
        }
    }
}
