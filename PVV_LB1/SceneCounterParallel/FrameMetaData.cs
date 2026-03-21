namespace PVV_LB1.SceneCounterParallel
{
    internal record class FrameMetaData(double[] Vector)
    {
        public int SceneIndex {  get; set; }
        public double Distance { get; set; }
    }
}
