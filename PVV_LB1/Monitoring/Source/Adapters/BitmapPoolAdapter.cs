namespace PVV_LB1.Monitoring.Source.Adapters
{
    public class BitmapPoolAdapter(SkBitmapPool pool) : ILoadAdapter
    {
        private readonly SkBitmapPool _pool = pool ?? throw new ArgumentNullException(nameof(pool));

        public int GetCurrent() => _pool.RentedCount;

        public int GetMax() => _pool.MaxSize;
    }
}
