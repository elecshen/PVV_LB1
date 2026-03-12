namespace PVV_LB1.ConsoleMonitor.MonitorSource.LoadAdapter
{
    // Пример адаптера для BlockingCollection
    public class BitmapPoolAdapter(SkBitmapPool pool) : ILoadAdapter
    {
        private readonly SkBitmapPool _pool = pool ?? throw new ArgumentNullException(nameof(pool));

        public int GetCurrent() => _pool.RentedCount;

        public int GetMax() => _pool.MaxSize;
    }
}