using PVV_LB1.Monitoring.Source.Adapters;
using PVV_LB1.Monitoring.Source.Modules;

namespace PVV_LB1.Monitoring.Source
{
    public class LoadSource : IMetricSource, IDisposable
    {
        public string Name { get; }

        public IModuleProgress? ProgressModule => null;
        public IModuleLogger LoggerModule { get; }
        public IModuleTimeSeries TimeSeriesModule { get; }

        private readonly ILoadAdapter _adapter;

        public LoadSource(string name, ILoadAdapter adapter)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            _adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));

            TimeSeriesModule = new LoadTimeSeriesModule(adapter);
            LoggerModule = new LoadLoggerModule(this);
        }

        public void Dispose()
        {
            GC.SuppressFinalize(this);
            (_adapter as IDisposable)?.Dispose();
        }

        private class LoadTimeSeriesModule(ILoadAdapter adapter) : IModuleTimeSeries
        {
            private readonly ILoadAdapter _adapter = adapter;
            private readonly List<(DateTime Time, int Value)> _history = [];

            public void CollectMetric()
            {
                int cur = _adapter.GetCurrent();

                lock (_history)
                {
                    _history.Add((DateTime.UtcNow, cur));
                }
            }

            public IEnumerable<string> GetCsvLines()
            {
                yield return "Timestamp,Current,Max";

                var max = _adapter.GetMax();

                lock (_history)
                {
                    foreach (var (t, cur) in _history)
                    {
                        yield return $"{t:yyyy-MM-dd HH:mm:ss.fff},{cur},{(max >= 0 ? max : "∞")}";
                    }
                }
            }

            public int GetLatest()
            {
                lock (_history)
                    return _history.Count > 0
                        ? _history[^1].Value
                        : 0;
            }
        }

        private class LoadLoggerModule(LoadSource parent) : IModuleLogger
        {
            private const int BarWidth = 20;
            private readonly LoadSource _parent = parent;

            public IEnumerable<string> GetConsoleLines(int width)
            {
                var cur = ((LoadTimeSeriesModule)_parent.TimeSeriesModule).GetLatest();
                int max = _parent._adapter.GetMax();

                double pct = max > 0 ? (double)cur / max : 0;

                int filled = (int)(pct * BarWidth);
                string bar = new string('#', filled).PadRight(BarWidth, '-');

                string text = $"{_parent.Name}: [{bar}] {cur}/{max} ({pct:P0})";
                yield return text.Length > width ? text[..(width - 3)] + "..." : text.PadRight(width);
            }
        }
    }
}
